"""Look for leftovers in the English of the text tables (round 24).

For every row of workspace/text/strings_*.tsv (Chinese, English) it reports:

  cjk       Chinese characters left in the English (outside [var=...] and {t0=...}, which the game fills)
  punct     full-width punctuation left in the English (，。！？；：（）、《》【】)
  tags      the tags of the two sides differ ([em2], [/color], [size=20], [var=...], {0}, {t1}, <...>)
  slots     the number slots N and K of the two sides differ
  marks     a different count of the ♂ mark
  doubled   a word twice in a row ("the the")
  spaces    two spaces in a row, or a space before , . ! ? ; :

    python tools/lint_text.py              counts and five examples of each kind
    python tools/lint_text.py --list cjk   every row of one kind
"""
import collections
import glob
import re
import sys
from pathlib import Path

TEXT = Path(__file__).resolve().parent.parent / "workspace" / "text"
CJK = re.compile(r"[㐀-鿿]")
PUNCT = re.compile(r"[，。！？；：（）、《》【】]")
TAG = re.compile(r"\[/?(?:em\d+|color|size|var|b|i|u)(?:=[^\]]*)?\]|\{[a-z]?\d+\}|</?(?:color|size|b|i|u)\b[^>]*>")
FILLED = re.compile(r"\[var=[^\]]*\]|\{t\d+=[^}]*\}")      # the game puts its own value there
SLOT = re.compile(r"(?<![A-Za-z])[NK](?![A-Za-z'])")
DOUBLED = re.compile(r"\b([A-Za-z]{2,}) \1\b")
SPACES = re.compile(r"\S  +\S| [,.!?;:](?!\.)")
FINE_DOUBLES = {"that", "had", "no", "ha", "very", "so", "now", "there", "well", "yes", "oh", "ah", "hey", "good",
                "come", "go", "wait", "hush", "bye", "really", "long", "far", "more", "again", "look", "run",
                "quick", "easy", "sorry", "please", "never", "tsk", "heh", "he", "ho", "hm", "mm", "eh", "aye",
                "boo", "knock", "tut", "there", "here", "why", "what", "who", "you", "me", "my", "big", "little",
                "many", "much", "old", "na", "la", "da", "ba", "ka", "hee", "haw", "woof", "meow", "moo", "cluck",
                "thump", "drip", "tick", "clang", "bang", "boom", "pat", "tap", "step", "bit", "day", "year",
                "round", "on", "up", "out", "over", "one", "two", "all", "do", "is", "it", "her", "him", "sir"}


def tag_key(tag):
    tag = re.sub(r"=[^\]]*", "", tag)           # [color=#ff0000] and [color=#aa0000] are the same kind
    return tag.lower()


def rows():
    for path in sorted(glob.glob(str(TEXT / "strings_*.tsv"))):
        with open(path, encoding="utf-8") as f:
            for no, line in enumerate(f, 1):
                cells = line.rstrip("\n").split("\t")
                if len(cells) >= 2 and cells[0] and cells[1]:
                    yield Path(path).name, no, cells[0], cells[1]


def check(zh, en):
    out = []
    bare = FILLED.sub("", en)
    if CJK.search(bare):
        out.append("cjk")
    if PUNCT.search(bare):
        out.append("punct")
    if collections.Counter(map(tag_key, TAG.findall(zh))) != collections.Counter(map(tag_key, TAG.findall(en))):
        out.append("tags")
    if len(SLOT.findall(zh)) != len(SLOT.findall(en)) and SLOT.search(zh):
        out.append("slots")
    if zh.count("♂") != en.count("♂"):
        out.append("marks")
    m = DOUBLED.search(en)
    if m and m.group(1).lower() not in FINE_DOUBLES:
        out.append("doubled")
    if SPACES.search(en) and not SPACES.search(zh):
        out.append("spaces")
    return out


def main():
    want = sys.argv[sys.argv.index("--list") + 1] if "--list" in sys.argv else None
    found = collections.defaultdict(list)
    n = 0
    for name, no, zh, en in rows():
        n += 1
        for kind in check(zh, en):
            found[kind].append((name, no, zh, en))
    if want:
        for name, no, zh, en in found[want]:
            print(f"{name}:{no}\t{zh[:60]}\t{en[:160]}")
        return
    print(f"{n} rows")
    for kind in ("cjk", "punct", "tags", "slots", "marks", "doubled", "spaces"):
        print(f"{kind}: {len(found[kind])}")
        for name, no, zh, en in found[kind][:5]:
            print(f"    {name}:{no}  {zh[:36]}  =>  {en[:90]}")


if __name__ == "__main__":
    main()
