"""Read FairyGUI binary packages (*_fui.bytes) for the screen inventory.

The game's UI is FairyGUI. Each package lists components, and each component lists children.
For every text child this gives the box, the font, the size, the auto-size mode and the static text.

Usage: python fgui.py            reads gamedata/fgui/*.bytes, writes base_ref/scan/fgui.jsonl
"""
import json
import re
import struct
import sys

import bs_paths as P

HAN = re.compile(r"[㐀-鿿豈-﫿]")
OBJECT_TYPES = ["Image", "MovieClip", "Swf", "Graph", "Loader", "Group", "Text", "RichText", "InputText",
                "Component", "List", "Label", "Button", "ComboBox", "ProgressBar", "Slider", "ScrollBar",
                "Tree", "Loader3D"]
ITEM_TYPES = ["Image", "MovieClip", "Sound", "Component", "Atlas", "Font", "Swf", "Misc", "Unknown",
              "Spine", "DragonBones"]
AUTO_SIZE = ["None", "Both", "Height", "Shrink", "Ellipsis"]


class Buf:
    def __init__(self, data, strings=None, version=0, base=0, end=None):
        self.d = data
        self.p = base
        self.base = base
        self.end = len(data) if end is None else end
        self.strings = strings
        self.version = version

    def u8(self):
        v = self.d[self.p]
        self.p += 1
        return v

    def boolean(self):
        return self.u8() == 1

    def i16(self):
        v = struct.unpack_from(">h", self.d, self.p)[0]
        self.p += 2
        return v

    def u16(self):
        v = struct.unpack_from(">H", self.d, self.p)[0]
        self.p += 2
        return v

    def i32(self):
        v = struct.unpack_from(">i", self.d, self.p)[0]
        self.p += 4
        return v

    def f32(self):
        v = struct.unpack_from(">f", self.d, self.p)[0]
        self.p += 4
        return v

    def string(self, n=None):
        if n is None:
            n = self.u16()
        s = self.d[self.p:self.p + n].decode("utf-8", "replace")
        self.p += n
        return s

    def s(self):
        i = self.u16()
        if i == 65534:
            return None
        if i == 65533:
            return ""
        return self.strings[i] if i < len(self.strings) else None

    def sub(self):
        n = self.i32()
        b = Buf(self.d, self.strings, self.version, self.p, self.p + n)
        self.p += n
        return b

    def seek(self, table, block):
        """Jump to a block of the segment table that starts at `table`. False when it is absent."""
        keep = self.p
        self.p = table
        count = self.u8()
        if block < count:
            short = self.u8() == 1
            if short:
                self.p += 2 * block
                new = self.i16()
            else:
                self.p += 4 * block
                new = self.i32()
            if new > 0:
                self.p = table + new
                return True
        self.p = keep
        return False


def read_child(b, begin):
    b.seek(begin, 0)
    kind = b.u8()
    src = b.s()
    pkg = b.s()
    b.seek(begin, 0)
    b.p += 5
    child = {"type": OBJECT_TYPES[kind] if kind < len(OBJECT_TYPES) else str(kind), "src": src, "src_pkg": pkg,
             "id": b.s(), "name": b.s(), "x": b.i32(), "y": b.i32()}
    if b.boolean():
        child["w"] = b.i32()
        child["h"] = b.i32()
    if b.boolean():
        b.p += 16
    if b.boolean():
        child["scale"] = [round(b.f32(), 3), round(b.f32(), 3)]
    if b.boolean():
        b.p += 8
    if b.boolean():
        b.p += 9
    b.f32()
    rot = b.f32()
    if rot:
        child["rotation"] = round(rot, 2)
    if kind in (6, 7, 8) and b.seek(begin, 5):
        child["font"] = b.s()
        child["size"] = b.i16()
        b.p += 4
        child["align"] = b.u8()
        child["valign"] = b.u8()
        child["lineSpacing"] = b.i16()
        child["letterSpacing"] = b.i16()
        child["ubb"] = b.boolean()
        a = b.u8()
        child["autoSize"] = AUTO_SIZE[a] if a < len(AUTO_SIZE) else str(a)
        b.p += 3
        child["singleLine"] = b.boolean()
    if b.seek(begin, 6):
        if kind in (6, 7, 8):
            child["text"] = b.s()
        elif kind in (9, 11, 12, 13) and b.p < b.end:
            ext = b.u8()
            if ext in (11, 12, 13):     # label, button, combo box: the title set on this instance
                child["text"] = b.s()
                if ext == 12:
                    child["selectedText"] = b.s()
    return child


