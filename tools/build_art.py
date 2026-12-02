"""Draw the English versions of the pictures that have Chinese painted in.

    python tools/build_art.py [--src base_ref/art] [--out workspace/art] [--font workspace/fonts/Alegreya.ttf]

Run tools/export_art_sources.py first: it writes the game's own pictures to base_ref/art
(atlases/, tutorials/, sprites/, help/), which stays out of git. This script reads only those files.

Output, read by the plugin (Art.cs):
    textures/<texture name>.png      a Unity texture replaced by name (tutorial hint boxes, help pages)
    fgui/<package>/<item id>.png     a FairyGUI picture replaced by package and item id

What is drawn:
  - 21 tutorial hint boxes (keyboard, PlayStation and Xbox variants): the box is kept, the text is new.
  - The clock face: the twelve hours as clock times, the middle of each, counted to 24: 0, 2, 4 ... 22 (the text says "7 AM", "midnight").
  - The large clock of the "pass time" screen, same words.
  - The tags on the martial arts page: Martial Arts, Grand Circulation, Minor Circulation.
  - The two help pages (fishing, catching gu insects): the Chinese notes are taken out of the picture and
    English ones are drawn in their place.
  - The title logo (title screen, settings, credits; Simplified and Traditional): the brush characters stay, the
    game's English name is set beneath them.
  - The trigram names round the figure of the martial arts page: Qian, Dui, Li, Zhen, Kan, Xun.

    python tools/build_art.py --sheet staged/art_review     also writes before/after sheets of the last two
"""
import argparse
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parent.parent
SS = 4  # supersampling for small text

WHITE = (253, 253, 253, 255)
RED = (209, 33, 33, 255)
# The twelve hours, from the one on top of the clock, clockwise, as clock times (owner's ruling of 2026-11-29,
# see tools/fix_hours.py for the text). Each field of the dial is two hours, 子 from
# 11 PM to 1 AM, and its label sits in the middle of the field, so the labels are the middles: midnight, 2 AM ...
# The small dial has room for the number only. It counts 24 hours, 0 on top and 12 below (owner's choice of
# 2026-12-01: with 12, 2, 4 ... every number stood on the dial twice, once for the morning and once for the
# evening, and nothing said which). The text and the large clock keep "2 AM" and "2 PM", which say it themselves.
HOURS = ["Midnight", "2 AM", "4 AM", "6 AM", "8 AM", "10 AM", "Noon", "2 PM", "4 PM", "6 PM", "8 PM", "10 PM"]
HOURS_SHORT = [str(2 * k) for k in range(12)]      # 0, 2, 4 ... 22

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


