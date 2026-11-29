# Art with Chinese painted in

Text that is part of a picture never passes through the text hooks. This
file lists what has been looked at and what was found.

## Interface art (reviewed 2026-11-28)

All 39 FairyGUI atlas textures in `resources.assets` were exported with
`tools/export_ui_atlases.py` and looked at one by one
(`base_ref/art/sheets/`, not in git).

| Atlas | Painted text | Meaning in play | Proposal |
|---|---|---|---|
| Login, Options, CurtainCall | Title logo 灵兽江湖 (and Traditional 靈獸江湖) | The game's name | Keep the brush logo; add "Beast Saga" as text beneath it |
| Main, TImeFastForward | Clock face with the twelve branches 子丑寅卯辰巳午未申酉戌亥 | Time of day | DONE 2026-11-29: redrawn with clock times, the middle of each hour: 12, 2, 4 ... on the dial, Midnight, 2 AM ... Noon on the large clock (the owner chose clock times for the hours) |
| CommonPictures | Tags 武艺 / 武藝, 小周天, 大周天 | Skill category tags | DONE 2026-11-29: Martial Arts, Grand Circulation, Minor Circulation (the run's terms) |
| Gamble | Plates 大 and 小 (four variants) | Bet on big or small | Redraw as "Big" / "Small" |
| KungFu | Trigram names around a figure (乾 坎 ...) | Decoration | Keep |
| OpenLock | 平安 engraved on the lock | Decoration | Keep |
| Logo | Studio logo with 嘉兴黑曜石 | Splash screen | Keep |

The other 32 atlases hold frames, icons, backgrounds and controller
glyphs with no Chinese.

## Not text at all

- The opening film's subtitles ("福佑众生" ...) are not in any text asset
  and no hook sees them: they are part of the video. English would need
  either an overlay timed to the film or a re-encoded video.

## Not reviewed yet

- The rest of the textures (maps, items, characters, effects; about
  15,000 distinct). Shop signs and plaques on the maps are the likely
  places for painted text.

## Redrawn in English (2026-11-29)

`tools/export_art_sources.py` writes the game's pictures to `base_ref/art`, `tools/build_art.py`
draws the English ones into `workspace/art` (neither folder is in git), and the plugin puts them in
place while the game runs (`src/BS_UI_EN/Art.cs`): a Unity texture by its name, a FairyGUI picture
by package and item id.

- 21 tutorial hint boxes (`Tutorial_*`, 358x162, also `_PS` and `_Xbox`): the box is the game's,
  the text is new, the controller buttons come from the game's own button pictures.
- The hour dial (Main, item n16fe) and the large clock (TImeFastForward, item eum56).
- The tags on the martial arts page (CommonPictures, items bpwa16, bpwa17, bpwa18, pv3wv2a).

Seen in the game: hint boxes of the first room, the hour dial, the three tags. Not seen: the large
clock (the pass-time screen is locked at the start of the story) and the controller variants.
