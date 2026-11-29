"""Draw the English versions of the pictures that have Chinese painted in.

    python tools/build_art.py [--src base_ref/art] [--out workspace/art] [--font workspace/fonts/Alegreya.ttf]

Run tools/export_art_sources.py first: it writes the game's own pictures to base_ref/art
(atlases/, tutorials/, sprites/), which stays out of git. This script reads only those files.

Output, read by the plugin (Art.cs):
    textures/<texture name>.png      a Unity texture replaced by name (tutorial hint boxes)
    fgui/<package>/<item id>.png     a FairyGUI picture replaced by package and item id

What is drawn:
  - 21 tutorial hint boxes (keyboard, PlayStation and Xbox variants): the box is kept, the text is new.
  - The clock face: the twelve hours as clock times, the middle of each: 12, 2, 4 ... (the text says "7 AM", "midnight").
  - The large clock of the "pass time" screen, same words.
  - The tags on the martial arts page: Martial Arts, Grand Circulation, Minor Circulation.
"""
import argparse
import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parent.parent
SS = 4  # supersampling for small text

WHITE = (253, 253, 253, 255)
RED = (209, 33, 33, 255)
# The twelve hours, from the one on top of the clock, clockwise, as clock times (owner's ruling of 2026-11-29,
# see tools/fix_hours.py for the text). Each field of the dial is two hours, 子 from
# 11 PM to 1 AM, and its label sits in the middle of the field, so the labels are the middles: midnight, 2 AM ...
# The small dial has room for the number only; its night fields are light and its day fields dark.
HOURS = ["Midnight", "2 AM", "4 AM", "6 AM", "8 AM", "10 AM", "Noon", "2 PM", "4 PM", "6 PM", "8 PM", "10 PM"]
HOURS_SHORT = ["12", "2", "4", "6", "8", "10", "12", "2", "4", "6", "8", "10"]

# Tutorial hint boxes. A line is a list of parts: plain text, ("r", text) for red, ("g", glyph) for a
# controller button from the CommonPictures atlas.
R = lambda t: ("r", t)
G = lambda t: ("g", t)


def tutorials():
    t = {}
    for v, cast, wheel, interact, light, save, stick, world in (
            ("", None, None, None, None, None, None, None),
            ("_PS", "ui_ps_R2", "ui_ps_L2", "ui_ps_X", "ui_ps_L1", "ui_ps_fang", "ui_ps_L", "ui_ps_space"),
            ("_Xbox", "ui_xbox_RT", "ui_xbox_LT", "ui_xbox_A", "ui_xbox_LB", "ui_xbox_X", "ui_xbox_L", "ui_xbox_options")):
        pad = bool(v)
        t["Tutorial_Battle" + v] = dict(align="center", lines=[
            [R("Speed"), " decides the turn order"],
            ["On your turn, ", R("move freely")],
            ["within your ", R("movement range")],
            ["Pick a martial art, ", G(cast), " to cast"] if pad else ["Pick a martial art, ", R("left-click"), " to cast"]])
        t["Tutorial_Control" + v] = dict(align="left", lines=[
            ["Move: ", G(stick) if pad else R("WASD")],
            ["Quick Save: ", G(save) if pad else R("F5")]])
        if pad:
            t["Tutorial_Kongfu" + v] = dict(align="center", lines=[
                [G(wheel), " radial menu: open ", R("Martial Arts")],
                ["Equip an ", R("Internal Skill"), ", then a ", R("Martial Art")],
                [G(wheel), " radial menu: open ", R("Equipment")],
                ["Equip the ", R("Short Iron Staff")]])
            t["Tutorial_TimePass" + v] = dict(align="center", lines=[
                [G(wheel), " radial menu: open ", R("Wait")],
                ["Pass time quickly"]])
            t["Tutorial_dress" + v] = dict(align="left", lines=[
                ["Press ", G(interact), " to interact"],
                [G(wheel), " radial menu: open ", R("Equipment")],
                ["Press ", G(light), " to highlight interactables"]])
        else:
            t["Tutorial_Kongfu"] = dict(align="center", lines=[
                ["Open Martial Arts: ", R("P")],
                ["Equip an ", R("Internal Skill"), ", then a ", R("Martial Art")],
                ["Open Equipment: ", R("B")],
                ["(drag equipment to put it on)"]], small_last=True)
            t["Tutorial_TimePass"] = dict(align="center", lines=[[R("F6"), ": Pass time quickly"]])
            t["Tutorial_dress"] = dict(align="left", lines=[
                ["Press ", R("E"), " to interact"],
                ["Press ", R("B"), " to open Equipment"],
                [R("Alt"), " highlights interactables"]])
        t["Tutorial_MapJump" + v] = dict(align="left", lines=[
            ["Press ", G(world) if pad else R("M"), " to open the World Map"],
            ["Pick a landmark to ", R("fast travel")]])
        t["Tutorial_Save" + v] = dict(align="center", lines=[[G(save) if pad else R("F5"), ": Quick Save"]])
    return t


