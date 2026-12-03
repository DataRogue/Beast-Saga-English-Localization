"""Package a release of Beast Saga English from the installed plugin folder: exactly the files that ran in the
game, nothing the game or the tools wrote there, checked before and after.

    python tools/release.py [--candidate] [--out DIR]

Gates (any failure refuses to package):
  1. Every shipped file in the plugin folder is byte for byte its source in this repository: the built DLL,
     workspace/text_ship/*.tsv (workspace/text as it ships, made again here by tools/hash_text.py and compared),
     workspace/layout.json, workspace/art/**/*.png, the font bundle and its licence, and README.txt and
     THIRD_PARTY_NOTICES.txt from src/BS_UI_EN. Run tools/publish.py first.
  2. Every file in the plugin folder is either shipped (SHIP below) or known not to be (the logs the game
     writes, the two font bundles kept for comparison). An unknown file refuses, so a new file never ships
     or goes missing unnoticed.
  3. compat_report.txt, which the plugin writes at every start of the game, names this version, shows no
     feature switched off, and carries the fingerprint of the files that ship ("files:", a SHA-256 over the
     DLL, the text files, layout.json and the font): the game has been started with exactly these files.
     --candidate lets a build through without that and names the zips ...-candidate, for testing the
     packages themselves.
  4. The BepInEx zip in _vendor is the pinned official file.
  5. The text checks pass: check_coverage.py (no text of the game without English), qa_text.py (the same
     choice reads the same, a capital after an ellipsis), qa_names.py and qa_terms.py (one thing, one English name), and
     the self test of the number texts ran in the game after the last change to the text tables and left
     nothing Chinese (tools/make_cases.py, the dev command "selftest", tools/make_cases.py --read).

Writes into DIR (default release/dist/<version>[-candidate]/):
  Beast-Saga-English-<version>-mod-only.zip   BepInEx/plugins/BS_UI_EN/... only
  Beast-Saga-English-<version>-full.zip       the same plus BepInEx 6.0.0-pre.2 (Unity IL2CPP, win-x64), every
                                              file of the official zip unchanged, and
                                              BepInEx/THIRD_PARTY_NOTICES-BepInEx.txt (its components, sources
                                              and licences, from release/licenses)
  SHA256SUMS.txt, and FILES.txt (every packaged file with its size and SHA-256)
The zips are deterministic (sorted entries, one fixed time stamp: the time of the compat report) and are read
back after writing: every entry's bytes must equal its source.
"""
import argparse
import subprocess
import datetime
import hashlib
import io
import re
import sys
import zipfile
from pathlib import Path

from bs_paths import GAME, REPO

SLUG = "Beast-Saga-English"
SRC = REPO / "src" / "BS_UI_EN"
PLUGIN = GAME / "BepInEx" / "plugins" / "BS_UI_EN"
PREFIX = "BepInEx/plugins/BS_UI_EN/"
FONT = "Alegreya-Regular.bundle"
FONT_LICENCE = "OFL_alegreya.txt"
BEPINEX_ZIP = "BepInEx-Unity.IL2CPP-win-x64-6.0.0-pre.2.zip"
BEPINEX_SHA256 = "616ec7eb06cf11b2a0000e8fcef04d1b12bb58e84a2e0bdac9523234fc193ceb"
BEPINEX_SOURCE = "https://github.com/BepInEx/BepInEx/releases/download/v6.0.0-pre.2/" + BEPINEX_ZIP

# what never ships: files the game writes while it runs, and the fonts kept only for comparison
NOT_SHIPPED = re.compile(r"^(compat_report\.txt|logs/.*|fonts/(CrimsonPro|EBGaramond)-Regular\.bundle"
                         r"|fonts/OFL_(crimsonpro|ebgaramond)\.txt)$")

