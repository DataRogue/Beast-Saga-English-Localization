"""Redraw the paper tags painted into the map pictures (building names on the town maps) with English words.

    python tools/build_maps.py [--only map,map] [--sheet staged/review/maps_sheet] [--find]

Reads the game's map pictures from base_ref/art/minimaps (minimap_<map>.png, exported from the game's files by
texture name) and the labels from glossary/map_labels.tsv, writes workspace/art/textures/minimap_<map>.png,
which the plugin's art feature puts in place of the game's texture of that name. Neither picture folder is in git.

A tag is an upright strip of paper (one flat colour) with brush characters. For each label the strip around the
label's point is found by the paper colour, painted over with the colours around it, and a flat tag with the
English, read from left to right, is set on the same spot. --find lists every map with paper of that colour and the
strips on it (how the labels were found: 19 of 188 maps carry tags).
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

REPO = Path(__file__).resolve().parent.parent
SRC = REPO / "base_ref" / "art" / "minimaps"
OUT = REPO / "workspace" / "art" / "textures"
FONT = REPO / "workspace" / "fonts" / "Alegreya.ttf"
LABELS = REPO / "glossary" / "map_labels.tsv"
PAPER = np.array([226, 218, 204])
INK = (24, 23, 20)
SIZE = 15          # letters: capitals come out near 10 px, the smallest that reads well on the map screen
SS = 4


def font(size, weight=700):
    f = ImageFont.truetype(str(FONT), size)
    try:
        f.set_variation_by_axes([weight])
    except Exception:
        pass
    return f


def blobs(mask):
    h, w = mask.shape
    seen = np.zeros_like(mask)
    out = []
    ys, xs = np.nonzero(mask)
    for y0, x0 in zip(ys.tolist(), xs.tolist()):
        if seen[y0, x0]:
            continue
        st = [(y0, x0)]
        seen[y0, x0] = True
        a, b, c, d = x0, y0, x0, y0
        while st:
            y, x = st.pop()
            a, b, c, d = min(a, x), min(b, y), max(c, x), max(d, y)
            for yy, xx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                if 0 <= yy < h and 0 <= xx < w and mask[yy, xx] and not seen[yy, xx]:
                    seen[yy, xx] = True
                    st.append((yy, xx))
        out.append([a, b, c + 1, d + 1])
    return out


def strips(rgb):
    """Boxes (x0, y0, x1, y1) of the paper strips: paper pixels, grown by 3 px so that the brush strokes do not
    cut a strip in two; pieces that stand above one another in one column (a wide stroke across) are joined."""
    raw = np.abs(rgb.astype(int) - PAPER).max(axis=2) <= 10
    if raw.sum() < 100:
        return []
    mask = raw.copy()
    for dy in range(-3, 4):
        for dx in range(-3, 4):
            mask |= np.roll(np.roll(raw, dy, 0), dx, 1)
    bs = [b for b in blobs(mask) if (b[2] - b[0]) >= 16 and (b[3] - b[1]) >= 8]
    joined = True
    while joined:
        joined = False
        for i in range(len(bs)):
            for j in range(len(bs)):
                if i == j:
                    continue
                a, b = bs[i], bs[j]
                over = min(a[2], b[2]) - max(a[0], b[0])
                gap = max(a[1], b[1]) - min(a[3], b[3])
                if over >= 0.7 * min(a[2] - a[0], b[2] - b[0]) and gap <= 10 and max(a[2], b[2]) - min(a[0], b[0]) <= 44:
                    bs[i] = [min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3])]
                    del bs[j]
                    joined = True
                    break
            if joined:
                break
    return [b for b in bs if 20 <= b[2] - b[0] <= 44 and 20 <= b[3] - b[1] <= 260]


def fill(rgb, box):
    """Paint the box over with the colours around it: every pixel is the mean of the pixels on the box's edge,
    weighted by 1 / distance^3. A soft ground only; patch() then lays real map texture over what stays in view."""
    h, w = rgb.shape[:2]
    x0, y0, x1, y1 = max(box[0], 1), max(box[1], 1), min(box[2], w - 1), min(box[3], h - 1)
    ring = [(x, y0 - 1) for x in range(x0 - 1, x1 + 1)] + [(x, y1) for x in range(x0 - 1, x1 + 1)]
    ring += [(x0 - 1, y) for y in range(y0, y1)] + [(x1, y) for y in range(y0, y1)]
    rx = np.array([p[0] for p in ring], float)
    ry = np.array([p[1] for p in ring], float)
    rc = np.array([rgb[p[1], p[0]] for p in ring], float)
    yy, xx = np.mgrid[y0:y1, x0:x1]
    d2 = (xx[..., None] - rx) ** 2 + (yy[..., None] - ry) ** 2
    wgt = 1.0 / np.maximum(d2, 0.25) ** 1.5
    out = (wgt[..., None] * rc).sum(axis=2) / wgt.sum(axis=2)[..., None]
    rgb[y0:y1, x0:x1] = np.clip(out, 0, 255).astype(np.uint8)


def patch(rgb, before, bad, rect, open_side, reach=70):
    """Lay a piece of the map itself over rect (a part of an old tag that the new tag does not cover): the piece
    of the same size, within reach px, whose surroundings look most like the surroundings of rect. The side of
    rect that lies under the new tag (open_side: "top" or "bottom") is not compared. bad marks the old tags."""
    H, W = before.shape[:2]
    x0, y0, x1, y1 = rect
    if x1 - x0 < 2 or y1 - y0 < 2:
        return
    pts = []
    for t in (1, 2, 3):
        if open_side != "top":
            pts += [(x, y0 - t) for x in range(x0 - t, x1 + t)]
        if open_side != "bottom":
            pts += [(x, y1 - 1 + t) for x in range(x0 - t, x1 + t)]
        pts += [(x0 - t, y) for y in range(y0, y1)] + [(x1 - 1 + t, y) for y in range(y0, y1)]
    pts = [(x, y) for x, y in pts if 0 <= x < W and 0 <= y < H and not bad[y, x]]
    if len(pts) < 12:
        return
    px = np.array([p[0] for p in pts])
    py = np.array([p[1] for p in pts])
    want = before[py, px].astype(int)
    integ = np.pad(bad.astype(np.int32).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
    best, at = None, None
    for dy in range(-reach, reach + 1):
        if y0 + dy < 4 or y1 + dy > H - 4:
            continue
        for dx in range(-reach, reach + 1):
            if x0 + dx < 4 or x1 + dx > W - 4:
                continue
            a, b, c, d = x0 + dx - 3, y0 + dy - 3, x1 + dx + 3, y1 + dy + 3
            if integ[d, c] - integ[b, c] - integ[d, a] + integ[b, a]:
                continue
            diff = before[py + dy, px + dx].astype(int) - want
            score = (diff * diff).sum() / len(pts) + 0.15 * (abs(dx) + abs(dy))
            if best is None or score < best:
                best, at = score, (dx, dy)
    if at is None:
        return
    dx, dy = at
    rgb[y0:y1, x0:x1] = before[y0 + dy:y1 + dy, x0 + dx:x1 + dx]


def tag(english):
    """The new tag as an RGBA picture: paper, a brushed edge left and right, the words in ink."""
    f = font(SIZE * SS)
    lines = english.split("\n")
    probe = ImageDraw.Draw(Image.new("L", (8, 8)))
    widths = [probe.textlength(l, font=f) for l in lines]
    asc, desc = f.getmetrics()
    cap = f.getbbox("H")
    line_h = int(SIZE * SS * 1.02)
    w = int(max(widths) + 14 * SS)
    h = int(line_h * len(lines) + 7 * SS)
    im = Image.new("RGBA", (w, h), tuple(PAPER) + (255,))
    d = ImageDraw.Draw(im)
    rng = np.random.default_rng(len(english) * 131 + w)
    for side in (0, 1):                       # the brushed edges: a dark bar whose inner side wavers
        for y in range(0, h, SS):
            t = int((2.2 + rng.random() * 1.3) * SS)
            x0 = 0 if side == 0 else w - t
            d.rectangle([x0, y, x0 + t, y + SS], fill=(38, 37, 33, 255))
    d.rectangle([0, 0, w, SS // 2], fill=(120, 116, 106, 255))
    d.rectangle([0, h - SS // 2 - 1, w, h], fill=(120, 116, 106, 255))
    top = (h - line_h * len(lines)) / 2 + (line_h - (cap[3] - cap[1])) / 2 - cap[1] - 0.2 * SS
    for i, l in enumerate(lines):
        d.text(((w - widths[i]) / 2, top + i * line_h), l, font=f, fill=INK + (255,))
    return im.resize((round(w / SS), round(h / SS)), Image.LANCZOS)


def labels():
    out = {}
    for line in LABELS.read_text(encoding="utf-8").split("\n"):
        if not line or line.startswith("#"):
            continue
        c = line.split("\t")
        name, x, y, zh, en = c[:5]
        box = [int(v) for v in c[5].split(",")] if len(c) > 5 and c[5] else None
        out.setdefault(name, []).append((int(x), int(y), zh, en.replace("\\n", "\n"), box))
    return out


def build(name, labs, sheet=None):
    src = Image.open(SRC / ("minimap_%s.png" % name))
    rgb = np.array(src.convert("RGB"))
    before = rgb.copy()
    H, W = rgb.shape[:2]
    found = strips(rgb)
    bad = np.zeros((H, W), bool)
    for b in found:
        bad[max(b[1] - 3, 0):b[3] + 3, max(b[0] - 2, 0):b[2] + 2] = True
    placed, notes = [], []
    for x, y, zh, en, hand in labs:
        hit = [b for b in found if b[0] - 2 <= x <= b[2] + 2 and b[1] - 2 <= y <= b[3] + 2]
        if hand:
            for b in hit:
                found.remove(b)
            hit = [hand]
            found.append(hand)
            bad[max(hand[1] - 3, 0):hand[3] + 3, max(hand[0] - 2, 0):hand[2] + 2] = True
        if not hit:
            notes.append("NO STRIP at %d,%d for %s" % (x, y, zh))
            continue
        b = hit[0]
        box = [b[0] - 1, b[1] - 2, b[2] + 1, b[3] + 2]
        fill(rgb, box)
        t = tag(en)
        cx, cy = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2
        px = min(max(cx - t.width // 2, 1), W - t.width - 1)
        py = min(max(cy - t.height // 2, 1), H - t.height - 1)
        placed.append((px, py, t, zh, en, b))
    # two new tags that would overlap: move them apart along the line between their centres
    for _ in range(40):
        moved = False
        for i in range(len(placed)):
            for j in range(i + 1, len(placed)):
                a, c = placed[i], placed[j]
                ox = min(a[0] + a[2].width, c[0] + c[2].width) - max(a[0], c[0]) + 2
                oy = min(a[1] + a[2].height, c[1] + c[2].height) - max(a[1], c[1]) + 2
                if ox > 0 and oy > 0:
                    if oy <= ox:
                        s = (oy + 1) // 2 * (1 if a[1] <= c[1] else -1)
                        placed[i] = (a[0], a[1] - s) + a[2:]
                        placed[j] = (c[0], c[1] + s) + c[2:]
                    else:
                        s = (ox + 1) // 2 * (1 if a[0] <= c[0] else -1)
                        placed[i] = (a[0] - s, a[1]) + a[2:]
                        placed[j] = (c[0] + s, c[1]) + c[2:]
                    moved = True
        if not moved:
            break
    final = []
    for px, py, t, zh, en, b in placed:
        px = min(max(px, 1), W - t.width - 1)
        py = min(max(py, 1), H - t.height - 1)
        final.append((px, py, t))
        x0, x1 = max(b[0] - 1, 0), min(b[2] + 1, W)
        y0, y1 = max(b[1] - 2, 0), min(b[3] + 2, H)
        if px > x0 or px + t.width < x1:                       # the new tag is not over the old one at all
            patch(rgb, before, bad, (x0, y0, x1, y1), "none")
            continue
        if py > y0:
            patch(rgb, before, bad, (x0, y0, x1, min(py + 2, y1)), "bottom")
        if py + t.height < y1:
            patch(rgb, before, bad, (x0, max(py + t.height - 2, y0), x1, y1), "top")
    im = Image.fromarray(rgb)
    for px, py, t in final:
        im.paste(t, (px, py), t)
    extra = [b for b in found if not any(p[5] is b for p in placed)]
    if extra:
        notes.append("strips without a label: %s" % extra)
    OUT.mkdir(parents=True, exist_ok=True)
    if src.mode == "RGBA":
        im.putalpha(src.getchannel("A"))
    im.save(OUT / ("minimap_%s.png" % name), optimize=True)
    print("%-24s %d of %d tags%s" % (name, len(placed), len(labs), "".join("\n    " + n for n in notes)))
    if sheet:
        Path(sheet).mkdir(parents=True, exist_ok=True)
        both = Image.new("RGB", (W * 2 + 8, H), (40, 40, 40))
        both.paste(Image.fromarray(before), (0, 0))
        both.paste(im.convert("RGB"), (W + 8, 0))
        both.save(Path(sheet) / ("map_%s.jpg" % name), quality=88)
    return len(placed)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only")
    ap.add_argument("--sheet")
    ap.add_argument("--find", action="store_true")
    a = ap.parse_args()
    if a.find:
        for f in sorted(SRC.glob("minimap_*.png")):
            s = strips(np.array(Image.open(f).convert("RGB")))
            if s:
                print(f.stem[8:], [(b[0], b[1], b[2] - b[0], b[3] - b[1]) for b in s])
        return 0
    labs = labels()
    n = 0
    for name in sorted(labs):
        if a.only and name not in a.only.split(","):
            continue
        n += build(name, labs[name], a.sheet)
    print(n, "tags redrawn")
    return 0


if __name__ == "__main__":
    sys.exit(main())
