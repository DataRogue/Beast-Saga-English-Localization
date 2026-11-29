# Changelog

## 0.1.0 (not released)

First complete pass, for game version 1.16.

- Text: 101,772 translated texts in five files (names, game data, quests and interface and books, story,
  and the texts the first scan was unsure about), plus hand-fitted menu strings and patterns for texts
  the game puts together while it runs (levels, skill levels, attribute and weapon art tooltips,
  item notices, a key hint).
- Plugin: FairyGUI, Unity UI and TextMeshPro text hooks, story and data text hooks, search box hints,
  a bundled Latin font (Alegreya), layout rules as data, and a compatibility report at every start.
  Story lines whose highlighted names the game colours before it asks for the text (501 lines) are
  found by their shape and keep the game's colours.
- Layout: 46 rules, 31 of them from a measured fit pass over all 402 interface text boxes, the rest
  from looking at the game. A rule can also name the wording for its box, for a Chinese word that
  needs two English ones (the Equip button and the Equipment tab).

Known gaps:
- 105 story lines (scenes s1316 to s1318) are still Chinese.
- Pictures with Chinese painted in (title logo, hour dial, tutorial hint boxes, tags on the martial arts
  page) and the opening film's subtitles.
- Seven batches (735 lines of game data and recipe names) were translated but have no saved review.
- In the game the check went as far as the first talk in the village. Later scenes, the shop, the
  blacksmith, lockpicking and battles have been measured but not looked at.
- One-character badges that became words (quest type dot, martial art tags, cost labels) are drawn small.
