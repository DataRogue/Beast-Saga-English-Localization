# Developing Beast Saga English

An English localization mod for **Beast Saga** (Unity 2021.3.1f1, IL2CPP), built from zero.

This repository is the maintainer's `BS_Localization` folder, which lives inside the game folder:
`<game>/BS_Localization`. The tools assume that place. Set `BS_GAME` if the game is somewhere else.

Changes per version are in `../CHANGELOG.md`. `tools/release.py` packages the mod, `docs/UPDATE.md` is the routine for game patches. Players: see the [README](../README.md).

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
