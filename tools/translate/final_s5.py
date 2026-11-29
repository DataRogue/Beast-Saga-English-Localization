"""Final pass on the stage 5 table (the texts the source table marked "unsure").

    python final_s5.py <final_s5.tsv> <chunks dir>
Rewrites the table in place and prints what it did:
- drops lines that are not text: character tables from the code (hundreds of characters with two or three Han
  among them) and strings with control characters. A "translation" of those would only do harm.
- number-led names: where the English wrote "Lv N name", writes "N name", the form the other chunks use.
- reports every line check_output.problems still finds (tags, slots, line breaks at the ends).
"""
import pathlib
import re
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import check_output  # noqa: E402


def han(s):
    return sum(1 for c in s if "一" <= c <= "鿿")


def not_text(zh):
    if any(ord(c) < 9 or c in "￾￿" for c in zh):
        return True
    return len(zh) >= 100 and han(zh) <= 3


def main(final):
    rows = [l.rstrip("\n").split("\t") for l in open(final, encoding="utf-8")]
    head, rows = rows[0], rows[1:]
    kept, dropped, lv, bad = [], [], 0, 0
    for p in rows:
        zh, en = p[3].replace("\\n", "\n"), p[4].replace("\\n", "\n")
        if not_text(zh):
            dropped.append(f"{p[0]} {p[1]}")
            continue
        m = re.match(r"^(\d+)\D", zh)
        if m and en.startswith(f"Lv {m.group(1)} "):
            en = en[3:]
            p[4] = en.replace("\n", "\\n")
            lv += 1
        for why in check_output.problems(zh, en):
            bad += 1
            print("CHECK", p[0], p[1], why, "|", p[3][:40], "|", p[4][:60])
        kept.append(p)
    with open(final, "w", encoding="utf-8") as f:
        f.write("\t".join(head) + "\n")
        for p in kept:
            f.write("\t".join(p) + "\n")
    print(len(kept), "lines kept;", len(dropped), "dropped as not text:", ", ".join(dropped))
    print(lv, "names changed from 'Lv N' to 'N';", bad, "check findings")


if __name__ == "__main__":
    main(sys.argv[1])