NOTICE_HEAD = """Beast Saga English - the bundled mod loader

The full package bundles BepInEx 6.0.0-pre.2 (Unity IL2CPP, Windows x64). Every file outside
BepInEx/plugins/BS_UI_EN and this notice is byte for byte a file of
  %(zip)s
  SHA-256 %(sha)s
  %(url)s
Nothing in it was changed. BepInEx: https://github.com/BepInEx/BepInEx (tag v6.0.0-pre.2).

What the package contains, where it comes from and its licence:
  BepInEx (BepInEx.*.dll)                          https://github.com/BepInEx/BepInEx            LGPL-2.1
  Unity Doorstop 4.3.0 (winhttp.dll)               https://github.com/NeighTools/UnityDoorstop   LGPL-2.1
  Il2CppInterop (Il2CppInterop.*.dll)              https://github.com/BepInEx/Il2CppInterop      LGPL-3.0
  HarmonyX (0Harmony.dll)                          https://github.com/BepInEx/HarmonyX           MIT
  MonoMod (MonoMod.Utils, MonoMod.RuntimeDetour)   https://github.com/MonoMod/MonoMod            MIT
  Mono.Cecil (Mono.Cecil*.dll)                     https://github.com/jbevain/cecil              MIT
  Cpp2IL (Cpp2IL.Core, LibCpp2IL,                  https://github.com/SamboyCoding/Cpp2IL        MIT
    StableNameDotNet, WasmDisassembler)
  Disarm (Disarm.dll)                              https://github.com/SamboyCoding/Disarm        MIT
  AsmResolver (AsmResolver*.dll)                   https://github.com/Washi1337/AsmResolver      MIT
  Iced (Iced.dll)                                  https://github.com/icedland/iced              MIT
  Capstone.NET (Gee.External.Capstone.dll)         https://github.com/9ee1/Capstone.NET          MIT
    with the Capstone engine                       https://github.com/capstone-engine/capstone   BSD 3-clause
  AssetRipper.CIL, AssetRipper.Primitives          https://github.com/AssetRipper                MIT
  SemanticVersioning (SemanticVersioning.dll)      https://github.com/adamreeve/semver.net       MIT
  Dobby (dobby.dll)                                https://github.com/jmpews/Dobby               Apache-2.0
  .NET runtime 6.0.7 (the dotnet folder)           https://github.com/dotnet/runtime             MIT
The licence texts follow in that order; the .NET runtime's own third-party notices come last.
"""
LICENCES = [("BepInEx: GNU Lesser General Public License 2.1", "BepInEx.txt"),
            ("Unity Doorstop: GNU Lesser General Public License 2.1", "UnityDoorstop.txt"),
            ("Il2CppInterop: GNU Lesser General Public License 3", "Il2CppInterop.txt"),
            ("HarmonyX", "HarmonyX.txt"), ("MonoMod", "MonoMod.txt"), ("Mono.Cecil", "Mono.Cecil.txt"),
            ("Cpp2IL", "Cpp2IL.txt"), ("Disarm", "Disarm.txt"), ("AsmResolver", "AsmResolver.txt"),
            ("Iced", "Iced.txt"), ("Capstone.NET", "Capstone.NET.txt"), ("Capstone engine", "capstone.txt"),
            ("AssetRipper.CIL", "AssetRipper.CIL.txt"), ("AssetRipper.Primitives", "AssetRipper.Primitives.txt"),
            ("SemanticVersioning", "SemanticVersioning.txt"), ("Dobby: Apache License 2.0", "Dobby.txt"),
            (".NET runtime", "dotnet-runtime.txt"), (".NET runtime: third-party notices", "dotnet-third-party.txt")]


class ReleaseError(Exception):
    pass


def sha256(b):
    return hashlib.sha256(b).hexdigest()


def version():
    m = re.search(r'public const string Version = "([^"]+)";', (SRC / "Plugin.cs").read_text(encoding="utf-8"))
    if not m:
        raise ReleaseError("no Version constant in src/BS_UI_EN/Plugin.cs")
    return m.group(1)


def sources():
    """{path inside the plugin folder: its source in the repository} for everything that ships."""
    want = {"BS_UI_EN.dll": SRC / "bin" / "Release" / "BS_UI_EN.dll",
            "README.txt": SRC / "PLAYER_README.txt",
            "THIRD_PARTY_NOTICES.txt": SRC / "THIRD_PARTY_NOTICES.txt",
            "layout.json": REPO / "workspace" / "layout.json",
            "fonts/" + FONT: REPO / "workspace" / "fonts" / "bundles" / FONT,
            "fonts/" + FONT_LICENCE: REPO / "workspace" / "fonts" / FONT_LICENCE}
    # The text as it ships: keyed on hashes, none of the game's Chinese (tools/hash_text.py). Made again from
    # workspace/text here, so a stale text_ship refuses instead of shipping.
    import hash_text
    made, *_ = hash_text.build()
    ship = REPO / "workspace" / "text_ship"
    for name in sorted(made):
        f = ship / name
        if not f.exists() or f.read_bytes() != made[name]:
            raise ReleaseError(f"workspace/text_ship/{name} is not up to date: run tools/publish.py (or cycle.ps1) and start the game")
        if not (name == "hashed.tsv" or name.lower().startswith(("patterns", "ui_keys"))):
            raise ReleaseError(f"text/{name} would ship the game's text")
        want["text/" + name] = f
    art = REPO / "workspace" / "art"
    for f in sorted(art.rglob("*.png")):
        want["art/" + f.relative_to(art).as_posix()] = f
    sources = art / "badges" / "SOURCES.tsv"      # the icon and colour behind each badge picture
    if sources.exists():
        want["art/badges/SOURCES.tsv"] = sources
    return want


