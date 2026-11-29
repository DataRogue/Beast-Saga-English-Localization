"""Scan every Unity file of the game and write what it holds, one JSON object per line.

Usage: python scan_assets.py [--seconds N] [--only NAME ...]

Resumable: files already listed in base_ref/scan/done.txt are skipped, so the scan can run in
several short sessions. Output (base_ref/scan/):
  strings.jsonl     every string field holding Chinese: file, path_id, class, object, field, text
  components.jsonl  every MonoBehaviour: file, path_id, class, object (for the screen inventory,
                    text components also carry their numeric and reference fields)
  textures.jsonl    every Texture2D: file, name, width, height
  files.jsonl       per file: object type counts, seconds, errors
"""
import argparse
import json
import re
import sys
import time
import traceback
from collections import Counter

import UnityPy

import bs_paths as P

HAN = re.compile(r"[㐀-鿿豈-﫿]")
TEXT_CLASSES = {"UILabel", "Text", "TextMeshProUGUI", "TextMeshPro", "TMP_Text", "UIInput",
                "UIPopupList", "InputField", "TMP_InputField", "TextMesh"}


SCRIPTS = {}   # (file name, path id) of a MonoScript in the player's own files -> class name
DIALOGUE_MARK = b"CustomFieldType_"


def load_scripts():
    """Class names of the scripts the player files point at (they live in globalgamemanagers.assets)."""
    for name in ("globalgamemanagers.assets",):
        env = UnityPy.load(str(P.DATA / name))
        for obj in env.objects:
            if obj.type.name == "MonoScript":
                try:
                    SCRIPTS[(name, obj.path_id)] = obj.read_typetree().get("m_ClassName", "")
                except Exception:
                    pass


BORROW_FROM = {}   # class -> (bundle file, path id) of an object of that class that has a type tree
BORROWED = {}      # class -> type tree node (or None)


def load_borrow_index():
    """Bundles carry type trees and the player's own files do not. Objects of the same class share
    a layout, so a tree from a bundle reads the player-file objects of that class."""
    path = P.SCAN / "components.jsonl"
    if not path.exists():
        return
    for line in open(path, encoding="utf-8"):
        r = json.loads(line)
        if not r.get("raw") and r["cls"] and r["cls"] not in BORROW_FROM:
            BORROW_FROM[r["cls"]] = (r["file"], r["id"])


def borrowed_node(cls):
    if cls not in BORROWED:
        node = None
        if cls in BORROW_FROM:
            name, pid = BORROW_FROM[cls]
            try:
                env = UnityPy.load(str(P.STREAMING / name))
                for obj in env.objects:
                    if obj.path_id == pid:
                        node = obj.serialized_type.node
                        break
            except Exception:
                node = None
        BORROWED[cls] = node
    return BORROWED[cls]


def external_class(obj, file_id, path_id):
    try:
        ext = obj.assets_file.externals[file_id - 1]
        name = ext.path.replace("\\", "/").rsplit("/", 1)[-1].lower()
    except Exception:
        return ""
    return SCRIPTS.get((name, path_id), "")


def raw_header(obj, data):
    """Class and object name of a MonoBehaviour without a type tree, from its fixed header:
    m_GameObject (4+8), m_Enabled (1, padded to 4), m_Script (4+8), m_Name (string)."""
    if len(data) < 32:
        return "?", ""
    file_id = int.from_bytes(data[16:20], "little", signed=True)
    path_id = int.from_bytes(data[20:28], "little", signed=True)
    if file_id == 0:
        cls = SCRIPTS.get((obj.assets_file.name.lower(), path_id), "")
    else:
        cls = external_class(obj, file_id, path_id)
    ln = int.from_bytes(data[28:32], "little")
    name = ""
    if 0 < ln < 256 and 32 + ln <= len(data):
        name = bytes(data[32:32 + ln]).decode("utf-8", "replace")
    return cls or "?", name


