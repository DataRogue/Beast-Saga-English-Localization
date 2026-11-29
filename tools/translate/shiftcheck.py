"""Find runs of lines whose English fits the Chinese of the NEIGHBOURING line better than its own (a translation
shifted by one line inside a chunk).

    python shiftcheck.py <final.tsv> [min run 3] [min gain 3.0]
Cost of a pair = |log(len(en) / (3.2 * len(zh)))| + 1.5 for a different closing mark (? ! ... ] other)
+ 1.5 for a different opening bracket. A run is reported when, for `min run` or more lines in a row, the shifted
pairing is no worse on every line and better by `min gain` in total. A hit is a question, not a verdict.
"""
import collections
import math
import sys


def end(s):
    s = s.replace("\\n", "").rstrip(" ~～\"'”’」』)）")
    if not s:
        return "-"
    c = s[-1]
    if c in "?？":
        return "Q"
    if c in "!！":
        return "E"
    if c in "…." and (s.endswith("...") or s.endswith("…")):
        return "L"
    if c in "]】］":
        return "B"
    return "P"


def start(s):
    s = s.lstrip()
    return "B" if s[:1] in "[【（(<" else "-"


def cost(z, e):
    if not z or not e:
        return 3.0
    return abs(math.log(len(e) / (3.2 * len(z)))) + 1.5 * (end(z) != end(e)) + 1.5 * (start(z) != start(e))


def main(final, minrun=3, mingain=3.0):
    by = collections.OrderedDict()
    with open(final, encoding="utf-8") as f:
        f.readline()
        for l in f:
            p = l.rstrip("\n").split("\t")
            by.setdefault(p[0], []).append(p)
    hits = 0
    for c, v in by.items():
        for d in (1, -1):
            run, gain = [], 0.0
            for i in range(len(v) + 1):
                ok = False
                if i < len(v) and 0 <= i - d < len(v):
                    a = cost(v[i][3], v[i][4])
                    b = cost(v[i - d][3], v[i][4])
                    ok = b <= a and a > 0.6
                if ok:
                    run.append(i); gain += a - b
                else:
                    if len(run) >= int(minrun) and gain >= float(mingain):
                        hits += 1
                        print(f"{c} lines {v[run[0]][1]}-{v[run[-1]][1]} shift {d:+d} gain {gain:.1f}")
                    run, gain = [], 0.0
    print(hits, "suspect runs in", len(by), "chunks")


if __name__ == "__main__":
    main(*sys.argv[1:4])
