# Game API notes for the plugin

Read from the interop assemblies with `tools/apidump` on 2026-11-28
(game build 26994564). Nothing here has been confirmed in a running game yet
unless it says so.

## Assemblies that matter

| Assembly | What it is |
| --- | --- |
| `Model.Runtime` | The game's own code (1,252 types, no namespace) |
| `LJGFramework.RunTime` | The studio's framework (`LJG.Framework.*`) |
| `FairyGUI` | UI library |
| `Dialogue` | Pixel Crushers Dialogue System, modified by the studio |
| `ExcelData` | Row classes for the `StreamingAssets/*.bytes` tables |
| `Assembly-CSharp` | Nearly empty (9 types) |

## The game's own language plumbing

The language setting has two values, `LanguageType` 1 and 2 (Simplified and
Traditional). Traditional text is produced at run time from the Simplified
source by a Windows `LCMapString` conversion, not from separate data.

| Member | Role | Our use |
| --- | --- | --- |
| `ParaManager.UseLanguage`, `InitLanguage()`, `LoadLanguageSetting()`, `SaveLanguageSetting()` | Holds and applies the setting | Force Simplified so source text matches |
| `FGUIHelp.ChangeLanguage(string fileContent)` | Feeds a strings XML (`languageCH`/`languageCHT`) to `UIPackage.SetStringsSource` | Rewrite the XML to English by UI key |
| `SolGameHelp.AutoLanguage(string txt)` | Per-language step for data text (calls `CommonHelp.ToTraditional`) | Translate by source text |
| `DialogueSystemController.StringLanguage(string txt)`, `StringLanguageOriginal`, `ToTraditional`, `ToSimplified`, static `UseLanguage` | The studio's addition to the Dialogue System: per-language step for story text | Translate by source text |
| `OptionsUILogicResident.OnClickChangeLanguage()`, `OptionsLanguage` | The options screen's language panel | Later: add "English" to the list |
| `DialogueDLC.CheckDLC()`, `normalExtraDatabases`, `dlcExtraDatabases` | Picks the base or `_DLC` story databases | Tells us which set a player has |

Text the code builds itself and that will need its own patches:
`SolGameHelp.NumberToString(int)`, `GetTimeHourName(int)`,
`TimeToOldTimeChin(int)`, `GetKungFuAdditionTxt`, `SubSkillDescription`.

## FairyGUI

- `GTextField.text` setter is the last stop before text is drawn; `SetVar`
  fills `{name=value}` templates. `GTextField.autoSize`, `textFormat`,
  `singleLine`, `width`/`height` are what layout rules will set.
- Fonts: `FontManager.RegisterFont(BaseFont, alias)`,
  `new DynamicFont(name, UnityEngine.Font)`, `UIConfig.defaultFont`.
  `UnityEngine.Font` still has `Font(string)` and
  `Internal_CreateFontFromPath`, so a bundled `.ttf` may load from disk.
- `GObject.packageItem.owner.name` / `.name` plus `GObject.name` up the
  `parent` chain give a stable path for layout rules.

## Dialogue System

Stock localisation is present (`Localization.language`,
`DialogueEntry.currentLocalizedDialogueText`, `Field.LookupLocalizedValue`,
`TextTable`), but the databases carry no language fields, so the plugin
translates at `StringLanguage` instead of adding 220,000 fields at load.
