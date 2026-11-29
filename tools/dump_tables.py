"""Read the ExcelData tables (StreamingAssets/*.bytes, .NET BinaryFormatter) into JSON.

Writes gamedata/tables/<Table>.json (the whole table) and base_ref/scan/tables.jsonl
({"table", "row", "field", "text"} for every string holding Chinese).
"""
import json
import re
import sys

import bs_paths as P
import nrbf

HAN = re.compile(r"[㐀-鿿豈-﫿]")


def walk(node, path, out):
    if isinstance(node, str):
        if HAN.search(node):
            out.append((path, node))
    elif isinstance(node, dict):
        for k, v in node.items():
            if isinstance(k, str) and HAN.search(k):
                out.append((f"{path}.$key", k))
            walk(v, f"{path}.{k}" if path else str(k), out)
    elif isinstance(node, list):
        for i, v in enumerate(node):
            walk(v, f"{path}[{i}]", out)


def main():
    dest = P.REPO / "gamedata" / "tables"
    dest.mkdir(parents=True, exist_ok=True)
    P.SCAN.mkdir(parents=True, exist_ok=True)
    n = 0
    with open(P.SCAN / "tables.jsonl", "w", encoding="utf-8") as out:
        for f in sorted(P.STREAMING.glob("*.bytes")):
            root = nrbf.parse(f.read_bytes())
            (dest / f"{f.stem}.json").write_text(
                json.dumps(root, ensure_ascii=False, indent=1, default=str), encoding="utf-8")
            rows = root.get("Dict", {}) if isinstance(root, dict) else {}
            for key, row in rows.items():
                found = []
                walk(row, "", found)
                for field, text in found:
                    out.write(json.dumps({"table": f.stem, "row": key, "field": field, "text": text},
                                         ensure_ascii=False) + "\n")
                    n += 1
    print(n, "table strings with Chinese")


if __name__ == "__main__":
    sys.exit(main())
