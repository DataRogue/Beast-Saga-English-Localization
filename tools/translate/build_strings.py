"""Build the plugin's strings files from the run's final tables.

    python build_strings.py <out dir> <name>=<final.tsv> [...] [--keep <strings.tsv> ...]
        -> <out dir>/strings_run_<name>.tsv   (Chinese source TAB English, the plugin's escapes)
A source text that a --keep file already translates differently is left out, so the hand-fitted
menu strings win whatever order the plugin reads the files in. Prints what was left out.
Final tables write a line break as \\n and nothing else is escaped; the plugin wants \\n and \\\\.
"""
import os
import sys


def plug(s):
    raw = s.replace("\\n", "\n")
    out = raw.replace("\\", "\\\\").replace("\t", "\\t").replace("\r", "").replace("\n", "\\n")
    return "\\" + out if out.startswith("#") else out   # a leading # would read as a comment line


def load(path):
    d = {}
    with open(path, encoding="utf-8") as f:
        for l in f:
            l = l.rstrip("\n")
            if not l or l[0] == "#" or "\t" not in l:
                continue
            k, v = l.split("\t", 1)
            d[k] = v
    return d


def main(argv):
    out, pairs, keep = argv[0], [], {}
    i = 1
    while i < len(argv):
        if argv[i] == "--keep":            # every file up to the next name=final pair
            i += 1
            while i < len(argv) and "=" not in argv[i] and argv[i] != "--keep":
                keep.update(load(argv[i])); i += 1
        else:
            pairs.append(argv[i].split("=", 1)); i += 1
    total = skipped = 0
    for name, final in pairs:
        n = 0
        with open(final, encoding="utf-8") as f, \
                open(os.path.join(out, f"strings_run_{name}.tsv"), "w", encoding="utf-8", newline="\n") as o:
            f.readline()
            o.write(f"# Step 3 full run: {name}, after translate, review, referee and the final pass.\n")
            o.write("# Chinese source TAB English. Made by tools/translate/build_strings.py; not hand-edited.\n")
            for l in f:
                p = l.rstrip("\n").split("\t")
                if len(p) < 5 or not p[4].strip():
                    continue
                k, v = plug(p[3]), plug(p[4])
                if k in keep and keep[k] != v:
                    skipped += 1
                    print(f"kept the hand string: {k[:20]} = {keep[k][:40]}  (run: {v[:40]})")
                    continue
                o.write(k + "\t" + v + "\n"); n += 1
        print(name, n, "rows"); total += n
    print(total, "rows,", skipped, "left to the hand strings")


if __name__ == "__main__":
    main(sys.argv[1:])
