"""Redraw the signs painted into the maps (door plaques, markers) with English words.

    python tools/build_signs.py [--only name,name] [--sheet staged/review/signs_pilot.png]

Reads the game's pictures from base_ref/art/signs (exported from the game's files by texture name)
and writes workspace/art/textures/<texture name>.png, which the plugin's art
feature puts in place of the game's texture of that name. Neither folder is in git.

A plaque is a board with a frame and a flat panel: the letters are taken out by giving every letter
pixel the colour of the panel in its row, and the English is set in the letters' own colour.
A sign inside a full-screen story picture (SCENES) is done by scene(): see there.
"""
import argparse
import json
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parent.parent
SRC = REPO / "base_ref" / "art" / "signs"
OUT = REPO / "workspace" / "art" / "textures"
FONT = REPO / "workspace" / "fonts" / "Alegreya.ttf"
SS = 4
SQUEEZE = 0.85

# texture name -> (English, kind). The English can be a list: the first wording whose capitals come out at
# READABLE px or more at the size the maps show the picture (GAME of the picture's own size) is painted, else the
# one with the largest capitals. Names are the game's own English (strings tables); the short forms are for the
# small plaques only. Kinds: "plaque" (letters lighter or darker than a flat panel, read from left to right).
GAME = 0.64
READABLE = 10.5


def res(name):
    return [f"{name}\nResidence", name]


SIGNS = {
    # town gates and places
    "anjuchengpaibian": ("Anju City", "plaque"),
    "longjuchengpai": ("Longju City", "plaque"),
    "wutianchengpaibian": ("Wutian City", "plaque"),
    "yuehanchengpaibian": ("Yuehan City", "plaque"),
    "anjugulipaibian": ("Anju Hometown", "plaque"),
    "changjiepaibian": (["Long Street", "Long\nStreet"], "plaque"),
    "huangquangupaibian": (["Huangquan Valley", "Huangquan\nValley"], "plaque"),
    "huanqiubangpaibian": (["Badger Qiu Gang", "Badger Qiu\nGang"], "plaque"),
    # shops
    "dangpupaibian": ("Pawnshop", "plaque"),
    "zahuopumenpai": ("General Store", "plaque"),
    "bufangpaibian": ("Cloth Shop", "plaque"),
    "dufangpaibian": (["Gambling\nHouse", "Gambling"], "plaque"),
    "tiejiangpumenpai": ("Smithy", "plaque"),
    "damengloupaibian": (["Great Dream Tower", "Great Dream\nTower", "Great Dream"], "plaque"),
    "paibian1": ("Deshou Hall", "plaque"),
    "zhenhuloupaibian": ("Zhenhu Tower", "plaque"),
    # the motto over the government offices, 公正廉明 (found by content, issue 19: its name says the words, not "plaque")
    "gongzhenglianming": (["Just and Upright", "Fair and Just", "Justice"], "plaque"),
    "mingjinggaoxuan": (["Clear-Eyed Justice", "Clear Justice"], "plaque"),
    # more plaques whose names are their words in pinyin (found by looking at 1,112 scene pictures, 2026-11-30)
    "hafu": (res("Ha"), "plaque"),
    "tufu": (res("Rabbit"), "plaque"),
    "mianfu": (res("Sheep"), "plaque"),
    "qianfu": (res("Qian"), "plaque"),
    "juxiantang": (["Juxian Hall", "Juxian"], "plaque"),
    "dushuyizhi": (["One of a Kind"], "plaque"),
    "miaoshouhuichuan": (["Healing Hands"], "plaque"),
    "shuyuan": ("Academy", "plaque"),
    "wuguan": (["Martial Arts School", "Martial Hall", "Martial"], "plaque"),
    "hexincheng": ("Hexing City", "plaque"),
    "linzhoucheng": ("Linzhou City", "plaque"),
    "jileloubian": (["Jile Tower", "Jile"], "plaque"),
    "kezhanbian": ("Inn", "plaque"),
    "xiangfangbian": (["Side Room", "Side\nRoom"], "plaque"),
    "yizhanbian": (["Relay Station", "Relay"], "plaque"),
    "biboshanzhuangzi": (["Bibo Manor", "Bibo\nManor"], "plaque"),
    "wupaibian": (["Martial Arts", "Martial\nArts"], "plaque"),
    # residences and offices
    "aofupaibian": (res("Mastiff"), "plaque"),
    "changfupaibian": (res("Chang"), "plaque"),
    "chuanshanfupaibian": (res("Pangolin"), "plaque"),
    "efupaibian": (res("Crocodile"), "plaque"),
    "lingfupaibian": (res("Ling"), "plaque"),
    "tianningfupaibian": (res("Tianning"), "plaque"),
    "shifupaibian": (res("Lion"), "plaque"),
    "xifupaibian": (res("Lizard"), "plaque"),
    "sgupaibian": (res("Gecko"), "plaque"),
    "paibianhubu": (["Ministry of\nRevenue", "Revenue"], "plaque"),
    "paibianlibu": (["Ministry of\nPersonnel", "Personnel"], "plaque"),
    "paibianbingbu": (["Ministry of\nWar", "War"], "plaque"),
    # temples and halls
    "cangjinggepaibian": ("Scripture Pavilion", "plaque"),
    "daxiongbaodianpaibian": ("Mahavira Hall", "plaque"),
    "guanxingtapaibian": (["Stargazing Tower", "Stargazing\nTower", "Stargazing"], "plaque"),
    "wuzisipaibian": ("Wuzi Temple", "plaque"),
    "xiaowuzisipaibian": ("Little Wuzi Temple", "plaque"),
    "wuzimiaomenpai": ("Wuzi Temple", "plaque"),
    "xiangjichupaibian2": ("Fragrant Kitchen", "plaque"),
    "chanyuanpaibian": ("Bodhidharma Hall", "plaque"),
    "wudianpaibian": ("Prajna Hall", "plaque"),
    "paibian_htct": (["Thick Earth Bears the Heavens", "Thick Earth\nBears the Heavens"], "plaque"),
}

# panels given by hand (left, top, right, bottom) where the search does not find them
BOXES = {
    "changjiepaibian": (139, 51, 277, 101),
    "zhenhuloupaibian": (47, 22, 232, 68),
    "paibian_htct": (18, 26, 316, 85),
    "miaoshouhuichuan": (10, 8, 298, 69),
}