def walk(node, path, out):
    if isinstance(node, str):
        if HAN.search(node):
            out.append((path, node))
    elif isinstance(node, dict):
        for k, v in node.items():
            walk(v, f"{path}.{k}" if path else k, out)
    elif isinstance(node, (list, tuple)):
        if node and isinstance(node[0], (int, float)):
            return
        for i, v in enumerate(node):
            walk(v, f"{path}[{i}]", out)


def raw_strings(data):
    """Length-prefixed UTF-8 strings holding Chinese, for objects without a type tree."""
    out = []
    i, n = 0, len(data)
    mv = memoryview(data)
    while i + 4 <= n:
        ln = int.from_bytes(mv[i:i + 4], "little")
        if 2 <= ln <= 20000 and i + 4 + ln <= n:
            chunk = bytes(mv[i + 4:i + 4 + ln])
            if b"\x00" not in chunk:
                try:
                    s = chunk.decode("utf-8")
                except UnicodeDecodeError:
                    s = None
                if s and HAN.search(s):
                    out.append((f"@{i}", s))
                    i += 4 + ((ln + 3) & ~3)
                    continue
        i += 4
    return out


def slim(tree):
    """Numbers, bools, short strings and references of a component, without big arrays."""
    out = {}
    for k, v in tree.items():
        if isinstance(v, (int, float, bool)):
            out[k] = v
        elif isinstance(v, str):
            out[k] = v[:200]
        elif isinstance(v, dict) and len(v) <= 6:
            out[k] = {kk: vv for kk, vv in v.items() if isinstance(vv, (int, float, bool, str))}
    return out


