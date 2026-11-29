"""After names were changed in a final table, carry the new English into the other lines that quote the old one.

    python propagate_names.py <final before.tsv> <final after.tsv> <out final.tsv>
For each line whose English differs between the two tables (a renamed name), every OTHER line whose Chinese contains
that name's Chinese and whose English contains the old English gets the old English replaced by the new one.
Longest names first. Prints each change as `chunk n: old -> new`. Lines changed this way get source P.
"""
import sys


def read(path):
    with open(path, encoding="utf-8") as f:
        head = f.readline()
        return head, [l.rstrip("\n").split("\t") for l in f]


def main(before, after, out):
    head, a = read(before)
    _, b = read(after)
    renames = []
    for ra, rb in zip(a, b):
        if ra[4] != rb[4] and len(ra[3]) >= 2 and len(ra[4]) >= 3:
            renames.append((ra[3].strip(), ra[4].strip(), rb[4].strip(), (ra[0], ra[1])))
    renames.sort(key=lambda r: -len(r[0]))
    n = 0
    for row in b:
        for zh, old, new, where in renames:
            if (row[0], row[1]) != where and zh in row[3] and old in row[4] and new not in row[4]:
                row[4] = row[4].replace(old, new)
                row[5] = "P"
                n += 1
                print(f"{row[0]} {row[1]}: {old} -> {new}")
    with open(out, "w", encoding="utf-8") as f:
        f.write(head)
        for row in b:
            f.write("\t".join(row) + "\n")
    print(len(renames), "renamed names,", n, "other lines updated")


if __name__ == "__main__":
    main(*sys.argv[1:])
