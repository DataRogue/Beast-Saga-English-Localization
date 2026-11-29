"""Pack a .ttf into a Unity asset bundle the game can load.

Unity 2021.3 cannot turn a font file on disk into a usable Font at run time,
and the only editor that could build a bundle for this player is 2021.3 itself.
The game ships one bundle with a dynamic Font in it (StreamingAssets/uipanelname).
This tool uses that bundle as a template: it keeps the Font, its texture and its
material, swaps in our font data and metrics, removes every other object, and
renames the bundle so it cannot clash with the game's own.

The output holds no game content: an empty font texture, a stock font material,
and the OFL font.

    python tools/build_font_bundle.py workspace/fonts/Alegreya-Regular.ttf
    -> workspace/fonts/bundles/Alegreya-Regular.bundle
"""
import hashlib
import struct
import sys
from pathlib import Path

import UnityPy

from bs_paths import REPO, STREAMING

TEMPLATE = STREAMING / "uipanelname"
OUT_DIR = REPO / "workspace" / "fonts" / "bundles"
IMPORT_SIZE = 16.0  # the size the template font was imported at; metrics are stored for this size


def ttf_metrics(data: bytes):
    """unitsPerEm, hhea ascender/descender/lineGap and the family name, read straight from the tables."""
    num = struct.unpack(">H", data[4:6])[0]
    tables = {}
    for i in range(num):
        tag, _, off, length = struct.unpack(">4sIII", data[12 + 16 * i: 28 + 16 * i])
        tables[tag.decode("latin1")] = (off, length)
    off, _ = tables["head"]
    upm = struct.unpack(">H", data[off + 18: off + 20])[0]
    off, _ = tables["hhea"]
    asc, desc, gap = struct.unpack(">hhh", data[off + 4: off + 10])
    off, _ = tables["name"]
    _, count, string_off = struct.unpack(">HHH", data[off: off + 6])
    family = None
    for i in range(count):
        pid, eid, lid, nid, length, o = struct.unpack(">HHHHHH", data[off + 6 + 12 * i: off + 18 + 12 * i])
        if nid != 1:
            continue
        raw = data[off + string_off + o: off + string_off + o + length]
        if pid == 3:
            family = raw.decode("utf-16-be")
            break
        if pid == 1 and family is None:
            family = raw.decode("latin1")
    return upm, asc, desc, gap, family or "Font"


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 1
    ttf = Path(sys.argv[1])
    data = ttf.read_bytes()
    upm, asc, desc, gap, family = ttf_metrics(data)
    stem = ttf.stem
    bundle_name = "bs_font_" + stem.lower().replace("-", "_")

    env = UnityPy.load(str(TEMPLATE))
    bundle = env.file
    (old_cab, sf), = bundle.files.items()

    font = tex = mat = ab = None
    for o in list(sf.objects.values()):
        n = o.type.name
        if n == "Font":
            font = o
        elif n == "AssetBundle":
            ab = o
    ft = font.read_typetree()
    tex_id = ft["m_Texture"]["m_PathID"]
    mat_id = ft["m_DefaultMaterial"]["m_PathID"]
    keep = {font.path_id, ab.path_id, tex_id, mat_id}
    for pid in [p for p in sf.objects if p not in keep]:
        del sf.objects[pid]

    scale = IMPORT_SIZE / upm
    ft["m_Name"] = stem
    ft["m_FontData"] = list(data) if isinstance(ft["m_FontData"], list) else data
    ft["m_FontNames"] = [family]
    ft["m_FontSize"] = IMPORT_SIZE
    ft["m_Ascent"] = asc * scale
    ft["m_Descent"] = desc * scale
    ft["m_LineSpacing"] = (asc - desc + gap) * scale
    ft["m_CharacterRects"] = []
    ft["m_KerningValues"] = []
    ft["m_FallbackFonts"] = []
    font.save_typetree(ft)

    at = ab.read_typetree()
    at["m_Name"] = bundle_name
    at["m_AssetBundleName"] = bundle_name
    at["m_Dependencies"] = []
    ptrs = [{"m_FileID": 0, "m_PathID": p} for p in (font.path_id, tex_id, mat_id)]
    at["m_PreloadTable"] = ptrs
    entry = {"preloadIndex": 0, "preloadSize": len(ptrs), "asset": {"m_FileID": 0, "m_PathID": font.path_id}}
    key = f"assets/bs_fonts/{stem.lower()}.ttf"
    at["m_Container"] = [(key, entry)] if isinstance(at["m_Container"], list) else {key: entry}
    if "m_MainAsset" in at:
        at["m_MainAsset"] = {"preloadIndex": 0, "preloadSize": 0, "asset": {"m_FileID": 0, "m_PathID": 0}}
    ab.save_typetree(at)

    new_cab = "CAB-" + hashlib.md5(bundle_name.encode()).hexdigest()
    bundle.files[new_cab] = bundle.files.pop(old_cab)
    try:
        sf.name = new_cab
    except Exception:
        pass

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out = OUT_DIR / f"{stem}.bundle"
    out.write_bytes(bundle.save(packer="lz4"))

    # read it back as a check
    back = UnityPy.load(str(out))
    kinds = sorted(o.type.name for o in back.objects)
    f2 = next(o for o in back.objects if o.type.name == "Font").read_typetree()
    ok = bytes(f2["m_FontData"]) == data
    print(f"{out.name}: {out.stat().st_size} bytes, objects {kinds}, cab {list(back.file.files)}, "
          f"family '{family}', ascent {f2['m_Ascent']:.2f}, line {f2['m_LineSpacing']:.2f}, font data intact: {ok}")
    return 0 if ok else 2


if __name__ == "__main__":
    sys.exit(main())
