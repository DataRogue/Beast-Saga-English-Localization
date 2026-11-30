"""Print every child of a FairyGUI component (all kinds, with place and size), for planning a layout rule.

Usage: python fgui_tree.py <Package> <Component> [<Component> ...]     e.g. fgui_tree.py Common DetailItemBase
       python fgui_tree.py <Package>                                    lists the package's components
"""
import sys

import bs_paths as P
import fgui


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 1
    f = P.REPO / "gamedata" / "fgui" / (sys.argv[1] + "_fui.bytes")
    pkg = fgui.read_package(f.read_bytes())
    comps = {i["name"]: i for i in pkg["items"] if i["type"] == "Component"}
    names = {i["id"]: i["name"] for i in pkg["items"]}
    if len(sys.argv) == 2:
        for n, c in sorted(comps.items()):
            print(f"{n:30s} {c.get('w')}x{c.get('h')}  children {len(c.get('children', []))}")
        return 0
    for want in sys.argv[2:]:
        c = comps.get(want)
        if c is None:
            print(f"no component {want} in {sys.argv[1]}")
            continue
        print(f"== {sys.argv[1]}/{want} {c.get('w')}x{c.get('h')}")
        for k in c.get("children", []):
            src = k.get("src")
            src = names.get(src, src) if src else ""
            if k.get("src_pkg"):
                src = k["src_pkg"] + ":" + src
            extra = ""
            if k.get("type") in ("Text", "RichText", "InputText"):
                extra = f" size {k.get('size')} {k.get('autoSize')}{' 1line' if k.get('singleLine') else ''} {k.get('text') or ''}"
            elif k.get("text"):
                extra = " title " + k["text"]
            print(f"  {k.get('type', '?'):9s} {k.get('name', ''):14s} at {k.get('x')},{k.get('y')} "
                  f"{k.get('w', '-')}x{k.get('h', '-')} {src}{extra}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
