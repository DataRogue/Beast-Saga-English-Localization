"""Copy the built plugin and its text files into the game.

    python tools/publish.py            # copy into <game>/BepInEx/plugins/BS_UI_EN
    python tools/publish.py --remove   # take the plugin out again
    python tools/publish.py --plain    # the Chinese text tables instead of the shipped hashed ones

Build first on Windows:  dotnet build src\\BS_UI_EN -c Release
The game reads the plugin only at start, so publish while it is closed or
restart it afterwards.
"""
import argparse
import shutil
import sys
from pathlib import Path

from bs_paths import GAME, REPO
import hash_text

DLL = REPO / "src" / "BS_UI_EN" / "bin" / "Release" / "BS_UI_EN.dll"
TEXT = REPO / "workspace" / "text"
FONTS = REPO / "workspace" / "fonts"
LAYOUT = REPO / "workspace" / "layout.json"
ART = REPO / "workspace" / "art"
DEST = GAME / "BepInEx" / "plugins" / "BS_UI_EN"


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--remove", action="store_true", help="delete the published plugin folder")
    ap.add_argument("--plain", action="store_true", help="copy workspace/text as it is (Chinese keys), not as it ships")
    args = ap.parse_args()

    if args.remove:
        if DEST.exists():
            shutil.rmtree(DEST)
            print(f"removed {DEST}")
        else:
            print("nothing to remove")
        return 0

    if not DLL.exists():
        print(f"missing {DLL} - build the plugin first", file=sys.stderr)
        return 1
    (DEST / "text").mkdir(parents=True, exist_ok=True)
    shutil.copy2(DLL, DEST / DLL.name)
    shutil.copy2(REPO / "src" / "BS_UI_EN" / "PLAYER_README.txt", DEST / "README.txt")
    shutil.copy2(REPO / "src" / "BS_UI_EN" / "THIRD_PARTY_NOTICES.txt", DEST / "THIRD_PARTY_NOTICES.txt")
    for old in (DEST / "text").glob("*.tsv"):
        old.unlink()
    rows = 0
    if not args.plain:
        hash_text.main_out(hash_text.OUT)
    for f in sorted((TEXT if args.plain else hash_text.OUT).glob("*.tsv")):
        shutil.copy2(f, DEST / "text" / f.name)
        rows += sum(1 for line in f.open(encoding="utf-8") if line.strip() and not line.startswith("#"))
    (DEST / "fonts").mkdir(exist_ok=True)
    for old in (DEST / "fonts").glob("*.ttf"):
        old.unlink()
    # The fonts ship as asset bundles (tools/build_font_bundle.py) with their licences.
    for f in sorted(list((FONTS / "bundles").glob("*.bundle")) + list(FONTS.glob("OFL_*.txt"))):
        shutil.copy2(f, DEST / "fonts" / f.name)
    if LAYOUT.exists():
        shutil.copy2(LAYOUT, DEST / "layout.json")
    # English versions of pictures with Chinese painted in (tools/build_art.py).
    if (DEST / "art").exists():
        shutil.rmtree(DEST / "art")
    if ART.exists():
        shutil.copytree(ART, DEST / "art")
    print(f"published {DLL.name}, {rows} text rows, fonts and layout rules to {DEST}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