def plugin_files():
    out = {}
    for p in sorted(PLUGIN.rglob("*")):
        if p.is_symlink():
            raise ReleaseError(f"a link in the plugin folder: {p}")
        if p.is_file():
            out[p.relative_to(PLUGIN).as_posix()] = p
    return out


def fingerprint(ship):
    """The same value the plugin writes into compat_report.txt as "files:": a SHA-256 over the name and
    SHA-256 of the DLL, layout.json, every text file, every picture and the font bundle it loads, sorted by name."""
    names = sorted(rel for rel in ship if rel in ("BS_UI_EN.dll", "layout.json", "fonts/" + FONT) or rel.startswith("text/") or (rel.startswith("art/") and rel.endswith(".png")))
    lines = "".join(f"{rel}:{sha256(ship[rel].read_bytes())}\n" for rel in names)
    return sha256(lines.encode("utf-8"))


def check_report(ver, ship):
    """The compat report must come from a start of the game with exactly the shipped files."""
    p = PLUGIN / "compat_report.txt"
    if not p.exists():
        return None, "there is no compat_report.txt: the game has not been started with this build"
    text = p.read_text(encoding="utf-8", errors="replace")
    stamp = datetime.datetime.fromtimestamp(p.stat().st_mtime)
    if f"Beast Saga English {ver} compat report" not in text:
        return stamp, f"compat_report.txt is not from version {ver}"
    off = [l.strip() for l in text.splitlines() if l.startswith("OFF")]
    if off:
        return stamp, "features switched off in the last run: " + "; ".join(off)
    m = re.search(r"(?m)^\s+files: ([0-9a-f]{64})\s*$", text)
    if not m:
        return stamp, "the last run did not write a files line: it was an older build of the plugin"
    if m.group(1) != fingerprint(ship):
        return stamp, "the files changed since the game last started with them"
    return stamp, None


def text_checks():
    """Gate 5. Returns the list of what failed."""
    bad = []
    for tool in ("check_coverage.py", "qa_text.py", "qa_names.py", "qa_terms.py", "qa_choices.py", "qa_script_names.py", "qa_fgui_strings.py"):
        r = subprocess.run([sys.executable, str(REPO / "tools" / tool)], cwd=str(REPO), capture_output=True, text=True, encoding="utf-8", errors="replace")
        if r.returncode != 0:
            tail = (r.stdout or r.stderr).strip().splitlines()[-1:] or [""]
            bad.append(f"tools/{tool} failed: {tail[0]}")
    result = REPO / "staged" / "qa" / "selftest.txt"
    tables = list((REPO / "workspace" / "text").glob("*.tsv"))
    if not result.exists():
        bad.append("no self test result: run tools/make_cases.py, the dev command selftest in the game, then tools/make_cases.py --read")
    else:
        m = re.match(r"none (\d+) partial (\d+)", result.read_text(encoding="utf-8"))
        if not m or m.group(1) != "0" or m.group(2) != "0":
            bad.append("the self test left texts Chinese: python3 tools/make_cases.py --read")
        elif tables and result.stat().st_mtime < max(t.stat().st_mtime for t in tables):
            bad.append("the self test is older than the text tables: run it again in the game")
    return bad


def bepinex_entries():
    p = REPO / "_vendor" / BEPINEX_ZIP
    if not p.exists():
        raise ReleaseError(f"{BEPINEX_ZIP} is missing: download it from {BEPINEX_SOURCE} into {p.parent}")
    data = p.read_bytes()
    if sha256(data) != BEPINEX_SHA256:
        raise ReleaseError(f"{BEPINEX_ZIP} is not the pinned official file (SHA-256 {sha256(data)})")
    out = []
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        for i in z.infolist():
            name = i.filename.replace("\\", "/")
            if name.startswith(PREFIX) or "/../" in "/" + name:
                raise ReleaseError(f"unexpected entry in the BepInEx zip: {name}")
            out.append((name, None if i.is_dir() else z.read(i)))
    return out


