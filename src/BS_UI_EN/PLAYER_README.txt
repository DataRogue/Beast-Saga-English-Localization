Beast Saga English
==================

An unofficial English text layer for Beast Saga (Steam). It shows the game's menus, story, quests, items and
martial arts in English while the game itself stays untouched: no game file is replaced.

Made for game version 1.16. After a game update the mod checks each of its parts when the game starts and
switches off the parts that no longer fit, so the worst case is some text back in Chinese, not a broken game.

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


What is not in English yet
--------------------------

  - A few pictures with Chinese painted in: the title logo, the trigram names on the martial arts page,
    signs on the maps. The hour dial, the tutorial hint boxes and the tags on the martial arts page are
    drawn in English.
  - The subtitles of the opening film (they are part of the video).
  - A small number of story lines.

If you meet Chinese text anywhere else, the mod writes it to
BepInEx\plugins\BS_UI_EN\logs\untranslated.tsv. That file, together with compat_report.txt from the same
folder, is the most useful thing to send with a report.


Settings
--------

BepInEx\config\bs.ui.en.cfg appears after the first start.
  Enabled            false turns the whole mod off without removing it
  File (under Font)  the Latin font; empty keeps the game's own font
  LogUntranslated    false stops the untranslated.tsv log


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
