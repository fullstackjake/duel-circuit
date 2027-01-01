# Modding Duel Circuit

You can change a lot of Duel Circuit without touching its code. Add decks, ban lists, portraits, card backs,
duel mats and map pictures through your `mods` folder, and write new characters and story scenes as plain text.
This guide says where each thing goes and what the files look like.

- [Rules for mods you share](#rules-for-mods-you-share)
- [The mods folder](#the-mods-folder)
- [Decks](#decks)
- [Extra ban lists](#extra-ban-lists)
- [Portraits and expressions](#portraits-and-expressions)
- [Character card backs](#character-card-backs)
- [Duel mats](#duel-mats)
- [Map pictures](#map-pictures)
- [Card pictures and art styles](#card-pictures-and-art-styles)
- [settings.txt](#settingstxt)
- [Characters](#characters)
- [Story scenes and other game data](#story-scenes-and-other-game-data)

## Rules for mods you share

What you do on your own computer is up to you. Anything you share with others, or send to the project, follows these
rules:

- **No card art.** Card pictures belong to Konami. Never share them, put them in a mod, or attach them to an issue.
- **Original characters only.** No characters from the anime, manga or other games.
- **No real people.** No real people's names or likenesses, including tournament players. Credit for real decklists
  goes in a sources file (as [decks/history/SOURCES.md](../decks/history/SOURCES.md) does), never in the game.

[CONTRIBUTING.md](../CONTRIBUTING.md) has the full rules for contributions.

## The mods folder

The game creates your `mods` folder the first time it starts. Your save, your decks and your own files all live there.

| Where the game runs | Your `mods` folder |
|---|---|
| Mac app | `~/Library/Application Support/YgoCampaign/YgoCampaign/mods` |
| Windows game | `%USERPROFILE%\AppData\LocalLow\YgoCampaign\Duel Circuit\mods` |
| Unity editor | `mods/` at the top of the project |

To open it on Windows:

1. Press **Windows key + R**.
2. Paste the Windows path from the table and press **Enter**.

To open it on a Mac:

1. In Finder, choose **Go → Go to Folder** (Shift+Cmd+G).
2. Paste the Mac path from the table and press **Return**.

What goes where inside it:

| Path in mods | What it holds | Made by |
|---|---|---|
| `save/profile.txt` | Your campaign save (plain text, with a `.bak` of the last one) | The game |
| `decks/` | Your decks (`.ydk`) | The game and you |
| `replays/` | Saved replays; `replays/recent` keeps the last 30 duels | The game |
| `settings.txt` | Card picture folders | You |
| `cards/images/` | Your card pictures | You, or **Import Cards** in the main menu |
| `cards/hd/` | Bigger (HD) card pictures | You, or **Import Cards** |
| `cards/styles/<style>/` | Other art styles of cards | You |
| `cards/back.png` (or `back.jpg`) | Your card back and the fallback for characters without one | You, or **Import Cards** |
| `card-backs/<id>.png` | [A CPU character's card back](#character-card-backs) | You |
| `cards/art-styles.txt` | Which style each card shows | The game |
| `lflists/` | Extra ban lists (`.conf`) | You |
| `portraits/` | Portraits and expressions that replace or add to the game's | You |
| `mats/` | Duel mat pictures | You |
| `map/` | Circuit map region pictures | You |

Make any folder that isn't there yet. Close the game before you change files, then start it again to see the change.

For decks, portraits, character card backs, mats and map pictures, your file wins over the game's file of the same name.

To try a mod without touching your save, start the game with a different `mods` folder. It starts with a fresh save in
that folder.

On Windows, open the `Duel Circuit` folder in File Explorer, type `cmd` in its address bar and press **Enter**. A
Command Prompt opens in that folder. Paste this and press **Enter**:

```
"Duel Circuit.exe" -mods "%USERPROFILE%\Desktop\test-mods"
```

On a Mac, paste this into Terminal and press **Return**:

```bash
"/Applications/Duel Circuit.app/Contents/MacOS/Duel Circuit" -mods "$HOME/Desktop/test-mods"
```

Always give `-mods` a full path, like the ones above. The Mac app ignores a relative one.

## Decks

Decks are `.ydk` files, the same format EDOPro and most deck builders use, so decks from those work here too.

- **Your decks** go in `mods/decks/`. They show up in Free Duel and the deck editor. Only files directly in that folder
  are read, not subfolders.
- **Replacing a built-in deck:** a deck in `mods/decks/` with the same file name as a built-in one (for example
  `warriors.ydk`) replaces it in the game. Saving a built-in deck in the editor does exactly this.
- **Importing:** the deck editor also takes a YDKE link or `.ydk` text pasted from the clipboard (**Import**).

A `.ydk` file is a list of card ids (the card's 8-digit passcode, the number EDOPro uses), one per line, under `#main`, `#extra` and `!side`:

```
#created by Duel Circuit
#about Lord of D. and the Flute call Blue-Eyes from your hand.
#main
89631139
89631139
89631139
#extra
!side
```

Lines starting with `#` are notes. EDOPro ignores them, and Duel Circuit reads a few:

| Line | What it does |
|---|---|
| `#about <text>` | How the deck works, shown in the deck editor |
| `#era <year>`, `#tier <text>`, `#why <text>` | A historic deck's story, shown in the deck editor |
| `#banlist <list name>` | The ban list the editor picks when it opens the deck, e.g. `#banlist TCG April 2005` |
| `#starters <id> <id>...` | Cards you marked as starters for the opening-hand odds |
| `#campaign` | A campaign deck (built from your collection); the game writes it |

**Built-in decks** live in the project's `decks/` folder: the starter decks and other built-in decks directly in `decks/`, the historic
tournament decks in `decks/history/`, the shop's structure decks in `decks/structure/`, and the Back Alley's in
`decks/alley/` and `decks/headliners/`.

**Recipes.** If you work from your copy of the project from GitHub, you can write decks by card name instead of id
(needs Python 3 and [BUILDING.md](BUILDING.md) steps 1 and 2). A recipe file (see `decks/recipes/starters.txt`) has `deck: <path>`, any `#note` lines, then `main:`, `extra:`
and `side:` sections of `<copies> <card name>` lines. This turns it into `.ydk` files and checks every name:

```bash
python3 tools/build_deck.py decks/recipes/starters.txt
```

It reports unknown names and Main Decks outside 40 to 60 cards, and writes nothing if anything is wrong.

## Extra ban lists

Put `.conf` files in `mods/lflists/` (make the folder). They use EDOPro's ban list format, so EDOPro's own lists work.
Your lists appear in the deck editor's ban list choice next to the game's.

```
#[My lists]
!My Format 2026
#Forbidden
55144522 0 --Pot of Greed
#Limited
70368879 1 --Upstart Goblin
#Semi-Limited
12580477 2 --Raigeki
```

- `!<name>` starts a list. One file can hold several lists.
- Each card line is `<card id> <copies allowed>`: 0 Forbidden, 1 Limited, 2 Semi-Limited. Anything after the number
  is a comment.
- A line `$whitelist` makes it a whitelist: only the listed cards are allowed.
- Lines starting with `#` are comments.

## Portraits and expressions

Each duelist has a portrait: a PNG with a transparent background, named after the character's id (the file name of
their profile, see [Characters](#characters)). The game's are in the project's `art/portraits/`. They're trimmed to the
figure, with no empty border, so their sizes vary: most duelists' portraits are about 1200 x 1500 pixels (from about
860 to 1850 wide and 1210 to 1840 tall), and the Back Alley regulars' faces are 1000 x 800. Trim yours to the figure
too, or it will look smaller than the others.

To replace one, or give a portrait to a character who has none, put `<character id>.png` in `mods/portraits/`. For
example, `mods/portraits/vera.png` replaces Vera's.

Portraits show in story scenes, on versus screens, on the duel board's player panels, and in the campaign's lists.

**Expressions.** During a duel a duelist's face changes for a moment when something big happens. Put these next to
the portrait (same size, same framing):

| File | When it shows |
|---|---|
| `<id>_smug.png` | They bring out a big monster or hit you hard |
| `<id>_hurt.png` | They take a big hit |
| `<id>_desperate.png` | Their LP falls to 1000 or less |

A character without one keeps their normal portrait. [docs/dev/EXPRESSIONS.md](dev/EXPRESSIONS.md) says what to draw.

## Character card backs

To change Kit's card back, put an original PNG in `mods/card-backs/kit.png` and restart the game. For another
duelist, use their [character id](#characters) as the file name. All anonymous Back Alley regulars share
`mods/card-backs/alley-grunt.png`. The shipped backs are 590 × 860 pixels. The game scales each back down
as needed to fit 236 × 344 pixels in memory and leaves your file alone.

You'll see the back on the CPU's hidden hand, Deck, Extra Deck and set cards. In a tag duel, the Deck changes
when a partner takes over. A card already set keeps its owner's back. Replays use the recorded characters and
the backs you have installed now.

If the game can't read your PNG, it tries the character's built-in back, then the
[standard back](CARD-PICTURES.md#the-card-back). Your own cards still use `mods/cards/back.png` or `back.jpg`.
Without either file, your equipped Road back takes priority over the standard back in duels you play.

## Duel mats

The duel mat is the picture behind the field. Each side has its own. Put a PNG or JPG in `mods/mats/`, named after
who it's for:

| File | Whose side |
|---|---|
| `<character id>.png` | That character's side, whatever deck they play |
| `<deck name>.png` | Anyone playing that deck (the `.ydk` file name) |
| `you.png` | Your side |

A picture replaces the mat the game paints in code. [docs/dev/MATS.md](dev/MATS.md) has the size (2048 x 768) and the
look of each boss's mat. The painted signature mats (colors and a motif per boss) are listed in `campaign/mats.txt`.

## Map pictures

The campaign's circuit map has one region per difficulty band. Each is painted in the game, and the project ships a
picture for each in `art/map/`. To replace one, put `<band>.png` or `<band>.jpg` in `mods/map/`. The band names are:

```
beginner  novice  intermediate  advanced  expert  master  gauntlet
```

A band can also have a picture for each part of the day: `<band>-morning.jpg`, `<band>-afternoon.jpg`,
`<band>-evening.jpg` and `<band>-late.jpg` (or `.png`). The map shows the one for the current part of the day as it is,
with no colour over it; a band without one keeps its plain picture under the day's colour wash.

[docs/dev/MAP.md](dev/MAP.md) describes each region.

## Card pictures and art styles

The game ships no card pictures. Adding your own, using an EDOPro install's pictures, HD picture folders, art styles
(`mods/cards/styles/`) and a card back are all in [CARD-PICTURES.md](CARD-PICTURES.md).

Card pictures are for your own computer only: never put them in a mod you share.

## settings.txt

`mods/settings.txt` holds the card picture folders. Every other setting is changed in the game's **Settings** screen
and saved by the game itself.

```
# Lines starting with # are comments. "~" means your home folder.
edopro_pics: ~/ProjectIgnis/pics
hd_pics: ~/Pictures/card-pictures-hd
hd_pics: /Volumes/External/more-pictures
```

| Line | What it does |
|---|---|
| `edopro_pics: <folder>` | An EDOPro install's `pics` folder. Without it, the game looks for EDOPro in your home folder (`~/ProjectIgnis`, `~/Applications/ProjectIgnis`, `~/Downloads/ProjectIgnis`, `~/Games/ProjectIgnis`) and in `/Applications/ProjectIgnis` |
| `hd_pics: <folder>` | A folder of bigger card pictures. Add one line per folder |

[CARD-PICTURES.md](CARD-PICTURES.md) explains how the game picks between folders.

## Characters

Characters are part of the game's data, not your `mods` folder. There are two ways to change them:

- **No building needed:** edit the copy inside the game you downloaded. The characters are in this folder:

  | | Characters folder |
  |---|---|
  | Windows | `Duel Circuit\Duel Circuit_Data\StreamingAssets\personalities\` |
  | Mac | `Duel Circuit.app/Contents/Resources/Data/StreamingAssets/personalities/` |

  The next version of the game replaces these files, so keep a copy of your changes. On a Mac, right-click the app and
  choose **Show Package Contents** to get inside it. Changing files inside the app may make macOS say the app is
  damaged; [BUILDING.md's Troubleshooting](BUILDING.md#troubleshooting) has a Terminal line that fixes that.
- **From the project's source:** change them in your copy of the project from GitHub and play them in the Unity editor
  or a build of your own ([BUILDING.md](BUILDING.md)).

Each character is one `.profile` file in `personalities/`. The file name is the character's id (`vera.profile` is
`vera`). Here is Vera's, shortened:

```
# Relentless beatdown. Attacks into set cards and trades happily.
name: Vera
title: the Vanguard
aggression: 0.95
caution: 0.05
patience: 0.3
spending: 0.75
skill: 1.0
decks: warriors, classic, dinosaurs-rage
intro: I run traps. I just never wait for them. Hit me if you can.
rematch: Round two. Same plan: hit you until you fall.
win: Pressure wins duels. Remember that.
lose: You held the line. Next time I hit harder.
partner: Partners! Good. I hit first. You hit second. Nobody waits.
look: Athletic young warrior-type in a red jacket with rolled sleeves.
ladder: 5
signature: Gearfried the Swordmaster
summon: Here comes the hammer!
strike: Feel that? That's pressure.
hit: Ha! Is that all you've got?
danger: I'm not done. Not even close.
```

Each line is `key: value`. A `#` starts a comment, so don't use `#` in a line of dialogue. Keys the game doesn't know
are skipped.

| Key | What it is |
|---|---|
| `name`, `title` | Shown as "Vera, the Vanguard". When a duel is watched, the board's small tags show the first word of `name` in capitals, up to 8 letters (a longer one is cut to 7 and "…"). A leading title such as Captain or Professor is skipped (the list is `OwnerTags.Titles`). `harness --board-words-test` checks that every character's tag is distinct |
| `decks` | Their own decks, by `.ydk` file name, separated by commas (Free Duel offers these first). A character with none of their decks in the game doesn't appear |
| `intro` | What they say before a duel |
| `rematch` | What they say the second time you meet them in the same circuit (optional) |
| `win`, `lose` | What they say after they win or lose |
| `partner` | What they say the first time they're your tag partner (optional) |
| `summon`, `strike`, `hit`, `danger` | Duel lines: a big summon, hitting hard, taking a hit, falling to 1000 LP. Repeat a key for more lines; one is picked each time |
| `look` | What they look like (for the character list and portrait artists) |
| `ladder` | Their place in the campaign order. Leave it out (or 0) for a character outside the campaign: they're open in Free Duel from the start |
| `signature` | Their signature card's name: your gift the first time you beat them |
| `aggression`, `caution`, `patience`, `spending` | How they play: numbers from 0 to 1 (below) |
| `skill` | Kept for mods and the harness's `--profile-skill` studies: the game doesn't read it (below). Every shipped profile says `1.0` |

How the four numbers change their play:

| Number | Low | High |
|---|---|---|
| `aggression` | Only attacks clear wins, summons defensively | Swings into set monsters, takes even trades |
| `caution` | Ignores your set Spell/Traps | Plays around them, sets monsters |
| `patience` | Uses disruption on your first play | Saves it for your strongest play |
| `spending` | Hoards removal and Extra Deck plays | Spends them freely |

Personality changes *how* a character plays, never *how well*: every CPU seat in the game plays at full strength (skill
1.0: its deck's playbook and turn planner always on), whatever the profile's `skill:` line says. The line stays readable so
old profiles and mods load, and the harness's `--profile-skill` studies play it (below 0.5 a character makes random
choices, at 0.5 or more it uses its deck's playbook, at 0.9 or more it also plans its turns ahead). To make a character
easier, give them a weaker deck.

A new character with a deck and no `ladder` line shows up in Free Duel. Putting them into the campaign means editing
`campaign/circuits.txt` too. The top of that file explains its format.

To see how a character plays against the standard CPU duelist, run the harness from your copy of the project from
GitHub (needs the harness: [BUILDING.md](BUILDING.md) steps 1–4, Mac only):

```bash
dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --styles --games 300
```

It plays every character against the balanced CPU and prints, for each, win rate, attacks per turn, monster sets,
disruption used, Extra Deck summons and game length.

## Story scenes and other game data

These are game data too, so you edit them the same two ways as characters. In the downloaded game, the `campaign/`
files are in the `campaign` folder next to `personalities` (the same updates replace them, so keep a copy). The
`art/` pictures are easiest to change in your copy of the project from GitHub.

| File | What it holds |
|---|---|
| `campaign/story.txt` | The story scenes: when each plays, where, and who says what. The top of the file explains the format |
| `campaign/circuits.txt` | The circuits, their matches and the Tag Cups. The top of the file explains the format |
| `campaign/guests.txt` | The special guests. The top of the file explains the format; [a guest a secret opens](#secrets-data) |
| `campaign/mats.txt` | The painted signature mats |
| `campaign/covers.txt` | The Album's covers: name, how it is earned or bought, price and a one-line look. The top of the file explains the format. Covers are drawn in code from the look line, so a new cover is a new block; a new material word needs code |
| `campaign/spreads.txt` | The Album's themed spreads: title, curator, when each opens, its note and done lines, and 8 to 12 slots, each a rule on one line (`set:LOB rarity:common`, `race:dragon rarity:ultra+`, `sig:vera`...). A spread fills by itself and pays only a stamp (and, with `pays: cover:<id>`, an earned cover). The top of the file explains the format. A new spread is a new block; a new rule word needs code. `hidden: yes` keeps a spread [off the shelf until it opens](#hidden-spreads-data). `--album-test` fails on a bad file, an unknown curator or cover, a slot with no way to get it, or a `card:` slot before its card is in the shop |
| `campaign/shop.txt` | What the shop's people say, including lines for a day of the week (see [the week's data](#the-week-at-guss-data)) and [hints for secrets](#shop-hints-and-line-numbers-data) |
| `campaign/calendar.txt` | The week at Gus's: the day's time, each day's name and Pick rule, the events and their costs, the Saturday counter pack, and the challenge rules (`daily-min`, `weekly-min`, `week-cap`). The top of the file explains the format; [details below](#the-week-at-guss-data). A missing file turns the week off, and nothing else changes |
| `campaign/daytime.txt` | The parts of the day at Gus's: their names and start times, the map's colours, who keeps which hours, the events that start only in some parts, and Last call's and Overtime's rules and prices. The top of the file explains the format; [details below](#the-parts-of-the-day-data). A missing file or a problem in it turns only the parts of the day off; the calendar keeps running |
| `campaign/shop-hours.txt` | The shop's lines by part of the day, and Gus's lines for Last call and Overtime: the format of `shop.txt` plus an `at:` line. [Details below](#the-parts-of-the-day-data). A missing file adds no lines |
| `campaign/weekend.txt` | Gus's Weekend Cup: its seats, rounds and top four, the rooms with their entry, pay and packs, the first-title tokens and the sweep pack. The top of the file explains the format; [details below](#the-weekend-cup-data). A missing file or a problem in a block turns only the cup off |
| `campaign/gem-tiers.txt` | The Grading Desk's gem tiers: which printings are tier A or B. The harness writes it; [details below](#the-grading-desks-gem-tiers-data). A missing file makes every printing tier C |
| `campaign/road.txt` | The Borrowed Road: its deck pool, towns, house champions, posters, boons, bus stages, fares, ranks, Mabel's souvenirs, the keepsake rewards and Kit's lines. The top of the file explains the format; [details below](#the-borrowed-roads-data). A missing file shuts the mode, and nothing else changes |
| `art/backdrops/<place>.png` | Story backgrounds use 16:9 PNGs at 1920 × 1080 or larger. The game dims them to 62% and draws a fallback when a file is missing. |
| `art/backdrops/bus-0.png` through `bus-5.png` | Kit’s six restoration stages appear in both story scenes and the Road. Each missing stage has its own fallback. Leave the sign blank and centred at (1002, 241) on a 1920 × 1080 canvas. From stage 2 the game draws “9 DEPOT” there. A single `bus.png` is ignored. |
| `art/coin/you.png`, `them.png` | The coin toss's two faces |

A story line is `<speaker>: <text>`, where the speaker is a character id, `partner`, or `-` for narration:

```
scene: my-first-scene
when: level:5
old-gus: Level five already? The regulars are talking about you.
vera: Talking. Not worried.
```

After editing the story, check that every scene's trigger and speaker exist (needs the harness: [BUILDING.md](BUILDING.md)
steps 1–4, Mac only):

```bash
dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --campaign-test
```

It prints its checks and ends with `All campaign checks passed.` (or how many failed, with `FAIL` beside each).

### The Grading Desk's gem tiers (data)

A copy that has slabbed a 9 gets a gem roll for a 10 on every regrade. Its printing's tier sets the odds: A is 1 in 20 a try
(sure by try 30), B is 1 in 40 (sure by 65), C is 1 in 65 (sure by 100). `campaign/gem-tiers.txt` lists the printings:
one line each, `<card code> <rarity> <A|B> <DP per pull>`, for example `10000 StarlightRare A 73600`. A printing that isn't
listed is tier C. The game reads the file at start, so restart after you edit it.

Don't edit the lines by hand. The tiers come from the packs' prices and odds, so regenerate the file after the card or
pack data changes (needs the harness: [BUILDING.md](BUILDING.md) steps 1-4, Mac only):

```bash
dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --gem-tiers --write
dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --gem-tiers
```

The first writes the file. The second checks it against the card data and exits with 1 if anything differs.
Add `--show 10000,89631139` to print those cards' printings and tiers.

### The Borrowed Road's data

`campaign/road.txt` is read by `Road.Parse`. One fact to a line, `key: value`, fields split by `|`, `#` starts a comment.
A bad line is named in `Road.Problems` (it never stops the game); `--road-test` fails on any problem.

| Line | What it says |
|---|---|
| `deck: <slug> <style> <mechanic> <easy 0\|1> <uses>` | A deck in the pool. It needs a rating in `campaign/deck-ratings.txt`, a `.ydk` in `decks/`, and an era (from `campaign/history.json`, or an `era:` line). A deck with a character of the same id (`personalities/<id>.profile`) can sit at a seat; one without is wall-only. It is rentable when its average game is at most 14 turns |
| `era: <slug> <year>` | An era for a deck `history.json` doesn't date |
| `name: <slug> \| <text>`, `how: <slug> \| <text>` | The name and the "how it plays" line for a deck `history.json` doesn't have |
| `out: <slug> \| <reason>` | A deck kept out of the pool |
| `host: <character>` | Kit: the last stop's seat. Needs a profile |
| `town: <name>` | A town. At least 5 |
| `champion: <id> \| <town> \| <bus stage>` | A house champion (stop 3): a seat deck and its town, and the bus stage they arrive at |
| `poster: <id> \| <name> \| <bus stage> \| <constraint> \| <line>` | A run's theme. The constraint clauses are listed at the top of the file |
| `boon: <id> \| <name> \| <bus stage> \| <text>` | A boon's name, words and the bus stage it arrives at. The eight ids are fixed in code |
| `bus: <stage> \| <DP> \| <what it adds>` | One of the 5 bus stages. All five are needed |
| `fare: <base> <per rank>`, `spare: <rank> <miles percent>` | The fare, and Kit's spare seat |
| `miles: <kind> <base> ...` | The Miles per win (`low high third champion kit postcard`) and `step`, the percent added per rank |
| `rule: <key> <values>`, `base:`, `rank: <n> \| <edits> \| <words>` | Rank 0's numbers, and what each rank changes. The keys and edits are at the top of the file |
| `pin: <price>`, `souvenir: <back\|tint\|frame> \| <id> \| <name> \| <price> \| <opens> \| <look>` | Mabel's stand. `opens` is `kitwins N`, `clear N`, `runs N`, `secret <id>` (a back or a tint, price 0: [a secret gives it](#secrets-data)) or `-`. Every other item needs a price above 0. `look` is colours and a motif word for a pattern the game draws; it takes no picture |
| `safe: ...` | The authored fallback route, checked on load |
| `reward: <rank> \| <passcode> \| <Rarity name> \| # <card name>` | The keepsake for the first clear of a rank. A rank with no line has none |
| `pool: <name>`, then `speaker: text` lines | Line pools: `road-kit`, `road-kit-double`, `road-kit-fallback` (Kit's last-stop lines) and `stand` (Mabel's) |

`personalities/mabel.profile` is Mabel, who runs the souvenir stand. She isn't a duelist: she has no portrait and no
campaign place (`ladder: 0`). Kit's profile is `personalities/kit.profile`.

**Story triggers.** A scene in `campaign/story.txt` can use these `when:` values:

| Trigger | When it plays |
|---|---|
| `road` | The first time the campaign screen opens with the Road open (Kit's invite) |
| `roadclear:<0-10>` | A rank is cleared for the first time (Kit's postcard) |
| `roadchamp:<id>` | A house champion's stop, before the versus |
| `roadchampbeat:<id>` | That champion beaten |
| `bus:<1-5>` | A bus stage paid for |

`<id>` is a `champion:` line's id. A scene with a `bus:` trigger is set at the `bus` place by default; any scene can
name `place: bus`. Besides the usual tokens, a Road scene can use `{deck}`, `{deck2}` and `{town}`. The game fills them
for Kit's last-stop lines and for a house champion's scene (`{town}` and `{deck}`). Anywhere else they read "that
deck", "the other deck" and "the last town". A Road scene must not give a card (`{card}` or `{set}`): `--campaign-test` fails on it.

**What is safe to change.** The `reward:` cards, the towns, the posters, the words of the boons (not their names), and the prices
(fare, bus stages, pins, souvenirs). After any change, run `--road-test` and `--road-check` (see
[DEVELOPING.md](DEVELOPING.md#the-harness)). Rank rules and deck tags move how hard the Road is: `--road-check` fails when a
route breaks the rules, and `--arbitrage` fails when anything on the Road pays DP. The Road never pays DP, EXP or ordinary
cards. Its opponents always play at full strength: don't weaken them.

### The week at Gus's data

`campaign/calendar.txt` is read by `CalendarSchedule.Parse`. One fact to a line, `key: value`, fields split by `|`, `#`
starts a comment, weekdays are `mon tue wed thu fri sat sun`. A bad line is named in `CalendarSchedule.Problems` (it never
stops the game); `--calendar-test` fails on any problem. A missing file, a file with a problem, or one that fails `Check`
against the circuits and the Library keeps the week off. See [The week at Gus's](CAMPAIGN.md#the-week-at-guss) for how it
plays.

**A Tag Cup that isn't there.** An `event:` line whose `tagcup:` name is not in `campaign/circuits.txt` is a note, not a problem.
The game drops that event, logs it, and the rest of the week runs. So a mod can take a Tag Cup out, or bring an older
`circuits.txt`, and keep the calendar. The log says:

```
calendar.txt: event back-room: no Tag Cup Back Room Doubles: the event is dropped
```

A `library:` name that doesn't exist is still a problem, and turns the week off.

| Line | What it says |
|---|---|
| `rule: day-time <2-8>` | Time in a day. Default 4 |
| `rule: closeup-after <1 to day-time>` | Time to spend before Close up is offered. Default 1 |
| `rule: event-duels <3-12>` | How many of one event's duels a day it holds the day for. Default 8 |
| `rule: first-day-until <circuit name>` | The circuit a new save's first day waits for |
| `rule: pick-off <0-30>`, `rule: pick-packs <0-20>` | Percent off Gus's Pick, and how many single packs a day get it. 15 and 10 |
| `rule: tournament-price <100-300>` | The Tournament Pack's price, as a percent of a booster of its year. 150 |
| `rule: daily-min <1-12>` | Counted duels in a day before a daily challenge pays. 2 |
| `rule: weekly-min <1-100>` | Counted duels in a week before the weekly challenges pay. 20 |
| `rule: week-cap <100-5000>` | The most DP the challenges can pay in a week. 1500 |
| `day: <weekday> \| <name> \| <line>` | The chip's name (at most 18 characters) and its tooltip line (at most 70). One per weekday |
| `pick: <weekday> \| <rule> \| <reason>` | Gus's Pick for that day. Rules: `newest`, `back`, `rarity`, `house`, `circuit`, `any`. The reason is at most 60 characters and can use `{year}`, `{set}` and `{circuit}` |
| `event: <id> \| <target> \| <cost> [\| <weekdays>]` | An event. The cost is 1-4 time, or `day` for the whole day. With weekdays, its unwon matches start only on those days |
| `product: <id> \| tournament \| <name> \| <limit a day>` | A counter product. `tournament` sells the latest tournament set dated by the shop's year |
| `only: <weekdays> \| product:<id>` | The days a product is sold |

Event targets: `tagcup:<Tag Cup name>`, `tagcup:*`, `library:<cup name>`, `library:*`, `everyera`, `locals`,
`bracket:brawl`, `bracket:midnight`, `bracket:invitational`, `road`, `capsule` and `guest:<id>` (a guest in
`campaign/guests.txt`: [its weekdays](#secrets-data)). A named target wins over `*`. Anything no event names is a single
duel and costs 1.

**Change a day.** Edit its `day:` and `pick:` lines. Every weekday must keep a `day:` line. A day with no `pick:` line
uses the rule `any`.

**Add an event.**

1. If it is a new Tag Cup, Library cup or bracket of a kind the list above names, add one `event:` line. Give it a new
   one-word id, its target and its cost.
2. Run `dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --calendar-test`. It must end with no failures.
3. A new kind of activity (say, a Season weekend) needs a small code change first: its result branch must pass an event
   id, and `CalendarEvents.InProgress` must learn when it is finished. Then add its target to the list and one `event:` line.

`Check` refuses a weekday gate on anything the campaign needs to move on: a Library cup, the Every Era final or a Tag Cup
a circuit requires. Today no Tag Cup is required (see `docs/dev/TODO.md`), so a gate on a Tag Cup is allowed.

**The shop's days.** Two things in `campaign/shop.txt` use the week:

- A pool can carry `day: <weekday>[,...]`. It plays only on those days, and never while the week is off. Without the line it
  plays any day.
- The hook `dayturn` plays one line from Gus (or whoever the pool names) each time the campaign screen shows a new day.
  Give each weekday its own `pool: dayturn` with a `day:` line. Several eligible pools draw from all of them.

```
pool: dayturn
day: sun
old-gus: Sunday. Quiet. Slow games by the window, and nobody rushes you.
```

A scene in `campaign/story.txt` with `when: calendar` plays once, at the save's first day turn.

**What is safe to change.** Names, lines, Pick rules, event costs, `day-time`, the prices and the challenge rules (within the checks below). After any change, run
`--calendar-test` and `--arbitrage --only Calendar` (see [DEVELOPING.md](DEVELOPING.md#the-harness)). Time itself never pays
DP, and Gus's Pick is the only discount; `--arbitrage` fails when any loop gains DP.

### The parts of the day (data)

`campaign/daytime.txt` is read by `DaytimeSchedule.Parse`, beside `campaign/calendar.txt`. Same shape as the calendar's file:
one fact to a line, `key: value`, fields split by `|`, `#` starts a comment, weekdays are `mon tue wed thu fri sat sun`. See
[The parts of the day](CAMPAIGN.md#the-parts-of-the-day) for how it plays.

| Line | What it says |
|---|---|
| `slot: <id> \| <name> \| <from> \| <line>` | A part of the day. It starts once `<from>` time of today is spent. The first has `from` 0 and the rest rise. The last runs to the end of the day (past `day-time` too) and must start at most at `day-time` minus 1. The name is at most 12 characters, the line at most 70. The game reads the line but does not show it anywhere yet |
| `look: <slot> \| <wash #RRGGBB> <alpha> \| <shade> \| <pip #RRGGBB>` | The map's colour over each band picture: a wash (a colour at an alpha of 0 to 0.40), then a shade (black at 0 to 0.50). The pip is the colour of the chip's current pip. One line per part |
| `hours: <character id> \| <slot>[,<slot>...] [\| <weekday>,...]` | Who is in at Gus's in those parts (on those weekdays, if given). Presence and lines only: nobody's duel, partner or counter waits on it |
| `slot-event: <event id> \| <slot>[,<slot>...] \| <cost>` | An event of `calendar.txt` whose new entries start only in those parts, at this cost (1-4, or `day`) instead of the calendar's. Something already under way finishes in any part, on any day, at this cost |
| `rule: first-light <slot or off>` | The part First Light is offered in. `off` turns it off |
| `lastcall: <kind> \| <weight> \| <percent off> [\| <weekday>,...]` | A Last call kind: how often it is drawn, how much it takes off, and the days it may be drawn. See [Last call and Overtime](#last-call-and-overtime-data) |
| `overtime: <band> \| <DP>` | Overtime's price when that is the highest band you have reached |
| `rule: lastcall <slot or off>`, `rule: overtime <slot or off>` | The part Last call and Overtime are offered in. `off` turns each off |
| `rule: lastcall-packs`, `rule: binder-min`, `rule: binder-max` | Pack count and binder size. See below |

The shipped file has four parts (Morning from 0, Afternoon from 1, Evening from 2, Late from 3), one `look:` for each, nine
`hours:` lines, and `slot-event: midnight-open | late | 1`. It also holds the `rule:`, `lastcall:` and `overtime:` lines of
Last call and Overtime, [below](#last-call-and-overtime-data).

**What a problem does.** A bad line (a wrong shape, a number out of range, a second line for the same thing, an unknown part
named by another line, a `slot-event:` on a Library cup, the Every Era final or a Tag Cup the campaign needs, an `hours:` id
that is not a character) is a problem. Any problem turns the parts of the day off: the chip shows no part, no hours, no
First Light, the Midnight Open costs what `calendar.txt` says (3) and has no Late gate. The calendar keeps running.
**What an unknown key does.** A key the game does not know (and an unknown `rule:` name) is a note: the game logs it and
skips the line, so a newer file in an older game loses only its new lines. `--daytime-test` fails on notes too.

**Add a slot-only event.**

1. Give the event its `event:` line in `campaign/calendar.txt` as usual (see [Add an event](#the-week-at-guss-data)).
2. Add one `slot-event:` line to `campaign/daytime.txt`: the event's id, the parts it may start in, and its cost.
3. Run `dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --daytime-test`. It must end with no failures.

The gate is on new entries only, and only where the app asks (the Alley's Enter button for the Midnight Open today). A
different kind of gate needs a code change first.

**Shop lines by part of the day.** `campaign/shop-hours.txt` has the format of `campaign/shop.txt` (hooks, pools, `after:`,
`day:`, `before:`, `band:`) plus one gate: `at: <slot>[,<slot>...]` plays the pool only in those parts. Its hooks are `footer`,
`arrival` and `slotturn` (Gus's line when the campaign screen first shows a new part), and `lastcall:<kind>`, `lastcall` and
`overtime` ([below](#last-call-and-overtime-data)). A pool with `at:` never plays while the
parts are off. The speakers of an `at:` pool must be in at those hours (`hours:`), or `--texts-check` reports it, and a line
whose speaker is out of hours never plays. A new regular with hours needs a character id in `personalities/` and an `hours:`
line.

```
pool: footer
at: late
day: fri
old-gus: Friday late. The lantern's on and the till is not counted.
```

**Retune the map's colours.** Edit a part's `look:` line. The wash is lightened or tinted by its colour and alpha (a pale wash
brightens, an orange one warms); the shade then darkens. Keep the alpha at 0.40 or less and the shade at 0.50 or less.
`--daytime-test` checks the numbers, and the map fades between parts over a fraction of a second.

**Where the files live.** Like `calendar.txt`, both files are game data and are not read from your `mods` folder: `-mods` does
not override them. Edit the copy in the game's own `campaign` folder (see
[Story scenes and other game data](#story-scenes-and-other-game-data)), or change them in your copy of the project from GitHub.

**What is safe to change.** Names, `look:` colours, `hours:`, the `slot-event:` cost and parts, `at:` pools and lines. After
any change, run `--daytime-test`, `--texts-check` and `--arbitrage --only Daytime` (see
[DEVELOPING.md](DEVELOPING.md#the-harness)). Time pays no DP, and First Light pays nothing.

### Last call and Overtime (data)

Both are in `campaign/daytime.txt`, in the same file and grammar as the parts of the day. See
[Last call](CAMPAIGN.md#last-call) and [Overtime](CAMPAIGN.md#overtime) for how they play. The shipped lines:

```
rule: lastcall late
rule: overtime late
rule: lastcall-packs 3
rule: binder-min 3
rule: binder-max 9

lastcall: one-short | 30 | 25
lastcall: box-end | 25 | 20
lastcall: bag | 20 | 15
lastcall: binder | 25 | 10
lastcall: last-tp | 100 | 0 | sat

overtime: Beginner | 250
overtime: Novice | 400
overtime: Intermediate | 500
overtime: Advanced | 600
overtime: Expert | 1000
overtime: Master | 1250
overtime: Gauntlet | 1500
```

**The rules.** The parser (`DaytimeSchedule.ParseRule`) enforces these ranges. Whole numbers only (no sign, no decimals).

| Line | Allowed | Default without the line | What it does |
|---|---|---|---|
| `rule: lastcall <slot or off>` | A part named by a `slot:` line, or `off` | off | The part Last call shows in. `off`, or no line, turns Last call off |
| `rule: overtime <slot or off>` | A part named by a `slot:` line, or `off` | off | The part Overtime is sold in. `off`, or no line, turns Overtime off |
| `rule: lastcall-packs <n>` | 1 to 5 | 3 | Packs in a Box end and in an Unmarked bag |
| `rule: binder-min <n>` | 1 to 12 | 3 | Fewest cards on a Binder page |
| `rule: binder-max <n>` | 1 to 12, and at least `binder-min` | 9 | Most cards on a Binder page |

**`lastcall: <kind> | <weight> | <percent off> [| <weekday>,...]`.** One line per kind, at most one a kind.

| Kind | Percent off allowed | Weekdays | Shipped |
|---|---|---|---|
| `one-short` | 0 to 25 | any | weight 30, 25 off |
| `box-end` | 0 to 20 | any | weight 25, 20 off |
| `bag` | 0 to 15 | any | weight 20, 15 off |
| `binder` | 0 to 20 | any | weight 25, 10 off |
| `last-tp` | 0 | `sat` only (the line must say `\| sat`) | weight 100, 0 off |

The weight is 0 to 100. It is how often the kind is drawn against the other kinds that have a candidate that day. A weight
of 0 keeps the kind out of the draw. A kind with no line is never offered. A weekday list limits the days a kind may be
drawn. The percent off is held to its range: you can't give more than the table says without code. A Binder page is
never priced below 80% of its cards' values, whatever the line says.

**`overtime: <band> | <DP>`.** The price is 100 to 5000 DP, one line a band, and the band is a band name from
`campaign/circuits.txt` (Beginner to Gauntlet; the match ignores case). Every band in `circuits.txt` needs a line, even with
`rule: overtime off`, or `Check` reports it. The post-game (the Library open) pays the last band's line.

**What a problem does.** Like the rest of the file: a bad line (an out-of-range number, a wrong shape, a second line for a
kind or a band, a `last-tp` that isn't Saturday-only, a `lastcall` or `overtime` rule naming a part that doesn't exist, a
`binder-min` above `binder-max`, a band with no `overtime:` line) is a problem, and any problem turns **all** of the parts of
the day off: no part, no First Light, no Last call, no Overtime, the Midnight Open's old cost. The calendar keeps running. A
kind name the game doesn't know (`lastcall: mystery | 10 | 5`) and an unknown `rule:` name are notes: the game logs them and
skips the line, and `--daytime-test` fails on them.

**A new deal kind needs code.** The kinds are fixed in `LastCall.cs` and in `DaytimeSchedule.LastCallMaxOff`, where the price
and the candidates are made. You can change the weight, the percent off and the days of a kind that exists, and remove one
by giving it weight 0 or deleting its line. You can't add a kind from data.

Gus's lines for the deals and for Overtime are in `campaign/shop-hours.txt`. A pool takes a hook:

| Hook | Plays |
|---|---|
| `lastcall:one-short`, `lastcall:box-end`, `lastcall:bag`, `lastcall:binder`, `lastcall:last-tp` | Beside the Last call row of that kind in the shop. The shipped pools use `at: late`. `last-tp` also has `day: sat` |
| `lastcall` | The line for any kind that has no pool of its own |
| `overtime` | In the day note, once, when you buy Overtime |

The usual pool rules apply (`at:`, `day:`, `after:`, `before:`, `band:`). A speaker must be a character id, and, if the pool has `at:`,
must be in at that hour (`hours:`; Gus, `old-gus`, is in all four). A line is at most 140 characters (`--texts-check`), and
the Last call row has room for one line and cuts a longer one.

**Change a Last call discount.**

1. In `campaign/daytime.txt`, change the third field of the kind's `lastcall:` line, for example
   `lastcall: bag | 20 | 10`.
2. Keep it inside the kind's range (the table above).
3. Run `dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --daytime-test` and `--arbitrage --only Daytime`.
   Neither may report a failure. A smaller discount can't make a loop DP-positive; a larger one is held to the range.

**Change Overtime's prices.**

1. Change the second field of the band's `overtime:` line (100 to 5000).
2. Keep one line for every band in `campaign/circuits.txt`.
3. Run `--daytime-test` (step 14 checks the shipped prices) and `--arbitrage --only Daytime`. Overtime is a pure DP sink:
   a lower price buys more time, and time pays no DP, so no price can make DP.

**Add Gus lines for a deal.**

1. Add a pool to `campaign/shop-hours.txt`:

   ```
   pool: lastcall:binder
   at: late
   old-gus: A page from one old binder. Same year, every card.
   ```

2. For a deal that has no pool of its own, use `pool: lastcall`.
3. Run `--texts-check` and `--daytime-test`.

Like the other two files, `daytime.txt` and `shop-hours.txt` are game data and not read from `mods`. **What is safe to
change:** weights, percentages (within the ranges), `weekday` lists, `lastcall-packs`, the binder sizes, the `overtime:`
prices and Gus's lines.

### The Weekend Cup (data)

The cup is `campaign/weekend.txt`, read by `WeekendSchedule.Parse`. One fact to a line, `key: value`, fields split by `|`,
`#` starts a comment, weekdays are `mon tue wed thu fri sat sun`. See [The Weekend Cup](CAMPAIGN.md#the-weekend-cup) for how
it plays. A file is one or more **blocks**, each from a `weekend:` line to the next. The shipped file has one block,
`weekend-cup`, with eight rooms (`division:` lines):

```
weekend: weekend-cup
name: Weekend Cup
opens: Rookie Cup
when: weekend
seats: 8
rounds: 3 | cost 3 | sat
cut: 4 | semis bo1 | final bo3 | cost 2 | sun
field: room
register: any
drop: no
first-title: tokens 1
sweep-pack: 1
division: beginner | Beginner room | Beginner | 2005 | entry 300 | pay 250,200,100,50,0 | packs 4,3,2,1,1
division: library | Library room | library | 2026 | entry 1000 | pay 900,650,400,150,0 | packs 4,3,2,1,1
```

(Two of the eight `division:` lines are shown; the file lists them all.)

**The keys.** Each key once a block (but any number of `division:` lines). `name`, `opens`, `seats`, `rounds`, `cut` and at
least one `division:` are required.

| Line | Allowed | What it does |
|---|---|---|
| `weekend: <id>` | One word, never twice in the file | Starts a block |
| `name: <text>` | 1 to 24 characters | The cup's name on screen and in Close up's question |
| `opens: <circuit name>` | A circuit named in `circuits.txt` (the match ignores case) | The cup opens once every deck of that circuit has been beaten, in any lap |
| `when: weekend` | `weekend` | Every week's Saturday and Sunday. The only value built |
| `seats: <n>` | 8 or 16 | You and `n - 1` CPUs |
| `rounds: <n> \| cost <c> \| <weekday>` | `n` 1 to 4, and 2 to the power `n` at most `seats` (8 seats: up to 3; 16: up to 4). `cost` 1 to 4, or `cost day` for the whole day | The rounds by record: one duel each, no rematches, draws replayed. They take `cost` once, on that weekday |
| `cut: <n> \| semis bo<k> \| final bo<k> \| cost <c> \| <weekday>` | `n` is 4 and at most half the seats. `k` is 1 or 3. `cost` as above | The top `n` by record play on that weekday |
| `field: room` | `room` | The room is drawn from decks you have beaten in the division. The only value built |
| `register: any` | `any` | Any saved deck of yours that is legal for the division. The only value built |
| `drop: no` | `no` | No dropping between rounds. The only value built |
| `first-title: tokens <n>` | 0 to 5 | Card Tokens for your first title in each division |
| `sweep-pack: <n>` | 0 to 2 | Prize packs more for winning every round, all played |
| `division: <id> \| <name> \| <sources> \| <era> \| entry <dp> \| pay <list> \| packs <list>` | See below | One room |

**A `division:` line** has seven fields:

- `id`: one word, unique in the block. `name`: 1 to 24 characters.
- `sources`: band names from `circuits.txt` and/or `library`, separated by commas. The **first** is the room's own: the
  room opens once a circuit of that band is cleared (for `library`, once the Library is open), and two of the seven CPUs
  come from the stronger half of its beaten decks. Every source feeds the rest of the seats.
- `era`: a year, 1990 to 2100. The room pays Tournament Packs of that year (the Tournament shelf must have a set for it:
  `--weekend-test --tournament` prints each room's set).
- `entry <dp>`: 1 to 20,000.
- `pay <list>` and `packs <list>`: one number a place, **1st, 2nd, out in the top four, then each record below the cut,
  best first.** With 8 seats, 3 rounds and a cut of 4 that is five places (1st, 2nd, 3rd-4th, 1-2, 0-3). With 16 seats, 4
  rounds and a cut of 4 it is seven. A pay is 0 to 20,000 and a pack count 0 to 10.

**The rails.** The parser holds these, and a break is a problem.

- Every `pay` is **below the entry**. The packs are the prize.
- Neither list may **rise** from one place to the next. A worse place, or rounds you did not play, never pays more.
- Both lists have exactly the right number of places.
- The rounds fit the seats, and a cut of 4 fits the players who can reach that record.

**Reserved values.** Some values are kept for the Regional Season. They are refused as a problem that reads `not built
yet: <key> <value>`: the keys `byes`, `bye`, `wildcard`, `wild-card`, `points` and `stage`; `when: any`; `field: season`;
`register: season`; `drop: yes`; `cut` of anything but 4; `entry stage`; and `pay points`. A different wrong value says
"unknown ..." instead.

**What a problem does.** A bad line (a wrong shape, a number out of range, a second line for the same key, a missing
required key, a reserved value, a second block or division with the same id) turns **that block** off, and nothing else:
no other block, no calendar, no other file. After parsing, the game also checks the file against the campaign: an `opens:`
that names no circuit, a source that is no band of `circuits.txt` (and is not `library`), and an era with no Tournament
Pack turn the block off too. A missing file means no cup. A key the game doesn't know (`prize: 5`) is a note: the game
logs it and skips the line, and `--weekend-test` fails on it. With every block off there is no cup, no button and no
Weekend Cup lines in the note, and the calendar runs as `calendar.txt` says.

**One cup runs.** The file is read as one block a weekend event, and one weekend event runs a week. The screen, the strip
button and the note read the first good block, so the second block of this file would not show. A second kind of
weekend event needs code (see [DEVELOPING.md](DEVELOPING.md#the-parts-of-the-day)).

**Story, lines and the Scorebook.**

- Story triggers for `campaign/story.txt`: `weekend` (the first Saturday the campaign screen shows with the cup open;
  once) and `weekendwin` (your first Weekend Cup title; once).
- Gus's lines are in `campaign/shop-hours.txt`, with the usual pool rules and no `at:` gate (the cup is on Saturday and
  Sunday): `weekend:enter` (beside the Enter tab), `weekend:cut` (on the Rounds tab while you are in the top four) and
  `weekend:board` (under Gus's board).
- In `campaign/accomplishments.txt`, `mode:weekend` is a valid mode in a `need:` line. It counts a won cup duel, and it is
  open while the cup is open. The Weekend Table (`day` entry, Saturdays) uses it, and Big Week's `bigevent` flag is set by
  a Weekend Cup title.

**Change a room's entry or pay.**

1. Change the numbers on its `division:` line. Keep every pay below the entry and every list from rising.
2. Run `dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --weekend-test` and `--arbitrage --only Weekend`.
3. Step 1 (`data`) checks the shipped file against the numbers the cup shipped with, so it fails on a changed fee or pay
   until its expected numbers are changed too (see `WeekendTest.cs`). Steps 2 to 16 run on the cup's own block text, held in
   the test. Neither run may report another failure.

**Add a room.**

1. Add a `division:` line with an id and name no other room has, sources that exist, an era with a Tournament Pack, and
   `pay` and `packs` lists of the right length.
2. Run `--weekend-test --tournament` and `--arbitrage --only Weekend`.

`weekend.txt`, like `daytime.txt`, is game data and not read from `mods`: `-mods` cannot override it. Edit the copy in the
game's own `campaign` folder. **What is safe to change:** the entry, `pay` and `packs` of a room (within the rails), the
era, the sources, `first-title`, `sweep-pack`, the costs and weekdays, and Gus's lines. A new weekday for the rounds or the
cut moves the whole cup, so run `--calendar-test` too.

### Stunts: repeat pay and per-card stunts (data)

A `duel` entry in `campaign/accomplishments.txt` pays its `pays:` the first time it is met. After that, its `repeat:
dp:<n>` is its own repeat amount (JAK-154): 25 for a common stunt, 50 for a hard one, 100 for a rare one. `repeat: none`
(or no `repeat:` line) means it never repeats. The `rule:` lines decide how a won duel pays its repeats:

- `repeat-slots 4`: at most four repeats pay in one win, the highest amounts first.
- `repeat-share 1`: the total is capped at the win's DP (`2` would cap it at half). The cap rounds down to `repeat-unit`.
- `repeat-unit 25`: every repeat amount must be a multiple of it.

Repeats pay only on a win that paid a win's DP (circuit, tag, guest, cup, final, Ladder). Locals, the alley, the Road and
the Time Capsule pay none.

**A per-card stunt** is a `need:` check `card:<id>[,<id>...]`: you played one of these cards this duel (summoned, set or
activated; a monster effect from the hand alone is not a play). Any printing counts, because ids are compared by base
card, and a renumbered id reads as its new one. Rules: a duel entry only, and its `need:` must also hold `won` and `own`;
it counts only in a duel that ended naturally; ids are numbers, each named once. Write the list as a theme. The game
picks no cards for the player.

```
acc: pot-luck | duel | Pot Luck
text: Win with your own deck after playing a Pot Spell that draws cards
need: won own card:55144522,35261759,49238328,67169062,98672567
pays: dp:100
repeat: dp:25
```

**After you edit.** Run `--career-test` and `--arbitrage --only Career`. The Scorebook's checks pin the shipped amounts
(`CareerTest.DuelTable`), so changing a rating means changing the harness too. `--career-fit` measures what the
ratings pay per won duel.

### Secrets (data)

A secret is a `duel`, `career` or `event` entry in `campaign/accomplishments.txt` with a `hidden:` line. The Scorebook
does not list it or count it until it is found. The shipped ones are hidden from players, so read them in that file. The
entry below is an example and is not in the game:

```
acc: close-call | duel | Close Call
text: Win with 100 LP or less left
need: won endlp<=100
pays: title:close-call
hidden: Gus: That was close. | shop.txt footer
find: few

title: close-call | Close Call
```

| Line | What it does |
|---|---|
| `hidden: <note> \| <where the hint lives>` | Makes the entry a secret. The note shows once it is found. The second field is for whoever edits the file |
| `find: most \| curious \| few` | How many players are expected to find it. Required on a hidden entry, refused on any other |

**A hidden entry may never pay DP:** no `dp:` in `pays:` and no `repeat: dp:`. Either one is a problem, but the game still
loads the entry and would pay it, so never ship one.

**When a secret is checked.** A duel secret: only after a duel you won that ended by LP, deck-out, a card's own win
condition or a Yata-lock. A win by turn cap finds none, and neither does a conceded duel. A tag duel needs `tag: yes`.
Meeting a found secret again shows and gives nothing.

**Career secrets.** A `career` secret takes `count:` and `tiers:` in place of `need:`, like any career line. It can be found
only after a duel that ended one of those four ways, won or not. The old-save back-fill skips it. Give it one tier, as
the shipped ones have.

```
acc: patient-one | career | The Patient One
text: Win 3 duels after choosing to go second
count: career.choosesecondwins
tiers: 3
pays: title:patient-one
hidden: Gus: No rush. | shop.txt footer
find: curious

title: patient-one | The Patient One
```

**Event secrets.** An `event` entry is found by something you do on a screen, with no duel. Its `need:` holds exactly one
`event:<name>`:

| Event | Happens when |
|---|---|
| `event:bell` | You ring the old bell in the Back Alley. The bell is there once the story's finale has played |
| `event:lessonagain` | You pass one of Gus's three lessons, and all three have now been passed at least twice. An old save's earlier pass of a lesson counts as one |
| `event:pickbought` | You buy a pack or a box of today's Gus's Pick. Never while the calendar is off |
| `event:postcard` | You take the Postcard boon on the Road. A run from a route code sends none |

```
acc: early-bird | event | Early Bird
text: On a Saturday, buy Gus's Pick before your first duel
need: event:pickbought on:sat day.duels==0
pays: title:early-bird tint:morning-light
hidden: Gus: First one at the counter. | shop.txt footer
find: curious

title: early-bird | Early Bird
```

- An `event` entry must be hidden, so it needs `hidden:` and `find:`. It has one `pays:` group and no `repeat:`, `count:`,
  `tiers:` or `days:`.
- The only other checks it can have are `seen:`, `found:`, `on:`, `ngplus` and `day.duels`. Every other check needs a duel,
  and is a problem here. `event:` on a `duel`, `day` or `week` entry is a problem too.
- `day.duels` is the number of counted duels today. In a `duel` entry it includes the duel just played. It never holds while
  the calendar is off.
- The event names are fixed in code. The game doesn't report a name it doesn't know: that entry is never found. A new event
  needs a call to `CampaignState.RaiseSecret`.
- A find from the bell shows at once. One from the shop, a lesson or the Road waits for the campaign screen.
- The Scorebook lists a found event secret under OVER A CAREER.

Three career totals exist for secrets. They start at 0 on an old save, and only a duel that ended one of those four ways
adds to them.

| Total | Adds 1 | Goes back to 0 |
|---|---|---|
| `career.sinceconcede` | A loss you played out, tag duels included | When you concede |
| `career.assists` | A tag duel you won where your partner landed the last hit | Never |
| `career.choosesecondwins` | A win after you were given the choice and chose to go second | Never |

**Checks.** These came with the secrets, and go on a `need:` line. A listed `duel` entry may use them too. A `day` or
`week` entry may not use any of them: each one there is a problem.

| Check | Holds when |
|---|---|
| `vs:<id>[,<id>]` | The opponent is one of these characters (in a tag duel, the lead opponent) |
| `partner:<id>` | A tag duel with this partner. One id |
| `seen:<scene>` | This story scene has played. One id |
| `found:<entry id>` | This secret is already found. One id |
| `finisher:code:<card id>` | This card took their last LP, on your side (your team's in a tag duel). Any printing counts |
| `finisher:sig:<character>` | The same, for that character's signature card |
| `lostrun` | Losses in a row at this match before this duel. Never holds on the Road or in the Time Capsule |
| `endlp` | Your LP at the end |
| `lasthit` | The damage that took their LP to 0; 0 when no damage did (a deck-out) |
| `exact` | 1 when that damage equalled their LP just before it |
| `theirs` | 1 when their own card dealt that damage. 0 when it was yours (in a tag duel, your team's) or when no card finished them |
| `decksize` | The number of cards in your main deck |
| `boss` | The duel was a circuit's last match. No other kind of duel counts: not a Tag Cup, a Locals final, a Library cup or a final round |
| `boxdeck` | Your main deck is exactly the main deck of a shipped starter or structure deck |
| `starterdeck` | Your main deck is exactly that of the starter your save began with |
| `gemfinish` | You own a Slab 10 copy of the card that took their last LP, on your side. It needn't be the copy in your deck |
| `ngplus` | The save is in New Game+ |
| `mirror` | The number of cards your main deck shares with theirs, copies counted (3 and 2 copies share 2). In a tag duel, the lead opponent's deck |
| `deckrun` | Wins in a row with this exact main deck, this one included. 0 with a loaner |
| `partnerduels` | Tag duels with this partner, this one included. 0 outside a tag duel |
| `on:<day>[,<day>]` | Today is one of these days (`mon` to `sun`). Never holds while the calendar is off. A duel that ends the day still counts for that day |
| `firsttry` | Your first win of this match, with no loss before it. Never holds in a rematch, on the Road, in the Time Capsule or against a guest with `rate: rematch` |
| `tpack` | You bought a Tournament Pack today, and your main or Extra Deck has a card you own a copy of from that pack's set. Last Call's Last Tournament Pack counts too. Any art of the card counts, and the copy needn't have come from today's pack. The Side Deck doesn't count. Never holds with a loaner |
| `scouted` | You opened the opponent's scouting report today, on any screen (in a tag duel, either opponent's). Never holds while the calendar is off |
| `deckage` | The shop's year minus the year the newest card in your main deck was first printed. A card with no known year makes it 0 |
| `decksigs` | How many characters' signature cards are in your main and Extra Decks. Each counts once, however many copies |
| `usedorplayed:code:<card id><op><n>` | You played that card, or used its effect, this many times this duel: the larger of the two counts. Any printing counts; the opponent's copies don't |

`lostrun`, `endlp`, `lasthit`, `exact`, `theirs`, `decksize`, `mirror`, `deckrun`, `partnerduels`, `deckage`, `decksigs` and
`usedorplayed:` take `>=`, `<=` or `==` and a number. `boss`, `boxdeck`, `starterdeck`, `gemfinish`, `ngplus`, `firsttry`,
`tpack` and `scouted` are words on their own.
`boxdeck` and `starterdeck` compare the main deck only, so the Extra and Side Decks may differ. A `mirror` check never
holds when either deck is unknown. Because a deck-out has a
`lasthit` of 0, pair `lasthit<=1000` with `exact==1` or `lasthit>=1`.

**Two keys.** `<key><op><key>` compares two of this duel's values, for example `monsters==normalmon`. Both sides must be
per-duel keys (`lostrun`, `theirs`, `decksize`, `mirror`, `deckrun`, `partnerduels`, `deckage` and `decksigs` are not).

```
need: won own mirror>=30 usedorplayed:code:83764718>=1
```

**Problems the game logs.** When the game loads, it writes a warning to its log for each problem, starting with
`accomplishments.txt:`. The entry still loads. Besides mistakes in how a line is written, it reports these three, in any entry:

| Mistake | Example | The log says |
|---|---|---|
| A character that doesn't exist, in `vs:`, `partner:` or `finisher:sig:`, or one with no signature card in `finisher:sig:` | `finisher:sig:nobody` | `x: finisher:sig:nobody: no character nobody` |
| A card that doesn't exist, in `finisher:code:`, `usedorplayed:code:`, `card:` or `keepsake:` | `keepsake:99999999:common` | `x: keepsake:99999999:common: no card 99999999` |
| Checks that can't hold together: numbers on one key, or `on:` days with none in common | `endlp>=5 endlp<=1` | `x: no number meets every endlp check (endlp>=5 endlp<=1)` |

Here `x` is the entry's id. Characters aren't looked up while the calendar is off. `vs:alley-regular` is allowed: it is any of
the Back Alley's regulars, who have no profile. The game doesn't look up the ids in `seen:` and `found:` (only that `found:`
doesn't name its own entry), and a mistyped one never holds.

**Rewards.** A secret can pay `tokens:`, `title:`, `poster:`, `scene:`, `keepsake:`, `back:`, `tint:` and `recipe:`.

- `keepsake:<card id>:<rarity>` gives one copy of the card, once a save. The rarity is `common`, `rare`, `super`, `ultra` or
  `secret`. The copy can't be sold, traded, staked or graded. Keep the entry's id to 40 characters or fewer.
- A scene plays through its own trigger in `campaign/story.txt`: `when: accomplish:<entry id>`. Name it in `pays:` as
  `scene:<scene id>` too.
- `back:<id>` gives a card back from `campaign/road.txt`. It isn't put on. Declare the back there with price 0 and
  `secret <entry id>` in the `opens` field:

  ```
  souvenir: back | quiet-grid | Quiet Grid | 0 | secret close-call | bg=#17110A fg=#E8A15A accent=#5A3A1A motif=grid
  ```

  The entry then has `pays: back:quiet-grid`. The back is never sold and isn't shown until you own it. It then appears in
  the Locker's Backs tab. The game gives the back that `back:` names, and `--secrets-test` checks that the two ids point at
  each other.
- `tint:<id>` gives a mat tint from `campaign/road.txt`, a wash over your half of the mat. It works as a back does: it isn't
  put on, it is never sold, and it isn't shown until you own it. It is then worn from the Backs tab, below the backs. For the
  example above:

  ```
  souvenir: tint | morning-light | Morning Light | 0 | secret early-bird | bg=#F2E6A8 motif=wash
  ```

  Only a back or a tint can be a `secret` item. A `secret` frame is a problem.
- `recipe:<deck>` adds a gift recipe to the Recipe Book, under Gifts: `pays: recipe:kit-swordsoul`. `kit-swordsoul` (Kit's
  own deck) is the only gift deck, and it is fixed in code. Any other name is a problem, so a new gift needs a code change.
  It can be borrowed like any unlocked recipe, and its packs cost the Master price.
- `secretfirst` is a story trigger for the save's first secret found. It comes after that duel's `accomplish:` scenes.
- A title or poster that only hidden entries pay is not named until you own it.

**A guest a secret opens.** A guest in `campaign/guests.txt` can wait on a secret. The character needs a
[profile](#characters):

```
guest: night-porter beatdown
unlock: secret:early-bird
hidden: yes
rate: rematch
blurb: Works the late shift. Plays one duel before it starts.
prize: 0
```

| Line | What it does |
|---|---|
| `unlock: secret:<id>` | The guest opens once that secret is found. The secret's Found card says "A new guest, on Mondays", and the Scorebook's word for what it gave is "Guest" |
| `hidden: yes` | The guest is in no list and no total until unlocked. Free Duel, Tag setup and the deck editor don't offer or name the character until you have beaten them |
| `rate: rematch` | Every win pays the rematch rate, the first one too. There is no first-win prize, whatever `prize:` says, and level-ups pay Card Tokens only |

- Use `hidden: yes` with `unlock: secret:<id>`. Without it the guest's row is listed as "Locked:" with no reason, because the
  game never says that a secret opens it.
- The id isn't checked: with a mistyped one the guest never opens. Any other value of `hidden:` or `rate:` is ignored.

**A guest who comes on some days.** Add an event to `campaign/calendar.txt`:

```
event: night-porter | guest:night-porter | 1 | sat
```

The guest can be challenged only on those days, before and after you beat them. On other days their row says when they are
next here ("Saturdays · in 3 days"). A duel begun on their day counts even if it ends the day. With the calendar off they are
there every day. The line needs a cost, but a guest duel always takes 1 time. The row's tooltip ("She drives the Monday run...")
and the Found card's "on Mondays" are fixed in code for Bryony, so another guest or day needs a code change there. The
calendar doesn't check that the id is a guest's; `--secrets-test` does.

**A Tag Cup a secret opens.** A Tag Cup in `campaign/circuits.txt` can wait on a secret. Add a `hidden:` line to its block:

```
tagcup: Back Room Doubles
after: Rookie Cup
hidden: secret:early-bird
blurb: Two tables in the back. Bring a partner.
prize: 500
tag: tink gadgets + brask warriors
tag: goat-control goat-control + hollis stall-burn
tag: ines stall-burn + old-gus classic
```

Until the secret is found, the cup is nowhere: not on the map, in no "Tag Cups cleared" count, and in no news or tooltip. Once
it is found, the cup is on the map, locked until its `after:` circuit is cleared. The secret's Found card names it, and the
Scorebook's word for what the secret gave is "Tag Cup".

A cup with a `hidden:` line is never a source of anything else, **even after its secret is found**:

- It unlocks no recipes, and its decks don't change the price of any recipe pack or house pack.
- Its decks don't count as its characters' decks for champion laps, signature cards or where you first meet someone.
- A win there counts only against a duelist you have already beaten elsewhere. It never makes anyone "beaten", so a
  character who plays only in this cup can't become your partner.
- It still pays as any Tag Cup does: the DP, the first-clear prize and the Card Token.
- One thing does carry over. A partner you have beaten three times can bring a deck they played in a match you won there,
  as with any Tag Cup.

**When the secret doesn't exist.** The cup stays hidden on every save, even one that has found everything. This covers a
mistyped id, an entry with no `hidden:` line of its own, a value that isn't `secret:<id>`, and a mod with no
`accomplishments.txt`. The game logs one warning for each such cup:

```
circuits.txt: Back Room Doubles: hidden: secret:early-brid names no secret
```

**Its days.** To hold the cup on some days, add an event to `campaign/calendar.txt`, as for any Tag Cup:

```
event: back-room | tagcup:Back Room Doubles | 2 | sat
```

The Found card takes its days from this line: "A new Tag Cup, on Saturdays: Back Room Doubles". With no weekdays, or with the
calendar off, it says "A new Tag Cup: Back Room Doubles".

- **Add a new cup after all the others, and never rename one.** A save keeps a cup's wins by its place in the file, and its prize
  by its name.
- Two cups can share an `after:` circuit. The second is drawn on the other side of the map, so don't give one circuit three.
- The seats may play decks that aren't on their characters' `decks:` lines. In an ordinary Tag Cup the tests refuse that.

**After you edit.** Run `--secrets-test`, `--arbitrage --only Secrets`, `--career-test` and `--campaign-test`, and
`--calendar-test` after a change to `calendar.txt`. They pin the shipped secrets (40 of them, two paying a Card Token), the
titles, posters and hint pools, the Tag Cups, and the calendar's events, so adding or changing one means changing the harness too
(`SecretsTest.Table`).

### Shop hints and line numbers (data)

A pool in `campaign/shop.txt` or `campaign/alley-voice.txt` can depend on the secrets:

| Line | The pool plays |
|---|---|
| `hint: <secret id>` | Only while that secret is unfound. One a pool |
| `found: <secret id>` | Only once it is found. Repeatable; all must hold |
| `unfound: <secret id>` | Only while it is unfound. Repeatable; all must hold |

```
pool: footer
hint: close-call
old-gus: Ryo likes to win with almost nothing left. I can't watch.
```

In `alley-voice.txt` the gate works the same way, on any alley hook. Put the plain lines in their own pool:

```
pool: stream:brawl:final
hint: close-call
mika: Chat wants a finish with nothing to spare.
```

A hint should not name the reward. On each hook, in every band, keep at most one hint line to four plain ones: four lines
from pools with no `hint:`, `found:`, `unfound:`, `before:` or `after:` for each hint line. `--secrets-test` checks it. It
also pins which hint pools ship, so a new one means changing the test.

**`numbered: <hook> <n>`** goes at the top, before any pool. A save remembers the lines it has heard by their place in the
file. `numbered: footer 70` says that the first 70 `footer` lines keep the old numbers, and every later one is numbered
separately. So **add a new line of a numbered hook below all of that hook's lines**, and never raise `<n>`. A line put in
the middle moves the numbers after it, and a save then treats the wrong lines as heard. Fewer than `n` lines, or a second
`numbered:` for one hook, is a problem.

### Hidden spreads (data)

`hidden: yes` in a `campaign/spreads.txt` block keeps the spread off the shelf, and out of its "more later" count, until it
opens. `yes` is the only value. A spread that opens with a secret's scene uses `opens: after:<scene id>`. Give it
`count: no` as well, as Office Hours does, so it doesn't count for the spread stamps.

### Daily and weekly challenges (data)

The challenges are `day` and `week` entries in `campaign/accomplishments.txt`, paid under three rules in `campaign/calendar.txt`.
See [Daily and weekly challenges](CAMPAIGN.md#daily-and-weekly-challenges) for how they play.

**The three rules.** `daily-min`, `weekly-min` and `week-cap` (ranges in the table above). The checks:

- Give **all three or none**. With none, the challenges are off: nothing is offered or paid, and the Scorebook shows no
  TODAY or THIS WEEK.
- `weekly-min` must be **at least 5 x `daily-min`**.
- `week-cap` must be **at most 75 x `weekly-min`**. This keeps a counted duel from paying more than 75 DP on average.

A rule that breaks a check is named in `CalendarSchedule.Problems`, and `--calendar-test` fails on it.

**Write a challenge.** A challenge is an entry whose scope is `day` or `week`:

```
acc: trap-day | day | Trap Day
text: Play 4 Trap Cards today
need: day.traps>=4
days: tue
pays: dp:100
```

- A `day` entry needs `days:` (weekday names, or `any`). A `week` entry takes no `days:`.
- Give exactly **one `dp:` reward** and nothing else in `pays:`.
- No `repeat:`, `count:` or `tiers:`. A challenge needs a `need:` line.
- None of the [secret checks](#secrets-data).
- `tag: yes` lets tag duels count for it. Without it, only one-on-one duels do.
- The checks in `need:` all must hold, as in any entry. A challenge is met once a day (or a week). Its DP is held until
  the minimum is reached, then paid under the week cap.
- **Operands for challenges:**
  - `day.<key>` is today's total of a per-duel key (`day.traps>=4`, `day.dealt>=20000`), and `week.<key>` is this week's.
    `day.duels`, `day.wins`, `week.duels` and `week.wins` count every counted duel, tag duels included.
  - `week.windays` is the number of different weekdays you won on this week. `week.beaten` is the number of different
    opponents you beat. `week.owndecks` is the number of different decks of your own you won with. `week.accs` is the
    number of different accomplishments you met in duels.
- **Flags:** `newdeck` (a deck of your own not yet won with this week), `revenge` (this opponent beat you last time),
  `bigevent` (a Locals or Weekend Cup title, a Library cup cleared by this win, or a Ladder rung first climbed) and
  `mode:<mode>[,<mode>...]` (any listed mode: `circuit`, `tag`, `guest`, `cup`, `final`, `locals`, `ladder`, `alley`,
  `bracket`, `road`, `weekend`). The key `extra` is `fusion + synchro + xyz + link` for one duel.

**How the daily is chosen.** When a day starts, the game lists the `day` entries whose `days:` has that weekday or `any`.
It leaves out an entry with a `mode:` check for a mode this save has not opened (`circuit` is always open; `locals`,
`alley`, `bracket`, `ladder` and `weekend` open as the campaign opens them: `weekend` while the Weekend Cup is open). It sorts the list by id and picks one by a fixed formula
from the save and the day number. The pick is saved, so a reload gives the same one, and a mode that opens mid-day
changes nothing until tomorrow. If nothing can be offered, the day has no daily.

**After you edit.** Run `--calendar-test` and `--career-test` (and `--arbitrage --only Calendar`). The Scorebook's
checks want the shipped data to have 10 `day` and 5 `week` entries, so a change to their count means changing the harness.