def same_words_later(english, wording):
    """True when a later wording has the same words on other lines: then the larger of the two is taken."""
    if isinstance(english, str):
        return False
    rest = english[english.index(wording) + 1:]
    return any(w.replace("\n", " ") == wording.replace("\n", " ") for w in rest)


def font(size, weight=700):
    f = ImageFont.truetype(str(FONT), size)
    try:
        f.set_variation_by_axes([weight])
    except Exception:
        pass
    return f


def find_panel(rgb, alpha, box=None):
    """The flat panel of a plaque: per row its colour (the median, letters cover less than half of a row),
    the pixels that have it, and the box they fill."""
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)
    solid = alpha > 200
    mid = slice(box[0], box[2]) if box else slice(int(w * 0.15), int(w * 0.85))
    rowmed = np.zeros((h, 3), np.float32)
    main = np.median(f[box[1]:box[3], mid].reshape(-1, 3), axis=0) if box else None
    for y in range(h):
        px = f[y, mid][solid[y, mid]]
        if box and box[1] <= y < box[3]:
            # a hand-given panel can have letters over more than half of a row: only the pixels near its main colour
            near = px[np.abs(px - main).sum(axis=1) < 70]
            rowmed[y] = np.median(near, axis=0) if len(near) > 8 else main
        else:
            rowmed[y] = np.median(px, axis=0) if len(px) > 4 else 0
    dist = np.abs(f - rowmed[:, None, :]).sum(axis=2)
    flat = (dist < 48) & solid
    # rows of the panel: from the middle outwards while the row colour goes on smoothly (a panel can have a
    # gradient). A row where letters cover more than half gives the letters' colour: up to three such rows
    # are stepped over, a frame is more rows of another colour.
    cy = (box[1] + box[3]) // 2 if box else h // 2
    lo, hi = (box[1], box[3]) if box else (0, h)
    good = np.zeros(h, bool)

    def walk(step):
        recent = [np.median(rowmed[max(0, cy - 5):cy + 6], axis=0)]
        y, last, miss = cy, cy, 0
        while lo <= y < hi and miss <= 3:
            if np.abs(rowmed[y] - np.median(recent[-3:], axis=0)).sum() < 40:
                good[y] = True; recent.append(rowmed[y]); last, miss = y, 0
            else:
                miss += 1
            y += step
        return last

    y0, y1 = walk(-1), walk(1) + 1
    if box:
        y0, y1 = box[1], box[3]
    ok_rows = np.where(good)[0]
    for y in range(y0, y1):
        if not good[y]:
            rowmed[y] = [np.interp(y, ok_rows, rowmed[ok_rows, c]) for c in range(3)]
    dist = np.abs(f - rowmed[:, None, :]).sum(axis=2)
    flat = (dist < 48) & solid
    if box:
        return rowmed, flat, dist, tuple(box)
    colshare = flat[y0:y1].mean(axis=0)
    xs = np.where(colshare > 0.55)[0]
    if len(xs) == 0 or y1 - y0 < 8:
        raise ValueError("no panel found")
    return rowmed, flat, dist, (int(xs[0]), int(y0), int(xs[-1]) + 1, int(y1))


