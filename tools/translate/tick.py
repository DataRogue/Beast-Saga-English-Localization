"""Per-message bookkeeping: tick.py <role> <first chunk no> <last chunk no> <tokens...>"""
import json, os, subprocess, sys
role, a, b = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
with open("usage.txt", "a") as f:
    for n in sys.argv[4:]:
        f.write(f"{role} {n}\n")
print(subprocess.run(["python3", "tools/run.py", "status"], capture_output=True, text=True).stdout.strip().splitlines()[-1])
ext = "t" if role.startswith("translate") else "r"
for i in range(a, b + 1):
    p = f"out/s{i:04d}.{ext}.json"
    if not os.path.exists(p):
        print("MISSING", p); continue
    for it in json.load(open(p, encoding="utf-8"))["items"]:
        if ext == "t" and it.get("note"):
            print(f"s{i:04d} {it['n']}: {it['note'][:240]}")
