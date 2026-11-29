# Where Beast Saga keeps its text

Result of step 1 of the plan, from a static read of the game files on 2026-11-28 (game build as installed that day;
`backups/pre_bepinex_manifest.txt` has the hashes). Nothing here was observed in the running game yet. Re-create
everything with the tools in `tools/` (see `tools/README.md`).

## What the game is built from

| Part | What it is | What it means for the mod |
|---|---|---|
| Engine | Unity 2021.3.1f1, IL2CPP, metadata version 29 | BepInEx 6 (IL2CPP). Hooks are Harmony prefixes and postfixes on interop types |
| UI | **FairyGUI**, 52 packages in `Resources/UIPictures/FGUI/*_fui` | Text boxes are FairyGUI `GTextField`s, not TextMeshPro or uGUI. Layout rules address FairyGUI objects |
| Story | **Pixel Crushers Dialogue System**, 45 databases in `sharedassets0.assets` | Every line has a stable key: database, conversation id, entry id |
| Game data | ScriptableObject "DataSets" (items, skills, kung fu, equipment, books) in `sharedassets0.assets` and the map bundles | Keyed by asset name and field |
| Tables | 29 `ExcelData` tables, .NET BinaryFormatter, in `StreamingAssets/*.bytes` | Keyed by table, row id, field |
| Fonts | `Fonts/jiangxizhuokai` (a Kai brush-style face, 9.9 MB), `Fonts/languageCHT` | One main font. Every FairyGUI text box uses the default font |
| Languages | A language setting exists (`LanguagePanel`, `LanguageType`, `InitLanguage`, `UseLanguage`). Simplified and Traditional Chinese ship. `Resources/languageEN` exists but only 27 of its 664 strings are English | The game already swaps UI strings per language through FairyGUI's string source (`UIPackage.SetStringsSource`), and converts other text with a `ToTraditional` call. Both are candidate hook points |

The `desk/` folder is a separate Mono program and is out of scope.

## How much text there is

`base_ref/game_source.tsv` holds one row per distinct text and kind. Han = Chinese characters, which is the
measure of translation volume.

| Kind | Distinct texts | Han characters | Where from |
|---|---:|---:|---|
| Dialogue lines | 81,377 | 1,594,403 | Dialogue System `Dialogue Text` |
| Player choices | 2,021 | 21,475 | Dialogue System `Menu Text` |
| Quest journal | 3,688 | 62,009 | Dialogue System quests: names, descriptions, entries |
| Descriptions | 3,570 | 70,135 | Items, equipment, kung fu, skills, battle intros |
| Books | 177 | 32,595 | `BookContentDataSet._Contant` |
| Names | 7,195 | 28,556 | Characters, items, skills, places, interactable objects |
| UI strings | 679 | 3,030 | FairyGUI string files and packages, small tables |
| Credits | 431 | 1,711 | `Thanks` tables (backer names: leave as they are) |
| **Shown to the player** | **99,138** | **1,813,914** | |
| Unsure | 4,328 | 27,220 | 1,816 code strings, the rest unclassified asset fields |
| Internal, never translated | 30,295 | 186,791 | Variable names, Lua conditions, designer notes, asset names |

Caveats:
- 18 of the 45 dialogue databases have a `_DLC` twin (for example `wang` and `wang_DLC`). The counts are the union.
  The base set alone is 74,690 lines and 1.43 million Han; 8,560 lines exist only in the DLC set. Between twins,
  4,484 lines share a key but differ in wording. Which set the game loads, and whether some older databases
  (`Mui0428` beside `New_Mui`) are dead, has to be read from the running game.
- "Unsure" is settled by the plugin's log of untranslated text once it exists.
- Art with Chinese baked into the image is not counted. The 15,413 textures are listed in
  `base_ref/scan/textures.jsonl` by name and size, and have not been looked at.

## The screens (FairyGUI)

`base_ref/scan/fgui.jsonl` lists every text box of the 52 UI packages: component, box, font size, auto-size mode,
single line or not, and its design-time text. The design resolution is 1920x1080.

- 402 text boxes. 395 plain text, 7 input.
- Auto-size: 190 Shrink (FairyGUI already shrinks text to fit), 121 Both (the box grows with the text),
  25 Height (grows downward), 65 None (fixed box), 1 Ellipsis.
- Font sizes: most are 20 to 32. 18 boxes are at 12 or 13, below the 18 px floor for English.
- Room for English: of the 181 fixed-width boxes that hold Chinese at design time, the box is a median 1.45 times as
  wide as its Chinese text, and 127 have less than twice the room. English needs about twice (prose) to five times
  (short labels), so most of these need a layout rule.
- Vertical text: 4 boxes stack one glyph per line by line breaks (`SmithPanel` n28 and n29, `Label3`, `Label4`).
  None use rotation. More may be built in code.
- 280 of the 402 boxes have UBB tags enabled (`[color=#ffff33]...[/color]`, `[size=32]`), and FairyGUI templates
  (`{t0=1}`) appear in the strings. Both must pass through translation unchanged.

## Keys

| Source | Key in `game_source.tsv` | Stable across game updates? |
|---|---|---|
| Dialogue | `dlg/<database>/<conversation id>/<entry id>/<field>` | Yes, ids are the Dialogue System's own |
| Quests, actors | `dlg/<database>/<item or actor>/<id>/<field>` | Yes |
| Data sets | `asset/<file>/<path id>/<field>` (the plugin will use asset name and field) | Asset names yes, path ids no |
| Tables | `table/<Table>/<row id>/<field>` | Yes |
| UI strings | `fgui/<package item id>-<element id>` (FairyGUI's own string keys) | Yes |
| Code strings | `code/<literal index>` | No: match these by their Chinese text |

## BepInEx check (2026-11-28)

The game was launched once through Steam (app id 2232880, build 26994564) with
BepInEx 6.0.0-pre.2 (reports itself as 6.0.0-be.697). It loaded: Cpp2IL read
metadata v29, Il2CppInterop wrote 104 interop assemblies to `BepInEx/interop`
(including `FairyGUI.dll` and `Dialogue.dll`; `Assembly-CSharp.dll` is nearly
empty, so the game's own code lives in other assemblies), and the log ends with
"Chainloader initialized". One warning to keep an eye on:
"Class::Init signatures have been exhausted, using a substitute!".
