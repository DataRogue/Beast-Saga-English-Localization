"""Check referee outputs for stage 4: python3 tools/refcheck.py <first> <last>  (file numbers s4_NNN)"""
import json, re, sys, os
a, b = int(sys.argv[1]), int(sys.argv[2])
tot = {"T": 0, "R": 0, "X": 0}
for i in range(a, b + 1):
    name = f"s4_{i:03d}"
    want = [(m.group(1), int(m.group(2))) for m in re.finditer(r"(?m)^## (\S+) line (\d+)", open(f"out/referee_in_{name}.txt", encoding="utf-8").read())]
    p = f"out/referee_out_{name}.json"
    if not os.path.exists(p):
        print(name, "MISSING"); continue
    try:
        items = json.load(open(p, encoding="utf-8"))["items"]
    except Exception as e:
        print(name, "BAD JSON", e); continue
    got = [(it["chunk"], it["n"]) for it in items]
    bad = [it for it in items if it.get("pick") not in ("T", "R", "X") or (it.get("pick") == "X" and not it.get("en", "").strip())]
    miss = set(want) - set(got); extra = set(got) - set(want)
    for it in items:
        if it.get("pick") in tot: tot[it["pick"]] += 1
    if miss or extra or bad or len(got) != len(set(got)):
        print(name, "PROBLEM missing", sorted(miss)[:5], "extra", sorted(extra)[:5], "bad", len(bad), "dups", len(got) - len(set(got)))
print("checked", a, "-", b, tot)
