"""Per-message bookkeeping for review runs: tickr.py <role> <first batch no> <last batch no> <tokens...>
Logs usage, prints the status line, then per batch: fixes/lines, or MISSING (the run did not save), or ALL-OK."""
import json, os, subprocess, sys
role, a, b = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
with open("usage.txt", "a") as f:
    for n in sys.argv[4:]:
        f.write(f"{role} {n}\n")
print(subprocess.run(["python3", "tools/run.py", "status"], capture_output=True, text=True).stdout.strip().splitlines()[-1])
rows = {r[0]: r[4].split() for r in (l.rstrip("\n").split("\t") for l in open("batches.tsv", encoding="utf-8"))}
tot = fix = 0
for i in range(a, b + 1):
    name = f"b{i:04d}"
    miss = [c for c in rows[name] if not os.path.exists(f"out/{c}.r.json")]
    if miss:
        print(name, "MISSING", " ".join(miss)); continue
    n = k = 0
    for c in rows[name]:
        for it in json.load(open(f"out/{c}.r.json", encoding="utf-8"))["items"]:
            n += 1; k += it.get("verdict") == "fix"
    tot += n; fix += k
    if k == 0:
        print(name, "ALL-OK", n, "lines")
print(f"{fix} fixes in {tot} lines")