class Art:
    def __init__(self, src, out, font):
        self.src, self.out, self.font_path = Path(src), Path(out), str(font)
        self.atlases, self.tables, self.fonts = {}, {}, {}

    def font(self, size, weight=700):
        key = (size, weight)
        if key not in self.fonts:
            f = ImageFont.truetype(self.font_path, size)
            try:
                f.set_variation_by_axes([weight])
            except OSError:
                pass
            self.fonts[key] = f
        return self.fonts[key]

    def table(self, pkg):
        if pkg not in self.tables:
            rows = json.loads((self.src / "sprites" / f"{pkg}.json").read_text(encoding="utf-8"))
            self.tables[pkg] = rows
        return self.tables[pkg]

    def sprite(self, pkg, key):
        """A sprite by item id or name, at its original (untrimmed) size."""
        row = next(r for r in self.table(pkg) if r["id"] == key or r["name"] == key)
        name = f"{pkg}_{row['atlas_file'].replace('.png', '')}.png"
        if name not in self.atlases:
            self.atlases[name] = Image.open(self.src / "atlases" / name).convert("RGBA")
        w, h = (row["h"], row["w"]) if row["rot"] else (row["w"], row["h"])
        img = self.atlases[name].crop((row["x"], row["y"], row["x"] + w, row["y"] + h))
        if row["rot"]:
            img = img.rotate(90, expand=True)
        ow, oh = row.get("orig") or (row["w"], row["h"])
        ox, oy = row.get("off") or (0, 0)
        full = Image.new("RGBA", (ow, oh), (0, 0, 0, 0))
        full.paste(img, (ox, oy))
        return row, full

    def save(self, img, *parts):
        p = self.out.joinpath(*parts)
        p.parent.mkdir(parents=True, exist_ok=True)
        img.save(p, optimize=True)
        return p

    # ---- tutorial hint boxes -------------------------------------------------------------------

    def measure(self, line, size):
        f = self.font(size)
        w = 0
        for part in line:
            if isinstance(part, tuple) and part[0] == "g":
                w += round(size * 1.25)
            else:
                w += f.getlength(part[1] if isinstance(part, tuple) else part)
        return w

    def tutorial_fit(self, name, spec):
        """The largest text size at which this box holds its lines."""
        src = Image.open(self.src / "tutorials" / f"{name}.png").convert("RGBA")
        box = src.getchannel("A").point(lambda a: 255 if a > 128 else 0).getbbox()
        bw, bh = box[2] - box[0], box[3] - box[1]
        pad_x = 14 if bw > 250 else 12
        size = 26
        while size > 11:
            lh = round(size * 1.38)
            if max(self.measure(l, size) for l in spec["lines"]) <= bw - 2 * pad_x and lh * len(spec["lines"]) <= bh - 16:
                break
            size -= 1
        return size

    def tutorial(self, name, spec, size):
        src = Image.open(self.src / "tutorials" / f"{name}.png").convert("RGBA")
        alpha = src.getchannel("A")
        box = alpha.point(lambda a: 255 if a > 128 else 0).getbbox()
        bw, bh = box[2] - box[0], box[3] - box[1]
        lines = spec["lines"]
        pad_x = 14 if bw > 250 else 12
        lh = round(size * 1.38)
        s = SS
        layer = Image.new("RGBA", (src.width * s, src.height * s), (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        f = self.font(size * s)
        asc, desc = f.getmetrics()
        widest = max(self.measure(l, size) for l in lines)
        y0 = box[1] + (bh - lh * len(lines)) / 2
        for i, line in enumerate(lines):
            w = self.measure(line, size)
            if spec["align"] == "center":
                x = box[0] + (bw - w) / 2
            else:
                x = box[0] + max(pad_x, (bw - widest) / 2)
            fl, small = f, False
            if spec.get("small_last") and i == len(lines) - 1:
                small = True
                fl = self.font(size * s)
                w = fl.getlength("".join(p if isinstance(p, str) else p[1] for p in line)) / s
                x = box[0] + (bw - w) / 2
            base = (y0 + i * lh + (lh - (asc + desc) / s) / 2) * s
            for part in line:
                if isinstance(part, tuple) and part[0] == "g":
                    g = round(size * 1.25)
                    _, glyph = self.sprite("CommonPictures", part[1])
                    glyph = glyph.crop(glyph.getbbox())
                    k = g * s / max(glyph.size)
                    glyph = glyph.resize((max(1, round(glyph.width * k)), max(1, round(glyph.height * k))), Image.LANCZOS)
                    gy = (y0 + i * lh + lh / 2) * s - glyph.height / 2
                    layer.alpha_composite(glyph, (round(x * s + (g * s - glyph.width) / 2), round(gy)))
                    x += g
                    continue
                text, colour = (part[1], RED) if isinstance(part, tuple) else (part, WHITE)
                d.text((x * s, base), text, font=fl, fill=colour)
                x += fl.getlength(text) / s
        layer = layer.resize(src.size, Image.LANCZOS)
        out = Image.new("RGBA", src.size, (0, 0, 0, 0))
        out.putalpha(alpha)                      # the game's box: black, with its soft edge
        black = Image.new("RGBA", src.size, (0, 0, 0, 255))
        black.putalpha(alpha)
        black.alpha_composite(layer)
        return black

    # ---- clock faces ---------------------------------------------------------------------------

    @staticmethod
    def branch_spots(img, centre=None):
        """Centre and colour of each of the twelve characters of a clock face (Zi on top, clockwise)."""
        px = img.load()
        w, h = img.size
        cx, cy = centre or (w / 2, h / 2)
        acc = [[0, 0, 0, 0] for _ in range(12)]
        for y in range(h):
            for x in range(w):
                r, g, b, a = px[x, y]
                if a < 128:
                    continue
                ang = math.degrees(math.atan2(x - cx, cy - y)) % 360
                k = int(((ang + 15) % 360) // 30)
                c = acc[k]
                c[0] += x; c[1] += y; c[2] += (r + g + b) / 3; c[3] += 1
        return [((c[0] / c[3], c[1] / c[3]), c[2] / c[3] > 128) for c in acc]

    def label(self, text, size, fill, outline=None, stroke=0):
        s = SS
        f = self.font(size * s, 800)
        l, t, r, b = f.getbbox(text, stroke_width=stroke * s)
        img = Image.new("RGBA", (r - l + 4 * s, b - t + 4 * s), (0, 0, 0, 0))
        ImageDraw.Draw(img).text((2 * s - l, 2 * s - t), text, font=f, fill=fill,
                                 stroke_width=stroke * s, stroke_fill=outline)
        return img.resize((max(1, img.width // s), max(1, img.height // s)), Image.LANCZOS)

    def clock_small(self):
        row, src = self.sprite("Main", "n16fe")
        white = [w for _, w in self.branch_spots(src)]
        out = Image.new("RGBA", src.size, (0, 0, 0, 0))
        cx, cy, r = src.width / 2, src.height / 2, 39
        for k, name in enumerate(HOURS_SHORT):
            ang = k * 30
            lab = self.label(name, 14, WHITE if white[k] else (0, 0, 0, 255))      # upright, one size
            x, y = cx + r * math.sin(math.radians(ang)), cy - r * math.cos(math.radians(ang))
            out.alpha_composite(lab, (round(x - lab.width / 2), round(y - lab.height / 2)))
        return row, out

    def clock_large(self):
        row, src = self.sprite("TImeFastForward", "eum56")
        # The characters are the pieces not joined to the web of ring and spokes.
        a = src.getchannel("A").point(lambda v: 255 if v > 40 else 0)
        w, h = a.size
        px = a.load()
        seen = bytearray(w * h)
        comps = []
        for sy in range(h):
            for sx in range(w):
                if px[sx, sy] and not seen[sy * w + sx]:
                    stack, pts = [(sx, sy)], []
                    seen[sy * w + sx] = 1
                    while stack:
                        x, y = stack.pop()
                        pts.append((x, y))
                        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                            if 0 <= nx < w and 0 <= ny < h and px[nx, ny] and not seen[ny * w + nx]:
                                seen[ny * w + nx] = 1
                                stack.append((nx, ny))
                    comps.append(pts)
        comps.sort(key=len, reverse=True)
        web = Image.new("L", (w, h), 0)
        wp = web.load()
        for x, y in comps[0]:
            wp[x, y] = 255
        web = web.filter(ImageFilter.MaxFilter(5))          # keep the soft edge of the lines
        chars = Image.new("RGBA", src.size, (0, 0, 0, 0))
        chars.paste(src, (0, 0), Image.eval(web, lambda v: 255 - v))
        spots = self.branch_spots(chars, centre=(w / 2, h / 2 + 22))
        out = Image.new("RGBA", src.size, (0, 0, 0, 0))
        out.paste(src, (0, 0), web)
        for name, ((x, y), white) in zip(HOURS, spots):
            lab = self.label(name, 21, WHITE if white else (0, 0, 0, 255))   # one size; Midnight sets it
            out.alpha_composite(lab, (round(x - lab.width / 2), round(y - lab.height / 2)))
        return row, out

    # ---- tags on the martial arts page ---------------------------------------------------------

    def tag(self, item, lines):
        row, src = self.sprite("CommonPictures", item)
        w, h = src.size
        px = src.load()
        # The field is the dark inside; the characters are the lighter pixels on it.
        x0, x1, y0, y1 = 10, w - 10, 16, h - 18
        field = sorted(px[x, y][:3] for y in range(y0, y1) for x in range(x0, x1))
        light = field[-max(1, len(field) // 40)]
        low = [c for c in field if sum(c) < (sum(field[0]) + sum(light)) / 2]
        dark = low[len(low) // 2]                 # the usual colour of the field
        out = src.copy()
        op = out.load()
        thr = (sum(dark) + sum(light)) / 2
        for y in range(11, h - 11):
            for x in range(8, w - 8):
                r, g, b, a = op[x, y]
                near = any(sum(px[i, j][:3]) > thr - 30 for i in (x - 1, x, x + 1) for j in (y - 1, y, y + 1)
                           if 0 <= i < w and 0 <= j < h)
                if a > 200 and x0 - 1 <= x <= x1 and y0 - 3 <= y <= y1 + 3 and (r + g + b > thr - 30 or near):
                    op[x, y] = dark + (a,)
        s = SS
        size = 11
        f = self.font(size * s, 800)
        lh = round(size * 1.0) * s
        tw = max(f.getlength(t) for t in lines)
        text = Image.new("RGBA", (int(tw) + 4 * s, lh * len(lines) + 2 * s), (0, 0, 0, 0))
        d = ImageDraw.Draw(text)
        asc, desc = f.getmetrics()
        for i, t in enumerate(lines):
            d.text(((text.width - f.getlength(t)) / 2, i * lh + (lh - asc - desc) / 2 + s), t, font=f, fill=light + (255,))
        text = text.rotate(-90, expand=True, resample=Image.BICUBIC)   # reads top to bottom
        text = text.resize((max(1, text.width // s), max(1, text.height // s)), Image.LANCZOS)
        out.alpha_composite(text, (round((w - text.width) / 2), round((h - text.height) / 2)))
        return row, out

    # ---- all -----------------------------------------------------------------------------------

    def build(self):
        n = 0
        specs = tutorials()
        # One text size for every hint box (the largest that fits the fullest box), not a size per box.
        size = min(self.tutorial_fit(name, spec) for name, spec in specs.items())
        for name, spec in sorted(specs.items()):
            self.save(self.tutorial(name, spec, size), "textures", f"{name}.png"); n += 1
        for pkg, (row, img) in (("Main", self.clock_small()), ("TImeFastForward", self.clock_large())):
            self.save(img, "fgui", pkg, f"{row['id']}.png"); n += 1
        for item, lines in (("bpwa17", ["Martial", "Arts"]), ("pv3wv2a", ["Martial", "Arts"]),
                            ("bpwa16", ["Grand", "Circulation"]), ("bpwa18", ["Minor", "Circulation"])):
            row, img = self.tag(item, lines)
            self.save(img, "fgui", "CommonPictures", f"{row['id']}.png"); n += 1
        return n


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--src", default=REPO / "base_ref" / "art")
    ap.add_argument("--out", default=REPO / "workspace" / "art")
    ap.add_argument("--font", default=REPO / "workspace" / "fonts" / "Alegreya.ttf")
    a = ap.parse_args(argv)
    n = Art(a.src, a.out, a.font).build()
    print(f"{n} pictures -> {a.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
