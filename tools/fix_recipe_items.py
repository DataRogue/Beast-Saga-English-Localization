"""Name the items that teach a recipe by their craft (round 20).

The game calls every such item a 图纸. In English a dish or a medicine has a recipe and a weapon,
a garment or a device has a blueprint. The craft of each recipe is read from the game's own
MakeDataSet objects (sharedassets0.assets): after the Unity header come the recipe's name, the
product's name, then level, rank and craft as integers
(1 blacksmithing, 2 crafts, 3 weaving, 4 healing, 5 cooking, 6 spiritual qi, 7 special).

    python tools/fix_recipe_items.py            what would change
    python tools/fix_recipe_items.py --apply    change workspace/text/strings_*.tsv in place

Running it twice changes nothing more.
"""
import collections
import glob
import json
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bs_paths as P

RECIPE_CRAFTS = (4, 5)      # healing, cooking


def crafts():
    import UnityPy
    ids = set()
    with open(P.SCAN / "strings.jsonl", encoding="utf-8") as f:
        for line in f:
            if '"MakeDataSet"' in line:
                ids.add(json.loads(line)["id"])
    out = {}
    for obj in UnityPy.load(str(P.DATA / "sharedassets0.assets")).objects:
        if obj.path_id not in ids:
            continue
        raw = obj.get_raw_data()
        off = 28                                    # game object, enabled, script
        for _ in range(2):                          # the recipe's name, then the product's
            n = struct.unpack_from("<i", raw, off)[0]
            name = raw[off + 4:off + 4 + n].decode("utf-8")
            off += 4 + (n + 3) // 4 * 4
        _level, _rank, craft = struct.unpack_from("<3i", raw, off)
        out[name] = craft
    return out


def main():
    apply = "--apply" in sys.argv
    craft = crafts()
    print("recipes by craft:", dict(sorted(collections.Counter(craft.values()).items())))
    wanted = {p for p, c in craft.items() if c in RECIPE_CRAFTS}
    total = 0
    for path in sorted(glob.glob(str(P.REPO / "workspace" / "text" / "strings_*.tsv"))):
        with open(path, encoding="utf-8", newline="") as f:
            lines = f.read().split("\n")
        changed = 0
        for i, line in enumerate(lines):
            cells = line.split("\t")
            if len(cells) < 2 or not cells[0].endswith("图纸") or cells[0][:-2] not in wanted:
                continue
            if cells[1].endswith(" Blueprint"):
                cells[1] = cells[1][:-len(" Blueprint")] + " Recipe"
                lines[i] = "\t".join(cells)
                changed += 1
        if changed:
            print(f"{Path(path).name}: {changed}")
            if apply:
                with open(path, "w", encoding="utf-8", newline="") as f:
                    f.write("\n".join(lines))
        total += changed
    print(f"{total} item names {'changed' if apply else 'would change'}")


if __name__ == "__main__":
    main()