# Help pages (fishing, catching gu insects): each is one tall picture of the game's own screens with notes painted in.
# The Chinese letters are taken out and English is drawn in their place.
NOTE, SMALL = 18, 15          # one size for the notes, one for the small labels of the pictured screen
GAMBLE_SIZE = 50              # the words on the plates of the dice table, one size for both
NOTE_STEP = 25                # line step of a note
# Each entry: kind, box of the Chinese (x0, y0, x1, y1), then what is drawn there.
#   small  a label of the pictured screen, light grey: text, "l" or "r" (which edge of the box it keeps)
#   note   an explanation, white with a dark edge: lines, x of the middle (None: from the left edge), top (None: centred)
#   dark   dark text on a light button: text
#   big    the catch prompt of the pictured screen: text
#   move   a part of the picture moved sideways: dx
#   arrows the arrows in the box are taken out and drawn again: (tail, tip) pairs
HELP_PAGES = {
    "fishjiaocheng": [
        ("arrows", (124, 10, 186, 72), [((188, 38), (146, 25)), ((188, 46), (150, 60))]),
        ("small", (26, 12, 124, 38), "Rod: Please Select", "l"),
        ("small", (26, 48, 124, 74), "Lure: Please Select", "l"),
        ("note", (186, 24, 422, 60), ["Choose a suitable rod and lure"], None, None),
        ("dark", (326, 296, 370, 322), "Start"),
        ("small", (26, 650, 124, 674), "Rod: Wooden Fishing Rod", "l"),
        ("small", (26, 686, 162, 712), "Lure: Earthworm Bait (1)", "l"),
        ("note", (486, 762, 680, 798), ["Fill the bar to land the fish"], 582, None),
        ("note", (380, 1156, 644, 1194), ["Keep the line inside the fan"], None, None),
        ("small", (26, 1290, 124, 1314), "Rod: Wooden Fishing Rod", "l"),
        ("small", (26, 1326, 162, 1352), "Lure: Earthworm Bait (3)", "l"),
        ("note", (518, 1418, 698, 1514),
         ["Clicking before the", "fish surfaces wears", "the line. At zero", "durability you fail."], 612, 1420),
        ("note", (2, 1682, 174, 1744), ["Left-click when the", "fish surfaces to stun", "it for a while."], 92, 1684),
        ("note", (290, 1784, 406, 1814), ["Left-click to stun the fish"], 348, None),
    ],
    "guchongjiaocheng": [
        ("small", (14, 20, 176, 46), "Bait: Honey Bug Bait ×2", "l"),
        ("note", (24, 100, 176, 164), ["Pick a suitable bait.", "The arrows change", "the amount."], 98, 104),
        ("small", (616, 50, 688, 72), "Countdown", "r"),
        ("note", (520, 108, 672, 168), ["More bait means a", "longer countdown."], 597, 112),
        ("note", (322, 234, 378, 266), ["Start"], 350, None),
        ("small", (14, 490, 186, 516), "Bait: Honey Bug Bait ×10", "l"),
        ("small", (616, 526, 688, 550), "Countdown", "r"),
        ("note", (12, 792, 182, 890),
         ["Put the round shadow", "over gu insects and", "left-click. One click", "can catch several."], 90, 794),
        ("big", (262, 898, 436, 934), "Left-click to catch"),
    ],
}


# The title logo: the brush characters stay as they are and the game's English name goes beneath the first two of
# them, where the picture is empty (the tail of the last character fills the room beneath the other two). Measures
# are for the 984 px wide picture; the small one of the settings screen is the same picture at 0.47 and gets the
# same line at 0.47.
LOGO_WORDS = "BEAST SAGA"
LOGO_SIZE = 68                # text size; capitals are 0.64 of it
LOGO_TRACK = 0.14             # air between the letters, in text sizes
LOGO_MID, LOGO_TOP = 270, 340  # middle of the line, top of its capitals
LOGOS = [("Login", "lyx4g26"), ("Login", "lyx4g27"), ("CurtainCall", "snup2"), ("CurtainCall", "snup3"),
         ("Options", "x61pe")]

# The trigram names round the figure of the martial arts page (KungFu, one picture, shown at 1.2). Six of the eight
# can be seen: Gen and Kun are behind the figure, and so is half of Xun, which the game draws faint. The names are
# the ones of the text tables (the pinyin). Each entry: name, boxes of the character in the picture as the atlas
# holds it (a fifth number: only pixels fainter than this are taken out, where the figure lies over the character),
# middle of the English, its turn in degrees clockwise. The names face outwards as the characters do, but the one
# in the lower half is turned to be read, not upside down.
TRIGRAM_SIZE = 17             # one size for all
TRIGRAMS = [
    ("Qian", [(113, 0, 138, 23)], (125.5, 10.5), 0),
    ("Dui", [(33, 32, 59, 59)], (46.5, 46.5), -45),
    ("Li", [(0, 113, 24, 137)], (11.0, 125.0), -90),
    ("Zhen", [(30, 192, 59, 219)], (45.5, 204.5), 45),
    ("Kan", [(229, 113, 251, 136)], (240.0, 122.0), 90),
    ("Xun", [(202, 30, 221, 42, 140), (214, 42, 221, 45, 110)], (216.5, 33.5), 45),
]


