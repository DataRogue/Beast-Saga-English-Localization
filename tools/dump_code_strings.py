"""String literals of the game's code (IL2CPP global-metadata.dat) that hold Chinese.

Writes base_ref/scan/code.jsonl: {"i": literal index, "text": ...}
"""
import json
import re
import struct
import sys

import bs_paths as P

HAN = re.compile(r"[㐀-鿿豈-﫿]")


def literals(data):
    magic, version, lit_off, lit_size, data_off, data_size = struct.unpack_from("<IiIiIi", data, 0)
    if magic != 0xFAB11BAF:
        raise ValueError("not an IL2CPP metadata file")
    for i in range(lit_size // 8):
        length, index = struct.unpack_from("<Ii", data, lit_off + i * 8)
        yield i, data[data_off + index:data_off + index + length].decode("utf-8", "replace")


def main():
    data = P.METADATA.read_bytes()
    P.SCAN.mkdir(parents=True, exist_ok=True)
    n = 0
    with open(P.SCAN / "code.jsonl", "w", encoding="utf-8") as out:
        for i, text in literals(data):
            if HAN.search(text) and len(text) < 2000 and "�" not in text:
                out.write(json.dumps({"i": i, "text": text}, ensure_ascii=False) + "\n")
                n += 1
    print(n, "code strings with Chinese")


if __name__ == "__main__":
    sys.exit(main())
