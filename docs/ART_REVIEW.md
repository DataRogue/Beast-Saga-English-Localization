# Art with Chinese painted in

Text that is part of a picture never passes through the text hooks. This
file lists what has been looked at and what was found.

## Interface art (reviewed 2026-11-28)

All 39 FairyGUI atlas textures in `resources.assets` were exported with
`tools/export_ui_atlases.py` and looked at one by one
(`base_ref/art/sheets/`, not in git).

| Atlas | Painted text | Meaning in play | Proposal |
|---|---|---|---|
| Login, Options, CurtainCall | Title logo 灵兽江湖 (and Traditional 靈獸江湖) | The game's name | DONE 2026-11-30: the brush logo is kept, "BEAST SAGA" is set beneath its first two characters (all five pictures) |
| Main, TImeFastForward | Clock face with the twelve branches 子丑寅卯辰巳午未申酉戌亥 | Time of day | DONE 2026-11-29: redrawn with clock times, the middle of each hour: 12, 2, 4 ... on the dial, Midnight, 2 AM ... Noon on the large clock (the owner chose clock times for the hours) |
| CommonPictures | Tags 武艺 / 武藝, 小周天, 大周天 | Skill category tags | DONE 2026-11-29: Martial Arts, Grand Circulation, Minor Circulation (the run's terms) |
| Gamble | Plates 大 and 小 (four variants) | Bet on big or small | Redraw as "Big" / "Small" |
| KungFu | Trigram names around a figure (乾 坎 ...) | Decoration | DONE 2026-11-30: Qian, Dui, Li, Zhen, Kan, Xun (the tables' names; Gen and Kun are hidden behind the figure in the game's picture too) |
| OpenLock | 平安 engraved on the lock | Decoration | Keep |
| Logo | Studio logo with 嘉兴黑曜石 | Splash screen | Keep |

The other 32 atlases hold frames, icons, backgrounds and controller
glyphs with no Chinese.

## Not text at all

- The opening film's subtitles ("福佑众生" ...) are not in any text asset
  and no hook sees them: they are part of the video. English would need
  either an overlay timed to the film or a re-encoded video.
  Looked at on 2026-11-30 (nothing changed): the film is the VideoClip
  `OpeningMovie` (H.264, 2560x1440, 30 fps, 1576 frames, 52.5 s; the
  Traditional one is `OpeningMovieCHT`, same timings), played by
  `LoginUILogicResident` (`m_video`, `OnEnterMovie`, `OnVideoEnd`) into the
  `Movie` loader of Login/LoginCom. It has 16 lines, white, centred, at 81 %
  of the frame's height, inside the picture; below the picture is a black
  bar 12 % high. Lines, frame times and a proposed English:
  `staged/art_review/film_subtitles.tsv` (not in git).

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

Added 2026-11-30 (drawn and looked at as pictures, not yet seen in the game):

- The title logo (Login `lyx4g26` and `lyx4g27`, CurtainCall `snup2` and `snup3`, Options `x61pe`):
  `build_art.py` `logo()`, constants `LOGO_*`.
- The trigram names (KungFu `10zkmg3t`): `build_art.py` `trigrams()`, table `TRIGRAMS`.
- The story picture `CGxuanshang` (gate of Linzhou): `build_signs.py` `scene()`, table `SCENES`. The
  bounty notices flying through that picture are handwriting and stay.
- `python tools/build_art.py --sheet staged/art_review` writes before/after sheets of the first two.