class Art:
    def __init__(self, src, out, font):
        self.src, self.out, self.font_path = Path(src), Path(out), str(font)
        self.atlases, self.tables, self.fonts = {}, {}, {}
        self.notes = []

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

    # ---- help pages ----------------------------------------------------------------------------

    @staticmethod
    def erase(img, box, dark=False, thr=150, grow=7, blur=7):
        """Take the letters out of a box: the letter pixels and a rim round them are filled from the picture around."""
        x0, y0, x1, y1 = box
        pad = 16
        X0, Y0, X1, Y1 = max(0, x0 - pad), max(0, y0 - pad), min(img.width, x1 + pad), min(img.height, y1 + pad)
        a = np.asarray(img.crop((X0, Y0, X1, Y1)).convert("RGB")).astype(np.float32)
        lum = a.mean(axis=2)
        inner = np.zeros(lum.shape, bool)
        inner[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0] = True
        letters = ((lum < thr) if dark else (lum > thr)) & inner
        m = np.asarray(Image.fromarray((letters * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(grow))) > 0
        keep = (~m).astype(np.float32)
        soft = lambda arr: np.asarray(Image.fromarray(arr.astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))).astype(np.float32)
        fill = soft(a * keep[..., None]) / np.maximum(soft(keep * 255) / 255.0, 0.02)[..., None]
        out = np.where(m[..., None], np.clip(fill, 0, 255), a).astype(np.uint8)
        img.paste(Image.fromarray(out), (X0, Y0))

    def cap_height(self, size, weight):
        box = self.font(size * SS, weight).getbbox("H")
        return (box[3] - box[1]) / SS

    def line(self, img, words, size, weight, fill, x, y, anchor="l", stroke=0):
        """One line of text; y is the top of the capital letters."""
        f = self.font(size * SS, weight)
        w = f.getlength(words)
        cap = f.getbbox("H")[1]
        pad = (stroke + 2) * SS
        layer = Image.new("RGBA", (int(w) + 2 * pad, size * SS * 2), (0, 0, 0, 0))
        ImageDraw.Draw(layer).text((pad, pad - cap), words, font=f, fill=fill, stroke_width=stroke * SS, stroke_fill=(0, 0, 0, 255))
        small = layer.resize((max(1, layer.width // SS), max(1, layer.height // SS)), Image.LANCZOS)
        left = x if anchor == "l" else x - w / SS if anchor == "r" else x - w / SS / 2
        img.alpha_composite(small, (int(round(left - pad / SS)), int(round(y - pad / SS))))

    @staticmethod
    def arrow(img, tail, tip, line=3, head=13):
        """A white arrow with a dark edge, like the ones of the picture."""
        (ax, ay), (bx, by) = tail, tip
        x0, y0 = int(min(ax, bx)) - 20, int(min(ay, by)) - 20
        x1, y1 = int(max(ax, bx)) + 20, int(max(ay, by)) + 20
        layer = Image.new("RGBA", ((x1 - x0) * SS, (y1 - y0) * SS), (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        length = math.hypot(bx - ax, by - ay)
        ux, uy = (bx - ax) / length, (by - ay) / length
        nx, ny = -uy, ux
        p = lambda x, y: ((x - x0) * SS, (y - y0) * SS)
        for grow, colour in ((1.5, (0, 0, 0, 255)), (0, (255, 255, 255, 255))):
            h, half = head + grow * 2, head * 0.42 + grow
            tx, ty = bx + ux * grow, by + uy * grow
            base = (tx - ux * h, ty - uy * h)
            d.line([p(ax - ux * grow, ay - uy * grow), p(tx - ux * h * 0.8, ty - uy * h * 0.8)],
                   fill=colour, width=int((line + grow * 2) * SS))
            d.polygon([p(tx, ty), p(base[0] + nx * half, base[1] + ny * half), p(base[0] - nx * half, base[1] - ny * half)],
                      fill=colour)
        img.alpha_composite(layer.resize((x1 - x0, y1 - y0), Image.LANCZOS), (x0, y0))

    def help_page(self, name, ops):
        img = Image.open(self.src / "help" / f"{name}.png").convert("RGBA")
        white, grey, ink = (255, 255, 255, 255), (236, 236, 236, 255), (20, 20, 20, 255)
        for op in ops:
            kind, box = op[0], op[1]
            x0, y0, x1, y1 = box
            if kind == "move":
                part = img.crop(box)
                self.erase(img, box)
                img.paste(part, (x0 + op[2], y0))
            elif kind == "arrows":
                self.erase(img, box, thr=225, grow=9)
                for tail, tip in op[2]:
                    self.arrow(img, tail, tip)
            elif kind == "small":
                self.erase(img, box, thr=120)
                self.line(img, op[2], SMALL, 600, grey, x0 + 2 if op[3] == "l" else x1 - 2,
                          (y0 + y1 - self.cap_height(SMALL, 600)) / 2, op[3])
            elif kind == "dark":
                self.erase(img, box, dark=True, thr=110)
                self.line(img, op[2], SMALL + 1, 700, ink, (x0 + x1) / 2, (y0 + y1 - self.cap_height(SMALL + 1, 700)) / 2, "c")
            else:
                note = kind == "note"
                self.erase(img, box, thr=225 if note else 150, grow=9)
                lines = op[2] if note else [op[2]]
                size = NOTE if note else NOTE + 2
                mid = op[3] if note else (x0 + x1) / 2
                top = op[4] if note and op[4] is not None else \
                    (y0 + y1 - self.cap_height(size, 700) - (len(lines) - 1) * NOTE_STEP) / 2
                for i, words in enumerate(lines):
                    if mid is None:
                        self.line(img, words, size, 700, white, x0 + 4, top + i * NOTE_STEP, "l", stroke=1)
                    else:
                        self.line(img, words, size, 700, white, mid, top + i * NOTE_STEP, "c", stroke=1)
        return img.convert("RGB")

    # ---- gambling table ------------------------------------------------------------------------

    def plate(self, img, centre, radius, word, size):
        """Take the character out of a round plate and write the word there, with the character's own edge colour."""
        a = np.asarray(img.convert("RGB")).astype(np.float32)
        h, w = a.shape[:2]
        yy, xx = np.mgrid[0:h, 0:w]
        far = (xx - centre[0]) ** 2 + (yy - centre[1]) ** 2
        disc = far <= radius ** 2
        sat = a.max(axis=2) - a.min(axis=2)
        ink = disc & ((a.mean(axis=2) < 95) | (sat > 45))
        # The character is the ink joined to the middle of the plate; the plate's own rim line is ink too and stays.
        glyph = ink & (far <= (radius * 0.62) ** 2)
        while True:
            grown = (np.asarray(Image.fromarray((glyph * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3))) > 0) & ink
            if grown.sum() == glyph.sum():
                break
            glyph = grown
        edge = glyph & (sat > 60)
        colour = tuple(int(v) for v in np.median(a[edge], axis=0)) if edge.sum() > size * 4 else None
        # The coloured edge of a lit character reaches a little past the plate's middle; grey rim lines have no colour.
        glyph |= (far <= (radius * 1.15) ** 2) & (sat > 60)
        m = np.asarray(Image.fromarray((glyph * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(7))) > 0
        keep = ((far <= (radius * 1.15) ** 2) & ~m & ~ink).astype(np.float32)
        blur = max(6, radius // 5)
        soft = lambda arr: np.asarray(Image.fromarray(arr.astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))).astype(np.float32)
        fill = soft(a * keep[..., None]) / np.maximum(soft(keep * 255) / 255.0, 0.02)[..., None]
        rgb = np.where(m[..., None], np.clip(fill, 0, 255), a).astype(np.uint8)
        out = Image.merge("RGBA", (*Image.fromarray(rgb).split(), img.getchannel("A")))
        f = self.font(size * SS, 800)
        stroke = max(2, size // 14) if colour else 0
        l, t, r, b = f.getbbox(word, stroke_width=stroke * SS)
        lay = Image.new("RGBA", (r - l + 4 * SS, b - t + 4 * SS), (0, 0, 0, 0))
        ImageDraw.Draw(lay).text((2 * SS - l, 2 * SS - t), word, font=f, fill=(16, 16, 16, 255),
                                 stroke_width=stroke * SS, stroke_fill=(colour + (255,)) if colour else None)
        lay = lay.resize((lay.width // SS, lay.height // SS), Image.LANCZOS)
        out.alpha_composite(lay, (round(centre[0] - lay.width / 2), round(centre[1] - lay.height / 2)))
        return out

    def gamble(self):
        """The Big and Small plates of the dice table: on the table picture, and as the lit pictures laid over it."""
        for item, word in (("UI_Bet_Item_da_1", "BIG"), ("UI_Bet_Item_da_2", "BIG"),
                           ("UI_Bet_Item_xiao1", "SMALL"), ("UI_Bet_Item_xiao2", "SMALL")):
            row, src = self.sprite("Gamble", item)
            yield row, self.plate(src, (src.width / 2, src.height / 2), 96, word, GAMBLE_SIZE)
        row, table = self.sprite("Gamble", "UI_Bet_background1")      # drawn at twice its size in the game
        for centre, word in (((146, 130), "SMALL"), ((576, 125), "BIG")):
            table = self.plate(table, centre, 48, word, GAMBLE_SIZE // 2)
        yield row, table

    # ---- title logo ----------------------------------------------------------------------------

    def logo(self, pkg, item):
        """The logo with the English name beneath its first two characters, in the logo's own two colours."""
        row, src = self.sprite(pkg, item)
        k = src.width / 984
        a = np.asarray(src)
        solid, lum = a[..., 3] > 250, a[..., :3].astype(np.int32).sum(axis=2)
        cream = tuple(int(v) for v in np.median(a[solid & (lum > 600)][:, :3], axis=0)) + (255,)
        ink = tuple(int(v) for v in np.median(a[solid & (lum < 150)][:, :3], axis=0)) + (255,)
        s = SS
        size = LOGO_SIZE * k * s
        f = self.font(round(size), 700)
        # letter by letter: the font's own kerning, and a little air
        spots, x = [], 0.0
        for i, ch in enumerate(LOGO_WORDS):
            spots.append(x)
            nxt = LOGO_WORDS[i + 1:i + 2]
            x += f.getlength(ch + nxt) - f.getlength(nxt) + (LOGO_TRACK * size if nxt else 0)
        left = LOGO_MID * k * s - x / 2
        top = LOGO_TOP * k * s - f.getbbox("H")[1]
        edge = max(1, round(2.6 * k * s))           # the dark edge of the brush characters, about as wide
        layer = Image.new("RGBA", (src.width * s, src.height * s), (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        for fill, stroke in ((ink, edge), (cream, 0)):
            for ch, dx in zip(LOGO_WORDS, spots):
                d.text((left + dx, top), ch, font=f, fill=fill, stroke_width=stroke, stroke_fill=fill)
        layer = layer.resize(src.size, Image.LANCZOS)
        box = layer.getbbox()
        over = int(((np.asarray(layer)[..., 3] > 40) & (a[..., 3] > 40)).sum())
        cap = (f.getbbox("H")[3] - f.getbbox("H")[1]) / s
        self.notes.append(f"logo {pkg}/{row['id']} {src.width}x{src.height}: '{LOGO_WORDS}' text size {LOGO_SIZE * k:.1f}, "
                          f"capitals {cap:.1f} px, box {box}, {over} px over the brush characters")
        out = src.copy()
        out.alpha_composite(layer)
        return row, out

    # ---- trigram names -------------------------------------------------------------------------

    def trigrams(self):
        """The figure of the martial arts page with the trigram names in English."""
        row, src = self.sprite("KungFu", "UI_Item")
        ox, oy = row.get("off") or (0, 0)
        a = np.array(src)
        grey = tuple(int(v) for v in np.median(a[a[..., 3] > 250][:, :3], axis=0))
        names = Image.new("RGBA", src.size, (0, 0, 0, 0))
        f = self.font(TRIGRAM_SIZE * SS, 700)
        for name, boxes, (mx, my), turn in TRIGRAMS:
            strength = 0
            for box in boxes:
                x0, y0, x1, y1 = (box[0] + ox, box[1] + oy, box[2] + ox, box[3] + oy)
                part = a[y0:y1, x0:x1, 3]
                gone = part < box[4] if len(box) > 4 else part > 0
                strength = max(strength, int(part[gone].max()) if gone.any() else 0)
                part[gone] = 0
            l, t, r, b = f.getbbox(name)
            pad = 2 * SS
            lab = Image.new("RGBA", (r - l + 2 * pad, b - t + 2 * pad), (0, 0, 0, 0))
            # a faint character gets a faint name
            ImageDraw.Draw(lab).text((pad - l, pad - t), name, font=f, fill=grey + (strength,))
            # the middle of the label is the middle of its capitals' height, so all names sit on one ring
            capbox = f.getbbox("H")
            cy = pad - t + (capbox[1] + capbox[3]) / 2
            side = int(2 * max(lab.width, lab.height))
            sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
            sq.alpha_composite(lab, (round(side / 2 - lab.width / 2), round(side / 2 - cy)))
            sq = sq.rotate(-turn, resample=Image.BICUBIC)
            sq = sq.resize((side // SS, side // SS), Image.LANCZOS)
            names.alpha_composite(sq, (round(mx + ox - sq.width / 2), round(my + oy - sq.height / 2)))
        out = Image.alpha_composite(names, Image.fromarray(a, "RGBA"))     # the figure lies over the names
        cap = self.cap_height(TRIGRAM_SIZE, 700)
        self.notes.append(f"trigram names KungFu/{row['id']} {src.width}x{src.height}: text size {TRIGRAM_SIZE}, capitals "
                          f"{cap:.1f} px in the picture, {cap * 1.2:.1f} px on a 1920x1080 screen (the page shows it at 1.2)")
        return row, out

    # ---- before and after ----------------------------------------------------------------------

    def sheet(self, path, rows, grounds, zoom=1):
        """The game's picture and ours side by side: the game's on the first ground, ours on every ground."""
        cells = []
        for pkg, item in rows:
            row, before = self.sprite(pkg, item)
            after = Image.open(self.out / "fgui" / pkg / f"{row['id']}.png").convert("RGBA")
            line = []
            for img, ground in [(before, grounds[0])] + [(after, g) for g in grounds]:
                cell = Image.new("RGBA", img.size, ground + (255,))
                cell.alpha_composite(img)
                line.append(cell.resize((img.width * zoom, img.height * zoom), Image.LANCZOS) if zoom != 1 else cell)
            cells.append(line)
        gap = 8
        w = max(sum(c.width + gap for c in line) for line in cells) + gap
        h = sum(line[0].height + gap for line in cells) + gap
        page = Image.new("RGB", (w, h), (30, 30, 30))
        y = gap
        for line in cells:
            x = gap
            for c in line:
                page.paste(c.convert("RGB"), (x, y))
                x += c.width + gap
            y += line[0].height + gap
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        page.save(path, quality=92)
        return path

    def sheets(self, folder):
        folder = Path(folder)
        return [self.sheet(folder / "logo_before_after.jpg", LOGOS, [(58, 62, 84), (196, 186, 164)]),
                self.sheet(folder / "trigrams_before_after.jpg", [("KungFu", "UI_Item")], [(214, 203, 180), (128, 128, 128)], zoom=3)]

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
        for name, ops in HELP_PAGES.items():
            self.save(self.help_page(name, ops), "textures", f"{name}.png"); n += 1
        for row, img in self.gamble():
            self.save(img, "fgui", "Gamble", f"{row['id']}.png"); n += 1
        for pkg, item in LOGOS:
            row, img = self.logo(pkg, item)
            self.save(img, "fgui", pkg, f"{row['id']}.png"); n += 1
        row, img = self.trigrams()
        self.save(img, "fgui", "KungFu", f"{row['id']}.png"); n += 1
        return n


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--src", default=REPO / "base_ref" / "art")
    ap.add_argument("--out", default=REPO / "workspace" / "art")
    ap.add_argument("--font", default=REPO / "workspace" / "fonts" / "Alegreya.ttf")
    ap.add_argument("--sheet", default="", help="folder for the before/after sheets of the logo and the trigram names")
    a = ap.parse_args(argv)
    art = Art(a.src, a.out, a.font)
    n = art.build()
    for note in art.notes:
        print(note)
    print(f"{n} pictures -> {a.out}")
    if a.sheet:
        for p in art.sheets(REPO / a.sheet):
            print("sheet", p)
    return 0


if __name__ == "__main__":
    sys.exit(main())
