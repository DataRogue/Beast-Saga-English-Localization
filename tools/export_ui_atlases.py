"""Export the FairyGUI atlas textures (resources.assets, *_atlas*) as PNG and
build contact sheets, for the review of art with Chinese painted in.

    python tools/export_ui_atlases.py            -> base_ref/art/atlases/*.png
                                                    base_ref/art/sheets/sheet_NN.png
"""
import sys
from pathlib import Path

import UnityPy
from PIL import Image

import bs_paths as P

OUT = P.REPO / "base_ref" / "art"


def main():
    (OUT / "atlases").mkdir(parents=True, exist_ok=True)
    (OUT / "sheets").mkdir(parents=True, exist_ok=True)
    env = UnityPy.load(str(P.DATA / "resources.assets"))
    images = []
    for obj in env.objects:
        if obj.type.name != "Texture2D":
            continue
        name = obj.peek_name() or ""
        if "_atlas" not in name:
            continue
        tex = obj.read()
        img = tex.image.convert("RGBA")
        img.save(OUT / "atlases" / f"{name}.png")
        images.append((name, img))
    images.sort(key=lambda x: x[0])
    # Contact sheets on mid grey so both light and dark art shows.
    sheet_w, sheet_h, pad, label_h = 2000, 2000, 12, 22
    from PIL import ImageDraw
    sheets, cur, x, y, row_h = [], None, pad, pad, 0

    def new_sheet():
        return Image.new("RGB", (sheet_w, sheet_h), (110, 110, 110))

    cur = new_sheet()
    for name, img in images:
        scale = min(1.0, 980 / img.width, 980 / img.height)
        im = img.resize((max(1, int(img.width * scale)), max(1, int(img.height * scale))))
        if x + im.width + pad > sheet_w:
            x, y, row_h = pad, y + row_h + pad, 0
        if y + im.height + label_h + pad > sheet_h:
            sheets.append(cur)
            cur, x, y, row_h = new_sheet(), pad, pad, 0
        ImageDraw.Draw(cur).text((x, y), name, fill=(255, 255, 0))
        cur.paste(im, (x, y + label_h), im)
        x += im.width + pad
        row_h = max(row_h, im.height + label_h)
    sheets.append(cur)
    for i, s in enumerate(sheets):
        s.save(OUT / "sheets" / f"sheet_{i:02d}.png")
    print(f"{len(images)} atlases, {len(sheets)} sheets -> {OUT}")


if __name__ == "__main__":
    sys.exit(main())
