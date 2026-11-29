# When the game is patched

The mod matches on the game's Chinese text, so most of a patch needs nothing: a text that is unchanged
is still translated, wherever it moved. The work is the texts that are new or reworded, and the hooks.

This routine is written from how the mod is built. It has not been run against a real patch yet.

## 1. See what still works

Start the patched game with the mod installed and read `BepInEx/plugins/BS_UI_EN/compat_report.txt`.
Each feature of the plugin checks the game before it hooks. `OFF` lines name what the patch broke;
fix those in `src/BS_UI_EN` first (`docs/GAME_API.md` says which game methods each hook relies on;
`tools/apidump` dumps the new interop API to compare).

Play a little with `LogSeen = true` in `BepInEx/config/bs.ui.en.cfg`. `logs/untranslated.tsv` then lists
every Chinese text that reached the screen.

## 2. Dump the text again and take the difference

    copy base_ref\game_source.tsv base_ref\game_source_before.tsv
    python tools/scan_assets.py
    python tools/dump_dialogue.py
    python tools/dump_tables.py
    python tools/dump_code_strings.py
    python tools/fgui.py
    python tools/build_source.py
    python tools/translate/diff_source.py base_ref/game_source_before.tsv base_ref/game_source.tsv base_ref/update workspace/text/strings_hand.tsv workspace/text/strings_proof.tsv workspace/text/strings_run_1_names.tsv workspace/text/strings_run_2_data.tsv workspace/text/strings_run_3_quests_ui_books.tsv workspace/text/strings_run_4_story.tsv workspace/text/strings_run_5_unsure.tsv

`base_ref/update/game_source_new.tsv` holds only the new texts, in the same six columns as the full table.

## 3. Translate only what is new

Feed `game_source_new.tsv` to the same pipeline as the full run (`tools/translate/`, see its files'
headers): settle the glossary terms, cut chunks, translate, review every line, referee the disputed
lines, final pass, then `build_strings.py` with a new name, for example

    python tools/translate/build_strings.py workspace/text 6_patch_1_17=base_ref/run/final/final_p117.tsv --keep workspace/text/strings_proof.tsv workspace/text/strings_hand.tsv

New names and terms go into `glossary/` first, so the new lines use the words the old ones use.

## 4. Fit, check, package

    python tools/fit_check.py base_ref/scan/fgui.jsonl workspace/fonts/Alegreya-Regular.ttf base_ref/fit_report.tsv workspace/text/strings_*.tsv --layout workspace/layout.json --seen <game>/BepInEx/plugins/BS_UI_EN/logs/seen.tsv
    python tools/publish.py
    (start the game, look at the changed screens)
    python tools/release.py

`release.py` refuses to package until the game has been started with exactly the files that ship.
Raise `Version` in `src/BS_UI_EN/Plugin.cs` and `BS_UI_EN.csproj`, and add the patch to `CHANGELOG.md`.
