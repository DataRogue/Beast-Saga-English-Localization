"""Write animal family names as the English animal word (owner ruling, 2026-11-29).

    python family_names.py glossary <families.tsv> <glossary.tsv>          rewrite person, role and title rows in place
    python family_names.py lines <families.tsv> <table.tsv> <zh col> <en col>   rewrite translated lines in place

families.tsv: zh (the family name as written), pinyin (how it was spelled before), en (the animal word).
A row is changed only when its Chinese holds the family name and its English holds that pinyin as a whole
word: 狼九思 Lang Jiusi -> Wolf Jiusi, 兔捕快 Constable Tu -> Constable Rabbit. Longer family names are tried
first (羊驼 before 羊). Every change is printed so it can be read over.
"""
import re
import sys

# Pinyin that is also an English word: only a name when a given name follows or a title stands before it.
WORDS = {"She", "He", "E"}
TITLES = ("Lord", "Lady", "Miss", "Madam", "Master", "Boss", "Brother", "Sister", "Uncle", "Auntie", "Old", "Elder",
          "Constable", "Censor", "Shopkeeper", "Hero", "Prefect", "Doctor")


def families(path):
    rows = []
    with open(path, encoding="utf-8") as f:
        f.readline()
        for line in f:
            p = line.rstrip("\n").split("\t")
            if len(p) >= 3 and p[0]:
                rows.append((p[0], p[1], p[2]))
    rows.sort(key=lambda r: -len(r[0]))
    return rows


def swap(zh, en, fams):
    """Replace each family's pinyin word in en, once per time the family name stands in zh."""
    rest = zh
    for key, pinyin, word in fams:
        n = rest.count(key)
        if not n:
            continue
        rest = rest.replace(key, "\0")
        n -= len(re.findall(r"(?<![A-Za-z])" + re.escape(word) + r"(?![a-z])", en))   # already written as the animal word
        if n <= 0:
            continue
        pat = re.compile(r"(?<![A-Za-zü'])" + re.escape(pinyin) + r"(?![a-zü])")
        if pinyin in WORDS:
            pat = re.compile(r"(?:(?<=" + r" )|(?<=".join(TITLES) + r" ))" + re.escape(pinyin) + r"(?![a-zü])|"
                             r"(?<![A-Za-zü'])" + re.escape(pinyin) + r"(?= [A-Z][a-z])")
        en = pat.sub(lambda m: word, en, count=n)
    return en


def glossary(fam_path, path):
    fams = families(fam_path)
    out, changed = [], 0
    with open(path, encoding="utf-8") as f:
        head = f.readline()
        cols = head.rstrip("\n").split("\t")
        ci, ei = cols.index("category"), cols.index("en")
        for line in f:
            p = line.rstrip("\n").split("\t")
            if len(p) > ci and p[ci] in ("person", "role", "title"):
                new = swap(p[0], p[ei], fams)
                if new != p[ei]:
                    print(f"{p[0]}\t{p[ei]}\t{new}")
                    p[ei] = new
                    changed += 1
            out.append("\t".join(p) + "\n")
    with open(path, "w", encoding="utf-8") as f:
        f.write(head)
        f.writelines(out)
    print(changed, "names changed")


def lines(fam_path, path, zi, ei):
    fams = families(fam_path)
    zi, ei = int(zi), int(ei)
    out, changed = [], 0
    with open(path, encoding="utf-8") as f:
        for line in f:
            p = line.rstrip("\n").split("\t")
            if len(p) > max(zi, ei) and not line.startswith("#"):
                new = swap(p[zi], p[ei], fams)
                if new != p[ei]:
                    p[ei] = new
                    changed += 1
            out.append("\t".join(p) + "\n")
    with open(path, "w", encoding="utf-8") as f:
        f.writelines(out)
    print(changed, "lines changed")


if __name__ == "__main__":
    {"glossary": glossary, "lines": lines}[sys.argv[1]](*sys.argv[2:])
