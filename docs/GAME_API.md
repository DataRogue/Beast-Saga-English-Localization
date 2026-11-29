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
  `Font(string)` and `Internal_CreateFontFromPath` exist but give a font
  that is not dynamic and has no glyphs (checked in the game), so the
  Latin font ships as an asset bundle: see "Fonts" below.
- `GObject.packageItem.owner.name` / `.name` plus `GObject.name` up the
  `parent` chain give a stable path for layout rules.

## Dialogue System

Stock localisation is present (`Localization.language`,
`DialogueEntry.currentLocalizedDialogueText`, `Field.LookupLocalizedValue`,
`TextTable`), but the databases carry no language fields, so the plugin
translates at `StringLanguage` instead of adding 220,000 fields at load.

## What the running game showed (step 2, 2026-11-28)

Checked by playing from the title screen to the first dialogue with the
plugin's logs on.

- Three text systems draw text, and each has its own last-stop hook:
  FairyGUI `GTextField.text` (menus, HUD, settings), Unity UI
  `UnityEngine.UI.Text.text` (the dialogue box, name labels over
  characters, enemy level tags), and TextMeshPro `TMP_Text.text` (hooked,
  nothing seen yet).
- The dialogue box is `LJGFramework/Dialogue Manager/Canvas/WRPG Template
  Standard Dialogue UI/Dialogue Panel/Main Panel/Scroll Rect/Scroll
  Content/ItemTemp(Clone)`, one Unity UI Text per line.
  `StringLanguage` receives the whole line already built as
  `<size=18>SPEAKER: </size> \nLINE`, so a pattern splits it and looks up
  speaker and line separately. The game's own typewriter then sets the
  text once per letter with the rest inside `<color=#00000000>`; it
  understands the rich-text tags, and English wraps on spaces.
- `StringLanguage` also carries a few interface strings
  ("左Ctrl快速对话", "自动对话").
- Name labels (`.../UIPanelName/Text_Name`, `.../Battle/Text_BattleName`)
  are set as NAME plus a run of line breaks plus `<size=1>.</size>`,
  a positioning trick. A pattern keeps the padding and translates the name.
  The names reach `SolGameHelp.AutoLanguage` first.
- The title menu text differs from the shipped language XML
  ("新游戏", not "进入新游戏"), so UI text is matched on source text at
  `GTextField.text`; no "UI strings file" call was seen before the title
  screen.
- The new-game screen offers "原版 / 重制版" (original / remastered),
  which is where the base or `_DLC` story databases are chosen.
- Not seen by any hook yet: the subtitles of the opening film
  ("福佑众生" ...). They are either part of the video or set another way.
- Baked art: the title logo and the twelve-branch clock face.

## Fonts

`tools/build_font_bundle.py <font.ttf>` writes
`workspace/fonts/bundles/<name>.bundle`. It takes the game's own
`StreamingAssets/uipanelname` bundle (which holds a dynamic font) as the
template, keeps only the Font, its texture and material, and swaps in the
`.ttf` bytes, names and metrics. The plugin loads it with
`AssetBundle.LoadFromFile`, wraps it in a FairyGUI `DynamicFont`, and
registers it as `BS_Latin`. A text box gets that font while its text has
no Chinese characters and its own font back when it does; Unity UI texts
get the raw `Font` the same way.