def redraw(name, english, kind, box=None):
    box = box or BOXES.get(name)
    im = Image.open(SRC / f"{name}.png").convert("RGBA")
    a = np.array(im)
    rgb, alpha = a[..., :3], a[..., 3]
    h, w = alpha.shape
    rowmed, flat, dist, found = find_panel(rgb, alpha, box)
    x0, y0, x1, y1 = found
    inner = np.zeros((h, w), bool)
    inner[y0 + 1:y1 - 1, x0 + 3:x1 - 3] = True
    letters = inner & ~flat & (alpha > 200)
    if letters.sum() < 20:
        raise ValueError(f"{name}: no letters found")
    # the letters' colour: their brightest part on a dark panel (gold with a darker rim), their darkest on a light one
    lum = rgb.astype(np.float32).sum(axis=2)
    panel_lum = float(np.median(rowmed[y0:y1].sum(axis=1)))
    lv = lum[letters]
    panel_rgb = np.median(rowmed[y0:y1], axis=0)
    bright = np.median(rgb[letters & (lum >= np.percentile(lv, 70))], axis=0)
    dark = np.median(rgb[letters & (lum <= np.percentile(lv, 30))], axis=0)
    # the body of a letter is the part that differs more from the panel; the other part is its rim
    if np.abs(bright - panel_rgb).sum() >= min(90.0, np.abs(dark - panel_rgb).sum() * 0.8):
        ink, rim = bright, dark
    else:
        ink, rim = dark, bright
    if np.abs(ink - panel_rgb).sum() < 150:      # too close to the panel to read at this size: push it away
        ink = np.clip(panel_rgb + (ink - panel_rgb) * (150.0 / max(1.0, np.abs(ink - panel_rgb).sum())), 0, 255)
    # what is painted over: the letters with their soft rim (nearer to the panel's colour than a letter is)
    core = np.array(Image.fromarray((letters * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(7))) > 0
    grown = core & inner & ((dist > 22) | letters)
    grown = np.array(Image.fromarray((grown * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3))) > 0
    grown &= inner
    out = a.copy()
    rng = np.random.default_rng(len(name))
    for y in range(y0, y1):
        xs = np.where(grown[y])[0]
        if len(xs):
            out[y, xs, :3] = np.clip(rowmed[y] + rng.normal(0, 2.0, size=(len(xs), 3)), 0, 255).astype(np.uint8)
    # letters that reach over the panel's edge rows: there every pixel far from its row's colour and beside a letter
    near_letter = np.array(Image.fromarray((letters * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(9))) > 0
    for y in list(range(max(0, y0 - 3), y0 + 1)) + list(range(y1 - 1, min(h, y1 + 3))):
        xs = np.where(near_letter[y, x0:x1] & (dist[y, x0:x1] > 40) & (alpha[y, x0:x1] > 200))[0] + x0
        if len(xs):
            out[y, xs, :3] = np.clip(rowmed[y], 0, 255).astype(np.uint8)
    res = Image.fromarray(out, "RGBA")

    ys, xs = np.where(letters)
    ly0, ly1, lx0, lx1 = int(np.percentile(ys, 2)), int(np.percentile(ys, 98)) + 1, int(np.percentile(xs, 2)), int(np.percentile(xs, 98)) + 1
    turned = kind == "column"
    lines = (english.upper() if kind == "plaque" else english).split("\n")
    pad = max(5, (x1 - x0) // 24)
    if not turned:
        # one line is as high as the game's letters were; two lines may fill the panel. The game's letters sit
        # in the middle of the panel, which is a safer middle than the found box (a frame's inner edge can be in it)
        lc = (ly0 + ly1) / 2
        avail_w = (x1 - x0) - 2 * pad
        avail_h = int(2 * min(lc - y0, y1 - lc) - 4) if len(lines) > 1 else min((y1 - y0) - 6, ly1 - ly0)
    else:
        avail_w, avail_h = (y1 - y0) - 2 * max(6, (y1 - y0) // 16), (x1 - x0) - 8
    gap = 0.12

    def fit(squeeze):
        size = int(avail_h * SS * 1.8 / len(lines))
        while True:
            f = font(size)
            boxes = [f.getbbox(t) for t in lines]
            cap = f.getbbox("H")[3] - f.getbbox("H")[1]
            tw = max(b[2] - b[0] for b in boxes)
            th = int(cap * len(lines) + cap * gap * 2.2 * (len(lines) - 1))
            if (tw * squeeze <= avail_w * SS and th <= avail_h * SS) or size <= 7 * SS:
                return f, cap, tw, th
            size -= SS // 2

    f, cap, tw, th = fit(1.0)
    if cap / SS < 18:
        # small letters: a sign painter narrows them a little before making them smaller (up to 15%)
        f, cap, tw, th = fit(SQUEEZE)
    layer = Image.new("RGBA", (tw + 8 * SS, th + 8 * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    darker = ink.sum() > panel_rgb.sum()
    shade = (tuple(int(c * 0.35) for c in panel_rgb) if darker else tuple(int(min(255, c * 1.25)) for c in panel_rgb)) + (200,)
    top = f.getbbox("H")[1]
    for i, t in enumerate(lines):
        bb = f.getbbox(t)
        x = 4 * SS + (tw - (bb[2] - bb[0])) // 2 - bb[0]
        y = 4 * SS + int(i * cap * (1 + gap * 2.2)) - top
        d.text((x, y), t, font=f, fill=shade, stroke_width=max(2, int(cap / 14)), stroke_fill=shade)
        d.text((x, y), t, font=f, fill=tuple(int(c) for c in ink) + (255,))
    narrow = min(1.0, avail_w * SS / max(1, tw))
    layer = layer.resize((max(1, int(layer.width * narrow) // SS), max(1, layer.height // SS)), Image.LANCZOS)
    if turned:
        layer = layer.rotate(-90, expand=True)
    cx, cy = (x0 + x1) / 2, ((ly0 + ly1) / 2 if not turned else (y0 + y1) / 2)
    res.alpha_composite(layer, (int(round(cx - layer.width / 2)), int(round(cy - layer.height / 2))))
    # keep the picture's own transparency
    r_ = np.array(res); r_[..., 3] = alpha
    redraw.last = (w, h, x1 - x0, y1 - y0, len(lines), cap / SS)
    return im, Image.fromarray(r_, "RGBA")


# Signs without a flat framed panel (cloth banners, stone markers, boards): texture name -> list of
# (English or list of wordings, rough box of the cloth or stone around the letters, turned). A turned text reads
# downwards (the way a book's spine does). The letters are found in the box as what differs from its main colour.
CURTAIN = (16, 12, 82, 62)      # the cloth inside the gold border of a door curtain of 99x88
OTHER = {
    "baozipai": [("Buns", (16, 78, 58, 152), True)],
    "dangpuqizizi": [("Pawn", (17, 46, 46, 134), True)],
    "zahuopupai2": [("Dry", (42, 50, 75, 84), True), ("Goods", (42, 98, 75, 138), True)],
    "zhoupupaizi": [("Congee", (98, 66, 152, 144), True)],
    "bibaoshanzhuangqizi2": [(["Requital Manor", "Requital\nManor"], (38, 30, 88, 158), True)],
    "qizimshc": [(["Healing Hands", "Healing\nHands"], (112, 92, 158, 222), True)],
    "lupaihyg": [(["Huangyu Valley", "Huangyu\nValley"], (94, 76, 148, 218), True)],
    "lupaixhc": [(["Xianghuo Village", "Xianghuo\nVillage"], (94, 76, 148, 218), True)],
    "kusjshibei": [(["Kunlun Divine Cult", "Kunlun\nDivine Cult"], (252, 230, 318, 462), True)],
    "podaotiangongshibei": [(["Podao Heavenly Palace", "Podao\nHeavenly Palace"], (92, 158, 164, 408), True)],
    # one character on a board, a disc or a flag. "best": upright or turned, whichever gives the larger letters.
    # A fourth entry "disc" says that the ground is the round field inside the box.
    "dangpai": [("Pawn", (46, 76, 108, 136), False)],
    "dangmenpai": [("Pawn", (148, 40, 225, 97), False, "disc")],
    "bupaizi": [("Cloth", (19, 26, 58, 60), False)],
    "yaopaizi": [("Herbs", (25, 32, 80, 76), False)],
    "qizi8": [("Iron", (40, 40, 80, 112), "best")],
    "qizi4": [("Iron", (86, 64, 140, 124), "best")],
    "qizi5": [("Iron", (27, 64, 80, 124), "best")],
    "qizi9": [("Goods", (106, 60, 157, 122), "best")],
    "yaopaizi2": [("Herbs", (22, 68, 75, 122), False, "disc")],
    "fanguanapizi": [("Eatery", (17, 52, 45, 150), True)],
    "jiuqi": [("Wine", (40, 22, 122, 92), False)],
    "yizhanqi": [("Relay", (106, 62, 156, 122), "best")],
    "diaoqifang": [("Shop", (22, 14, 76, 62), False)],
    "dangtiezi": [("Pawn", (14, 14, 56, 54), False, "disc")],
    "bianmoyunshanghang": [("Moyun", (51, 29, 91, 97), True)],
    "kezhandiaopai": [("Inn", (12, 59, 33, 126), True, "light")],
    # found by looking at the pictures (2026-11-30): the two cloths of the cloth shop, the gambling banner, the court boards 肃静
    "bufang": [("Cloth", (20, 14, 92, 58), False), ("Shop", (126, 14, 198, 58), False)],
    "dujignqi1": [("Bets", (94, 20, 182, 106), False, "disc light")],
    "shujing": [("Silence", (18, 20, 52, 92), True, "light")],
    "sujing": [("Silence", (18, 20, 52, 92), True, "light")],
    # door curtains of the side rooms (one character on each) and of the gambling house (half of one large
    # character on each curtain of a pair: a word on each instead). A fifth entry is the place for the English.
    # Fourth entry, words: "disc", "light" (thick letters cover most of the box: the ground is its lighter part),
    # "soft" (letters only a little darker than the ground), "dark" (the ink is the dark part of what was found).
    "klsjmenlian5": [("Side", (20, 10, 82, 60), False, "soft")],
    "klsjmenlian4": [("Room", (20, 10, 82, 60), False, "soft")],
    "menlian3_2": [("Place", (8, 14, 104, 135), True, "", (56, 34, 104, 130))],
    "menlian3_1": [("Bets", (6, 8, 106, 131), True, "", (8, 30, 60, 128))],
    "menlian2_2": [("Win", (8, 14, 106, 135), True, "", (58, 34, 104, 130))],
    "menlian2_1": [("Big", (6, 8, 108, 131), True, "", (8, 30, 56, 126))],
    # the four direction stones of the maze
    "dongnanxibeii_bei": [("N", (8, 7, 43, 41), False, "disc")],
    "dongnanxibeii_dong": [("E", (8, 7, 43, 41), False, "disc")],
    "dongnanxibeii_nan": [("S", (8, 7, 43, 41), False, "disc")],
    "dongnanxibeii_xi": [("W", (8, 7, 43, 41), False, "disc")],
    # GitHub issue 30 (2026-12-01): the squarish pictures. The sweeps before took boards (1.6 to 7 times as wide
    # as high) and the names of known signs; a second picture of a known sign (yizhanqi2, dangtiezi2) and every
    # cloth or curtain about as wide as high were never looked at. staged/review/sweep35.py exported the 2,172
    # map pictures left, and these carry writing. A name with two spaces at its end is the game's own.
    "yizhanqi2": [(["Relay Station", "Relay\nStation"], (22, 36, 60, 114), True)],
    "dang": [("Pawn", (62, 48, 188, 178), False)],
    "bufangbu1  ": [("Cloth", (14, 44, 96, 122), False, "soft")],
    "bufangbu2": [("Shop", (14, 40, 94, 108), False, "soft")],
    # shop cloths with one character in a round field
    "fangbu": [("Shop", (20, 15, 70, 65), False, "disc")],
    "danbu": [("Pills", (25, 14, 75, 63), False, "disc")],
    "tianbu": [("Sweet", (20, 15, 70, 65), False, "disc")],
    "yangbu": [("Lamb", (20, 15, 70, 65), False, "disc")],
    "yaobu": [("Herbs", (23, 14, 71, 62), False, "disc")],
    "zhibu": [("Weave", (20, 15, 71, 65), False, "disc")],
    "xinpin": [("New", (37, 34, 77, 91), "best")],
    "bazhe": [("Sale", (37, 34, 77, 91), "best")],
    "ya": [("Yamen", (10, 10, 56, 56), False, "disc")],
    # door curtains with one character each, hung side by side: two or three make a shop's name (铁 匠 铺), so each
    # has a word that reads with its neighbours in the Chinese order: Iron Craft Shop, Fine Craft Shop, Sundry
    # Goods Shop, Cloth Shop, Herbs Shop, Mix Herbs Room
    "wtcbulian": [("Cloth", CURTAIN, False, "dark")],
    "wtcfanglian": [("Shop", CURTAIN, False, "dark")],
    "wtchuolian": [("Goods", CURTAIN, False, "dark")],
    "wtcjianglian": [("Craft", CURTAIN, False, "dark")],
    "wtcpuian": [("Shop", CURTAIN, False, "dark")],
    "wtcqiaolian": [("Fine", CURTAIN, False, "dark")],
    "wtctielian": [("Iron", CURTAIN, False, "dark")],
    "wtcyaolian": [("Herbs", CURTAIN, False, "dark")],
    "wtczalian": [("Sundry", CURTAIN, False, "dark")],
    "yhcjianglian": [("Craft", CURTAIN, False, "dark")],
    "yhcpulian": [("Shop", CURTAIN, False, "dark")],
    "yhcqiaolian": [("Fine", CURTAIN, False, "dark")],
    "yhcyaolian": [("Herbs", CURTAIN, False, "dark")],
    "lianzipei": [("Mix", CURTAIN, False, "dark")],
    "lianzipei2": [("Mix", CURTAIN, False, "dark")],
    "lianziyao": [("Herbs", CURTAIN, False, "dark")],
    "lianziyao2": [("Herbs", CURTAIN, False, "dark")],
    "shilian": [("Room", (16, 12, 84, 62), False, "dark")],
    "duliian": [("Poison", (16, 12, 84, 62), False, "dark")],
    # one large character across a pair of cloths, half on each: the word on both
    "huo1": [("Goods", (60, 40, 101, 130), True, "soft", (22, 24, 90, 132))],
    "huo2": [("Goods", (7, 28, 52, 130), True, "soft", (20, 22, 92, 128))],
    "tie1": [("Iron", (50, 42, 100, 126), True, "soft", (22, 24, 90, 132))],
    "tie2": [("Iron", (7, 32, 68, 120), True, "soft", (20, 22, 92, 128))],
    "diaoqidu": [("Bets", (24, 16, 76, 58), False)],
    # court stones, carpets, market canopies. Left as they are, because no English word reaches a size one can read
    # on them (capitals under 6 px on the map screen): the second pawn diamond dangtiezi2, the eight gambling flags
    # qiyi..qida (two sayings, a character on each), the pennant diaoqi2, the roof ornaments wudinghua*, the seven
    # stones of the elements biaoji_*, the office screens and blinds pingfeng11/12 and lianzi3_1/2, the inn's small
    # flag kezhanqizhi, the labels on jars, and the ink rings wu and wumaobizi1.
    "li": [("Honor", (14, 16, 102, 96), False, "soft")],
    "lian": [("Honesty", (14, 16, 102, 96), False, "soft")],
    "zhong": [("Loyalty", (14, 16, 102, 96), False, "soft")],
    "ditan13": [("Martial", (170, 130, 332, 292), False, "disc")],
    "ditan22": [("Arena", (170, 130, 332, 292), False, "disc")],
    "bupengzi1": [("Iron", (205, 120, 392, 268), False)],
    "bupengzi3": [("Herbs", (84, 72, 242, 194), False, "disc")],
}


def diffuse(rgb, keep, rounds=(4, 8, 16, 32)):
    """Each pixel that is not kept gets the blurred colour of the kept pixels around it."""
    f = rgb.astype(np.float32)
    out = f.copy()
    known = keep.copy()
    for r in rounds:
        if known.all():
            break
        wimg = Image.fromarray((known * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
        wsum = np.asarray(wimg, np.float32) / 255.0
        est = np.zeros_like(f)
        for c in range(3):
            ch = Image.fromarray(np.where(known, out[..., c], 0).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
            est[..., c] = np.asarray(ch, np.float32) / np.maximum(wsum, 1e-3)
        got = ~known & (wsum > 0.08)
        out[got] = est[got]
        known = known | got
    return out


def set_text(res, lines, area, ink, ground, turned, stroke=True):
    """Paint the lines into the area (left, top, right, bottom), as large as they fit. Returns the capitals' height."""
    x0, y0, x1, y1 = area
    if turned:
        avail_w, avail_h = (y1 - y0), (x1 - x0)
    else:
        avail_w, avail_h = (x1 - x0), (y1 - y0)
    gap = 0.12

    def fit(squeeze):
        size = int(avail_h * SS * 1.8 / len(lines))
        while True:
            f = font(size)
            cap = f.getbbox("H")[3] - f.getbbox("H")[1]
            tw = max(f.getbbox(t)[2] - f.getbbox(t)[0] for t in lines)
            th = int(cap * len(lines) + cap * gap * 2.2 * (len(lines) - 1))
            if (tw * squeeze <= avail_w * SS and th <= avail_h * SS) or size <= 5 * SS:
                return f, cap, tw, th
            size -= SS // 2

    f, cap, tw, th = fit(1.0)
    if cap / SS < 18:
        f, cap, tw, th = fit(SQUEEZE)
    layer = Image.new("RGBA", (tw + 8 * SS, th + 8 * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    lighter = ink.sum() > ground.sum()
    shade = (tuple(int(c * 0.35) for c in ground) if lighter else tuple(int(min(255, c * 1.25)) for c in ground)) + (200,)
    top = f.getbbox("H")[1]
    for i, t in enumerate(lines):
        bb = f.getbbox(t)
        x = 4 * SS + (tw - (bb[2] - bb[0])) // 2 - bb[0]
        y = 4 * SS + int(i * cap * (1 + gap * 2.2)) - top
        if stroke:
            d.text((x, y), t, font=f, fill=shade, stroke_width=max(2, int(cap / 14)), stroke_fill=shade)
        d.text((x, y), t, font=f, fill=tuple(int(c) for c in ink) + (255,))
    narrow = min(1.0, avail_w * SS / max(1, tw))
    layer = layer.resize((max(1, int(layer.width * narrow) // SS), max(1, layer.height // SS)), Image.LANCZOS)
    if turned:
        layer = layer.rotate(-90, expand=True)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    res.alpha_composite(layer, (int(round(cx - layer.width / 2)), int(round(cy - layer.height / 2))))
    return cap / SS


def repaint(name, choice=None):
    """A sign of OTHER: the letters in each box are painted over with the cloth or stone around them and the
    English is set in their colour. `choice` picks a wording per box (index), else the first of each."""
    im = Image.open(SRC / f"{name}.png").convert("RGBA")
    a = np.array(im)
    alpha = a[..., 3]
    out = a.copy()
    todo = []
    for k, item in enumerate(OTHER[name]):
        english, box, turned = item[:3]
        x0, y0, x1, y1 = box
        sub = a[y0:y1, x0:x1, :3].astype(np.float32)
        solid = alpha[y0:y1, x0:x1] > 100
        opts = item[3].split() if len(item) > 3 else []
        disc = "disc" in opts
        if disc:
            yy, xx = np.mgrid[0:y1 - y0, 0:x1 - x0]
            solid &= ((xx - (x1 - x0 - 1) / 2) / ((x1 - x0) / 2)) ** 2 + ((yy - (y1 - y0 - 1) / 2) / ((y1 - y0) / 2)) ** 2 <= 1.0
        if "light" in opts:      # thick letters cover more than half of the box: the ground is its lighter part
            lum_ = sub.sum(axis=2)
            main = np.median(sub[solid & (lum_ > lum_[solid].mean())], axis=0)
        else:
            main = np.median(sub[solid], axis=0)
        far = np.abs(sub - main).sum(axis=2)
        letters = (far > (40 if "soft" in opts else 90)) & solid
        # second look: against the ground as it is around each place (cloth has folds, stone has shades)
        ground = diffuse(sub, ~np.array(Image.fromarray((letters * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))).astype(bool) & solid)
        far = np.abs(sub - ground).sum(axis=2)
        letters = (far > (30 if "soft" in opts else 48)) & solid
        if letters.sum() < 12:
            raise ValueError(f"{name}: no letters in box {k}")
        grown = np.array(Image.fromarray((letters * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(7))) > 0
        ground = diffuse(sub, ~grown & solid)
        rng = np.random.default_rng(len(name) + k)
        patch = np.clip(ground + rng.normal(0, 2.0, size=ground.shape), 0, 255).astype(np.uint8)
        region = out[y0:y1, x0:x1, :3]
        region[grown & solid] = patch[grown & solid]
        lv = far[letters]
        ink = np.median(sub[letters & (far >= np.percentile(lv, 50))], axis=0)
        if "dark" in opts:       # dark letters on cloth with bright folds: the folds are not the ink
            lum_ = sub.sum(axis=2)
            ink = np.median(sub[letters & (lum_ <= np.percentile(lum_[letters], 40))], axis=0)
        ys, xs = np.where(letters)
        # the English goes where the letters were: their box with a little air, inside the given box
        ly0, ly1 = int(np.percentile(ys, 1)), int(np.percentile(ys, 99)) + 1
        lx0, lx1 = int(np.percentile(xs, 1)), int(np.percentile(xs, 99)) + 1
        if disc:
            # the part of a round field a word fits in: its middle band
            mx, my = (x1 - x0) * 0.10, (y1 - y0) * 0.22
            area = (int(x0 + mx), int(y0 + my), int(x1 - mx), int(y1 - my))
        else:
            area = (x0 + 2, y0 + 2, x1 - 2, y1 - 2)
        upright = (x0 + 2, max(y0 + 2, y0 + ly0 - 2), x1 - 2, min(y1 - 2, y0 + ly1 + 2)) if not disc else area
        if len(item) > 4:
            area = upright = item[4]
        todo.append((english, area, upright, ink, np.median(ground[solid], axis=0), turned))
    res = Image.fromarray(out, "RGBA")
    caps, used = [], []
    for k, (english, area, upright, ink, ground_rgb, turned) in enumerate(todo):
        wordings = [english] if isinstance(english, str) else english
        best = None
        for wording in wordings:
            cap = 0
            for way in ([True, False] if turned == "best" else [turned]):
                t = res.copy()
                c = set_text(t, wording.upper().split("\n"), area if way else upright, ink, ground_rgb, way, stroke=ink.sum() > ground_rgb.sum())
                if c > cap * 1.15:      # upright only when clearly larger: a turned word is the banners' way
                    cap, trial = c, t
            if best is None or cap > best[0]:
                best = (cap, wording, trial)
            if cap * GAME >= READABLE and not same_words_later(english, wording):
                break
        res = best[2]; caps.append(best[0]); used.append(best[1])
    r_ = np.array(res); r_[..., 3] = alpha
    repaint.last = (im.width, im.height, used, caps)
    return im, Image.fromarray(r_, "RGBA")


# Hanging shop signs with one character per diamond: no English word fits a diamond at a size one can read, so the
# diamonds are taken out and one long board in their colours hangs in their place, with the word turned downwards.
DIAMONDS = {
    "bufangpai": ["Cloth Shop", "Cloth"],
    "kezhanpai": ["Inn"],
    "moyunpaizi": ["Moyun Trading House", "Moyun"],
    "yaopupai": ["Apothecary", "Herbs"],
    "zahuopupai": ["General Store", "Goods"],
}


def board(name, wordings):
    im = Image.open(SRC / f"{name}.png").convert("RGBA")
    a = np.array(im)
    rgb, alpha = a[..., :3].astype(np.int32), a[..., 3]
    h, w = alpha.shape
    # the diamonds' fields: light, grey-ish, opaque, between the posts
    light = (alpha > 200) & (rgb.min(axis=2) > 120) & ((rgb.max(axis=2) - rgb.min(axis=2)) < 45)
    light[:, :85] = False; light[:, 175:] = False; light[:50] = False; light[262:] = False
    rows, segs, start = light.sum(axis=1), [], None
    for y, v in enumerate(rows):
        if v > 0 and start is None:
            start = y
        if v == 0 and start is not None:
            if y - start > 10:
                xs = np.where(light[start:y].any(axis=0))[0]
                segs.append((int(xs.min()), start, int(xs.max()) + 1, y))
            start = None
    if not segs:
        raise ValueError("no diamonds found")
    yy, xx = np.mgrid[0:h, 0:w]
    gone = np.zeros((h, w), bool)
    for x0, y0, x1, y1 in segs:
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        gone |= (np.abs(xx - cx) / ((x1 - x0) / 2 + 13) + np.abs(yy - cy) / ((y1 - y0) / 2 + 13)) <= 1.0
    gone &= alpha > 60
    field = np.median(rgb[light], axis=0)
    inside = gone & ~light
    red = np.median(rgb[inside & (rgb[..., 0] > rgb[..., 1] + 40)], axis=0)
    lum = rgb.sum(axis=2)
    glyph = np.zeros((h, w), bool)
    for x0, y0, x1, y1 in segs:
        glyph[y0:y1, x0:x1] = True
    glyph &= (alpha > 200) & (lum < 200)
    ink = np.median(rgb[glyph], axis=0)
    # behind the diamonds: what the shadow and the open air around them give
    pre = a[..., :3].astype(np.float32) * (alpha[..., None] / 255.0)
    known = (alpha < 200) & ~gone
    back_rgb = diffuse(np.clip(pre, 0, 255), known, rounds=(3, 6, 12, 24))
    back_a = diffuse(np.repeat(alpha[..., None], 3, axis=2), known, rounds=(3, 6, 12, 24))[..., 0]
    out = a.copy()
    al = np.clip(back_a, 0, 255)
    un = np.clip(back_rgb / np.maximum(al[..., None] / 255.0, 1e-3), 0, 255)
    out[gone, :3] = un[gone].astype(np.uint8)
    out[gone, 3] = al[gone].astype(np.uint8)
    res = Image.fromarray(out, "RGBA")
    # the board
    cx = sum((s_[0] + s_[2]) / 2 for s_ in segs) / len(segs)
    top, bottom = segs[0][1] - 5, segs[-1][3] + 5
    bx0, bx1 = int(round(cx - 24)), int(round(cx + 24))
    layer = Image.new("RGBA", ((bx1 - bx0) * SS, (bottom - top) * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    W, H = layer.size
    dark = (30, 22, 20, 255)
    d.rounded_rectangle([0, 0, W - 1, H - 1], radius=4 * SS, fill=dark)
    d.rounded_rectangle([2 * SS, 2 * SS, W - 1 - 2 * SS, H - 1 - 2 * SS], radius=3 * SS, fill=tuple(int(c) for c in red) + (255,))
    d.rounded_rectangle([6 * SS, 6 * SS, W - 1 - 6 * SS, H - 1 - 6 * SS], radius=2 * SS, fill=dark)
    d.rounded_rectangle([7 * SS, 7 * SS, W - 1 - 7 * SS, H - 1 - 7 * SS], radius=2 * SS, fill=tuple(int(c) for c in field) + (255,))
    layer = layer.resize((bx1 - bx0, bottom - top), Image.LANCZOS)
    la = np.array(layer).astype(np.float32)
    rng = np.random.default_rng(len(name))
    la[..., :3] = np.clip(la[..., :3] + rng.normal(0, 3.0, size=la[..., :3].shape), 0, 255)
    layer = Image.fromarray(la.astype(np.uint8), "RGBA").filter(ImageFilter.GaussianBlur(0.5))
    res.alpha_composite(layer, (bx0, top))
    area = (bx0 + 9, top + 11, bx1 - 9, bottom - 11)
    best = None
    for wording in wordings:
        trial = res.copy()
        cap = set_text(trial, [wording.upper()], area, ink, field, True, stroke=False)
        if best is None or cap > best[0]:
            best = (cap, wording, trial)
        if cap * GAME >= READABLE:
            break
    board.last = (w, h, best[1], best[0])
    return im, best[2]


# Story pictures (full-screen paintings) with a sign in them: texture name -> list of (English, the four corners of
# the part of the panel that holds the letters, clear of the frame and of the grey washes beside them: top left, top
# right, bottom right, bottom left). The brush letters are taken out by filling with the clean paper around them and
# the English is set in their ink, lying the way the panel lies. These pictures fill the screen, so a letter is as
# large on a 1920x1080 screen as it is in the picture.
SCENES = {
    # the gate of Linzhou with the bounty notices flying past (the notices are handwriting and stay)
    "CGxuanshang": [("Linzhou", ((770, 314), (916, 303), (916, 358), (770, 378)))],
}
SCENE_INK = 105       # darker than this (mean of red, green, blue) is ink
SCENE_REACH = 8       # how far past the given corners a stroke's tip is followed


def grain(rgb, box, paper, near=(520, 320), step=4):
    """The fine texture of the painting's paper: what the flattest window of the box's size near the box, about as
    light as `paper`, has on top of its own blurred self. Same size as the box, three colours."""
    x0, y0, x1, y1 = box
    w, h = x1 - x0, y1 - y0
    X0, Y0 = max(0, x0 - near[0]), max(0, y0 - near[1])
    X1, Y1 = min(rgb.shape[1], x1 + near[0]), min(rgb.shape[0], y1 + near[1])
    lum = rgb[Y0:Y1, X0:X1].astype(np.float64).mean(axis=2)
    total = lambda v: np.pad(v, ((1, 0), (1, 0))).cumsum(axis=0).cumsum(axis=1)
    s1, s2 = total(lum), total(lum * lum)
    win = lambda t: (t[h:, w:] - t[:-h, w:] - t[h:, :-w] + t[:-h, :-w])[::step, ::step] / (w * h)
    mean, sq = win(s1), win(s2)
    cost = (sq - mean * mean) + (mean - paper) ** 2
    j, i = np.unravel_index(int(np.argmin(cost)), cost.shape)
    donor = rgb[Y0 + j * step:Y0 + j * step + h, X0 + i * step:X0 + i * step + w].astype(np.float32)
    soft = np.asarray(Image.fromarray(donor.astype(np.uint8)).filter(ImageFilter.GaussianBlur(5)), np.float32)
    grain.last = (X0 + i * step, Y0 + j * step)
    return donor - soft


def scene(name):
    """A sign in a story picture. Returns the part of the picture round the signs, before and after."""
    im = Image.open(SRC / f"{name}.png").convert("RGBA")
    a = np.array(im)
    out = a.copy()
    caps, used, xs_, ys_ = [], [], [], []
    for english, quad in SCENES[name]:
        (tlx, tly), (trx, try_), (brx, bry), (blx, bly) = quad
        pad = 14
        x0, y0 = min(tlx, blx) - pad, min(tly, try_) - pad
        x1, y1 = max(trx, brx) + pad, max(bly, bry) + pad
        xs_ += [x0, x1]; ys_ += [y0, y1]
        sub = a[y0:y1, x0:x1, :3].astype(np.float32)
        mask = Image.new("L", (x1 - x0, y1 - y0), 0)
        ImageDraw.Draw(mask).polygon([(x - x0, y - y0) for x, y in quad], fill=255)
        panel = np.array(mask) > 0
        lum = sub.mean(axis=2)
        wider = lambda m, n: np.array(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(n))) > 0
        # the letters: the ink in the panel, and the tips of strokes that reach a little past it
        dark = (lum < SCENE_INK) & wider(panel, 2 * SCENE_REACH + 1)
        letters = dark & panel
        if letters.sum() < 20:
            raise ValueError(f"{name}: no letters found")
        while True:
            more = wider(letters, 3) & dark
            if more.sum() == letters.sum():
                break
            letters = more
        # the soft rim of a brush stroke is wider than the stroke's dark middle
        grown = wider(letters, 9) & wider(panel, 2 * SCENE_REACH + 1)
        # the clean paper: what is left of the panel, without the shades of a wash or of a stroke's rim
        clean = panel & ~grown
        clean &= lum > float(np.median(lum[clean])) - 20
        paper = float(np.median(lum[clean]))
        ground = diffuse(sub, clean, rounds=(3, 6, 12, 24))
        # the paper's grain is taken from the flattest piece of clean paper of the box's size near the sign
        patch = np.clip(ground + grain(a[..., :3], (x0, y0, x1, y1), paper), 0, 255).astype(np.uint8)
        region = out[y0:y1, x0:x1, :3]
        # no hard edge where the new paper meets a wash
        soft = np.asarray(Image.fromarray((grown * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)), np.float32)[..., None] / 255.0
        region[:] = np.clip(sub * (1 - soft) + patch * soft, 0, 255).astype(np.uint8)
        ink = np.median(sub[letters & (lum <= np.percentile(lum[letters], 50))], axis=0)
        # the line: along the middle of the panel, as long as the panel's middle and as high as its sides allow
        lx, ly = (tlx + blx) / 2, (tly + bly) / 2
        rx, ry = (trx + brx) / 2, (try_ + bry) / 2
        length = float(np.hypot(rx - lx, ry - ly))
        turn = float(np.degrees(np.arctan2(ly - ry, rx - lx)))          # anticlockwise
        avail_w = length
        avail_h = min(bly - tly, bry - try_) * 0.80
        words = english.upper()

        def fit(squeeze):
            size = int(avail_h * SS * 1.8)
            while True:
                f = font(size, 800)
                cap = f.getbbox("H")[3] - f.getbbox("H")[1]
                tw = f.getbbox(words)[2] - f.getbbox(words)[0]
                if (tw * squeeze <= avail_w * SS and cap <= avail_h * SS) or size <= 7 * SS:
                    return f, cap, tw
                size -= SS // 2

        f, cap, tw = fit(SQUEEZE)                 # a sign painter narrows the letters a little to make them larger
        bb = f.getbbox(words)
        top = f.getbbox("H")[1]
        layer = Image.new("RGBA", (tw + 8 * SS, cap + 8 * SS), (0, 0, 0, 0))
        ImageDraw.Draw(layer).text((4 * SS - bb[0], 4 * SS - top), words, font=f, fill=tuple(int(c) for c in ink) + (235,))
        narrow = min(1.0, avail_w * SS / max(1, tw))
        layer = layer.resize((max(1, int(layer.width * narrow)), layer.height), Image.LANCZOS)
        side = int(max(layer.size) * 1.2) // SS * SS
        sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        sq.alpha_composite(layer, ((side - layer.width) // 2, (side - layer.height) // 2))
        sq = sq.rotate(turn, resample=Image.BICUBIC).resize((side // SS, side // SS), Image.LANCZOS)
        sq = sq.filter(ImageFilter.GaussianBlur(0.5))          # ink on paper has no hard edge
        res = Image.fromarray(out, "RGBA")
        cx, cy = (lx + rx) / 2, (ly + ry) / 2
        res.alpha_composite(sq, (int(round(cx - sq.width / 2)), int(round(cy - sq.height / 2))))
        out = np.array(res)
        out[..., 3] = a[..., 3]
        caps.append(cap / SS); used.append(english)
    scene.last = (im.width, im.height, used, caps)
    box = (max(0, min(xs_) - 110), max(0, min(ys_) - 70), min(im.width, max(xs_) + 110), min(im.height, max(ys_) + 70))
    after = Image.fromarray(out, "RGBA")
    return im.crop(box), after.crop(box), after


def export(names):
    """Write the game's own pictures of these texture names to base_ref/art/signs (found through the texture scan)."""
    import UnityPy
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import bs_paths as P
    want, by_file = set(names), {}
    for line in open(P.SCAN / "textures.jsonl", encoding="utf-8"):
        row = json.loads(line)
        if row["name"] in want and not (SRC / f"{row['name']}.png").exists():
            by_file.setdefault(row["file"], set()).add(row["name"])
    SRC.mkdir(parents=True, exist_ok=True)
    for file, group in by_file.items():
        path = P.STREAMING / file
        if not path.exists():
            path = P.DATA / file
        for obj in UnityPy.load(str(path)).objects:
            if obj.type.name == "Texture2D":
                data = obj.read()
                if data.m_Name in group and not (SRC / f"{data.m_Name}.png").exists():
                    data.image.save(SRC / f"{data.m_Name}.png")
                    print("exported", data.m_Name, "from", file)


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--sheet", default="")
    ap.add_argument("--other", action="store_true", help="only the signs of OTHER")
    ap.add_argument("--export", default="", help="texture names to fetch from the game first")
    args = ap.parse_args(argv)
    if args.export:
        export([x for x in args.export.split(",") if x])
        return 0
    OUT.mkdir(parents=True, exist_ok=True)
    only = [x for x in args.only.split(",") if x]
    pairs = []
    for name, (english, kind) in SIGNS.items():
        if (only and name not in only) or args.other:
            continue
        best = None
        for wording in ([english] if isinstance(english, str) else english):
            try:
                before, after = redraw(name, wording, kind)
            except Exception as e:
                print("skipped", name, repr(wording), e); continue
            cap = redraw.last[5]
            if best is None or cap > best[0]:
                best = (cap, wording, before, after, redraw.last)
            if cap * GAME >= READABLE and not same_words_later(english, wording):
                break
        if best is None:
            continue
        cap, wording, before, after, (w, h, pw, ph, n, _) = best
        after.save(OUT / f"{name}.png")
        pairs.append((name, before, after))
        print(f"{name:24} {w}x{h} panel {pw}x{ph} {wording!r}: capitals {cap:.0f} px, in the game {cap * GAME:.1f} px{'  SMALL' if cap * GAME < READABLE else ''}")
    for name in OTHER:
        if only and name not in only:
            continue
        try:
            before, after = repaint(name)
        except Exception as e:
            print("skipped", name, e); continue
        after.save(OUT / f"{name}.png")
        pairs.append((name, before, after))
        w, h, used, caps = repaint.last
        low = min(caps) * GAME
        print(f"{name:24} {w}x{h} {used!r}: capitals {', '.join(f'{c:.0f}' for c in caps)} px, in the game {low:.1f} px{'  SMALL' if low < READABLE else ''}")
    for name, wordings in DIAMONDS.items():
        if only and name not in only:
            continue
        try:
            before, after = board(name, wordings)
        except Exception as e:
            print("skipped", name, e); continue
        after.save(OUT / f"{name}.png")
        pairs.append((name, before, after))
        w, h, used, cap = board.last
        print(f"{name:24} {w}x{h} {used!r}: capitals {cap:.0f} px, in the game {cap * GAME:.1f} px{'  SMALL' if cap * GAME < READABLE else ''}")
    for name in SCENES:
        if (only and name not in only) or args.other:
            continue
        try:
            before, after, whole = scene(name)
        except Exception as e:
            print("skipped", name, e); continue
        whole.convert("RGB").save(OUT / f"{name}.png", optimize=True)
        pairs.append((name, before, after))
        w, h, used, caps = scene.last
        print(f"{name:24} {w}x{h} {used!r}: capitals {', '.join(f'{c:.0f}' for c in caps)} px, fills the screen")
    print(len(pairs), "signs written to", OUT)
    if args.sheet and pairs:
        cw = max(p[1].width for p in pairs) * 2 + 40
        rh = max(p[1].height for p in pairs) + 12
        ncol = 3
        nrow = (len(pairs) + ncol - 1) // ncol
        sheet = Image.new("RGB", (cw * ncol, rh * nrow), (80, 80, 80))
        for i, (name, b_, a_) in enumerate(pairs):
            x, y = (i % ncol) * cw, (i // ncol) * rh
            sheet.paste(b_, (x, y), b_); sheet.paste(a_, (x + cw // 2, y), a_)
        sheet.save(REPO / args.sheet)
    return 0


if __name__ == "__main__":
    sys.exit(main())
