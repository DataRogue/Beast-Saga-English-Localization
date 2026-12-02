# BS_Localization/tools

Maintainer tools. They read the game in place (`<repo>/..`, or `BS_GAME`) and write under `base_ref/` and
`gamedata/`, which stay out of git. Python 3.10+, with `UnityPy` (1.25.x) installed.

| Tool | Reads | Writes |
|---|---|---|
| `scan_assets.py` | Every Unity file and bundle of the main game | `base_ref/scan/strings.jsonl`, `components.jsonl`, `textures.jsonl`, `files.jsonl`. Resumable (`--seconds N`); `--only NAME...` re-reads named files |
| `dump_dialogue.py` | The Dialogue System databases in `sharedassets0.assets` | `base_ref/scan/dialogue.jsonl` |
| `dump_tables.py` | `StreamingAssets/*.bytes` (uses `nrbf.py`) | `gamedata/tables/*.json`, `base_ref/scan/tables.jsonl` |
| `dump_code_strings.py` | `il2cpp_data/Metadata/global-metadata.dat` | `base_ref/scan/code.jsonl` |
| `fgui.py` | `gamedata/fgui/*_fui.bytes` (the FairyGUI packages, extracted from `resources.assets`) | `base_ref/scan/fgui.jsonl` |
| `build_source.py` | All of the above, and `gamedata/language*.xml` | `base_ref/game_source.tsv`, `base_ref/source_stats.json` |

Order for a fresh dump: `scan_assets.py` (bundles first give the type trees it borrows for the player's own files, so
finish with `scan_assets.py --only sharedassets0.assets resources.assets`), `dump_dialogue.py`, `dump_tables.py`,
`dump_code_strings.py`, `fgui.py`, `build_source.py`.

Not a tool yet: extracting `gamedata/fgui/*.bytes` and `gamedata/language*.xml` from `resources.assets` was done by
hand (TextAssets whose bytes start with `FGUI`, and the three `language*` TextAssets). It becomes part of the update
routine in step 4.

How the readers cope with missing type trees: the player's own `.assets` files carry none. `scan_assets.py` reads the
class from each MonoBehaviour's fixed header, borrows the type tree of the same class from a bundle where one exists,
and otherwise falls back to a scan for length-prefixed strings. `dump_dialogue.py` reads the databases by layout
(`int id, int fieldCount`, then fields of `title, value, type, typeString`).

## Step 2 tools

| Tool | What it does |
| --- | --- |
| `apidump/` | .NET 8 console tool. Reads the interop assemblies BepInEx generates (`BepInEx/interop`) and prints types and members, so the game's API can be read without running it. `apidump <game> list <asm regex>`, `types <asm regex> <type regex>`, `find <member regex>`. Output used so far is kept in `base_ref/api/` (untracked). |
| `publish.py` | Copies the built `BS_UI_EN.dll`, `workspace/text/*.tsv`, the font bundles with their licences and `workspace/layout.json` into `<game>/BepInEx/plugins/BS_UI_EN`. `--remove` takes it out. |
| `build_font_bundle.py` | Packs a `.ttf` from `workspace/fonts` into `workspace/fonts/bundles/<name>.bundle`, the form the plugin can load (see docs/GAME_API.md, "Fonts"). Needs UnityPy. |
| `build_code_patterns.py` | Turns the templates in the game's code that have English (`{0}升为{1}级`) into pattern rows, `workspace/text/patterns_code.tsv`. Run it again after the strings change. |
| `export_art_sources.py`, `build_art.py` | Pictures with Chinese painted in: the first writes the game's own pictures to `base_ref/art`, the second draws the English versions into `workspace/art` (hint boxes, clock faces, tags). The plugin swaps them in while the game runs. Neither folder is in git. |
| `fix_hours.py` | Rewrites the English of the texts that name one of the twelve old hours (子时, 辰初, 午正) as clock times ("at 7 AM", "midnight"), the owner's choice. The wording is a hand-made table inside the tool, one entry per row, found by a hash of the Chinese. Works on `workspace/text/strings*.tsv` in place, can be run again, `--check` only reports, and it names rows that still need an entry. The clock pictures in `build_art.py` show the same times. |
| `dev/cycle.ps1` | On the Windows PC: build the plugin, publish it, start the game through Steam. It refuses while the game runs ("NOT BUILT: the game is running"); `-Kill` closes a game you started yourself first, `-NoStart` leaves the game closed. `dev/shot.ps1 <bundle or none>` does the same after setting the Latin font. `dev/game.ps1 start|stop|front` handles the game alone. |

Build on Windows (needs the .NET SDK, 8.0 works):

    dotnet build tools\apidump -c Release
    dotnet build src\BS_UI_EN -c Release

## tools/translate: the step 3 pipeline (pilot state)

Order of work for a batch of text:

