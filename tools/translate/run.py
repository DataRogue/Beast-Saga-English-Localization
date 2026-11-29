"""Drive the full run from batches.tsv (work dir: the folder that holds cj/ ct/ settled/ out/ prompts/ card/).

    python tools/run.py prep translate|review <first batch> <last batch>   write inputs and briefs for those runs
    python tools/run.py status                                             what is done per stage
    python tools/run.py todo translate|review [stage]                      batches still to do, in order
A batch is done for a role when every chunk has its result file and check_output finds nothing.
"""
import io
import contextlib
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent
sys.path.insert(0, str(HERE))
import batch  # noqa: E402
import check_output  # noqa: E402

EXT = {"translate": "t", "review": "r"}


def batches():
    rows = [l.rstrip("\n").split("\t") for l in open(ROOT / "batches.tsv", encoding="utf-8")][1:]
    return [(r[0], r[1], r[4].split()) for r in rows]


def done(role, chunks):
    for c in chunks:
        p = ROOT / "out" / f"{c}.{EXT[role]}.json"
        if not p.exists():
            return False
        with contextlib.redirect_stdout(io.StringIO()):
            try:
                if check_output.main(str(ROOT / "cj" / f"{c}.json"), str(p), role):
                    return False
            except Exception:
                return False
    return True


def prep(role, first, last):
    brief = (ROOT / "card" / f"prompt_{role}_batch.md").read_text(encoding="utf-8")
    brief = brief.replace("/home/claude/pilot/batch/out/", f"{ROOT}/out/").replace(
        "/home/claude/pilot/tools/batch.py", f"{ROOT}/tools/batch.py").replace(
        "/home/claude/pilot/chunks /home/claude/pilot/batch/out", f"{ROOT}/cj {ROOT}/out")
    n = 0
    for name, stage, chunks in batches():
        if not (first <= name <= last):
            continue
        if role == "review" and not done("translate", chunks):
            print(name, "translation not clean yet, skipped")
            continue
        with contextlib.redirect_stdout(io.StringIO()):
            batch.make(role, name, str(ROOT / "card" / "translator_card.md"), str(ROOT / "glossary.tsv"),
                       str(ROOT / "cj"), str(ROOT / "settled"), str(ROOT / "out"), *chunks)
        (ROOT / "prompts" / f"{role}_{name}.md").write_text(brief.replace("{B}", name), encoding="utf-8")
        n += 1
    print(n, role, "runs prepared")


def todo(role, stage=None):
    out = [n for n, s, cs in batches() if (stage is None or s == stage) and not done(role, cs)]
    print(len(out), "to do:", " ".join(out[:40]), "..." if len(out) > 40 else "")


def status():
    for stage in "12345":
        bs = [b for b in batches() if b[1] == stage]
        print("stage", stage, "runs", len(bs), "translated", sum(done("translate", b[2]) for b in bs),
              "reviewed", sum(done("review", b[2]) for b in bs))


if __name__ == "__main__":
    {"prep": prep, "todo": todo, "status": status}[sys.argv[1]](*sys.argv[2:])
