"""After a game patch: which texts are new, and which are gone.

    python tools/translate/diff_source.py <old game_source.tsv> <new game_source.tsv> <out dir> [strings.tsv ...]
        -> <out dir>/game_source_new.tsv   rows of the new table whose text the old table did not have and no
                                           strings file translates yet (same six columns, so the chunk
                                           cutters take it as their source table)
           <out dir>/gone.tsv              texts the old table had and the new one does not (their English
                                           can stay in the mod: a text that never shows costs nothing)
The game matches on the Chinese text, so a text that only moved to another place needs no work.
"""
import os
import sys


def texts(path):
    rows = []
    with open(path, encoding="utf-8", errors="replace") as f:
        for l in f:
            p = l.rstrip("\n").split("\t")
            if len(p) == 6:
                rows.append(p)
    return rows


def translated(paths):
    done = set()
    for path in paths:
        with open(path, encoding="utf-8") as f:
            for l in f:
                if l.strip() and l[0] != "#" and "\t" in l:
                    done.add(l.split("\t", 1)[0])
    return done


def main(old, new, out, *strings):
    old_rows, new_rows = texts(old), texts(new)
    had = {p[5] for p in old_rows}
    have = {p[5] for p in new_rows}
    done = translated(strings)
    os.makedirs(out, exist_ok=True)
    fresh, seen = [], set()
    for p in new_rows:
        if p[5] in had or p[5] in seen or p[5] in done:
            continue
        seen.add(p[5])
        fresh.append(p)
    with open(os.path.join(out, "game_source_new.tsv"), "w", encoding="utf-8", newline="\n") as f:
        for p in fresh:
            f.write("\t".join(p) + "\n")
    gone = sorted(had - have)
    with open(os.path.join(out, "gone.tsv"), "w", encoding="utf-8", newline="\n") as f:
        for t in gone:
            f.write(t + "\n")
    by = {}
    for p in fresh:
        by[(p[0], p[1])] = by.get((p[0], p[1]), 0) + 1
    print(len(fresh), "new texts,", len(gone), "gone,", len(have & had), "unchanged")
    for k, v in sorted(by.items()):
        print(f"  {k[0]} {k[1]}: {v}")


if __name__ == "__main__":
    main(*sys.argv[1:])
