"""Merge the glossary proposal batches and the arbiter's rulings into one glossary.

    python build_glossary.py <proposals dir> <rulings.tsv> <glossary.tsv> [conflicts.tsv]

Proposal files are out_*.tsv (zh, en, category, gender, confidence, question, note). rulings.tsv
(zh, en, category, gender, note) is the arbiter's layer and wins. Rows marked not_a_term are dropped.
Where batches disagree on the English and no ruling settles it, the first batch in ORDER is used and
the row is written to conflicts.tsv.
status in the result: ruled (arbiter), agreed (two or more batches gave the same English), proposed.
A proposed term that holds a ruled term but not its English (兽化者 "beastified" beside 兽化 "the feral plague")
is printed and written to conflicts.tsv too: it needs a ruling, or the two will be mixed in one scene.
"""
import collections
import pathlib
import re
import sys

ORDER = ["out_run_s1", "out_run_s2", "out_run_s3", "out_run_s4a", "out_cast_1", "out_cast_2", "out_places", "out_mined", "out_arts_system", "out_chunks"]


def read(path):
    rows = []
    with open(path, encoding="utf-8") as f:
        head = f.readline().rstrip("\n").split("\t")
        for line in f:
            p = line.rstrip("\n").split("\t")
            if p and p[0]:
                rows.append(dict(zip(head, p + [""] * (len(head) - len(p)))))
    return rows


def main(src, rulings, out, conflicts=None):
    got = collections.OrderedDict()
    for name in ORDER:
        p = pathlib.Path(src) / f"{name}.tsv"
        if not p.exists():
            continue
        for r in read(p):
            if r.get("category") == "not_a_term" or not r.get("en", "").strip():
                continue
            got.setdefault(r["zh"].strip(), []).append((name, r))
    ruled = {r["zh"]: r for r in read(rulings)} if pathlib.Path(rulings).exists() else {}
    clash = []
    with open(out, "w", encoding="utf-8") as f:
        f.write("zh\ten\tcategory\tgender\tstatus\tquestion\tnote\n")
        for zh, r in ruled.items():
            if r["en"] == "-":
                continue
            f.write("\t".join([zh, r["en"], r.get("category", ""), r.get("gender", ""), "ruled", "",
                               r.get("note", "")]) + "\n")
        for zh, props in got.items():
            if zh in ruled:
                continue
            first = props[0][1]
            ens = collections.OrderedDict((p[1]["en"].strip(), p[0]) for p in props)
            status = "agreed" if len(props) > 1 and len(ens) == 1 else "proposed"
            if len(ens) > 1:
                clash.append((zh, " | ".join(f"{e} [{s[4:]}]" for e, s in ens.items())))
            gender = next((p[1].get("gender", "") for p in props if p[1].get("gender") in ("he", "she")), "")
            q = next((p[1].get("question", "") for p in props if p[1].get("question")), "")
            f.write("\t".join([zh, first["en"].strip(), first.get("category", ""), gender, status, q,
                               first.get("note", "")]) + "\n")
    def core(en):
        return re.sub(r"^(the|a|an) ", "", en.lower().split(" / ")[0].split(" | ")[0])

    family = []
    for zh, props in got.items():
        if zh in ruled:
            continue
        en = props[0][1]["en"].strip()
        for rz, r in ruled.items():
            if len(rz) >= 2 and rz in zh and r["en"] != "-" and core(r["en"]) not in en.lower():
                family.append((zh, f"{en} <> {rz} = {r['en']}"))
    for zh, why in family:
        print("contradicts a ruling:", zh, "=", why)
    clash += family
    if conflicts:
        with open(conflicts, "w", encoding="utf-8") as f:
            for zh, s in clash:
                f.write(f"{zh}\t{s}\n")
    print(len(ruled), "ruled,", len(got), "proposed terms,", len(clash) - len(family), "unsettled disagreements,",
          len(family), "proposals that contradict a ruling")


if __name__ == "__main__":
    main(*sys.argv[1:5])
