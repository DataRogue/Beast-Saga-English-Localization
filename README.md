# Beast Saga English Localization

An English localization mod for **Beast Saga** (Unity 2021.3.1f1, IL2CPP), built from zero.

This repository is the maintainer's `BS_Localization` folder, which lives inside the game folder:
`<game>/BS_Localization`. The tools assume that place. Set `BS_GAME` if the game is somewhere else.

Status: version 0.1.2, a test build (pre-releases v0.1.0 and v0.1.1 on GitHub). The whole game text is translated and runs in the game; `CHANGELOG.md` lists the known gaps. `tools/release.py` packages it, `docs/UPDATE.md` is the routine for game patches.

## What is where

| Path | Holds |
|---|---|
| `docs/` | The plan, the references it works from, and development notes |
| `tools/` | Maintainer tools: text dump, screen inventory, checks |
| `src/` | The BepInEx 6 (IL2CPP) plugin source |
| `workspace/` | The working translation and layout rules: the source of truth for what ships |
| `glossary/` | Conventions, the owner's rulings and the terminology table |

These stay out of the repository (see `.gitignore`):
- `base_ref/`: the game's own Chinese text (`game_source.tsv`) and the screen inventory, dumped from the game files.
- `gamedata/`: raw extracted game data.
- `backups/`: copies of original game files taken before anything is installed.
- `_vendor/`: third-party downloads (BepInEx, Python wheels, fonts before they are licensed into `src/`).