1. `extract_terms.py` lists names and terms with their use counts (cast, places, arts, system words, mined words) under `base_ref/pilot/terms/`.
2. Proposal batches fill `glossary/proposals/out_*.tsv` (brief: `card/glossary_brief.md`). The arbiter's rulings go in `glossary/rulings.tsv`; `build_glossary.py` merges both into `glossary/glossary.tsv` and lists disagreements.
3. `make_chunks.py pilot` cuts chunks of about 35 lines with context, following the conversation links (`dump_dialogue.py` now reads links, conditions and scripts).
4. `settle_chunks.py` appends the settled English of the glossary terms each chunk uses.
5. Translate, review and referee follow `card/translator_card.md` and the three `card/prompt_*.md` briefs. `check_output.py` checks every result file (line numbers, tags, placeholders, line breaks, leftover Chinese).
6. `referee_input.py collect` gathers the lines the reviewer changed; `referee_input.py apply` writes the final table.

Chunks, results and the final table hold game text and live under `base_ref/pilot/` (not in git). The paths inside `card/prompt_*.md` are relative to the repo root.

`check_terms.py` lists settled terms whose English is missing from a line (one chunk before review, or a whole final table). The review brief runs it first. A glossary column `alt` can hold other accepted forms.

Animal family names are written as the English animal word (owner ruling, 2026-11-29): `glossary/families.tsv` lists each family name, its old pinyin and its English. After `build_glossary.py`, run `family_names.py glossary glossary/families.tsv glossary/glossary.tsv`; `family_names.py lines` rewrites already translated tables the same way. `build_glossary.py` also lists proposals that contradict a ruling (a longer term that holds a ruled term but not its English).

