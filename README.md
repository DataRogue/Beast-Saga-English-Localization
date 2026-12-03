# Beast Saga English

An unofficial, fan-made English translation for **[Beast Saga](https://store.steampowered.com/app/2232880/)** (灵兽江湖) on Steam.

The whole game is in English: menus, story, quests, items, martial arts, help pages, map signs and the
pictures with Chinese written in them. No game file is replaced; the mod sits beside the game and can be
removed at any time.

> **Status: test builds.** Every line of the game is translated and runs in the game, but it
> is still early. Expect the odd rough line and please [report it](#reporting-a-problem).

![The title screen in English](docs/images/title.jpg)

![Martial art panels in English, with sect, kind and element badges](docs/images/badges.jpg)

## Contents

- [What it does](#what-it-does)
- [Install](#install)
- [Update](#update)
- [Settings](#settings)
- [Reporting a problem](#reporting-a-problem)
- [Remove](#remove)
- [Credits and licences](#credits-and-licences)

## What it does

- **All the text in English.** Around 100,000 lines of story, quests, books, items and menus. Names follow one
  glossary across the whole game, so a person, place or martial art is called the same everywhere.
- **Pictures in English.** Map signs, door plaques, tutorial hint boxes, the clock and the logo are redrawn
  with English lettering. The opening film has English subtitles.
- **Layouts made for English.** Panels, tooltips and lists are rearranged so longer English text fits
  without being cut off or shrunk.
- **Badges you can read at a glance.** The sect, kind of art and element of a martial art show as coloured
  icons, with the full name when you hover over them.
- **Optional quality-of-life features**, all off until you turn them on (see [Settings](#settings)).
- **Safe after game updates.** When the game is patched, any part of the mod that no longer fits switches
  itself off and the rest keeps working. The worst case is some text back in Chinese, not a broken game.

<p align="center">
  <img src="docs/images/shop.jpg" width="49%" alt="A shop in English">
  <img src="docs/images/travel_markers.jpg" width="49%" alt="The quest tracker and a travel marker over a relay station">
</p>

## Install

You need Beast Saga on Steam (Windows). Download the latest release from the
**[Releases page](../../releases)**. Each release has two zips:

| Zip | For |
|---|---|
| `Beast-Saga-English-<version>-full.zip` | **First install.** Brings the mod loader (BepInEx) along. |
| `Beast-Saga-English-<version>-mod-only.zip` | Updating, or if you already have BepInEx 6 (IL2CPP) installed. |

1. Close the game.
2. Open the game folder: in Steam, right-click **Beast Saga** > **Manage** > **Browse local files**.
   It is the folder that holds `BeastSaga.exe`.
3. Unzip **everything** from the full zip into that folder.
4. Start the game. **The first start takes a few minutes** and needs an internet connection once: the mod
   loader prepares itself and may open a console window. The game can look frozen during this. Let it
   finish; later starts are quick.

Leave the game's own language setting on **Simplified Chinese**. The mod reads the Chinese text and shows the
English in its place, so it needs the game to stay on Simplified Chinese underneath.

When it works, the title screen is in English and the bottom-right corner of the screen shows a small line
such as `Beast Saga English 0.1.12`:

![The version line in the bottom-right corner](docs/images/version_line.jpg)

## Update

1. Close the game.
2. Unzip the new **mod-only** zip into the game folder and let it replace the files.

Your settings and saves are kept.

## Settings

In the game, open **Settings** (on the title screen, or Esc during play) and choose the **English Mod** tab.
Every change is saved at once.

![The English Mod tab in Settings](docs/images/settings.jpg)

### Translation

| Option | What it does | Default |
|---|---|---|
| Badge icons | Sect, kind of art and element badges show a coloured icon. Off: the first three letters of the name. | On |
| Badge names on hover | Shows the full name while the mouse is on a badge. | On |
| Film subtitles | English lines under the opening film. | On |
| English signs and pictures | Map signs, plaques and the logo in English. Takes effect at the next start. | On |
| Log untranslated text | Lists any Chinese text that still shows in a file, to help with reports. | On |

### Quality of Life

All of these are off until you turn them on.

| Option | What it does |
|---|---|
| Entrance arrows | A gold arrow over every door you can enter. **Inspect Mode**: only while the highlight key (Alt) is held. **Always On**: all the time. |
| Travel markers | A marker over everyone who can take you to another city (relay stations, ferries), also shown on the local map. |
| Shop filter by kind | A Kind box in shops, to show only one kind of thing (a fist technique, tools, swords, headwear...). |
| Shop Buy All button | Puts everything the shop lists right now into the trade, as far as your money goes. You still confirm with the game's Trade button. |
| Crushing Victory button | A fist button under the clock that turns the game's own Crushing Victory option (Settings, Difficulty) on and off. |
| Life skill level-up notice | A notice when Fishing, Cooking, Lockpicking and the other life skills go up a level. |

![Entrance arrows, off and on](docs/images/entrance_arrows.jpg)

A few more settings are in `BepInEx\config\bs.ui.en.cfg`, which appears after the first start.
`Enabled = false` turns the whole mod off without removing it.

## Reporting a problem

Found Chinese text, a line that reads wrong, text that does not fit, or something that broke?
**[Open an issue](../../issues/new)** and include:

1. **A screenshot** that shows the problem **and the version line in the bottom-right corner** of the screen
   (for example `Beast Saga English 0.1.12`). That tells us which build you are on.
2. Where you were and what you did just before.
3. If you can, these files from the game folder:
   - `BepInEx\plugins\BS_UI_EN\logs\untranslated.tsv`: every Chinese text the mod saw on screen
   - `BepInEx\plugins\BS_UI_EN\compat_report.txt`: which parts of the mod are working
   - `BepInEx\LogOutput.log`: the mod loader's log, for crashes

   If GitHub refuses a file type, put the files in a zip first.

If the version line in the corner turns **red**, a part of the mod has switched itself off (usually after a
game update). **Settings > English Mod** names which part. Please report it with the files above.

## Remove

- **Just the mod:** delete the folder `BepInEx\plugins\BS_UI_EN` in the game folder.
- **The mod loader as well:** also delete `BepInEx`, `dotnet`, `.doorstop_version`, `changelog.txt`,
  `doorstop_config.ini` and `winhttp.dll` from the game folder.

Your saves are not touched either way. If anything seems off afterwards, use **Verify integrity of game
files** in Steam.

## Credits and licences

- **Translation and mod:** [DataRogue](https://github.com/DataRogue). The translation was made with the help
  of AI language models, with every line reviewed against a shared glossary and checked in the game.
- **Beast Saga** and all of its text, names, characters, art and world belong to its developer. This is a
  fan work and is not made or endorsed by them. You need to own the game to use it.
- **Font:** [Alegreya](https://github.com/huertatipografica/Alegreya) by The Alegreya Project Authors,
  SIL Open Font License 1.1.
- **Badge and button icons:** [Game-icons.net](https://game-icons.net) by Lorc, Delapouite and Sbed,
  [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Recoloured and set on round badges.
- **Mod loader:** [BepInEx](https://github.com/BepInEx/BepInEx) 6 with HarmonyX, Il2CppInterop and their
  components, each under its own licence (included in the full package as
  `BepInEx\THIRD_PARTY_NOTICES-BepInEx.txt`, and in [`release/licenses`](release/licenses)).

The full third-party notices ship with the mod in `BepInEx\plugins\BS_UI_EN\THIRD_PARTY_NOTICES.txt`.
The mod's own code and tools are under the [MIT licence](LICENSE). The licence does not cover the game's
content or the English translation of it; see [LICENSE](LICENSE) for the exact scope.

For developers: how the mod is built, the tools and the update routine are in
[docs/DEVELOPING.md](docs/DEVELOPING.md). Changes per version are in [CHANGELOG.md](CHANGELOG.md).
