"""Group chunks into agent runs: python plan_batches.py <manifest.tsv> <batches.tsv> [max lines] [max Han] [max chunks]

A run holds chunks of one stage, in order, up to about three full chunks (110 lines or 2,600 Han)."""
import sys


def main(manifest, out, ml=110, mh=2600, mc=6):
    ml, mh, mc = int(ml), int(mh), int(mc)
    rows = [l.rstrip("\n").split("\t") for l in open(manifest, encoding="utf-8")][1:]
    batches, cur, l, h, stage = [], [], 0, 0, None
    for c, s, ln, hn, _ in rows:
        ln, hn = int(ln), int(hn)
        if cur and (s != stage or l + ln > ml or h + hn > mh or len(cur) >= mc):
            batches.append((stage, cur, l, h))
            cur, l, h = [], 0, 0
        cur.append(c)
        l += ln
        h += hn
        stage = s
    if cur:
        batches.append((stage, cur, l, h))
    with open(out, "w", encoding="utf-8") as f:
        f.write("batch\tstage\tlines\than\tchunks\n")
        for i, (s, cs, l, h) in enumerate(batches, 1):
            f.write(f"b{i:04d}\t{s}\t{l}\t{h}\t{' '.join(cs)}\n")
    by = {}
    for s, cs, l, h in batches:
        by[s] = by.get(s, 0) + 1
    print(len(batches), "runs per pass;", by)


if __name__ == "__main__":
    main(*sys.argv[1:])
