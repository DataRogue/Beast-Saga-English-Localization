# Changelog

## 0.1.14 (test build, 2026-12-06)

Issues 48 and 49.

- The map page came up with only the map, no frame, buttons or Quest Guide, after going back to a map seen before with Travel markers on (issue 48). When the game unloads a map it also destroys the materials FairyGUI made for the mod's own pictures. The mod made a picture again only when its texture was gone, so a travel pin kept dead materials, FairyGUI failed on it in its drawing pass (NullReferenceException in ApplyClippingProperties) and drew nothing of the page after it. Kind: a mod picture whose materials the game destroyed. Fixed at the source: every picture of the mod (English art, badge icons, the Crushing Victory button, travel pins) counts as broken when its texture, shader or one of its materials is gone, and is made again; the pins also before the map page is drawn. Dev commands `pics` (broken pictures on screen) and `stacks` (full stack traces in Player.log).
- The kind tags of the bag (Supplies: All, Food, Medicine, Hidden Weapon) lay over each other (issue 49). The fix for issue 46 gave every tag one width, right for the storehouse and shop columns, but the bag sets its tags side by side in a row, spaced by the width the game gives each and 14 px under the one before. The bag's row now has its own rule: each tag as wide as its word at 16 px, 4 px apart (new layout field `listColumnGap`). Swept: the other places these tags appear are columns (storehouse, shops), covered by the issue 46 rule.

## 0.1.13 (test build, 2026-12-03)

Issues 46 and 47.

