# Changelog

## 0.1.0 (not released)

First complete pass, for game version 1.16.

- Text: 101,772 translated texts in five files (names, game data, quests and interface and books, story,
  and the texts the first scan was unsure about), plus hand-fitted menu strings and patterns for texts
  the game puts together while it runs (levels, skill levels, attribute and weapon art tooltips,
  item notices, key hints). The templates the game's code fills in before showing them (battle log,
  level-up and "learned" notices, save names, requirements) become patterns of their own, made from
  their translations by `tools/build_code_patterns.py`. The names the game takes from its code
  (damage types, item kinds, key names, sort orders) are translated by hand.
- Plugin: FairyGUI, Unity UI and TextMeshPro text hooks, story and data text hooks, search box hints,
  a bundled Latin font (Alegreya), layout rules as data, and a compatibility report at every start.
  Story lines whose highlighted names the game colours before it asks for the text (501 lines) are
  found by their shape and keep the game's colours.
- Pictures: 27 pictures with Chinese painted in are drawn again in English by `tools/build_art.py`
  and put in place while the game runs (`src/BS_UI_EN/Art.cs`): the 21 tutorial hint boxes
  (keyboard, PlayStation and Xbox), the hour dial and the large clock (clock times: 12, 2, 4 ... on the
  dial, Midnight, 2 AM ... Noon on the large clock), and the tags on the martial arts page. The game's files are not changed.
- Hours: the twelve old hours read as clock times (owner's choice over animal hours), in the 68
  texts that name one (`tools/fix_hours.py`) and on both clocks: "at 7 AM", "midnight", "high noon",
  "rest until 5 AM". An hour named as a moment is the time it starts, a quest goal gives the two
  hours ("between 7 and 9 AM"), the twelve labels are ranges ("7–9 AM"), and the clocks show the
  middle of each hour, which is where the game's hand points at that time.
- Text sizes: boxes that the game lets shrink their own text now share one size per group of like
  boxes (same container, same designed box), so the tabs of one row and the cells of one list match
  (`src/BS_UI_EN/SizeMatch.cs`). The group takes the size its longest text needs. The 21 hint box
  pictures are drawn in one size as well. Dev command `sizes` lists the groups.
- Layout: 55 rules, 31 of them from a measured fit pass over all 402 interface text boxes, the rest
  from looking at the game. A rule can also name the wording for its box, for a Chinese word that
  needs two English ones (the Equip button and the Equipment tab).

Known gaps:
- 105 story lines (scenes s1316 to s1318) are still Chinese.
- Pictures with Chinese painted in that are not redrawn: the title logo, the trigram names on the
  martial arts page, the Big and Small plates of the gambling game, and whatever the maps carry
  (about 15,000 textures are not reviewed). The opening film's subtitles. The large clock of the
  pass-time screen is redrawn but has not been seen in the game.
- Seven batches (735 lines of game data and recipe names) were translated but have no saved review.
- In the game the check went as far as the first talk in the village, and one battle started from a
  dev command (skill panel, skill bar and tooltip, aiming hint, auto battle, battle log, win and defeat).
  Later scenes, the shop, the blacksmith, lockpicking, and battle screens that need more than one
  fighter or skill (buffs, items in battle, retreat, rewards with loot) have not been looked at.
- Dev commands: with `[Dev] Commands = true` in the config the plugin reads commands from a file
  beside the DLL (see `src/BS_UI_EN/Dev.cs`). Off unless set; it is for checking the mod.
- One-character badges that became words (quest type dot, martial art tags, cost labels) are drawn small.
- A group of like boxes is as small as its longest label needs: the side tabs of the character panel
  are about 16 px, the life skill cells 10 px, the sect and type badges 9 px. Shorter wording for the
  longest label of a group makes the whole group larger.
