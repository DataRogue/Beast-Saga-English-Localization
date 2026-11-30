"""Write the game's own pictures that tools/build_art.py redraws to base_ref/art (not in git).

    python tools/export_art_sources.py

    base_ref/art/atlases/<Package>_atlasN.png   FairyGUI atlas pages (same files as export_ui_atlases.py)
    base_ref/art/sprites/<Package>.json         where each picture of a package sits in its atlas
    base_ref/art/tutorials/Tutorial_*.png       the tutorial hint boxes
    base_ref/art/help/<name>.png                the help pages (fishing, catching gu insects), one tall picture each
"""
import json
import sys

import UnityPy

import bs_paths as P
import fgui
from fgui import Buf

OUT = P.BASE_REF / "art"
PACKAGES = ["CommonPictures", "Main", "TImeFastForward", "Gamble", "Login", "Options", "CurtainCall", "KungFu"]
# Each help page is one texture in an asset bundle of the same name.
HELP = ["fishjiaocheng", "guchongjiaocheng"]


def sprites(data):
    """The sprite table of a FairyGUI package: item id -> atlas, rectangle, trim."""
    b = Buf(data)
    b.string(4)
    b.version = b.i32()
    b.boolean(); b.string(); b.string()
    b.p += 20
    table = b.p
    b.seek(table, 4)
    b.strings = [b.string() for _ in range(b.i32())]
    b.seek(table, 2)
    out = {}
    for _ in range(b.u16()):
        nxt = b.u16()
        nxt += b.p
        item, atlas = b.s(), b.s()
        sp = {"atlas": atlas, "x": b.i32(), "y": b.i32(), "w": b.i32(), "h": b.i32(), "rot": b.boolean()}
        if b.version >= 2 and b.boolean():
            sp["off"] = (b.i32(), b.i32())
            sp["orig"] = (b.i32(), b.i32())
        out[item] = sp
        b.p = nxt
    return out


def main():
    for d in ("atlases", "sprites", "tutorials", "help"):
        (OUT / d).mkdir(parents=True, exist_ok=True)
    for name in PACKAGES:
        data = (P.REPO / "gamedata" / "fgui" / f"{name}_fui.bytes").read_bytes()
        pkg = fgui.read_package(data)
        items = {i["id"]: i for i in pkg["items"]}
        rows = []
        for iid, s in sprites(data).items():
            it, at = items.get(iid, {}), items.get(s["atlas"], {})
            rows.append({"pkg": pkg["name"], "pkg_id": pkg["id"], "id": iid, "name": it.get("name"),
                         "type": it.get("type"), "atlas_file": at.get("file"), **s})
        (OUT / "sprites" / f"{name}.json").write_text(json.dumps(rows, ensure_ascii=False, indent=0), encoding="utf-8")
        print(f"{name}: {len(rows)} pictures")
    env = UnityPy.load(str(P.DATA / "resources.assets"))
    n = t = 0
    for obj in env.objects:
        if obj.type.name != "Texture2D":
            continue
        name = obj.peek_name() or ""
        if name.startswith("Tutorial_"):
            obj.read().image.convert("RGBA").save(OUT / "tutorials" / f"{name}.png"); t += 1
        elif any(name.startswith(p + "_atlas") for p in PACKAGES):
            obj.read().image.convert("RGBA").save(OUT / "atlases" / f"{name}.png"); n += 1
    h = 0
    for name in HELP:
        for obj in UnityPy.load(str(P.DATA / "StreamingAssets" / name)).objects:
            if obj.type.name == "Texture2D" and (obj.peek_name() or "") == name:
                obj.read().image.convert("RGBA").save(OUT / "help" / f"{name}.png"); h += 1
    print(f"{n} atlas pages, {t} tutorial hint boxes, {h} help pages -> {OUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
