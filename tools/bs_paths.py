"""Shared paths for the BS_Localization tools.

The repository lives at <game>/BS_Localization. Set BS_GAME to point somewhere else.
"""
import os
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
GAME = Path(os.environ.get("BS_GAME", REPO.parent))
DATA = GAME / "BeastSaga_Data"
STREAMING = DATA / "StreamingAssets"
METADATA = DATA / "il2cpp_data" / "Metadata" / "global-metadata.dat"
BASE_REF = REPO / "base_ref"          # not in git: the game's own text
SCAN = BASE_REF / "scan"              # raw scan output, one JSON object per line
SOURCE_TSV = BASE_REF / "game_source.tsv"


def unity_files():
    """Every Unity serialized file or bundle of the main game, smallest first."""
    out = []
    for p in DATA.iterdir():
        if p.is_file() and (p.suffix == ".assets" or p.name.startswith("level")
                            or p.name == "globalgamemanagers"):
            out.append(p)
    for p in STREAMING.iterdir():
        if p.is_file() and p.suffix not in (".manifest", ".bytes"):
            out.append(p)
    out.sort(key=lambda p: (p.stat().st_size, p.name))
    return out