def bepinex_notice():
    parts = [NOTICE_HEAD % {"zip": BEPINEX_ZIP, "sha": BEPINEX_SHA256, "url": BEPINEX_SOURCE}]
    for title, name in LICENCES:
        p = REPO / "release" / "licenses" / name
        if not p.exists():
            raise ReleaseError(f"licence text missing: {p}")
        text = p.read_text(encoding="utf-8", errors="replace").replace("\r\n", "\n").strip("\n")
        parts.append("=" * 78 + "\n" + title + "\n\n" + text + "\n")
    return "\n".join(parts).encode("utf-8")


def write_zip(path, entries, stamp):
    """entries: [(name, bytes or None for a folder)], written sorted with one time stamp, then read back."""
    seen = set()
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for name, data in sorted(entries, key=lambda e: e[0]):
            if name in seen:
                raise ReleaseError(f"duplicate zip entry {name}")
            seen.add(name)
            zi = zipfile.ZipInfo(name, date_time=stamp)
            if data is None:
                zi.external_attr = 0o40755 << 16 | 0x10
                z.writestr(zi, b"")
            else:
                zi.compress_type = zipfile.ZIP_DEFLATED
                zi.external_attr = 0o100644 << 16
                z.writestr(zi, data)
    with zipfile.ZipFile(path) as z:
        if z.testzip():
            raise ReleaseError(f"{path}: a corrupt entry")
        want = {n: d for n, d in entries if d is not None}
        got = {i.filename: z.read(i) for i in z.infolist() if not i.is_dir()}
        if set(got) != set(want) or any(sha256(got[n]) != sha256(want[n]) for n in want):
            raise ReleaseError(f"{path} does not read back as written")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--candidate", action="store_true", help="package a build the game has not been started with")
    ap.add_argument("--out", help="output folder")
    args = ap.parse_args(argv)
    try:
        ver = version()
        want, have = sources(), plugin_files()
        problems = []
        for rel, src in want.items():
            if not src.exists():
                problems.append(f"source missing: {src}")
            elif rel not in have:
                problems.append(f"not in the plugin folder: {rel}")
            elif sha256(have[rel].read_bytes()) != sha256(src.read_bytes()):
                problems.append(f"differs from its source: {rel}")
        unknown = [rel for rel in have if rel not in want and not NOT_SHIPPED.match(rel)]
        problems += [f"unknown file in the plugin folder: {rel}" for rel in unknown]
        if problems:
            raise ReleaseError("run tools/publish.py, then start the game once:\n  " + "\n  ".join(problems))
        failed = text_checks()
        if failed:
            raise ReleaseError("the text checks do not pass:\n  " + "\n  ".join(failed))
        ship = {rel: have[rel] for rel in want}
        stamp, why = check_report(ver, ship)
        if why and not args.candidate:
            raise ReleaseError(why + "\n  (start the game with this build, or pass --candidate)")
        tag = ver + ("-candidate" if why else "")
        when = stamp or datetime.datetime(2026, 1, 1)
        zip_time = (when.year, when.month, when.day, when.hour, when.minute, when.second - when.second % 2)
        out = Path(args.out) if args.out else REPO / "release" / "dist" / tag
        out.mkdir(parents=True, exist_ok=True)
        mod = [(PREFIX + rel, p.read_bytes()) for rel, p in ship.items()]
        full = mod + bepinex_entries() + [("BepInEx/THIRD_PARTY_NOTICES-BepInEx.txt", bepinex_notice())]
        names = {}
        for kind, entries in (("mod-only", mod), ("full", full)):
            path = out / f"{SLUG}-{tag}-{kind}.zip"
            write_zip(path, entries, zip_time)
            names[path.name] = entries
        sums = "".join(f"{sha256((out / n).read_bytes())}  {n}\n" for n in sorted(names))
        (out / "SHA256SUMS.txt").write_text(sums, encoding="utf-8", newline="\n")
        listing = [f"{SLUG} {tag}", f"compat report: {stamp:%Y-%m-%d %H:%M:%S}" if stamp else "compat report: none",
                   ("NOT verified in the game: " + why) if why else "verified: the game started with exactly these files", ""]
        for n in sorted(names):
            listing.append(n)
            for name, data in sorted(names[n], key=lambda e: e[0]):
                if data is not None:
                    listing.append(f"  {sha256(data)}  {len(data):>10}  {name}")
            listing.append("")
        (out / "FILES.txt").write_text("\n".join(listing), encoding="utf-8", newline="\n")
        print(sums, end="")
        print(f"packaged {tag} into {out}" + (f"\nCANDIDATE: {why}" if why else ""))
        return 0
    except ReleaseError as e:
        print("refused: " + str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
