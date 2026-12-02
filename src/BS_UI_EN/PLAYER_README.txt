Beast Saga English
==================

An unofficial English text layer for Beast Saga (Steam). It shows the game's menus, story, quests, items and
martial arts in English while the game itself stays untouched: no game file is replaced.

Made for game version 1.16. After a game update the mod checks each of its parts when the game starts and
switches off the parts that no longer fit; a part that keeps failing while you play is switched off as well,
and the rest of the mod goes on. So the worst case is some text back in Chinese, not a broken game. Settings,
English Mod lists any part that is not working, and the version line in the bottom-right corner of the screen
turns red and says how many.

This is a fan work. It is not made or endorsed by the game's developer. You need to own the game.


Install
-------

Full package (the zip whose name ends in -full):
  1. Close the game.
  2. Unzip everything into the game folder, the one that holds BeastSaga.exe.
     In Steam: right-click Beast Saga > Manage > Browse local files.
  3. Start the game. The FIRST start takes a few minutes and needs the internet once: the mod loader
     (BepInEx) downloads Unity support files and prepares itself. A console window may open and the game
     may look frozen. Let it finish. Later starts are normal.

Mod-only package (the zip whose name ends in -mod-only):
  For players who already have BepInEx 6.0.0-pre.2 (Unity IL2CPP, Windows x64) in the game folder.
  Unzip into the game folder; it adds only BepInEx\plugins\BS_UI_EN.

Leave the game's language on Simplified Chinese. The mod keeps it there underneath, because the English is
matched on the Simplified text.


What is not in English
----------------------

  - The brush lettering of the title logo (it has BEAST SAGA under it) and a few signs on the maps that are
    part of a larger painting.

If you meet Chinese text anywhere else, the mod writes it to
BepInEx\plugins\BS_UI_EN\logs\untranslated.tsv. That file, together with compat_report.txt from the same
folder, is the most useful thing to send with a report, with a screenshot that shows the version line in the
bottom-right corner.


Settings
--------

In the game: Settings (title screen, or Esc in a game) has a tab "English Mod".
  Badge icons                  the round badges (sect, kind of art, element) show a picture;
                               off: the first three letters of the name
  Badge names on hover         the full name while the mouse is on a badge
  Film subtitles               English lines under the opening film
  Entrance arrows              a gold arrow over the door of every building or cave you can enter:
                               Off (the default), Inspect Mode (while the highlight key, Alt, is held)
                               or Always On
  Shop filter by kind          a Kind box under the tabs on both sides of a shop: show only one kind
                               of thing (Fist Technique, Tools, Swords, Headwear); off by default
  Shop Buy All button          puts every row the shop lists right now (after tab, Kind and Search)
                               into the trade, as much as your money covers; you still pay with the
                               game's Trade button and its Confirm; off by default
  Travel markers               a gold badge over everyone who can take you to other places (relay
                               station keepers, ferries) and a pin for each on the local map; off by
                               default
  English signs and pictures   map signs, plaques and other pictures in English (acts at the next start)
  Log untranslated text        keeps the untranslated.tsv log

The same and a few more are in BepInEx\config\bs.ui.en.cfg, which appears after the first start.
  Enabled            false turns the whole mod off without removing it
  File (under Font)  the Latin font; empty keeps the game's own font


Remove
------

The mod alone: delete the folder BepInEx\plugins\BS_UI_EN.
The mod loader as well: delete BepInEx, dotnet, .doorstop_version, changelog.txt, doorstop_config.ini and
winhttp.dll from the game folder. Your saves are not touched by either.


Licences
--------

The bundled font and, in the full package, the mod loader are other people's work under their own licences:
see THIRD_PARTY_NOTICES.txt in this folder and BepInEx\THIRD_PARTY_NOTICES-BepInEx.txt.
The game's text, names and world belong to its developer.