- A whole side quest was still in Chinese (issue 47): "Have You Seen My Little Figurine?" (Miemiemie's quest in Hexing City), its name in the tracker and the big banner, its 16 steps and its two endings. The tool that reads the game's quests (`tools/dump_dialogue.py`) skipped any record with a field name over 128 bytes, and in this quest a writer had pasted a whole sentence into a field's name, so the quest never reached the translation. The limit is 4096 now. Kind: a reader that drops a record whole on one odd field. Swept: all 45 dialogue databases read again; this quest (in the base game and the DLC copy) was the only record that came back, 19 texts, translated by hand in `strings_hand.tsv`.
- The small kind tags under a tab of the storehouse and the shops (Items: Tools, Books, Spirit Bead, Letter, Hidden Weapon ...) were cut at both ends (issue 46). The game made each tag as wide as its word and centred it in a list 123 px wide. All tags are now the list's width with one size of text, 16 px, at which the longest kind (Shanhai Record) fits. Swept the other components the game sizes to their word: the sort lists are already arranged; one more such tag (`Tag2BtnNoSound`) was never seen on a screen.

## 0.1.12 (test build, 2026-12-03)

Issue 45.

- The Crushing Victory button stays beside the game's round button under the clock (issue 45). The mod placed it once, when the main screen was built; the game lays that screen out again afterwards (here when a save loads), and its round button moved down while the fist stayed above, on the last icon of the top row. The fist now follows the game's button every frame (dev `crush` says how often it moved). Kind: a button the mod adds, placed once beside a game button that the game moves later. Swept every place the mod adds something to a game screen (badges, travel pins, entrance arrows, the corner line, the shop's Kind boxes and Buy All, the arranged rows, the mod menu): one more of this kind, the shop's Buy All, which took the Haggle button's place when the shop had none and stayed there if the game showed Haggle later. It now moves aside the same way. The rest are placed again each time already.

## 0.1.11 (test build, 2026-12-03)

The packages carry none of the game's text, and a page for players.

- The text tables ship keyed on hashes (`tools/hash_text.py`). Until now the text files of a package were "Chinese source TAB English": about 100,000 lines, the whole script of the game. The plugin only has to find a text, not read it, so the shipped `text/hashed.tsv` keys every row on a 64-bit FNV-1a hash of the Chinese instead, and the tables the plugin works out from the Chinese at start (fragments with spaces around them, lines with [emN] marks, rows with number slots) are worked out by the tool and shipped the same way. `TextStore` keys every table on the hash, so plain and hashed files give the same tables. Left in: the patterns (regexes of the game's own formats, 165 lines) and 47 English rows that carry the game's variable names (`[var=...]`, `{t0=...}`). `publish.py` and `cycle.ps1` install the hashed tables (`--plain` / `-Plain` for the Chinese ones); `release.py` makes them again and refuses a stale or a Chinese text file. Checked: 132,040 texts (every row, its marked and spaced forms, numbers filled in, glued pairs and the self test cases) give the same English as 0.1.10, byte for byte; a hash shared by two texts stops the tool.
- README.md is written for players (what the mod does, install, update, the options, how to report a problem, credits); the maintainer notes moved to `docs/DEVELOPING.md`. A problem report form for GitHub issues, and a LICENSE proposal.
- Dev command `selftest full` writes every text with its English, to compare two builds line by line.

## 0.1.10 (test build, 2026-12-02)

Issue 43, every part of the mod failing on its own, and the version in the corner of the screen.

- A folded slot row (issue 43). A click on a row of the martial arts page (Martial Arts, Grand Circulation, Minor Circulation) folds it: the game hides the list of arts and shows only its count. The English layout made every row as high as its slots and did not know that state, so a folded row stood tall and empty with a large "5/5" in it, which read as if the equipped arts were gone. A folded row is one line high now and says "Folded: click to show" (a click opens it again); the rows under it move up. The count beside the plaque stays. Kind: an arranged panel that ignores a state the game can switch it to. Swept: the other four arrangements (filter lists, attack list, companion page, element rows) and the detail panels; none of them has such a state. The battle buff list can fold too, but the mod does not arrange it.
- Every feature fails on its own (`Compat.cs`). Each part of the mod (the text doors, the layout rules and each arrangement, size groups, word wrap, detail panels, the English pictures, film subtitles, badges, the mod menu and each quality-of-life option, 36 in all) has its own record. A part whose game code is missing at start stays off, as before; new: a part whose hooks or per-frame steps keep failing while the game runs (5 errors within two minutes) is switched off by itself, logs why in `BepInEx/LogOutput.log` and in `compat_report.txt`, and the rest of the mod goes on. The English Mod page marks the row of such a part in red and its last line lists every part that does not work (or says that all work). Dev commands `health` and `break <part>`.
- A small line in the bottom-right corner of every screen: "Beast Saga English 0.1.10", so a screenshot in a bug report says which version it came from. When a part of the mod is switched off it turns red and says how many (`Corner.cs`).

## 0.1.9 (test build, 2026-12-01)

Two more quality-of-life options, both Off by default (Settings, English Mod), and a clock that counts 24 hours.

- Life skill level-up notice (`[Menu] LifeSkillLevelNotice`, Off by default; `LifeLevel.cs`). The game notes life skill experience ("Cooking EXP +40", bottom left) but says nothing when Fishing, Cooking, Lockpicking and the others go up a level. With the option on, a line follows in the same place and wording the game uses for martial arts: "Cooking rose to level 3". Every gain goes through `PlayerDataManager.AddLifeExp`; a prefix and postfix compare the level before and after (several levels at once give one line with the new level). Dev command `lifelv` (`lifelv test [lv]`, `lifelv style 0|1|2`).
- Crushing Victory button (`[Menu] CrushingVictoryButton`, Off by default; `Crush.cs`). A round fist button in the main screen, left of the round button under the clock, turns the game's own Crushing Victory option (Settings, Difficulty) on and off: red fist = on, grey = off, a box on hover says which. It sets `ParaManager.BattleLvWin` and saves it with `SaveOptionDiffBattleLvWin`, as the Settings page does, so both always agree and the choice is kept. Pictures `art/hud/crush_on.png`, `crush_off.png`, made by `tools/build_hud_icons.js` around Lorc's punch-blast (Game-icons.net, CC BY 3.0). Dev command `crush` (`crush click` toggles).
- The clock in the main screen counts 24 hours: 0 on top (midnight), then 2, 4 ... 22, with 12 below (noon). With 12, 2, 4 ... every number stood on the dial twice, once for the morning and once for the evening, and nothing said which. The large clock of the pass-time screen and the text keep "Midnight", "2 AM", "2 PM" (`tools/build_art.py`, HOURS_SHORT).

## 0.1.8 (test build, 2026-12-01)

Issues 41 and 42, each fixed as a kind.

- A line or choice that starts with a small letter (issue 41). The game cuts one sentence into several lines
  or hands its end to a choice; the English followed the sentence and started the next line small. 84 lines
  and choices, all in the story table. Every text shown on its own starts with a capital now, as after an
  ellipsis. `tools/qa_text.py` has rule 5 "line starts" for it (it reads which texts are whole dialogue lines
  or choices from the game's conversations, skips a leading stage direction, and `--apply-starts` writes the
  capitals); the rule is part of the release gate.
- Martial arts with element lines (issue 42; `Shanhai.cs`). An art such as Seal Breaker lists its effects in
  two more lists than other arts: plain rows and rows with an element icon. No layout rule knew their three
  row kinds, the lists have fixed places drawn for Chinese, and the code that grows a detail panel left such
  panels alone. In a fight the small panel over the art bar showed two lists on top of each other in two
  text sizes, and cut. Four places share the rows and all are arranged now: the small panel of a fight (one
  text size, every row, as high as its content, lower edge where the game put it), the large panel of an art
  (pinned and beside the mouse), a Shanhai Record in the item panel, and the list a fight shows to choose a
  Seal Breaker from (a virtual list: the heights it noted for its rows are set right, so the rows stand
  evenly). A text box that gets another width has its line ends looked for again (`Rewrap.Again`).
- The art panel beside the mouse on the martial arts page is drawn in front of the row of equipped arts when
  it grew (the last lines of a long description lay behind the row).
- A pinned panel whose description does not fit even from edge to edge of the screen stays below the icons
  at the top (they covered the two badges of its head); the description scrolls with the wheel as before.
- `tools/dev/cycle.ps1` does not close a running game any more: it stops with "NOT BUILT: the game is
  running" unless `-Kill` is given. A build had closed a game that was being played.
- Dev command `shanhai` (how often element rows and small panels were arranged, the last change).
- Not seen in the game: an art with more element rows than the choose list shows at once (it scrolls), the
  detail panels DetailChong, DetailChongPot and DetailSuit, which the growing code does not
  know.

## 0.1.7 (test build, 2026-12-02)

- The English Mod settings page has two sections, each with a gold title: **Translation** (badge icons, badge names on hover, film subtitles, English signs and pictures, log untranslated text) and **Quality of Life** (entrance arrows, travel markers, shop filter by kind, shop Buy All button). Rows are a little closer (54 px) and the page starts higher (y 262) so both fit above Back. Options and config keys are unchanged (`Menu.cs`, `Row_.Heading`).

## 0.1.6 (test build, 2026-12-01)

The quality-of-life options and the fix for the spikes after a map change. The options were built on branches
of their own and were not part of 0.1.5, so the English Mod tab of the settings did not show them. All are Off
by default and switch on and off while the game runs (Settings, English Mod).

- Entrance arrows (`[Menu] EntranceArrowMode` = Off, Inspect or Always; `Doors.cs`). A gold arrow hangs over
  the door of every place the player can enter. The game marks each way in with a pair of triggers; the arrow
  belongs to the outside one, bobs, fades near the player and is hidden while the player is inside a room.
  Inspect Mode shows the arrows only while the game's own highlight key is held (Alt by default; it follows
  the key the player has set).
- Shop filter by kind (`[Menu] ShopKindFilter`). A "Kind" box under the tabs on each side of a shop. The
  game's own tabs are wide groups (Manuals, Items, Equipment, Materials); the box lists the kinds under the
  chosen tab with how many of each, and a click shows only that kind. Kinds: the kind of martial art for
  manuals (the game's own names: Fist Technique, Qinggong, Ultimate Art...), slot for clothes (Headwear,
  Clothing, Trousers, Accessories), the art a weapon serves (Sabers, Swords, Staves, Footwear...), the craft
  of a blueprint or recipe, the life skill of a material, Tools / Medicine / Food / Hidden Weapons / Books
  for items. It works after the game's tab and Search; a new shop or a finished trade starts at All, like
  the game's tabs. The tab list ends above the box, so a long list of tabs scrolls instead of running under it.
- Shop Buy All button (`[Menu] ShopBuyAll`). Beside the shop's side, under its list. It puts every row the
  shop lists right now (after tab, Kind and Search) into the trade with its whole stock, as each row's own
  "All" button would. It pays nothing: the trade shows the total and the game's Trade button and Confirm
  pay. Rows the money cannot cover (after what the trade already costs) are left out, and a line beside the
  button says how many ("Not enough money for 2 items"); a second press adds nothing more.
- Dev commands `shop` (both sides, kinds, the trade's balance), `kinds` (the game's names of the kinds of
  martial art and recipe groups), `buyall`. `tools/dev/idle.ps1` prints how long the PC has been idle and what
  is in front, to check before driving the game.
- Travel markers (`[Menu] TravelMarkers`; `Relay.cs`). A gold badge over everyone who can take the player to
  three or more other places (relay station keepers, the relay ladies of the cities, ferries, the sect guides
  of the late story) and a pin for each on the local map. The game has no flag for them: the rule reads the
  person's conversation for answers that lead to a trip.
- Spikes after a map change (`Art.cs`, `Pictures.cs`, `Perf.cs`). After every change of map the mod made all
  its English pictures again and looked through every texture in one frame: frames of 20 to 58 ms, several
  times. Pictures are made again only when they are broken, the materials of old ones are freed, and the look
  through the textures is spread over frames at about 2 ms each: 2 to 9 ms for about a second after a change.
  `[Logs] LogPerf` (Off) writes the mod's time per frame to `logs\perf.tsv`. Whether this was the camera
  stutter in cut scenes that was reported is not proven.
- Dev tools: `tools/dev/dev.ps1` sends a dev command and waits for its answer, `drive.ps1` can hold a key
  (`hold ALT 1500`), dev commands `doors`, `relay`, `relaymap`, `perf`.

## 0.1.5 (test build, 2026-12-01)

Issues 29 to 40, and the kind of problem behind each.

- A text of the game filed as a debug message (issue 29: the banner on reaching a new place stayed Chinese,
  "发现" and the place). `tools/build_code_patterns.py` leaves out the templates of the game's code that are
  messages for its developers; one of its marks also fit the banner's template. The mark is gone, the banner
  reads "Discovered Guanglin Relay Station". The other 83 templates left out were read again: none is shown to
  the player.
- Pictures the sweeps never looked at (issue 30: the hanging banner of the relay stations). The sweeps for
  painted Chinese took boards (1.6 to 7 times as wide as high) and the names of signs already known. A second
  picture of a known sign and every cloth, curtain or banner about as wide as high was never seen. All 2,172
  map pictures left were exported and looked through (`staged/review/sweep35.py`): 44 more are in English, in
  `tools/build_signs.py`: the relay banner, the framed pawn sign, shop cloths (Cloth, Shop, Pills, Sweet, Lamb,
  Herbs, Weave), 21 door curtains with one character each (they hang side by side, so each has a word that
  reads with its neighbours: Iron Craft Shop, Sundry Goods Shop, Mix Herbs Room), the pairs of cloths with one
  large character across both, the boards New and Sale, the yamen's disc, the gambling pennant, the three
  court stones, two carpets and two market canopies. 30 small pictures stay as they are, because no English
  word reaches a readable size on them (capitals under 6 px on the map screen): the gambling flags, roof
  ornaments, the stones of the five elements, office screens and blinds, labels on jars, two ink rings.
- A list the game builds with only a space after each item (issue 31: "Required: Serpent Belly Crawl Physique
  25"). In Chinese the items stand apart by themselves; English names are several words. `TextStore.TryList`:
  a text of names and numbers with a space or two after every item is a list, and its items come out with
  ", " between them: "Perception 18, Fist Technique 10". The same for a companion's sects and usable weapons.
- A page of the game the English layout was never tried on (issue 32). For a companion the game writes the
  sects and the usable weapons into the Life panel of the attributes page, where the player has two round
  buttons; the two-column layout of the Life skills, made on the player's page, lay under that text, and the
  text shrank to fit. On a companion's page the sects stand above the Life skills, the weapons under the kinds
  of art in the panel beside it, both 16 px fixed; measured with the longest lists the game has (seven sects,
  nine weapons). `Arrange.cs`, arrangement "companion".
- One place with two English names (issue 33). The game calls the building a money house (钱庄) on the map
  and in its place name and paints a pawn sign on it; the English had "Private Bank" on the map and "Pawnshop"
  on the plaque. By the owner's word it is the Pawnshop: the map tag of Linzhou, the place name, and Xining's
  (Xining Pawnshop, its building carries the pawn signs too). A bank in a sentence stays a private bank. Map
  tags, place names and sign words of every town were laid side by side: no other pair differs in kind.
- A name and its number on one line (issue 34: the attack power behind "Crimson Refined Divine Palm" was cut).
  An equipped art's row is 324 px for its picture, name and attack power; 89 of the 334 art names leave no
  room for a number of three digits. A name that does not fit takes a second line with the number behind its
  last word, the row grows, and the five values under the list follow it. `Arrange.cs`, arrangement
  "attack-list"; seen in the game with three of the longest names at once.
- A text a script command hands to the screen (issue 35: a girl's line and her name stayed Chinese). The
  speaker's name came from `ChangeActorName("…", "香儿")` in a dialogue entry's script, which no table held, and
  the talk box writes name and line as one text, so the unknown name cost the whole line. The scripts of all
  entries were read for commands that show their argument: 10 names (4 had no English) and 14 names of story
  saves (11 had none). They have rows now (Xiang'er, Uncle Fu, Gecko Shuda, 'A'Liu'), `tools/qa_script_names.py`
  finds the next one and is part of the release gate, and `TextStore.TrySpoken` gives a line its English even
  when the name before the colon is unknown.
- A line the game glues from words with their own spaces (issue 36: a battle log line stayed Chinese). The rows
  of such words carry the spaces (" 施展了 ", " 对 "), the cutter of glued texts threw the spaces away and found
  no row. 207 rows have a space at an edge. `TextStore` knows them by their bare form as well (`ByCore`), the
  battle log has patterns of its own in `patterns_game.tsv` (13, with any number of result clauses behind), and
  13 fragments were reworded so that the line reads as a sentence: "Poisoner unleashed Jianghu Demonic Sound on
  Poisoner, restoring 454 Health".
- A text moved onto a control that was hidden when the layout was tried (issue 37: the plus buttons of the
  attribute points lay over the values). The value box was moved to the right end of its row with no points to
  spend, where the plus button is hidden. The value ends left of the button now (`layout.json`,
  `<StateBag/Point> > Txt`). The dev command `overflow` has a new kind UNDER: a text that overlaps a button or
  a control hidden at the moment. Character pages, bag and shop were looked through with it: no other case
  (the effect lines of a detail panel are listed by design, the game switches them between two forms).
- Texts inside the FairyGUI packages (issue 38: "价格" in the bag's sort list). The game's language file does not
  hold them all, and the inventory took only texts of text boxes. `tools/qa_fgui_strings.py` reads the whole
  string table of all 52 packages: 671 texts with Chinese, 10 had no English (Price, the question before a map
  marker is deleted, three more a player can meet, the rest a developers' panel). It is part of the release gate.
- One attribute with two English names (issue 39: "Insight" in the level-up notice, "Comprehension" on the
  attributes page). 13 rows said Insight or another word for 悟性; all say Comprehension now, and
  `glossary/terms_one_name.tsv` holds the name so that `qa_terms.py` stops the next one. The notice reads
  "Comprehension Up" (34 px on one line inside the gold ring) and "Comprehension + 1". The other six attributes
  have one name each.
- Slot boxes that did not follow the number of slots (issue 40: a skill that gives 4 / 3 / 2 slots showed boxes
  of 3 / 2 / 2 lines). The three boxes shared seven lines, a number from the panel's own height, and the game
  shows no count. Each box is as high as its slots now. Up to nine lines fit (the frame has more room than the
  panel used); with more, the whole column scrolls with the wheel as the game made it, and "Scroll for more"
  stands under it while there is more below. Beside each plaque stands the game's own count, "1/4": slots in
  use and slots given (an empty slot is drawn as two rings, so the rings alone do not say it). `Arrange.cs`,
  `KungFuRows`.

## 0.1.4 (test build, 2026-12-01)

Issues 26 to 28, and the kind of problem behind each.

- A number that outgrows its box (issue 26: Lockpicking 25 read "Lockpicking 2"). The skill boxes of the
  attributes page were sized with a level of one digit, so a second digit was cut. Both skill grids are 16 px
  now and the life skill columns are wider; measured in the game with level 100 (Demonic Sound 100, Blacksmithing
  100, Lockpicking 100 all fit). So that a screenshot is not needed for the next one: `Overflow.cs` has a new
  kind, GROW. A fixed box that holds "name + number" of one or two digits is listed in `logs/overflow.tsv` when
  the same text with three digits would be cut. A tour of the character pages, shop, quest log, gu, fishing and
  battle listed no other box.
- A capital after every ellipsis (issue 27). Rule 3 of `tools/qa_text.py` kept a small letter where the ellipsis
  was a pause inside a sentence; the owner reads that as a mistake, in choices above all. The rule is strict
  now: the first letter after "..." is a capital, everywhere. 6,339 places in 5,637 texts.
- Bracket choices in sentence case. The context review of 0.1.3 fixed the Title Case choices it happened to
  read. New check `tools/qa_choices.py` reads every choice that starts with a bracket: inside the brackets only
  the first word and names keep a capital ("[Pick the lock]", "[Check failed]"). Names come from the glossary
  and from `glossary/choice_case_keep.tsv`. 93 rows. It is a gate of the release tool.
- A highlighted term keeps its capital (issue 28). The game highlights Censor, Wedge and Dragon Qi as terms;
  the lines around them wrote "a censor", "the 'wedge'", "dragon qi", "the dragon's qi". The token of the
  Censor's office had three names (Censor's Order, Censor's token, Censor's order) and is the Censor's Order
  everywhere, like the item. A sweep of all 466 highlighted terms for the same thing added Chancellor, Acting
  Sect Leader, Yin-Yang Jade, Divine Beast Qi, Sutra Debate Assembly and Xiao's Gall. 147 rows.
  `tools/qa_terms.py` holds it: "case" rows in `glossary/terms_one_name.tsv` name the terms whose capitals
  must stand wherever the Chinese stands, "ok" rows name the texts that are right as they are (the three lines
  that play on a plain wedge).
- By hand, six rows: Nutgrass (was Cyperus in one choice, the item is Nutgrass), three labels "Lockpicking"
  (was "Lockpick"), "[Perception succeeded]", "[Persuasion failed] Damn your mother!".

- From the bug and leak audit of the plugin (branch `audit-leaks`). The overflow scan, a walk over every text of
  every panel every two seconds, ran for every player: it runs only with `Dev / Commands` on now, and
  `Logs / LogOverflow` is off by default. Maps keyed by a box's address without holding the box could hand a
  freed box's rule or pieces to a new box at the same address (a layout rule could move a box it was never
  meant for): they hold the box and drop disposed ones as they grow. Maps that grew for the whole session
  are pruned (one entry per talk row ever shown, boxes without a size group). Redrawn pictures are known by
  Unity's instance id, so a map picture loaded again is swapped again. The logs stop at 20,000 lines each,
  and no closure is allocated per text the game sets.

Not done: the small unit sheet (`RoleInfo/Label1`) has boxes of 90 and 70 px for "attribute + number" and
"art + number"; it was never seen in the game, so it is not measured. Words the game highlights that are also
plain words (snow mountain, docks, starlight) keep the small letter outside the highlight.

## 0.1.3 (test build, 2026-11-30)

The context review. The owner's rule is that a line or a choice is translated with the lines before it, the
lines after it and every choice beside it in view. The full run gave that view to 77,890 of its 83,082 story
lines; 5,192 lines (5,189 texts) had a part of it missing, mostly the other choices at a branch.

- All 5,189 texts were read again in their place: 3,089 points of the story, each with what leads to it, every
  line or choice offered there and what follows each (`staged/review/ctx33_make.py` builds the sheets from
  `staged/qa/context_gaps.tsv`). The reviewers proposed 149 changes, 136 were taken after a second look, 13
  turned down. What was wrong: who is spoken to or about (a line said to Wolf Jiusi read as if about a third
  person), "hand it to" where the choice means "leave it to", he for she, a choice that no longer matched the
  choices beside it, a word that the reply plays on, and about thirty choices in Title Case.
- One thing, one name, also inside sentences. The review showed names that whole-name checks cannot see: one
  sword written five ways (now the Cloud-Splitting Sword everywhere), the Traceless Fairy, the Poison Lady,
  Master Dragon (the chinchilla whose name the dragon joke needs), the Thief King, the Head Shopkeeper, the
  Merchant Voucher, yangchun noodles, the ranks Kongkongzi / Rafter Earl / Night Marquis / Lord Gleaner
  (plural Lords Gleaner) and Jia / Yi / Bing rank, Teacher Civet, Uncle Dog Ha, Lord Bear Ji. 172 rows.
  New check `tools/qa_terms.py` with the list `glossary/terms_one_name.tsv`: every text that holds a listed
  Chinese name must hold its English name. It is a gate of the release tool.
- A check result reads one way: (Check passed), (Check failed), (Perception succeeded), (Agility failed).
  103 rows had "success", "failure", "check passed" or a full stop inside the brackets. `tools/qa_text.py`
  checks it (rule 4).

Not done: the names in the new list are the ones this review happened to show. Other names may still be
worded apart inside sentences; `python3 tools/qa_terms.py <Chinese>` shows how the texts word one.

## 0.1.2 (test build, 2026-11-30)

The causes behind issues 1 to 16, not the sixteen cases: each kind of problem is now caught by the mod or by a
check, and the whole text and every reachable screen were swept for more of each kind.

- Text the game glues together at run time (issues 3, 4, 8, 11, 12, 14, 15). The mod knew whole rows and
  hand-written patterns only. `TextStore.TryPieces` is the fallback for everything else: the text is cut along
  marks, brackets, colons, spaces, numbers and punctuation, every Chinese piece is looked up, and the English
  is put together in the same order (all pieces or nothing). A label that holds its own colon or brackets
  ("Sect:" in front of a value, in either width of colon) is found with it. Every text made this way goes to
  `logs/glued.tsv`, so a place where a pattern would word it better is listed without a screenshot.
  Issue 15: "Level 25: <talent>" and "Requires <skill> Level 3" are patterns.
- Number texts. Rows with a number slot failed when a minus sign stood before the slot or the row ended in a
  space; counts the game shortens with 千 / 万 / 亿 were never translated (5K, 15K). `tools/make_cases.py`
  writes 1,917 made-up filled texts, the dev command `selftest` sends them through the real lookup in the
  game: none stays Chinese.
- Boxes too small for English (issues 1, 2, 5). `Overflow.cs` measures every text with the game's own text
  engine and writes what is cut, shrunk below 80 %, outside its button or over another text to
  `logs/overflow.tsv` (config `Logs / LogOverflow`). `tools/dev/tour.ps1 -hover` puts the pointer over
  everything on every screen it visits. Found and fixed this way: the three filter drop-downs of the martial
  arts page (rows as wide as the longest title, arrangement `filter-drop`), the toxin text of the gu battle,
  Confirm on the key binding page.
- One thing, two English names (issues 13, 16). New check `tools/qa_names.py`: names that differ only in a
  part mark must have one English shape, and twin names must share their words (accepted twins in
  `glossary/qa_names_accepted.tsv`). 138 rows changed (`staged/review/names31_fix.py`): the two halves of
  the staff manual are "Fragmentary Staff Technique (Part One / Part Two)"; the offices of Qiyao Palace are
  pinyin everywhere (Muyao, Shuiyao, Huoyao, Tuyao, Yueyao like Jinyao; was Wood Luminary and others in 34
  rows); a form of address uses the name as the name plate writes it (Great Hero Erjing, Xiaoxue, Xiaowu);
  Phantom Fiend Mound, Moon Lake Bridge, Zhexian Poetry Gathering and Zhexian Inn (like Zhexian Tower),
  Deathbringer Nail (like Deathbringer Fingers), Taoist Sanxian, and the chapter path names in one shape.
- `tools/release.py` gate 5: no package unless check_coverage, qa_text, qa_names and the self test pass.
- Dev commands: `tr <text>` (which way a text is translated, quiet), `pieces`, `overflow`, `hoverall`,
  `selftest`.
- Not reached by the sweep: screens that need a save further into the game (a companion's sheet, later
  chapters). The logs above list what is wrong there when someone plays it.
- Known: "None" in an empty gu slot is drawn larger than the slot.

Second pass the same evening, issues 17 to 25, again by kind:

- Pictures of the mod thrown away by the game (issues 17, 18: a pink square in a battle tip, a pink
  rectangle on the martial arts page). Both were pictures the mod makes (a badge icon, the redrawn trigram
  figure). The game disposes of the textures of a panel it closes or a package it unloads, and the mod went
  on using the dead picture. Every picture of the mod is now checked twice a second and made again when it
  is gone, all are renewed on a scene or bundle change, and the game is told not to destroy them. Dev
  commands `texkill [native] [hold]` (throws them away on purpose) and `tex` (how often they were made
  again). On the test PC a destroyed picture shows as nothing, not as pink; the loss and the repair are
  reproduced, the pink colour is not.
- Things of the mod left on an object the game emptied (issue 22: names of equipped arts gone after a switch
  of the internal skill). A badge icon stayed in an emptied slot; an icon now follows its box off the screen.
- Slot boxes that hold two lines only (issue 23). `Arrange.KungFuRows`: each of the three boxes is as high
  as its equipped arts (plus free slots while room is left, the fullest box first), the others give way.
- Glued tips (issues 21, 24): "Not enough Grand Circulation slots" (`patterns_before_code.tsv`: text files
  are read in name order, a pattern there wins over the patterns made from the game's code) and the talent
  tips "Requires Persuasion Level 35 / effect". `make_cases.py` now makes up every talent tip from the
  skill data (356) and the slot tips; the self test has 2,276 texts, none stays Chinese.
- One thing, two names (issue 25): 无用短剑 was a "Dagger" while 短剑 is a short sword everywhere else; now
  "Useless Short Sword" (7 rows). `qa_names.py` has a third check: a name that ends in a weapon word must
  say that kind of weapon in English (no other case found; four person names and one free rendering are on
  the accepted list). The two quests that offer the sword as a choice were read with the new
  `tools/dialogue_context.py`, which shows a line with the nodes before it, the choices beside it and the
  nodes after it, each with its English: a line or a choice is never reworded without that view.
- Chinese painted into pictures (issues 19, 20). The search for signs went by the names of the pictures and
  missed every sign whose name is its own words in pinyin. Now by content: `tools/build_maps.py` finds the
  paper tags on the map pictures by their paper colour (19 of 188 maps carry tags, 117 tags), paints each
  over with a piece of the map and sets an English tag in its place (`glossary/map_labels.tsv`); and 1,112
  scene pictures with the shape of a board were looked at by eye, which found 17 more signs
  (`build_signs.py`): the court mottos 公正廉明 "Fair and Just" and 明镜高悬 "Clear Justice", the gate
  plaques of Hexing City and Linzhou City, five residence plaques, Academy, Martial, Juxian, One of a Kind,
  Healing Hands, the two cloths of the cloth shop, the gambling banner, the court boards "Silence".
  Left Chinese on purpose as before: emblems of one character, couplets, calligraphy, notices.

## 0.1.1 (test build, 2026-11-30; pre-release v0.1.1 on GitHub)

The fixes for the first eleven issues reported from a second machine, and one name.

- Issues 1 to 11 on GitHub (2026-11-30, reported by the owner from a second machine):
  - Issue 10, a save loaded from the pause menu left the game without any interface text until a restart.
    The game unloads every open asset bundle with its assets when it loads a save; the Latin font was still
    owned by the mod's open font bundle and died there, and every text box that used it threw in FairyGUI
    (`DynamicFont.GetLineHeight`). `Fonts.cs` now takes the font out and closes the bundle at once, marks the
    font's material and texture as kept, and loads the font again into the same FairyGUI font if it is ever
    found dead (dev commands `fontkill`, `font`). "Continue" on the title screen never took this path, which
    is why it was not seen before.
  - Issue 11, quest log: every step that has an explanation under it stayed Chinese (the step and the
    explanation are one text with a line break and tags). Two patterns in `patterns_game.tsv`.
  - Issue 8, a spoken line while a full-screen picture is up stayed Chinese: there the game glues the
    speaker's name, a colon and the line into one text before it asks for the language. One pattern, last in
    the file ("Wolf Jiusi: (Last night... )").
  - Issue 9, "Knight-Errant should translate to Xia": the kind of person 侠客 / 侠士 / 侠者 / 游侠 is "Xia",
    with a capital, the same for one and for many, in 80 texts and the names of 15 nameless speakers
    (`staged/review/xia31.py`; was knight-errant, hero, swordsman, knight). The forms of address 大侠 Great
    Hero, 少侠 Young Hero and 女侠 Heroine are as they were. Recorded in `glossary/rulings.tsv`.
  - Issue 7, the same check choice worded three ways: 12 check choices read the same up to "(Check: ...)" and
    like the plain sentence, 52 more texts that differ only in a number read the same. New check
    `tools/qa_text.py` (check choices, number variants, capitals after an ellipsis); it reports nothing now
    but one long line kept on purpose.
  - Issue 6, a small letter after an ellipsis: after an interjection or a form of address that stands alone
    at the start of a sentence ("Hm... I think", "Sir... You"), the next word has a capital, 733 places. A
    pause inside a sentence and a repeated word ("I... I think") keep the small letter.
  - Issue 5, the list of a skill's targets in battle is as wide as its longest name and its dark panel lies
    behind the whole name: rule field `listFit`. The list is tied to the right edge of the battle panel and
    would grow to the left, over the fighters; its left edge is kept.
  - Issue 4, the attribute tooltip with a bonus or a penalty behind the value ("8-20 (...)") stayed Chinese:
    two patterns. Issue 3, a catch's weight or length in 两 分 尺 寸 stayed Chinese: "liang", "fen", "chi",
    "cun" beside "jin".
  - Issue 2, the upright plaques on the martial arts page (Martial Arts, Grand Circulation, Minor
    Circulation) lie flat: the same picture a quarter turn round, as a tab on the upper left corner of its
    row's frame; each row is 31 px higher for it. `src/BS_UI_EN/Arrange.cs`, named by a rule's new field
    `arrange` ("kungfu-rows"); the game puts the rows back whenever it fills the page, so an arranged panel
    is looked at every frame.
  - Issue 1, "Reset" on the character menu was cut off while the mouse was not on it: 20 px in a box as wide
    as the button.
- Zhenlong (2026-11-30, the owner: "True Dragon should probably be named in the same style as Kunpeng"):
  真龙, the being who sealed Kunpeng (the Dragon Emperor), is a name in pinyin without an article, in 13 texts
  and two subtitles of the opening film (`staged/review/zhenlong30.py`). The board puzzle 珍珑棋局 reads
  "chess puzzle" (2 texts) so that nothing else is called Zhenlong. Recorded in `glossary/rulings.tsv`.

## 0.1.0 (test build, 2026-11-30; pre-release v0.1.0 on GitHub)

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
- Pictures: 34 pictures with Chinese painted in (27 until round 10, then the two help pages, then the five of the dice table) are drawn again in English by `tools/build_art.py`
  and put in place while the game runs (`src/BS_UI_EN/Art.cs`): the 21 tutorial hint boxes
  (keyboard, PlayStation and Xbox), the hour dial and the large clock (clock times: 12, 2, 4 ... on the
  dial, Midnight, 2 AM ... Noon on the large clock), and the tags on the martial arts page. The game's files are not changed.
- Hours: the twelve old hours read as clock times (owner's choice over animal hours), in the 68
  texts that name one (`tools/fix_hours.py`) and on both clocks: "at 7 AM", "midnight", "high noon",
  "rest until 5 AM". An hour named as a moment is the time it starts, a quest goal gives the two
  hours ("between 7 and 9 AM"), the twelve labels are the start too ("11 AM": the pass-time screen
  writes "Wait until" in front of them), and the clocks show the middle of each hour, which is where
  the game's hand points at that time.
- Fixed text sizes on every screen (2026-11-30, the owner: no auto-sizing text): about 70 more places on 30
  screens where a box or a group of boxes chose its size by fitting now have one fixed size and a layout
  that holds the longest real text (measured with the font): the attributes page (titles, attack and defense
  rows 22 px, kinds of art 18 px in three columns, life skills 18 px in two columns beside the two round
  buttons, the five elements in two columns), the side tabs, the tags of the pack, the shop, the storehouse
  and the melting pool (titles 22, rows 18 on up to three lines), the quest log tabs, the recipe screen, the
  martial arts page, the gu rearing, gu battle, gu catching and fishing screens, the battle screen and the
  Settings pages. New in `Layout.cs`: a `*` in a rule's path stands for one name (`T*<StateBag/BtnTxt>`),
  and "size-hold": a size a rule gave stays when the game writes its own size later (a chosen tab 42 px, a
  row under the mouse 28 px, a placed button's title). `tools/dev/tour.ps1` visits the screens from code and
  saves a picture of each, for before and after sheets. Left to shrink: the notice box (`<Tip/Tip1>`), the
  small print inside effect rows, and a description too long for the screen (last guard). The rod list of
  the fishing screen is drawn at 0.8 by the game, so its 18 px shows as 14.
- One name per thing across the quest and interface tables (`staged/review/terms30.py` checks every term
  against the rows that use it): 76 rows, among them secret chamber (密室), Snow Mountain (雪山), Boss (首领),
  Teammate (队友), Dock (码头), Pack (背包), rich merchant (富商), Chapter 3 (not Three), Main Quest (主线),
  the Great Desert (大漠), Automaton (机关人), Linzhou Casino.
- Effect lines in one shape, 98 rows: a stat that changes reads "X increased by K%" / "X reduced by K%", and
  inside a sentence "X is increased by K%" / "is reduced by K%" (no more "increases by", "decreases by",
  "decreased by" or "+K%"); what an art does reads "Increases X by N" / "Reduces X by N"; "by K% of maximum".
- Wording calls settled (the owner, 2026-11-30: go with the recommendation; `glossary/rulings.tsv` marks
  them DECIDED): the open rulings stand as written (Qiyao Palace, Podao Heavenly Palace, Requital Manor,
  Wedge Lord, Saber, the feral plague, Taiyang, Lako and the others), the majority terms stand, 凤皇 the
  divine beast is Fenghuang like the other divine beasts and every other 凤 is Phoenix (the gear set is
  Phoenix Plume, 15 rows), a divine beast's qi is "X's Qi", 虫罐 is Gu Jar (was Worm Jar, 37 rows).
- Mod menu (`src/BS_UI_EN/Menu.cs`, feature "mod-menu"): a sixth tab "English Mod" in the game's Settings
  screen, on the title screen and in a game, with five check boxes: Badge icons (off: the first three
  letters of the name), Badge names on hover, Film subtitles, English signs and pictures (next start), Log
  untranslated text. The first three and the last act at once. Each is a line under [Menu] in
  BepInEx/config/bs.ui.en.cfg. The tab and the boxes are copies of the game's own; the Settings panel is
  found by looking for it and the boxes are read once a frame, so no method of the game is hooked (a hook on
  an empty method of the Settings class took the game down at start: empty methods share one body).
- Text sizes: boxes that the game lets shrink their own text now share one size per group of like
  boxes (same container, same designed box), so the tabs of one row and the cells of one list match
  (`src/BS_UI_EN/SizeMatch.cs`). The group takes the size its longest text needs. The 21 hint box
  pictures are drawn in one size as well. Dev command `sizes` lists the groups.
- Effect texts: 733 texts keep a letter where the game writes a number while it runs ("Speed
  increased by N", "K%", "for T turns"). A shown text is found by its shape with the numbers taken
  out and gets the same numbers in English (`TextStore.TryNumber`). Before this, skill and buff
  tooltips with numbers stayed Chinese.
- Screen check from code (rounds 2 to 4, 2026-11-29): the pass-time clock, shops, pawn shop,
  crafting, life skill tree, melting, quest log, saves, gallery, lockpicking, storage, quick wheel,
  battle preparation and a battle with companions, a later city and talks from later chapters were
  opened with dev commands (`tools/dev/look.ps1`). Fixed from what they showed: shop goods, numbered
  save names, item and companion notices through patterns; words lying on button frames; "Storehouse"
  cut; the Search hint and texts with Chinese sample values in the game's own font; unequal sizes in
  tab rows that belong together; a lone number on a second line.
- Size groups: a layout rule can name a `group`, so boxes of different containers share one size (the
  two tab columns of a shop); lists inside the items of a list form one group; a size that cuts a
  word or leaves a number alone on a second line is stepped down for the whole group.
- Search (round 5): every Search box finds English names, in any letter case: shop, pack, equipment,
  martial arts, storehouse, melting and crafting. The game compares what is typed with the Chinese
  name and then with the item's effect names; the plugin adds the English name and English effect
  names to that second check (`InfoFormatUnit.CheckStringInSkillDescription`), and filters the
  crafting list itself (`SmithUILogicResident.SetFiterData`). Feature `search-english`. Chinese input
  works as before.
- Line ends (round 6): the game's text engine keeps a word whole only when it starts after a space,
  so "+750", "(Self)" and "Bone-and-Flesh" could be cut anywhere at a line end. In boxes that grow in
  height the plugin now looks at the laid-out lines and moves such a line end back to the space or
  hyphen before (`src/BS_UI_EN/Rewrap.cs`, feature `word-wrap`). Colour and size tags are kept.
- Round 7 (2026-11-29): the level-up and insight notices ("Level Up" and "Insight Up" inside the ring,
  the point lines at one size), the gu rearing screen (jar title, rearing time, both info labels at
  one size, the start button, the sort box and its list), the recipe-learned notice, the craft level
  label ("Blacksmithing: Lv. 16") and two-line recipe names. New patterns: "X: Lv. N", "Learned the
  recipe X", "X's opinion of you has improved / worsened", "X +N", "X N%".
- A count of old hours in a game rule is twice as many clock hours ("2 hours" for 1时辰; one data
  text went from "12 hours" to "24 hours"). This follows from the clock-time ruling; it is the
  editor's reading, not the owner's word. Sort boxes say "Default" for the unsorted order.
- Round 8 (2026-11-29): the trait tree, the pause menu, the five settings pages and the credits were
  opened from code. Credits: the 720 names of thanks stood at 9 px (and 15 px in the first list),
  because the longest name set the size for all; they are 13 px and 18 px now and a long name takes
  two lines. Settings: "Overwhelming Victory:" at the 32 px of "Difficulty:", "Gu Insect Hints" at
  its designed 24 px, the two page Confirm buttons at one size (25 px), the key binding buttons at
  22 px ("Defaults" for "Reset to Default"), the action names level with the key names, and the small
  word beside a key while rebinding is "Edit" (the place was made for two Chinese characters).
  A rule path has to start at a package name (`<Options/...>`): the name a panel has in its parent
  is not known yet when its texts are set.
- Round 9 (2026-11-29): items and buffs. Battle items were put into the six battle slots on the
  Items page and used in a forced battle. An item's buff block with two or more effect lines
  stayed Chinese (the game sets it as one text; `TextStore.TryLines` now translates such a text
  line by line when no pattern takes the whole). A food effect with its length ("... for 12 hours")
  and the battle log line for a used item ("Wolf Jiusi used Strongman Pill on Wolf Jiusi, restoring
  500 Health"; clauses for Health, Armor, True Qi, cooldowns, a cure "curing 3 Bleed") have patterns
  now. The target word of a buff reads "Ally" (was "Toward Ally"; the editor's wording). Buff icons
  on the turn bar carry only a count of turns and have no tooltip. `tools/dev/drive.ps1` has a
  `drag` verb.
- Round 10 (2026-11-29): retreat, the game over screen, the desk box and the help pages. The two help
  pages (fishing, catching gu insects) are tall pictures of the game's screens with Chinese notes
  painted in; `tools/build_art.py` now takes the Chinese letters out of both and draws English notes
  and labels (29 redrawn pictures in all), and the plugin swaps them in by texture name like the
  hint boxes. The Retreat button of a battle (shown only at the edge of the ring) reads "Retreat" at
  the size of Items and Wait. Two wordings: the heading after a retreat was "Evade" and is "Tactical
  Retreat"; the settings said "Overwhelming Victory:" for what the battle heading calls "Crushing
  Victory", now "Crushing Victory:" in both (the editor's wording). New dev command `uishow`.
- Round 11 (2026-11-29): fishing, catching gu insects and the dice table, all three opened from
  code and played. Fishing: the chosen lure read as its Chinese name with a count ("Lure: Earthworm
  Bait (1)" now), a catch's weight had the Chinese unit ("11 jin" now), the prompt to stun the fish
  stood off the middle, and the Rod and Lure labels and the list of rods each have one text size.
  Catching gu: the chosen bait's label was Chinese and reads "Bait: Honey Bug Bait ×2" (was to be
  "Use Bug Bait: ..."; the shorter wording is the editor's, and the help page's label follows it),
  "Countdown" stays inside its frame, the catch prompt and "Captured" stand in the middle. The dice
  table: the Big and Small plates were pictures and read BIG and SMALL now (five pictures, 34 in
  all), the heading "Bet on 'Small':" was cut after four letters, it says Big where the general
  word is Large, and "Not enough Copper Coins" has its plural. A layout rule with `whenText` now
  also rewords a value the game puts into a text. New dev commands: `probe block`, `near`,
  `open gu`, `open gamble`; `call` reaches a screen's logic class once `probe` has seen it.
- Round 12 (2026-11-29): the beetle battle (gu against gu), opened from code and played to a win,
  a defeat and a concession. The trait block of a gu was Chinese under its heading and reads
  "Toxin:" with the trait's text, the battle messages were Chinese wherever the game glues two
  clauses together ("Your gu attacked the enemy, dealing 120 damage. It was very effective.",
  "Inflicted Poison.", "Used Gu Medicine."), poison and burn read "Poison hurts the enemy: -100
  Health" (the game sends the number with its minus sign), and the help page behind "?" was Chinese.
  The three skills have one name each on the button, in the tooltip and in the message ("Now!",
  "Dodge!", "Rally!"; the button said "Steady yourself!" over two lines), and the six action
  buttons share one text size. A choice in a talk is numbered "1." where the game writes "1、".
  Five more maps were visited from code without an untranslated text. New dev command:
  `open beetle`. The wordings named here are the editor's.
- Round 13 (2026-11-29): a check of all 102,109 text rows outside the game (tags, placeholders, line
  breaks, leftover Chinese, spacing and punctuation) found the tables clean; four wordings were
  tidied (a line of backwards speech now runs word by word like the others of its speaker). In the
  game, a quest step with a counter was Chinese ("Split 0/4 pieces of firewood ..." now): the game
  puts the number in before the text is shown, so the row with `[var=...]` never matched. Fourteen
  patterns cover these steps and the score lines of four talks ("Current Morality: 0"), and a
  pattern is now also tried without the spaces the quest log puts before a step. The round badge
  of a quest in the tracker read 支, 杂 or 角 and reads Side, Misc or Char beside Main. A long quest
  name began under that badge ("aying the Bandit Chief"); the text now starts right of it (new
  rule field `insetLeft`).
- Round 14 (2026-11-29): every text of the game was compared with the finished tables the way the
  plugin looks a text up (new `tools/check_coverage.py`). Two holes came out of it. 108 of the 177
  book pages (diaries, letters, case files) were Chinese in the game: their lines end in CR LF and
  the tables hold them without the CR; the plugin now looks a text up without its carriage returns.
  And 83 story lines had no English row at all: the run only ever showed them to the translators as
  context of other lines. They went through the same three steps as the run (translate, review of
  every line, referee) and load from `strings_run_6_holes.tsv`. The chapter banner, the two message
  boxes and the notices opened from code were English and fit.
  Also: a notice the game glues from "not enough items" and an item's name now reads
  "Not enough items: Copper Coin" (pattern), and six lines that called Wangyou "Lord" say
  "Lady Wangyou" like the rest of the story (she is a woman).
- Round 15 (2026-11-29): every story command that gives or takes something was run in the game (41
  calls: items, coins, gear, experience, martial arts and skills for the hero and for companions,
  favour, attributes, life skills, gu, jars, recipes, chests, status effects, weather, companions
  joining and leaving). All notices came out English. Two fixes: the message box with one Confirm
  button cut its text at 180 px (the level-up message lost its last line under the button), it is
  26 px now and a longer text shrinks to fit; and the trainer's question read "Would you like to
  give your Staff Technique some pointers?", now "Would you like some pointers on your Staff
  Technique?" (the trainer offers them). Not run: `Achievements(...)`, it would unlock a real Steam
  achievement, and the commands that save the game.
- Round 16 (2026-11-29): the longest story lines (up to 699 letters) were shown in the talk box. The
  box holds seven rows and the game keeps its list at the lower end, so an English line of eight to
  ten rows began above the visible part and the reader saw only its end being written (some 8 to
  30 lines of the game are that long). New feature `talk-scroll` (`src/BS_UI_EN/TalkScroll.cs`): while
  such a line is written the box starts at the top of the line and follows the row being written;
  a complete line is left alone and scrolls as before. Shorter lines and the list of earlier lines
  are untouched.
- Round 17 (2026-11-29): the longest texts of their kind were shown in the game (a book page of
  7,099 letters, a case file, the longest item, gear and martial art descriptions). They scroll and
  read well. What came out of it:
  - The element lines of a martial art were Chinese ("使敌人的着火条增加 100+150/等级..."): the game
    puts a formula that grows by level where the row has a number slot. The plugin takes such a
    formula for one number, finds the row and writes it back as "100+150/Level"
    (`TextStore.TryPerLevel`).
  - A pair of gloves showed the art kinds it fits in Chinese ("拳掌指"), glued by the game from
    one-character words: a pattern part `{{1/}}` gives each character by itself, joined with a
    slash ("Fist/Palm/Finger").
  - Lists of items, gear and martial arts: one long name on one line made every row tiny (11 px);
    the rows hold two lines now (15 to 19 px with the same names). The name at the head of an
    item's detail panel also takes two lines.
  - "Hold Z to Melt Down" lay over the heart that marks a favourite; it now ends left of it.
  - The small box that explains a coloured word glued word and explanation with an underscore
    ("Poison_Each stack ..."); a colon stands there now (layout rules can carry "find" and "put").
  - The three "Provides" figures of an internal skill share one text size, and the last one no
    longer stands on the panel's frame.
- Round 18 (2026-11-29): shops, the storehouse and the quest log's list with their longest names.
  - A manual's requirement in the detail panel was Chinese ("棍法60"), glued by the game from the
    kind of art and a level: patterns for one, two or three of them ("Staff Technique 60").
  - A martial art's name at the head of the detail panel ran under the three round tags (kind,
    weapon, element): a layout rule can carry `endBefore` with the names of boxes beside its box,
    and while one of them shows the box ends left of it. The game fills such a name piece by
    piece, so the box is measured again at the end of the frame (`Layout.Revisit`, `LayoutTick`).
  - A recipe in the detail panel: "Product" and "Ingredients" ran under the pictures beside them
    (the Chinese labels are two characters one above the other). They read "Makes" and "Needs".
  - The description at the foot of the detail panel showed four lines above an empty strip, and
    the panel that shows on hover in a shop cannot be scrolled: the area holds six lines now
    (rule field `parentHeight`).
  - A long shop name (Stargazing Tower Qiyao Palace Jade Pendant Shop) came out at 13 px, and
    "Pack" beside it with it: the name takes two lines at 22 px (rule field `valign` keeps a name
    of one line where it stood).
  - Storehouse rows: "All" and "Qty" ran out of their round buttons and were cut to "Al" and "Qt";
    a long name takes two lines, as in a shop row.
  - Quest log: a quest's name in the list takes two lines (the longest came out at 9 px, now 16).
  - Dev commands `uikids <path end>` (the boxes inside a panel with place and size) and `ended`.
- Round 19 (2026-11-29): the signs painted into the maps, in English (the owner's choice: all of them).
  - `tools/build_signs.py` redraws 85 pictures and the plugin's art swap puts them in place of the
    game's textures of the same name: 44 door plaques (town gates, shops, residences, ministries,
    temple halls), 36 banners, flags, boards, stone markers and door curtains, and 5 hanging shop
    signs. The four direction stones of the maze read N, E, S, W.
  - The maps show these pictures at about 0.64 of their size. The tool prints the height of the
    capitals at that size for every sign and takes the first wording of a list that reaches
    10.5 px: the full name where it fits ("Scripture Pavilion"), the short one on the small plaques
    ("Mastiff" for Mastiff Residence, "Revenue" for the Ministry of Revenue).
  - Words on upright banners and stones are turned to read downwards. The hanging signs with one
    character per diamond could not hold a readable word: one long board in the diamonds' colours
    hangs in their place ("INN", "CLOTH", "GENERAL STORE").
  - Left as they are: emblems of one character (the flags and the wall discs of Requital Manor,
    the martial school and the temple), couplets and calligraphy on walls and scrolls, notices
    (their writing is scribble but for a 9 px heading), the stable's post (two characters of 12 px),
    a curved kitchen plaque, and the painted scene with the gate of Linzhou.
  - Dev commands `sprites <part>` and `tiles <part>` (where on the map a picture of that texture name
    is shown), `goto x y`; `call` lists the signatures of a method when the arguments do not fit.
- Round 20 (2026-11-29): one name for one thing, and the screen for forging, cooking and brewing.
  - Names: a 药铺 is an "apothecary" in every line (three said "pharmacy"); the smithies of the
    towns read "Anju Smithy" and so on (eight said "Blacksmith Shop"); the cooking material 蚌 is
    "Clam", as the dish made from it and the pearl's description say (it was "Mussel"); one poison
    had three names and is "Sinew-Softening Powder" everywhere.
  - The item that teaches a recipe is a 图纸 for every craft. For the 53 dishes and medicines it now
    reads "... Recipe" ("Sea Clam in Chicken Broth Recipe"), for weapons, armour, clothes and
    devices it stays "... Blueprint". `tools/fix_recipe_items.py` reads the craft of each recipe
    from the game's recipe data.
  - Recipe screen (`OpenSmith`): a product's description of three lines stood on the heading
    "Materials" and now starts higher; the skill's level left of the bar reads "Blacksmithing 51"
    at 17 px on every tab (it was "Blacksmithing: Lv. 51" at 14 px beside "Cooking: Lv. 48" at
    17); the recipe list is 14 px on every tab (one name that could not break took its tab to
    13 px, the others stood at 15) and a one-line name stands beside its marker; the button under
    a recipe (Forge, Craft, Weave, Brew, Cook, Make, Combine) is 26 px, "Combine" touched the
    frame at 32; the hints "Please open this from a loom" and its like are in lower case as the
    others were.
- Round 21 (2026-11-29): more things with two names.
  - 灵气 reads "spiritual qi" in all 209 lines that have it (157 said "spiritual energy" or "spirit
    energy"). The screens and statuses already said "Spiritual Qi", and 真气 is "True Qi". The owner
    is asked whether he prefers "spiritual energy"; the old wording of every line is kept in
    `staged/review/lingqi_changes.tsv`.
  - `tools/audit_names.py` lists the names that longer lines write differently. From its list, 49
    lines now use the name the others use: Lord Gleaner (not "Gleaner Lord"), Nine Pearl Sword (not
    "Nine-Bead Sword"), Great Immortal Wolf, Pillar of Central Heaven (not "Jun Heaven" or
    "Juntian"), Marriage Tree (not "Fated Match Tree"), Ice Cavern (not "Ice Melt Cave"), Tier N
    Spirit Essence (not "Grade N"), secret base.
- Round 22 (2026-11-29): the gu screens with the longest names, and the gu's own name.
  - The jar panel and the box that shows a gu on hover hold the longest names ("Silver-Gray Sun
    Spider") at full size; nothing to fix there.
  - 蛊虫 was "gu insect" in 60 lines and "gu worm" in 28 (the gu are spiders, cicadas, scorpions):
    "gu insect" in all of them now. Six stray "bug jar" and "insect jar" read "worm jar" like the
    31 other lines and the jars' own names.
  - Three more names from the audit list: The Aquatic Tycoon, The Greatest Heroism, Evil Path.
- Round 23 (2026-11-29): the quest tracker at the left edge grows with its quests.
  - The tracker shows 338 px and scrolls when its quests need more. English names and steps are
    about twice as high as the Chinese ones, so four ordinary quests already ran out of it, and the
    longest step of the game (404 letters) alone is 440 px. The tracker now grows with its quests
    up to 540 px and shrinks again when a quest ends; beyond that it scrolls as before. New rule
    field `listHeight` in `workspace/layout.json` (the list around the box's item may grow to this
    height).
- Round 24 (2026-11-29): a check for leftovers over all 102,195 rows (`tools/lint_text.py`): Chinese
  characters or full-width punctuation left in the English, tags, number slots and ♂ marks that
  differ from the Chinese side, doubled words, stray spaces, lines much shorter than their Chinese,
  lines that end in the middle of a sentence. Nothing to fix: the 54 hits are sounds ("Boo hoo
  hoo"), a name (Qian Qian), four lines of speech written backwards on purpose, and sentences that
  go on in the next line.
  One more name made one in this round: 暴击 is "Crit" in 29 names, and the nine effect lines that
  said "Critical rate" and "Critical damage" say "Crit rate" and "Crit damage".
- Round 25 (2026-11-29): sentences the game repeats with one name changed
  (`tools/audit_templates.py` lists every such sentence whose English has more than one shape or
  names the thing differently from the thing itself).
  - The 253 descriptions of recipe and blueprint items said one sentence four ways ("Use to learn
    the recipe for crafting the X", "... for making X", "Teaches the recipe for crafting X"), and 96
    of them named the product differently from the product ("Premier Tofu" for Peerless Tofu). All
    read "Use to learn the recipe for X." with the product's own name.
  - 21 buff lines ("Effect gained after using X") named their martial art differently from the art.
  - Effect lines that end in a number ended four ways ("increased by K%", "increases by K%",
    "+K%", "deal K% more damage"): 64 lines now end "increased by" or "reduced by".
  - One name each: 腿法 "Leg Technique" (30 lines said "Kick Technique"), 武功 in effect lines
    "martial art" (12 lines said "Skill"; the six sect labels read "X Martial Arts"), 魔音
    "Demonic Sound" (5 lines), 品 "Tier N" (21 lines said "Rank N" or "Grade N").
  - "Jianghu" with a capital, as the glossary says, in the 380 lines that wrote "jianghu".
  - Small ones: seven plants "grow" (not "yield"), "X must be greater than: N" for all eight
    requirements, "Truly Take X's Qi" for all five, one sentence for the nine basic arts.
- Round 26 (2026-11-29): status and stat names in effect lines follow their own labels: 断筋
  "Sinew Sever" (lines said "Severed Tendons", "Tendon Sever", "Hamstring"), 滞息 "Stagnation"
  (not "Stagnant Breath"), 中蛊 "Gu Infestation" (not "Gu control"), 脚程 "Pace" (not "Movement",
  "Mobility", "Stride"), 闪避 "Dodge" (not "Evasion"), 弱点 "Weak Point". The 11 effect lines
  with a duration end "increased by N for T turns" / "reduced by ...", and the 32 lines that
  start "While this skill is equipped" all start that way (four said "While equipped"); the 12
  about a school's or element's martial arts share one sentence. Single names: the Grand Hotpot
  item is a "Recipe" (its recipe makes a dish under another name, so `fix_recipe_items.py` did not
  see it), "Orange Blueprint" (was "Tangerine", its product is "Orange"), "Dezhou Pumpkin" (was
  "Texas Pumpkin"; 德州 is Dezhou in the chicken's name). 54 lines.
- Round 27 (2026-11-29): two different things with one English name. The dish 米饭 is "Steamed
  Rice" (the grain 稻谷 is "Rice"; item, recipe item and its description), 凤舞环 "Phoenix Dance
  Band" (凤舞戒指 is the Ring), 金刚琢 "Vajra Bangle" (金刚戒指 is the Ring), 诡异的香水 "Eerie
  Perfume" (奇怪的香水 is "Strange Perfume"), the level 超高 "Ultra High" (极高 is "Extremely
  High"). 11 lines. Character names were compared with the story lines too: each name with ten or
  more lines is written one way.
- Round 28 (2026-11-29): dialogue choices without a full stop are in sentence case ("[Say
  nothing]", not "[Say Nothing]"), as the owner chose; about 600 were in title case and 460 in
  sentence case, and the 520 that end in a full stop were sentences already. 455 choices changed.
  Names, titles before a name, terms and item names keep their capitals ("[Ask on Senior Sister
  Lynx Lingli's behalf]", "[Hand over Tianshan Snow Lotus]"). Left in title case on purpose: the
  names of orders, poem lines and chapter titles offered as choices, the lists of sects, and the
  system choices (Quick Save, Load Save, Retry Battle).
- Filter retry (2026-11-30): the 106 story lines of scenes s1316 to s1318 that an output filter of the
  translation service had stopped twice were run again in nine pieces of 11 or 12 lines, as the owner
  chose. Eight pieces passed; the ninth (11 lines, the end of s1318) was stopped twice more as a
  whole and passed when the owner had it cut into three smaller pieces (4 story lines, 1 joke line,
  6 leftover test lines of the developers). One more piece held two lines that had only ever been
  context. No line was reworded to get it through. Every line was reviewed (8 real fixes). 106 rows
  are in `strings_run_7_filter_retry.tsv`; one line was already in the stage 6 file and keeps that
  English. `tools/check_coverage.py` now finds no text without English.
- Pictures (2026-11-30), 41 in all: the title logo keeps its brush characters and has "BEAST SAGA"
  set beneath them (title screen, settings, end of the credits; Simplified and Traditional); six
  trigram names on the martial arts page read Qian, Dui, Li, Zhen, Kan and Xun (the other two are
  hidden behind the figure in the game's own picture); the plaque on the gate in the story picture
  `CGxuanshang` reads LINZHOU. Seen in the game: title screen, settings, martial arts page. Not
  seen: the credits and the story picture. `docs/ART_REVIEW.md` has what was found about the
  opening film's subtitles.
- Opening film (2026-11-30): its sixteen Chinese lines are part of the video, so the plugin shows the
  English of each line while the film plays, in the black bar the film leaves below its picture, as the
  owner chose (`src/BS_UI_EN/FilmSubs.cs`, feature `film-subtitles`). It follows the playing video by
  frame, so a line stands exactly as long as its Chinese line, and a click or Esc still skips the film.
  The lines were translated and reviewed like the rest of the text. Seen in the game from a new game.
- Seven batches without a saved review (2026-11-30): the 735 lines of batches 46, 47, 63, 65 (game
  data) and 1030, 1032, 1034 (recipe names), whose reviewers had judged every line right but could
  not save, were read again line by line, as the owner asked. Every recipe, blueprint and bead row
  was compared with the English name of the thing it makes or holds (697 rows, none differs). Two
  wordings changed, in 30 rows: the two head pieces 青冥束 and 皓月束 were "Sash" and are "Hair Tie"
  (a sash is worn at the waist, and each stands in its set beside a robe and trousers), and 抗穴珠
  was "Seal Resist Bead" and is "Acupoint Seal Resist Bead", like the resistance it raises.
- Requirements of a manual (2026-11-30, found in a shop while taking pictures of the layout limits):
  "Required:" stayed Chinese when a manual asks for an attribute and an art (感知128 拳法60); the
  patterns for these glued texts now know the seven attributes too ("Required: Perception 128, Fist
  Technique 60"). That line then shrank by itself beside a large "Owned: 0": a text the game fills
  piece by piece (`SetVar`) is now measured again with its value in it, and boxes tied by a rule's
  `group` are measured together, so both lines share one size and grow back for the next manual
  (`SizeMatch.Refill`). `drive.ps1` has a `wheel` step.
- Layouts made for English (2026-11-30, asked for after the layout limits were shown: smaller text
  where needed, larger panels):
  - The detail panel of an item, a manual or a piece of equipment follows what it holds
    (`src/BS_UI_EN/DetailPanel.cs`, feature `detail-panel`). The effect list is as high as its rows,
    the description gets the room it needs, and the panel grows downwards by what is missing, by up
    to 300 px, with its frame, its Value line and its buttons. A panel that would leave the screen
    is moved up, at first only as far as the row of icons at the top; a description that still does
    not fit goes to 23 px, then the panel may reach the upper edge, then the text goes to 20 px.
    Two or more requirements get a row of their own under "Owned". A panel whose text fits looks
    as the game made it, and the same panel goes back to its own shape for the next thing it
    shows. The game shows these panels at 1, 0.8 and 0.7 of their size, scaled about their middle,
    and grows the pinned one in from nothing: the panel's upper edge is held where the game put it
    at every scale. Seen in the game: shop (long effect list, two requirements, the longest item
    description), pack, equipment page beside the mouse and pinned, a recipe (unchanged).
  - The three round tags at the head of a manual are 52 px circles instead of 40; the name beside
    them is measured again when the tags appear (`SizeMatch.Again`), or a long word was cut in two.
    "Equipment 1" and "Equipment 2" are 156 px buttons instead of 112.
  - The tooltip of an attribute is broken into lines of about equal length once it is wider than
    640 px, and its frame is as high as the lines (rule field `wrapOver`).
  - Life skill tree: the names are 14 px on up to two lines instead of 10 px on one. A name over 15
    letters is broken at the space nearest its middle, never before the number that ends it (rule
    field `breakOver`; the game's own line ends leave such a number alone on the second line, and
    a no-break space does not hold it).
  - Life skills on the attributes page: four columns of 88 px instead of 70, which takes
    "Blacksmithing 1" from 10 to 13 px (rule field `parent`: a place, a size or a scale for the
    component a text box lies in).
  - `tools/fgui_tree.py <Package> [<Component> ...]` prints the children of a FairyGUI component
    with place and size; dev command `detail` prints what the detail panel did last, and `sizes`
    prints what each box of a group needs.
- Martial arts page and martial art panel (2026-11-30, second pass over the layouts):
  - The detail panel of a martial art or an internal skill grows like the item panel
    (`DetailKFBase` in `DetailPanel.cs`). A description that lacks room first takes the room the
    effect list does not use, then the panel grows. Seen in the game with a twelve-line description,
    beside the mouse and pinned.
  - Its two round tags are 52 px circles like those of a manual, and its name may take two lines.
    The round tags of every detail panel have one text size (11, shown as 14); before, "Po" stood
    at 29 px in one panel and "Jianghu" at 14 in the next.
  - The slots an internal skill provides were three names in one 400 px row at 12 px (8 px beside
    the mouse). Two stand in the row and the third below the second: 20 px. The slot a martial art
    uses ("Minor Circulation" at 10 px, 6 beside the mouse) has 130 px at 16 px, and its number
    stands where the name ends (rule field `follower`).
  - Sect badges follow the sects' English names. The game shows the first character of a sect's
    name, and the run had translated each character by itself: River, Break, Vault, Hundred,
    Sovereign, Bi. They are Jianghu, Po, Qiong, Bai, Huang and Req. now (Podao, Qiongkong, Bailing,
    Huangyu, Requital), as Wu and Kun already were; the kind badge of Qinggong is Qing (rule field
    `words`: a set of whole texts and what stands in their place in one kind of box). Replaced
    the same day by three letters and a hover name, see the next entry.
  - The rings in the rows of the martial arts page: one text size (10) in the middle of the ring.
    Before, a row with Jianghu had 9 px at the ring's upper left and other rows 13. The ring beside
    the internal skill is 46 px instead of 33 with the word inside it (rule field `also`: a place
    or size for a box beside the text). A name over 22 letters in the list is broken at the space
    nearest its middle; "Soul" / "-Ferrying Art" began a line with a hyphen.
  - The quest type dot of the tracker is 34 px instead of 26 ("Main" was 10 px).
  - "Ability Bonus" showed the grade above A in Chinese (Agility 特): it is S.
- Badges of three letters with their full name on hover, and rows on one baseline (2026-11-30,
  third pass over the layouts, on the owner's word):
  - Every word in a round badge is its first three letters: sects Wuz, Kun, Req, Pod, Qio, Bai, Hua,
    Jia; kinds of martial art Int, Qin, Ult, Sab, Swo, Fis, Sta, Leg, Whi, Pal, Fin, Sou; elements
    Met, Woo, Wat, Fir, Ear, Non. This replaces Po, Qiong, Huang, Req. and Qing of the second pass
    ("What does Po mean?"). One text size, 14, in every badge: list rows, the ring beside the
    internal skill (16 in its 46 px ring), the 52 px tags of the detail panels.
  - While the mouse is on a badge, a small box under it gives the full name: "Podao Heavenly
    Palace", "Staff Technique", "Five Elements: Wood" (`Tip.cs`, feature "badge-tips"; rule field
    `tips` beside `words`: the name to show for each word of the game). Seen on the rows of the
    martial arts page, the sect ring, the tags of a panel beside the mouse and of a pinned one.
  - Text of different sizes on one row stood by its middle, so the smaller text looked lifted. Rule
    field `baseline` (the name of a text in the same panel) puts a text on that text's baseline,
    `baselineAt` on a height given in the panel. In the martial art panel: the slot name and its
    number beside "Uses:", the slot names beside "Provides:", "Damage Type" (was 7 px high), "Five
    Elements" and "Cooldown" beside "Attack Range:" (3 px), the Preview button (4 px low). In a
    manual's panel "Ability Bonus" and "Damage Type" share one size and one baseline (were 19 and
    15), as do "Attack Multiplier" and "Applicable Arts" in the equipment panel, and the names of
    the seven attributes stand on the baseline of their numbers.
  - Dev command `baselines` lists the one-line texts of a panel that share a row and whose
    baselines differ by 1 to 9 px; with a part of a path it prints each text's baseline. Looked at
    with it: martial arts, attributes, traits, items, equipment, a shop, storehouse, quest log, map,
    save and recipe screens. Left as they are: words inside rings (they stand in the middle of the
    ring), tabs of different sizes, and the rows of shop lists, where a one-line name stands 3 px
    above the price's baseline because names of two lines share the list and stand by their middle.
  - A text that stands in the middle of its box: FairyGUI keeps that shift in the line's own `y`,
    so the baseline is `line.y + line.baseline`; with `_yOffset` added the text came out 6 px high.
  - Fault of the first pass, found here: the panel of a letter, book page or case file has its line
    and description lower than an item's, and `DetailPanel` put them back to the item's places, so
    the text ran over the description. The panel's page is now watched: whenever other boxes show,
    the places the game gave are asked again (`Page`, `Leave`).
  - "Value: Priceless" ran out of the frame of the item panel: the Value line ends at a fixed place
    and grows to the left.
- Smaller description and effect text (2026-11-30, on the owner's word: "Description and ability
  effect text is pretty massive"): the effect rows of every detail panel are 24 instead of 28
  (`Common/SkillText`), the description at the foot 22 instead of 26 (`Common/DescriptionTxt`), a
  book page, letter or case file 24 instead of 30 (`Common/LetterText`). Owned, Required, Uses,
  Provides and Ability Bonus keep 26, the name its size. A panel beside the mouse shows them at
  0.8 or 0.7 of that. `DetailPanel` takes the description's size from the rule
  (`Layout.FontSizeOf`), so the panels grow less: the longest item description needs 199 px more
  instead of 290 and no smaller letters. Seen on item, letter, equipment, martial art and internal
  skill panels, pinned and beside the mouse. Not changed: the product description of the recipe
  screen and the skill tooltip of a battle (not seen this time).
- Spacing in the detail panels after the smaller text (2026-11-30, on the owner's word: "we should
  also adjust spacing"): the blocks of a panel follow each other instead of standing where the
  game drew room for five large rows. Effect rows are 2 px apart instead of 5 (`RowGap`), the
  empty row above the effect list is gone when none of the rows between head and list shows
  (`Kind.Between`, `Kind.Pull`), the line stands right under the last effect row and the
  description under the line. A pinned panel and the panel beside the mouse in a shop are as high
  as what they hold, down to 0.45 of the game's height (`MostShrink`, `Free`); a pinned panel
  stays in the middle of the screen. The panel beside the mouse on the character pages keeps the
  game's height, because it lies in a frame drawn for it (the room left is at its foot). On the
  martial arts page that frame stands right behind the pinned panel and is hidden while a shorter
  pinned panel shows (`Veil`). Found on the way: a box the game places per page of its panel
  remembered my place as the page's own, so an item opened after a letter stood 46 px higher each
  time; my moves no longer go into that memory (`_gearLocked`). Seen on item, case file, manual
  (shop), equipment, martial art, stance and internal skill panels, pinned and beside the mouse.
  Not changed: a letter or case file page (its text list keeps the game's height).
- Icons in the round badges (2026-11-30, on the owner's word: "make an Icon for all of these stats
  with an associated color and just use that (with a tooltip of course)"): the badge for a martial
  art's sect, kind and element shows a picture in its own colour instead of three letters, in the
  lists, the detail panels and the shop; the full name still shows on hover. 26 pictures in
  `art/badges` (8 sects, 12 kinds, 6 elements), made by `tools/build_badges.js` from the icons
  and colours named in `workspace/art/badges/SOURCES.tsv`. The icons are from Game-icons.net
  (CC BY 3.0; credited in THIRD_PARTY_NOTICES.txt). `Badge.cs` (feature "badge-icons"), rule
  fields `icons` and `iconSize`. The box keeps its three letters, not drawn; a badge whose picture
  is missing shows them again. Which icon and colour stands for what is the mod's choice.
- Four layout leftovers (2026-11-30, owner: "Fix these and show me the before and after"; pictures 16
  to 19 in the plan document). Quest tracker: the quest name is 20 px instead of 24 and the step
  17 instead of 20, and the list may grow to 760 px instead of 540: seven usual quests show without
  scrolling, and the longest step in the game (404 letters) shows whole with five more quests.
  Recipe screen: the tabs read at 18 px in a column drawn 1.1 times as large (about 20 px on the
  screen, was 13); for that the first tab says Smithing and Spiritual Qi stands on two lines; the
  recipe rows stand 8 px apart, so two two-line names do not run together. Character panel: the
  side tabs are 20 px (were 16): the label box is as wide as the frame, without the game's letter
  spacing. Shop: a panel beside the mouse ends above the Trade and Back buttons (`Floor` in
  DetailPanel.cs). New rule fields `listGap`, `listScale`, `listX`, `listY` (the list a box's row
  lies in) and `letterSpacing`.
- Word-wrap also handles a text the game fills piece by piece ({t1=..} with SetVar), such as a quest
  step in the tracker: a line end that fell before a comma ("True Lord Jile" / ", fooled you") is
  moved inside the piece, and the same piece set again gets the same line ends (Rewrap.cs).
- One text size in the detail panels (2026-11-30, owner: "Why is required line so big? Why is Owned
  so Big? Why is Ability Bonus so small? Let's avoid using auto-sizing text and instead try to find
  a consistent size and layout that reads well"; picture 20 in the plan document). Each head row of
  the item, equipment and martial art panels had shrunk to its own box (28 px where the box was
  wide, 12 where it was narrow). Now the name is 28 px on up to three lines beside the picture, and
  every other line is 22 px: Owned, Required, Ability Bonus, Damage Type, the slots, Cooldown,
  Attack Range and Preview, Five Elements, Attack Multiplier, Applicable Arts, the effect rows (were
  24), book and letter pages (were 24), the description and the Value. No box of these shrinks any
  more. The head rows stand one under the other, each fact at a place that holds its longest text,
  and a row that does not show takes no room (`Head` in DetailPanel.cs, a table of rows per kind
  of panel); the effect list starts under the last row and the panel grows as before.
- Layout: 170 rules, 31 of them from a measured fit pass over all 402 interface text boxes, the rest
  from looking at the game. A rule can give an `inset` for a title box that was made as wide as its
  button. A rule can also name the wording for its box, for a Chinese word that
  needs two English ones (the Equip button and the Equipment tab).

Known gaps:
- Pictures with Chinese painted in that are not redrawn: on the maps the emblems, couplets and
  calligraphy named under round 19 (the maps' signs were found by texture name; a sign with an
  unusual name can have been missed), the bounty notices flying through the story picture of the
  Linzhou gate. The opening film keeps its Chinese lines in the picture; English stands below them.
- In the game the check went as far as the first talk in the village, and one battle started from a
  dev command (skill panel, skill bar and tooltip, aiming hint, auto battle, battle log, win and defeat).
  Rounds 2 to 4 opened most other screens from code (see above). Rounds 5 to 8 added the search boxes, notices, gu rearing, trait tree, settings and credits.
  Round 9 added items and buffs in a battle, round 10 the Retreat button and the help pages.
  Not looked at: an item with two or more clauses in the battle log (the patterns are checked only
  outside the game), a retreat carried out and the headings "Crushing Victory" and "Tactical
  Retreat" on a real result (their widths are measured), and most maps (ten are visited at the
  spot where the player lands; signs painted into the scenery are pictures). Round 12 played the
  beetle battle and round 13 the quest tracker with quests switched on from code (they do not
  appear in the quest log's own list, whose steps were tried with `uiset`); not seen in the beetle battle: the skill buttons unlocked by the story (they were shown with
  `uishow`), a swap between two gu, and the last of the 2,021 choices beyond the longest one. Round 11
  played fishing, gu catching and the dice table from code; not seen there: gu insects on the
  catching screen and a cell with a caught one (none came in the forced run), the item button of
  the dice table, and the prompts with a controller.
- The game's text engine only wraps after a space. A word that follows a bracket or a hyphen is not
  a word to it and can be cut in two at a line end ("(" at the end of one line, "Self)" on the next).
  Shrinking boxes are guarded against it (SizeMatch), boxes that grow in height by the word-wrap
  feature, also in texts the game fills through a FairyGUI template ({name=value}).
- Dev commands: with `[Dev] Commands = true` in the config the plugin reads commands from a file
  beside the DLL (see `src/BS_UI_EN/Dev.cs`). Off unless set; it is for checking the mod.
- Layout limits that are left: the quest tracker scrolls beyond 760 px (more than about seven quests,
  or the longest steps together with many quests), and it stays on the screen behind the character
  panel, as in the game, where the name plate lies over its first lines.
- The rings in the rows of the martial arts page hold their words at 10 px: the rows stand ring to
  ring, so the rings cannot grow. The slot a manual uses, under its name in the item panel, is
  still small.
- A group of like boxes is as small as its longest label needs: the martial art kinds on the
  attributes page are 13 px. Shorter wording for the
  longest label of a group makes the whole group larger.