def scan_file(path, fh):
    env = UnityPy.load(str(path))
    counts = Counter()
    errors = Counter()
    names = {}      # path_id of a GameObject -> name
    scripts = {}    # (file id, path id) of a MonoScript -> class name
    rel = path.name

    def go_name(obj, tree):
        ref = tree.get("m_GameObject") or {}
        pid = ref.get("m_PathID", 0)
        if not pid:
            return tree.get("m_Name", "")
        key = (id(obj.assets_file), pid)
        if key not in names:
            try:
                names[key] = obj.assets_file.objects[pid].peek_name() or ""
            except Exception:
                names[key] = ""
        return names[key]

    def class_name(obj, tree):
        ref = tree.get("m_Script") or {}
        key = (id(obj.assets_file), ref.get("m_FileID", 0), ref.get("m_PathID", 0))
        if key not in scripts:
            name = ""
            try:
                target = obj.assets_file
                if ref.get("m_FileID", 0):
                    name = external_class(obj, ref["m_FileID"], ref["m_PathID"])
                    target = None
                if target is not None:
                    ms = target.objects[ref["m_PathID"]].read_typetree()
                    name = ms.get("m_ClassName", "")
            except Exception:
                name = ""
            scripts[key] = name
        return scripts[key]

    for obj in env.objects:
        t = obj.type.name
        counts[t] += 1
        try:
            if t == "MonoBehaviour":
                tree = None
                try:
                    tree = obj.read_typetree()
                except Exception:
                    errors["no_typetree"] += 1
                if tree is None:
                    # No type tree (player-built .assets files): header only, then a raw scan.
                    data = obj.get_raw_data()
                    cls, name = raw_header(obj, data)
                    fh["components"].write(json.dumps(
                        {"file": rel, "id": obj.path_id, "cls": cls, "obj": name, "raw": True},
                        ensure_ascii=False) + "\n")
                    if data.count(DIALOGUE_MARK) > 20 and b"Dialogue Text" in data:
                        continue          # a dialogue database: dump_dialogue.py reads those
                    node = borrowed_node(cls) if cls != "?" else None
                    if node is not None:
                        try:
                            tree = obj.read_typetree(nodes=node)
                        except Exception:
                            tree = None
                            errors["borrow_failed"] += 1
                        if tree is not None:
                            found = []
                            walk(tree, "", found)
                            for field, text in found:
                                fh["strings"].write(json.dumps(
                                    {"file": rel, "id": obj.path_id, "cls": cls, "obj": tree.get("m_Name", name),
                                     "field": field, "text": text}, ensure_ascii=False) + "\n")
                            continue
                    found = raw_strings(data)
                    for field, text in found:
                        fh["strings"].write(json.dumps(
                            {"file": rel, "id": obj.path_id, "cls": cls, "obj": name,
                             "field": field, "text": text, "raw": True}, ensure_ascii=False) + "\n")
                    continue
                cls = class_name(obj, tree)
                name = go_name(obj, tree)
                found = []
                walk(tree, "", found)
                for field, text in found:
                    fh["strings"].write(json.dumps(
                        {"file": rel, "id": obj.path_id, "cls": cls, "obj": name,
                         "field": field, "text": text}, ensure_ascii=False) + "\n")
                row = {"file": rel, "id": obj.path_id, "cls": cls, "obj": name}
                if cls in TEXT_CLASSES:
                    row["f"] = slim(tree)
                    row["go"] = (tree.get("m_GameObject") or {}).get("m_PathID", 0)
                fh["components"].write(json.dumps(row, ensure_ascii=False) + "\n")
            elif t == "TextAsset":
                tree = obj.read_typetree()
                text = tree.get("m_Script", "")
                if isinstance(text, str):
                    text = text.encode("utf-8", "surrogateescape")
                try:
                    text = bytes(text).decode("utf-8")
                except UnicodeDecodeError:
                    text = ""             # binary (FairyGUI packages, Spine skeletons)
                if HAN.search(text):
                    fh["strings"].write(json.dumps(
                        {"file": rel, "id": obj.path_id, "cls": "TextAsset", "obj": tree.get("m_Name", ""),
                         "field": "m_Script", "text": text}, ensure_ascii=False) + "\n")
            elif t == "Texture2D":
                d = obj.read()
                fh["textures"].write(json.dumps(
                    {"file": rel, "id": obj.path_id, "name": d.m_Name, "w": d.m_Width, "h": d.m_Height},
                    ensure_ascii=False) + "\n")
            elif t in ("Font", "AudioClip", "VideoClip"):
                pass
        except Exception as e:  # keep going: one bad object must not lose the file
            errors[f"{t}:{type(e).__name__}"] += 1
    return counts, errors


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--seconds", type=float, default=1e9, help="stop starting new files after this long")
    ap.add_argument("--only", nargs="*", help="scan just these file names again, replacing their rows")
    a = ap.parse_args()
    load_scripts()
    load_borrow_index()
    P.SCAN.mkdir(parents=True, exist_ok=True)
    done_path = P.SCAN / "done.txt"
    done = set(done_path.read_text(encoding="utf-8").split("\n")) if done_path.exists() else set()
    files = P.unity_files()
    if a.only:
        files = [f for f in files if f.name in a.only]
        for k in ("strings", "components", "textures", "files"):
            path = P.SCAN / f"{k}.jsonl"
            if path.exists():
                keep = [l for l in open(path, encoding="utf-8") if json.loads(l)["file"] not in a.only]
                open(path, "w", encoding="utf-8").writelines(keep)
    else:
        files = [f for f in files if f.name not in done]
    fh = {k: open(P.SCAN / f"{k}.jsonl", "a", encoding="utf-8") for k in ("strings", "components", "textures", "files")}
    start = time.time()
    n = 0
    for f in files:
        if time.time() - start > a.seconds:
            break
        t0 = time.time()
        try:
            counts, errors = scan_file(f, fh)
            rec = {"file": f.name, "size": f.stat().st_size, "types": counts, "errors": errors,
                   "sec": round(time.time() - t0, 2)}
        except Exception as e:
            rec = {"file": f.name, "size": f.stat().st_size, "fatal": f"{type(e).__name__}: {e}",
                   "trace": traceback.format_exc()[-600:]}
        fh["files"].write(json.dumps(rec, ensure_ascii=False) + "\n")
        for h in fh.values():
            h.flush()
        if not a.only:
            with open(done_path, "a", encoding="utf-8") as d:
                d.write(f.name + "\n")
        n += 1
    left = len(files) - n
    print(f"scanned {n} files in {time.time() - start:.0f}s, {left} left")


if __name__ == "__main__":
    sys.exit(main())