def read_component(raw):
    b = raw
    table = b.base
    out = {"children": []}
    if not b.seek(table, 0):
        return out
    out["w"] = b.i32()
    out["h"] = b.i32()
    if not b.seek(table, 2):
        return out
    n = b.i16()
    for _ in range(n):
        length = b.i16()
        cur = b.p
        try:
            out["children"].append(read_child(b, cur))
        except (IndexError, struct.error):
            out["children"].append({"type": "?", "error": True})
        b.p = cur + length
    return out


def read_package(data):
    b = Buf(data)
    if b.string(4) != "FGUI":
        raise ValueError("not a FairyGUI package")
    b.version = b.i32()
    b.boolean()
    pkg = {"id": b.string(), "name": b.string(), "version": b.version, "items": []}
    b.p += 20
    table = b.p
    b.seek(table, 4)
    strings = [b.string() for _ in range(b.i32())]
    if b.seek(table, 5):
        for _ in range(b.i32()):
            idx = b.u16()
            n = b.i32()
            strings[idx] = b.string(n)
    b.strings = strings
    pkg["strings"] = strings
    b.seek(table, 1)
    for _ in range(b.i16()):
        nxt = b.i32()
        nxt += b.p
        kind = b.u8()
        item = {"type": ITEM_TYPES[kind] if kind < len(ITEM_TYPES) else str(kind), "id": b.s(), "name": b.s()}
        b.s()
        item["file"] = b.s()
        b.boolean()
        item["w"] = b.i32()
        item["h"] = b.i32()
        if kind == 3:
            ext = b.u8()
            item["ext"] = OBJECT_TYPES[ext] if 0 < ext < len(OBJECT_TYPES) else "Component"
            try:
                item.update(read_component(b.sub()))
            except (IndexError, struct.error):
                item["error"] = True
        pkg["items"].append(item)
        b.p = nxt
    return pkg


def vertical(c):
    """One glyph per line: a line break after every glyph, or a box about one glyph wide and
    several tall that is free to wrap."""
    size = c.get("size") or 0
    w, h = c.get("w"), c.get("h")
    text = c.get("text") or ""
    lines = text.split("\n")
    if len(lines) >= 2 and all(len(x.strip()) == 1 and HAN.search(x) for x in lines):
        return True
    if not size or w is None or c.get("singleLine"):
        return False
    return w <= size * 1.6 and h >= size * 2 and c.get("autoSize") in ("None", "Height") and len(text.strip()) != 1


def main():
    src = P.REPO / "gamedata" / "fgui"
    P.SCAN.mkdir(parents=True, exist_ok=True)
    out = open(P.SCAN / "fgui.jsonl", "w", encoding="utf-8")
    total = texts = vert = 0
    for f in sorted(src.glob("*.bytes")):
        pkg = read_package(f.read_bytes())
        comps = [i for i in pkg["items"] if i["type"] == "Component"]
        n = 0
        for item in comps:
            for c in item.get("children", []):
                total += 1
                if c.get("type") in ("Text", "RichText", "InputText"):
                    c["vertical"] = vertical(c)
                    vert += c["vertical"]
                    texts += 1
                    n += 1
                if c.get("type") in ("Text", "RichText", "InputText") or c.get("text"):
                    row = {"pkg": pkg["name"], "pkg_id": pkg["id"], "comp": item["name"], "comp_id": item["id"],
                           "comp_w": item.get("w"), "comp_h": item.get("h")}
                    row.update(c)
                    out.write(json.dumps(row, ensure_ascii=False) + "\n")
        han = sum(1 for s in pkg["strings"] if HAN.search(s))
        print(f"{pkg['name']:24s} v{pkg['version']} items {len(pkg['items']):4d} components {len(comps):4d} "
              f"text fields {n:4d} strings with Chinese {han:4d}")
    print(f"children {total}, text fields {texts}, vertical candidates {vert}")


if __name__ == "__main__":
    sys.exit(main())