Several chunks per agent run: `batch.py make translate|review <name> ...` writes one input file with the house card and the chunks (for review also the translator's lines and the term check), the agent answers in one JSON file, and `batch.py check` splits it into the usual per-chunk result files and checks each. Briefs: `card/prompt_translate_batch.md`, `card/prompt_review_batch.md`. Measured on nine pilot chunks at three per run: about 52,000 tokens per chunk for translate plus review, against about 139,000 one chunk per run.

Known gaps: ordinary place words carried as map labels need their own glossary category; the glossary has no `alt` forms yet, so the term check also questions good wordings; family names that only hint at the animal (藏, 金, 竹, 松 and others) stay pinyin until the kind is checked against the art; larger batches than three are untested.

## Full run (step 3)

- `translate/full_chunks.py` cuts the whole game into `base_ref/run/chunks/` and `base_ref/run/manifest.tsv`
  (stage 1 character names, 2 game data, 3 quests, interface and books, 4 story).
- `translate/plan_batches.py <manifest.tsv> <batches.tsv>` groups chunks into runs (about three chunks each).
- `translate/run.py prep translate|review <first> <last>`, `todo <role> [stage]`, `status` drive the runs from
  `batches.tsv` in a work folder that holds `cj/ ct/ settled/ out/ prompts/ card/`.
- After a stage: `referee_input.py collect/apply`, then `check_names.py` (a name must carry the English of a shorter
  name it contains) and `harmonize_input.py` (sibling names listed together for one referee pass), then
  `feed_glossary.py <final.tsv> <proposals.tsv>` so later stages get the names as settled English.

## Looking at the game without playing up to a screen

`dev/tour.ps1 <part> <prefix>` visits the screens from code and saves `staged/shots/<prefix>_<screen>.jpg` (parts: give, char, shop, misc, gu, catch, fish, battle, dice; start from the first room after Continue; "catch" works once per game start, "dice" changes the map). Dev command `menu` prints the state of the mod menu. Dev command `doors` lists the doors of the loaded maps and their entrance arrows (`doors all` also the doors switched off, `doors long` their room names, `doors layers` the sorting layers and the top-most pictures); `doorsre` makes the arrows again. Dev command `shop` prints both sides of an open shop (kind of each row, the Kind lists, the trade's balance), `buyall` presses Buy All, `kinds` lists the game's names of the kinds of martial art. `dev/idle.ps1` prints the PC's idle time and the program in front: check it before drive.ps1 clicks. `dev/dev.ps1 "<command>" ["wait 1500"] ...` sends dev commands one by one and prints each reply once it is written.
`dev/drive.ps1` sends clicks and keys to the game, and only while its window is in front. `dev/grab.ps1 <name>`
saves a picture of the game window to `staged/shots/<name>.jpg`, in front or not. `dev/look.ps1 <name> "<dev
command>" ...` sends dev commands (also `"wait 1500"`), saves a picture, and prints the texts on screen with
their size, box and place (`uitext`) and what the plugin logged as untranslated. It needs no input focus.

Screens open from code with `call OpenUIManager <method> <arguments>`: `OpenTimeFast true false` (after
`lua UnLockTime()`), `OpenSmith true false null`, `OpenSmithSkill true false`, `OpenDissolve true false`,
`OpenMission true false`, `OpenMap true false`, `OpenSaveData true false 0`, `OpenGallery true false`,
`OpenWheel true false`, `OpenWareHouse true false null`, `OpenOpenLock true false 1 1 3 3 null`, and
`EscQuitPanel` to close. A shop: `lua OpenShop('<its Chinese name>')`. Another map: `lua GoOtherMap('<name>')`.
A talk from anywhere in the story: `conv <conversation title> <entry id>`, then `continue` and `stopconv`.
Companions and items: `lua FriendAdd('langyuan'); AwardItem('<name>', 3)`. A battle with the preparation
screen: `send EnterBattleFullSelectFriendCanCheTui <the same argument as battle>+null+conversTitleCheTui+entryIdCheTui`,
then `uiclick BattlePrepareOver<Common/SureBtn>`. In PowerShell a Lua string goes in single quotes.

Notices and smaller screens (round 7): `ShowLevelUp 3 4 2 1 1`, `ShowWuxingUp 2`, `ShowFriendLove <name> 5`,
`ShowLeftDownKFExpUp <art> <exp>`, `ShowLeftDownKFLVUp <art> <level>`, `ShowTip2 <text>`, `OpenBeetle true false`
(gu rearing), `OpenKungfuTypeLevelUp true false 1 1 5`. Things to fill the screens with: `lua AwardMake('<recipe>')`,
`AwardEquip('<name>', 1)`, `AwardKongFu('<name>')`, `AwardChong('<gu>')`, `AwardChongPot('<jar>')`. Fishing, gu
catching, the dice table and the beetle battle need data objects; rounds 11 and 12 below open them.

Two more dev commands help when a screen will not show a state by itself. `uiset <end of a box path> = <text>`
writes a text into the boxes on screen whose path ends that way (`\n` for a line break), to try a long word or a
wrap. `probe watch <Type> <Method>` counts the calls of a game method and shows the last arguments (`probe` reports,
`probe off` ends it); the search fix was found with it. `sizes` also lists the boxes whose line ends were moved.
`drive.ps1` knows the key `BACK` (backspace) for emptying a search box.

`uishow` lists the hidden children of what is on screen and `uishow <end of a path>` shows one, for a state the
game only shows under a condition that is hard to reach: `uishow BtnRun<Battle/Btn1>` is the Retreat button of a
battle started with `send EnterBattleFullSelectFriendCanCheTui ...`. More screens: `OpenGameEnd true` (game over),
`OpenDesk true false`, `OpenHelp true false 钓鱼` and `OpenHelp true false 抓蛊虫` (the two help pages, which are
the textures `fishjiaocheng` and `guchongjiaocheng`; drag inside the page to scroll it).

Fishing, gu catching and the dice table (round 11). Their logic classes are no Unity components, so `call` and
`get` cannot find them by themselves: `probe watch <Class> <Method>` (or `probe block`, which also stops the
method from running; only for methods that return nothing) remembers the object once the method has run, and
`call <Class> <method>` then works on it. Properties are reached as `call <Class> get__X` / `set__X <value>`.

- Fishing: `lua AwardItem('木钓竿',5)`, `lua AwardItem('蚯蚓鱼饵',5)` (more: 紫竹钓竿, 竹钓竿, 粗铁钓竿, 奇珍鱼饵,
  混合鱼饵, 米虫鱼饵), then `probe block FishGoUILogicResident OnExitCollider` (the screen closes itself at once
  when the player is not at a pond), `call SaveFishData OnShowFish`, wait 3 s, `call FishGoUILogicResident
  OpenGamePanel`. Rod label (560,98), Lure label (480,156), Start (970,557). A catch without playing:
  `call FishGoUILogicResident set__HPSpeedReduce -3`; the stun prompt: `call FishGoUILogicResident SetJump true`.
- Gu catching: `lua AwardItem('蜂蜜虫饵',10)`, `open gu 3` (three kinds of gu at equal odds), wait 3 s. The bait
  list is filled by `call BeetleCatchUILogicResident GetEatItem` (after a `probe watch BeetleCatchUILogicResident
  OnClickFood` and a click on the bait label at (440,195)). `call BeetleCatchUILogicResident RendererCatchTip`
  fills the prompt, `uishow ResultPanel<AmbrosiaBeetleCatch/ResultPanel>` shows the result panel. After
  `ToClose` the screen does not open again until the game is started again. The real catching places are
  switched off by a task condition and do nothing.
- The dice table: `lua GoOtherMap('息宁城')`, wait 12 s, `open gamble 5000`, `lua AwardItem('铜钱', 5000)` for
  coins to bet. Small plate (530,380), Big plate (1390,370), a number (1050,245), "Place Your Bets!" (958,938),
  then a click on the die to go on.
- `near <object>` puts the player in the middle of an object's first 2D collider.

The beetle battle (round 12): `lua AwardChongPot('1虫罐-毒')`, `lua AwardChong('固定_裂金蝉')` (also
`'固定_蚀骨蝶'`), for the medicine buttons `lua AwardItem('蛊药', 3)` and `lua AwardItem('好蛊药', 3)`, then
`open beetle 100` (the number picks the enemy from the gu kinds in memory; 100 is a strong one that lets a fight
last, 1 a weak one), wait 3 s. Awards are not saved, so give them again after a restart. Click "Choose Gu Insects
to Deploy" (662,435) and the first gu (625,292). Attack (1367,747), Now! (1524,747), Dodge! (1367,820), Rally!
(1524,820), Gu Medicine (1680,747), Good Gu Medicine (1680,820), Auto (1325,683), Concede (1700,686) and its
Confirm (814,560), the help page "?" (177,844), closed by a click outside. The skill buttons are locked at the
start of the story: `uishow Btn1<AmbrosiaBeetleBattle/SureBtn>` to `Btn5` show them.

A long choice: `conv 熊追风 2011`, then `continue`, shows the longest choice of the game (306 letters) in the
talk box. `base_ref/scan/dialogue.jsonl` gives a conversation's title and the entry that leads to a choice.

Quests (round 13): `lua SetQuestState('<quest name>', 'active'); SetQuestEntryState('<quest name>', 3, 'active')`
puts a quest and one of its steps into the tracker at the left edge (names and steps: the `item` rows of
`base_ref/scan/dialogue.jsonl`; a group of each kind: `支线给老人送货`, `杂项强盗头子`, `猴千冲二阶段`). Such a quest does
not appear in the quest log's list; `uiset <Mission/ChapterContent> > title =    <Chinese step>` sends a text
through the same path as a step of the log. A text with `[var=...]` in the game's data reaches the screen with
the number already in it, so its row never matches: it needs a line in `workspace/text/patterns_game.tsv`.
The tracker only takes up a quest switched on from code after the quest log was opened and closed once
(`call OpenUIManager OpenMission true false`, then `call OpenUIManager EscQuitPanel`). The longest steps of the game
are steps 8 to 13 of `b拨云见日` (step 12 has 404 letters). The rule field `listHeight` lets the tracker's list grow
with its quests (round 23); `uikids MainBottom/MissionPanel>` prints its height.

Longest texts (round 17): `lua AwardItem('书_小说第三章真', 1)` (a book page of 7,099 letters), `'失踪案件卷宗'` (case
file), `'6瘅熄映红'` (longest item description), `lua AwardEquip('7无限拳套', 1)` (gloves that fit three art kinds),
`lua AwardKongFu('5催破')` (longest art description, three element lines with a per-level formula),
`'4醉八仙棍法'` (a long art name). The pages: `call OpenUIManager OpenItemBag true false`, then the side tabs at
(1844,611) Equipment and (1844,715) Martial Arts; rows of a list start at (1027,250) and are 52 px apart; `drag x1 y1
x2 y2` in drive.ps1 scrolls a text. `uitext` prints a filled box as its template (`{t2=...}`), so look for a list
row by its path, not by its words. In patterns `{{1/}}` gives each character of group 1 by itself, joined with "/".
A layout rule can carry "find" and "put" to change a piece inside whatever text comes.

Shops, storehouse, quest log (round 18): a shop of each kind: `lua OpenShop('五子寺全武功轻功3')` (manuals with a
requirement and three tags), `'牛大力的铁匠铺'` (recipes), `'喵金贵的典当铺'`, `'黑市鲨鱼3'`, `'观星塔七曜宫环佩商店'` (the longest
shop name; paid in jade pendants). `hover 1300 228` in drive.ps1 shows the detail panel of the first row; Back is at
(1057,959). The storehouse: `call OpenUIManager OpenWareHouse true false null`. The quest log: `call OpenUIManager
OpenMission true false`; its list stays empty for quests switched on from code, so a long name is tried with
`uiset <Mission/ChapterItem> > title = 皇羽谷-仙人抚顶，怜尔长生`. `uikids <path end>` lists the boxes inside a panel
with place, size and whether they show. Layout rules: "endBefore" (names of boxes beside the box; while one shows,
the box, which needs a "width", ends left of it), "parentHeight" (the scroll area around a text), "valign".

Badges and baselines (2026-11-30): rule fields "words" and "tips" (a short form and a hover name for each word the
game shows in one kind of box; `tips` in the dev file prints how many boxes carry a name and the last one shown),
"baseline" (the name of a text in the same panel whose baseline this text takes) and "baselineAt" (a height in the
panel, for a text inside a sub-component). `baselines` lists texts on one row whose baselines differ; `baselines
<part of a path>` prints each text's baseline. Without the mouse: `uiclick <KungFu/KFBase>` pins the first row of the
martial arts page, `uiset <Common/CostTake> > cost1 = Minor Circulation` puts a long slot name beside "Uses:".
A letter panel to check the pages of the item panel: `lua AwardItem('失踪案件卷宗', 1)` (its Value is "Priceless").

Spacing in the detail panels (2026-11-30): `DetailPanel` places list, line and description one after the other and
makes a free panel (pinned, or beside the mouse in a shop) as high as its content; `detail` in the dev file prints the
last pass (list height needed and drawn, description height and room, how far the list was pulled up, how much the
panel grew or, negative, shrank). To check a page change: pin an item, a case file and the item again; "grown by" must
be the same both times.

Badge icons (2026-11-30): a `words` rule may also carry "icons" (the same texts and the name of a picture in
workspace/art/badges, without .png) and "iconSize". To change an icon or a colour, edit SOURCES.tsv in that folder and
run `node tools/build_badges.js` (needs Node with playwright; it fetches the icon from the game-icons repository), then
name any new author in src/BS_UI_EN/THIRD_PARTY_NOTICES.txt. `tips` in the dev file also counts the badges that show
a picture.

Signs on the maps (round 19): `python tools/build_signs.py` draws the English signs into `workspace/art/textures`
(`--sheet staged/review/x.png` adds a before/after sheet, `--only a,b`, `--export a,b` fetches more of the game's
pictures by texture name into `base_ref/art/signs`). Three tables in the tool: `SIGNS` (framed plaques: the panel
is found by itself, `BOXES` gives it by hand), `OTHER` (cloth, stone, boards: a rough box around the letters, turned
or upright, options "disc", "light", "soft") and `DIAMONDS` (hanging signs rebuilt as one board). It prints the
capitals' height of every sign at the size the maps show it (0.64) and marks those under 10.5 px. To see a sign in
the game: `lua GoOtherMap('五子寺')`, then `sprites pai` (or `tiles pai`) lists the pictures shown with their places
and `goto x y` puts the Player there. A town builds its shops only when the Player walks up to them, so most shop
signs are not listed from the landing spot. Places seen: gate of Anju City (539.9 -234.5), Wuzi Temple
(-11.6 455.8), the stone of the Kunlun Divine Cult (141 -295), the inn tag in Guanglin City (673.9 185.6).

Recipes (round 20): `call OpenUIManager OpenSmith true false null` opens the recipe screen anywhere; its tabs are
at x 403 and y 240 (Blacksmithing), 318, 396, 474, 552 (Cooking), 630, 708 (Special), the first row of the list at
(630,233). It is empty until recipes are learned: `lua AwardMake('56盘龙亮银枪配方'); AwardMake('12淡糟香螺片配方')`. A
recipe's name is its level, the product and 配方; the 300 of them are the rows of the text tables whose Chinese
starts with a number and ends in 配方, and each award shows a notice for about a second, so wait before looking.
Long ones per tab: `70天龙圣甲配方`, `100千机变配方`, `70凤翎裤配方`, `22十香软筋散配方`, `50熊猫仙人的药膳大餐配方`,
`5天命抛锅甲众筹配方` (the longest description), `3阴阳九转十二重天配方`. The craft of a recipe (1 blacksmithing, 2 crafts,
3 weaving, 4 healing, 5 cooking, 6 spiritual qi, 7 special) stands in the game's `MakeDataSet` objects in
`sharedassets0.assets`, after the two names and the level and rank. In `workspace/layout.json` only the first rule
that fits a box is applied: a rule for one button must repeat the fields of the general rule for its kind.

Long lines in the talk box (round 16): `conv 守宫岛其他交互点 6` is the longest line of the game (699 letters, ten
rows), `conv 无名山庄 1615` has eight rows. The dev command `talk` prints what the `talk-scroll` feature saw last
(letters written, heights of the line, the list and the box, the row it moved to).

Notices of story commands (round 15): the Lua functions the talks call (`AwardItem`, `AwardEquip`, `AwardExp`,
`AwardKongFu`, `AwardInKongFu`, `AwardKongFuSkill`, the `AwardFriend...` forms, `AddFriendLoveNum`, `AwardPro`,
`AwardLifeExp`, `AwardWuXueExp`, `AwardChong`, `AwardChongPot`, `AwardMake`, `AwardBox`, `FriendAdd`, `FriendLeave`)
can be run with `lua ...` and the game's Chinese names; the notices they show are then in `logs/seen.tsv`.
Never run `Achievements(...)` (it unlocks a real Steam achievement) and do not run `SaveData()` without need.

Coverage without the game (round 14): `python3 tools/check_coverage.py [--list]` looks up every shown text of
`base_ref/game_source.tsv` and every line and choice of `base_ref/scan/dialogue.jsonl` (the game's own form, with
its CR LF line ends) the way the plugin does, and prints what would stay Chinese. `tools/translate/hole_chunks.py`
makes chunks for such lines from the chunks that show them as context, with the English of the lines around. A book
page is seen in the game by giving its item (`lua AwardItem('书_牛大力的日记', 1)`, `'书_未寄出的信件'`, `'泛黄的日记'`),
`call OpenUIManager OpenItemBag true false` and a click on the item.

A fourth check, for sameness (GitHub issues 6 and 7): `python3 tools/qa_text.py` writes `staged/qa/report.tsv` with
(1) check choices (`（判定：X N）`) whose English differs before "(Check: ...)" or from the plain sentence, (2) texts that
differ only in a number and read differently, (3) a small letter after an ellipsis, anywhere (strict since 0.1.4, GitHub issue 27: no exception for a pause
inside a sentence); `--apply-ellipsis` writes the capitals of (3). Run it
after any change to the tables; it should report 0, 1 (one long line kept on purpose) and 0.

A fifth check, for names (GitHub issues 13 and 16): `python3 tools/qa_names.py` (`--list`, `--accept`). Names that
differ only in a part mark (上 / 下, 其一 / 其二, 第N章) must have one English shape; short names that differ in one
character must share their English words. Honest twins stand in `glossary/qa_names_accepted.tsv`; a new group or a
changed one fails the check until it is fixed or accepted.

Finding a kind of problem instead of one case (2026-11-30):

- `logs/glued.tsv` (plugin folder): every text the mod put together from pieces because no row and no pattern
  stood for it. `logs/untranslated.tsv`: a text or a piece without English. `logs/overflow.tsv`: every text that
  is cut, shrunk below 80 %, outside its button or over another text. All three are written while anyone plays.
- `tools/make_cases.py` writes made-up filled texts for every row with a number slot, every code template and
  tip into the plugin folder; the dev command `selftest` sends them through the lookup in the running game;
  `python3 tools/make_cases.py --read` (in the VM, not in the PC console) reads the result and writes
  `staged/qa/selftest.txt`.
- `tools/dev/tour.ps1 <part> <prefix> -hover` puts the pointer over everything on every screen it photographs.
- Dev commands: `tr <text>` says how a text is translated (row, shape, pieces, none) and logs nothing.
- `tools/release.py` refuses to package unless check_coverage, qa_text, qa_names and the self test pass.

Dev commands added with the issue work: `uiprop <path end of a panel> | <child or .> | x= y= w= h= rot= pivot=a:b
scale= vis=` tries a layout on what is on screen before it becomes a rule or code; `convs <part of a title or an
id>` lists conversations, and `conv <title> <entry>` then `continue` plays one from an entry (a line over a
full-screen picture: start at the entry whose sequence shows the picture); `fit`, `arranged`, `font` and
`fontkill` report on listFit, on Arrange.cs and on the Latin font. A save is loaded from the pause menu with
`key ESC`, a click on Load Game (958,483), on a save, and `uiclick SurePanel<SaveData/PopUp> > Sure<Common/EmptyBtn3>`:
the one way to see what a load does to the mod (issue 10).

Three more checks of the English tables, all without the game (rounds 21, 24, 25):
`python3 tools/audit_names.py [n]` lists names that longer lines write differently,
`python3 tools/lint_text.py [--list <kind>]` looks for leftovers (Chinese letters and punctuation, broken tags and
number slots, doubled words, stray spaces), and `python3 tools/audit_templates.py [n] [--show <part of a shape>]`
lists sentences the game repeats with one name changed ("使用后可以学会制作X的配方。") whose English has more than
one shape or does not use the name's own English. Most hits of the first and third are harmless (articles,
plurals, internal titles). A text can be seen through the plugin without its screen:
`call OpenUIManager OpenMission true false`, `uiset <Mission/ChapterContent> > title = <Chinese text>`, then
`uitext Mission/ChapterContent` prints the English the plugin put there.

Checking the tables without the game: `problems()` of `tools/translate/check_output.py` over every row of
`workspace/text/strings*.tsv` (the only findings are the rows whose Chinese has a line break between two
letters, and the padded "Rebind").

Two cautions. `uiclick` matches the END of a path and can press a button of a panel that is hidden (the main
screen keeps a hidden confirm box with the same button names): click by place when two could match. After a
change to a row with a `{0}` slot, run `python3 tools/build_code_patterns.py`, or the game keeps the old wording.

`tools/export_art_sources.py` also writes the pictures of the `Gamble` package; the plates are drawn by
`plate()` in `tools/build_art.py`, which takes the brush character out by growing from the middle of the disc.

Items in a battle (round 9): an item's data name is not its shown name; it often has a number in front and its
use behind, for example `lua AwardItem('5大力丸', 3)`, `'1金疮药回春气血'`, `'1止血丹治疗流血'`, `'3安神丹治疗疯狂'`,
`'1七厘散回复真气'` (one `AwardItem` in each `lua` line). The names are the name strings of the item objects in
`sharedassets0.assets`. To use an item in a fight it must lie in a battle slot: open the Items page (key I) and
drag the item onto a slot with `drive.ps1 "drag x1 y1 x2 y2"`, then confirm the quantity box. In the battle the
Items button opens the six slots; click an item, then the fighter.

With `[Dev] Commands = true` in `BepInEx/config/bs.ui.en.cfg` the plugin reads one line from
`BepInEx/plugins/BS_UI_EN/dev_command.txt`, runs it and writes what it found to `dev_out.txt` beside it
(`src/BS_UI_EN/Dev.cs` lists the commands). The game keeps running behind other windows, so this works without
taking the screen. A battle, for example:

    lua AwardInKongFu("1田园经"); AwardKongFu("1江湖棍法"); AwardEquip("1短铁棍", 1)
    parent Battle_XCZAshouBBone hexingxiaocunzhuangCorrect/Battle
    move Battle_XCZAshouBBone Player 3 0
    battle Battle_XCZAshouBBone+null+conversTitleSuccess+entryIdSuccess+null+conversTitleFail+entryIdFail
    call BattleManager SetAuto true

List fields (2026-11-30): beside "listHeight", a rule may give "listGap" (the room between two rows), "listScale",
"listX" and "listY" for the list its box's row lies in, and "letterSpacing" for the box itself. A rule with "find" and
"put" does not let later rules apply, so its layout fields go into the same rule. Recipes for the recipe screen:
`lua AwardMake('<level><name>配方')` (about one second per notice), then `call OpenUIManager OpenSmith true false null`
and a click on a tab (the list is empty until then); the rows are in order of level. `sizes` in the dev file also lists
the line ends word-wrap moved, with `{name}` before one it moved inside a piece of a template.

Head rows of the detail panels (2026-11-30): the owner wants no auto-sizing text. The rows between the name and
the effect list get their size from rules (22 px, autoSize Both, one line) and their place from the table `Head` of
their kind of panel in DetailPanel.cs (a row lists its boxes with a start x or the box they follow); a new fact
needs a rule for its size and a cell in that table. A button's word (Preview) gets its size there too, because the
game writes a button's title size after the rules have run. A label whose size a rule changes keeps its old box
until its text changes: use the width of the letters (`WidthOf`). Text boxes in these panels turn about their middle
(pivot), so a box that sizes itself moves when its text changes: place it after the text is written. Dev `detail`
shows "head rows N".

The game only starts a battle whose setup object (`...BBone`) is switched on in the loaded map: `find Battle_`
lists them, and `parent` and `move` bring one that is off to the player. A martial art needs an internal skill
equipped before it can be slotted.

## Second pass of 0.1.2 (GitHub issues 17 to 25)

- Map labels: `python3 tools/build_maps.py [--only map,map] [--sheet folder] [--find]` redraws the paper tags painted
  into the map pictures (`base_ref/art/minimaps/minimap_<map>.png`, exported by texture name) from
  `glossary/map_labels.tsv` (map, a point inside the tag, the Chinese, the English, a strip by hand where the paper
  is shaded). `--find` lists the maps that carry tags. See one in the game: `lua GoOtherMap('禾兴城')`, key M.
- Signs by content: a sign's picture can be named after its words (gongzhenglianming, hafu, linzhoucheng), so a
  search by name parts (pai, bian, qi) misses it. `staged/review/sweep32.py` exports every board-shaped picture of
  the map bundles that is not redrawn yet; look at the contact sheets, add what carries words to `build_signs.py`.
- Context of a line: `python3 tools/dialogue_context.py <Chinese> [--depth 2] [--max 3] [--exact]` prints the nodes
  that lead to a dialogue line or choice, the choices beside it and the nodes after it, with the current English.
  Use it before any line or choice is translated again or reworded.
- Pictures lost in the game: dev commands `texkill` (dispose of the mod's pictures as the game does), `texkill native`
  (destroy the Unity textures), `texkill hold` (keep them dead for 6 s, for a screenshot), `tex` (repair counts).
- `workspace/text/patterns_before_code.tsv`: patterns that must win over the ones made from the game's code
  (text files are read in name order).
- `qa_names.py` check 3 (kinds): a name ending in a weapon word must say that weapon in English.

## The context review (0.1.3)

The owner's rule: a line or a choice is translated with the lines before it, the lines after it and every choice
beside it in view. `staged/review/context_audit32.py` lists the story lines the full run translated without that
view (`staged/qa/context_gaps.tsv`). `staged/review/ctx33_make.py` turns the list into review sheets, one block per
point of a conversation (before / here / then, each line with its English); `staged/review/ctx33_apply.py` applies
what the review found, with a backup and a change list (`staged/review/ctx33_changes.tsv`).

- `python3 tools/dialogue_context.py <Chinese>` shows one line in its place.
- `python3 tools/qa_terms.py` checks the names of `glossary/terms_one_name.tsv` inside sentences: every text that
  holds the Chinese name must hold its English name. `python3 tools/qa_terms.py <Chinese>` shows how the texts
  word a name now, to choose the name before it goes into the list.
- `tools/qa_text.py` rule 4: a check result reads (Check passed), (Check failed), (Stat succeeded), (Stat failed).
- `tools/release.py` gate 5 runs check_coverage, qa_text, qa_names, qa_terms, qa_choices and wants a fresh self test.

Since 0.1.4 (GitHub issues 26 to 28):

- `python3 tools/qa_choices.py` reads every choice that starts with a bracket: inside the brackets only the first
  word and names keep a capital. Names are the glossary names whose Chinese stands in the same text, quoted
  spans, and the lines of `glossary/choice_case_keep.tsv` (`word`, `name`, `rx`). `--apply` writes the small
  letters and logs them to `staged/qa/choices_applied.tsv`; read that log, a name the lists do not know is
  lowered too.
- `glossary/terms_one_name.tsv` has two more kinds of row. `case<TAB>Chinese<TAB>English`: wherever the Chinese
  stands, the English keeps exactly these capitals (Censor, Wedge, Dragon Qi: terms the game highlights).
  `ok<TAB>hash`: this text is right as it is (the first 12 hex digits of the SHA-1 of its Chinese). `staged/review/em34_scan.py` lists highlighted terms that
  are written with other capitals somewhere; plain words among them (docks, starlight) are not for the list.
- Overflow kind GROW: a fixed box with "name + number" of one or two digits whose text would be cut with three
  digits. Size boxes with the largest value the game can show, measured in the game (dev command
  `uiset <path end> = <a real game text with 100>`), never with a sample of one digit.

Since 0.1.5 (GitHub issues 29 to 40):

- Painted Chinese is looked for in every map picture, whatever its shape. `staged/review/sweep35.py` exports the
  map pictures of 24 to 700 px a side that no sweep exported before into `base_ref/art/sweep35` and makes contact
  sheets; `staged/review/ruler35.py <out.png> <names>` shows pictures enlarged with a pixel ruler, to read the
  box of the letters for `OTHER` in `tools/build_signs.py`; `staged/review/pairs35.py <out.png> <names>` shows
  before and after. New option word "dark" in `OTHER`: the ink is the dark part of what was found (cloth with
  bright folds). A sign is painted only when its capitals reach about 6 px on the map screen; the comment in
  `OTHER` lists what was left for that reason.
- When a map tag, a place name and a sign name the same building, they carry the same English word. To compare:
  the tags in `glossary/map_labels.tsv`, the place names in the text tables, the sign words in `build_signs.py`
  by map (the texture scan says which map holds which sign).
- A layout made on the player's page is tried on a companion's page too (dev command
  `lua FriendAdd("langyuan")`, then the companion's name on the character page), and a list or a name is tried
  with the longest value the game has (`uiset <path end> = <a real game text>`).
- A text that a script command shows is no row of any database: `python3 tools/qa_script_names.py` reads the
  script of every dialogue entry and lists the shown texts without English (`--all`: every command with Chinese
  arguments); add a command to `SHOWN` when the game shows its argument. In the release gate.
- `python3 tools/qa_fgui_strings.py` reads the whole string table of every FairyGUI package and lists texts with
  Chinese and no English; `glossary/fgui_not_shown.tsv` (optional) holds what is never shown. In the release gate.
- A row whose Chinese begins or ends with a space is also known by its bare form (`TextStore.ByCore`), because
  the cutter of glued texts cuts at spaces. A line that is glued from such words gets a pattern in
  `patterns_game.tsv` when the pieces would not read as a sentence (the battle log).
- A layout is tried in every state of its row: with and without points to spend, with and without an equipped
  art. `overflow` lists as UNDER a text that overlaps a button or a control that is hidden at the moment
  (known by design: the effect lines `<Common/SkillText> > title`, which the game switches between two forms).
- A box whose content the game counts shows the game's count. The slot boxes of the martial arts page are as
  high as their slots; the panel is a scroll pane, the lists in it are not (dev command `uikids <path end>`
  prints "scrolls: at … of …, view …" for a scroll pane). To try: `lua AwardInKongFu("5太极心法")` gives a skill
  with 7 / 3 / 5 slots, click it in the list, Equip.
- `lua AwardPro("悟性", 1)` shows the notice of an attribute going up; `lua AwardExp(30000)` the level-up notice.
  The light patch behind a line of the notice holds about 175 px of dark text.
- `tools/build_code_patterns.py`: before a mark goes into `DEBUG`, read every template it throws out.
