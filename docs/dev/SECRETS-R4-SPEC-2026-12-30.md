# Secrets, stage R4: build spec (JAK-60), 2026-12-30

The last three secrets, for 40 in all, and the hidden Tag Cup the third one opens: Old Timers' Night. This page turns
[SECRETS-R4-DESIGN-2026-12-30.md](SECRETS-R4-DESIGN-2026-12-30.md) ("the design") into parts to build. Where the two differ, this page wins; 3.1 lists
each difference and why. The words will be in `SECRETS-R4-WORDS-2026-12-30.md` ("the words file"), written after this page: section 6 lists every slot.

Engine, data and harness line numbers were read at `58f76c0` (R3's engine, data and tests are in `72f8553`). Unity line numbers were read while R3's Unity
parts were still being written, so they will move: search by name. Section 7 has a "Depends on R3" list. Short names:
`Camp/` is `src/Ygo.Engine/Campaign/`, `UI/` is `unity/Assets/Scripts/`, `Harness/` is `src/Ygo.Harness/`, `Acc` is `Camp/Accomplishments.cs`.

## 1. What the player gets

- Buy a Tournament Pack on a Saturday, play a card from that set in the Weekend Cup and win a round: a title.
- Win on all seven days of one week, Monday to Sunday: a poster. The day chip's tooltip now lists the weekdays already won this week, for everyone.
- Hear the old crowd's four stories and Gus calls them all in. A new Tag Cup, Old Timers' Night, appears beside the Golden Age Championship. It plays on Sundays.
- Winning it pays what any Tag Cup pays, plus a scene and a poster. It never gives a recipe.
- Two new hints in the shop's footer, one on the Tournament Pack's page, and 4 new everyday lines from Gus so the hints stay rare.
- The secrets pay no DP. Nothing is given to an old save on load.

Not in R4: new event scope, a second pass after a find, new art or music, a change to anyone's hours, stronger decks for the champion lap (D3).

## 2. The secrets and the cup

### 2.1 The table

| # | id | scope | Name | `need:` | `pays:` | find |
|---|---|---|---|---|---|---|
| 38 | `counter-fresh` | duel | Fresh Off the Counter | `won mode:weekend tpack` | `title:counter-fresh` | few |
| 39 | `all-week` | duel, `tag: yes` | All Week Long | `won week.windays>=7` | `poster:all-week` | curious |
| 40 | `old-timers` | duel, `tag: yes` | Old Timers' Night | `won found:fortress found:first-page found:four-hours found:throwback` | `scene:gus-old-timers` | few |

The exact entries (the `text:` and `hidden:` words are drafts until the words file is in):

```
acc: counter-fresh | duel | Fresh Off the Counter
text: On a Saturday, win a Weekend Cup round with a card pulled that day
need: won mode:weekend tpack
pays: title:counter-fresh
hidden: Gus: Win with one, I'll remember it. | the Tournament Pack's page in the shop, Saturdays
find: few

acc: all-week | duel | All Week Long
text: Win on all seven days of one week
need: won week.windays>=7
tag: yes
pays: poster:all-week
hidden: Gus: Win every day this week and I'll put a star on the calendar. | shop.txt footer
find: curious

acc: old-timers | duel | Old Timers' Night
text: Hear the old crowd's four stories
need: won found:fortress found:first-page found:four-hours found:throwback
tag: yes
pays: scene:gus-old-timers
hidden: Gus: Hear the rest of our old stories and I'll get the whole crowd in. | shop.txt footer
find: few

title: counter-fresh | Fresh Off the Counter
poster: all-week | All Week Long | A star on Gus's calendar | #1F8A5A
```

**Order matters.** `old-timers` must come after `fortress`, `first-page`, `four-hours` and `throwback`. Entries are checked in file order and each find is written at once, so the
duel that finds the fourth story also finds `old-timers`, and both scenes play. Put the three after `by-the-window`, before `trapsmith`.

### 2.2 The new check: `tpack`

A flag, for secrets only. `counter-fresh` is its only user. It is true when, for one and the same set:

| # | What must hold | How it is known | Saved as | Cleared |
|---|---|---|---|---|
| 1 | A Tournament Pack of that set was bought today | A new mark `tpack:<set code>` in `CalendarState.Bought`, written by the counter's buy and by Last Call's "Last Tournament Pack" | `calendarbought <day> <n> tpack:TU06` | When the day turns (`Camp/GameCalendar.cs:475`). A line for another day is dropped on load |
| 2 | You own a copy printed in that set | `PrintingIndex.SetPrefix(copy.Set)` equals the code | the copy's own line, as today | never; it goes if the copy is sold |
| 3 | That card is in your main or Extra Deck | the copy's base code is in `DuelContext.MainDeck` or `ExtraDeck` | nothing | |

It is false with a loaned deck. The side deck doesn't count.

- It doesn't prove that very copy came out today. Someone with last week's copy who buys one pack also passes. That is fair play (D1).
- Any art counts, because base codes are compared. The copy in the deck needn't be the copy from that set: decks hold card codes, not copies.
- **Why the bought set must be saved.** "Today's set" follows the shop's year, which rises with your level, and it changes at 16 of the 21 yearly steps from 2005 to 2026
  (probe). A round's EXP is paid before `AfterDuel` runs. Without the mark, a level-up on Saturday could swap the set between the purchase and the check. The count saved today doesn't say which set was bought.

`week.windays` and `found:` are shipped. `all-week` counts tag wins and needs the calendar running each day. A new save starts on a Wednesday, so its first chance is its second week.

### 2.3 Where each hint lives

| Secret | Hint | Gate |
|---|---|---|
| `counter-fresh` | a line under WHY THIS SET on the Tournament Pack's page (`UI/ShopScreen.cs`), code | Saturday (the pack is only sold then), unfound, and the Weekend Cup is open to this save |
| `all-week` | new footer, `hint: all-week` | `day: mon` |
| `old-timers` | new footer, `hint: old-timers` | `found: first-page`, `found: four-hours` |

Monday is the only day the `all-week` hint can still be acted on in full. After R4 the footers have 17 hint pools; at most 15 can wait at once, so 60 plain lines are needed and there are 56. Hence 4 more.

### 2.4 Old Timers' Night

| | |
|---|---|
| Match 1 | Tink `kozmo` + Captain Brask `k9-vanquish-soul` |
| Match 2 | Shepherd Wren (`goat-control`) `radiant-typhoon` + Professor Hollis `kashtira` |
| Match 3 | Ines `chaos-ritual` + Old Gus `eldlich` |
| Champion lap | the same six decks (D3) |
| Opens | the secret `old-timers` is found, **and** the Golden Age Championship is cleared in this lap (or a match of this cup is already won in it) |
| Day | Sundays, any part of the day. With the calendar off, any day |
| Cost | 2 of the day's 4 for the evening. Entry is free |
| Losing | Play that match again. Matches won stay won. After 8 duels in a day the day may close |
| Rematches | any day, as single duels |
| CPUs | full strength, no ban list |
| Pays | normal Tag Cup pay, section 2.6; the scene `old-timers-clear`; the poster `old-timers`. **No recipe** |
| Map | beside the Golden Age Championship, on the side the Advanced Tag Cup doesn't use |

`campaign/circuits.txt`, at the very end. A save keeps a cup's wins by its position.

```
tagcup: Old Timers' Night
after: Golden Age Championship
hidden: secret:old-timers
blurb: Sunday at the shop. The old crowd brings the decks they never showed you. Pour the tea and mind your life points.
prize: 3800
tag: tink kozmo + brask k9-vanquish-soul
tag: goat-control radiant-typhoon + hollis kashtira
tag: ines chaos-ritual + old-gus eldlich
ngplus: 1 kozmo + k9-vanquish-soul
ngplus: 2 radiant-typhoon + kashtira
ngplus: 3 chaos-ritual + eldlich
```

`campaign/calendar.txt`, directly above `event: tag-cup | tagcup:* | 2`:

```
event: old-timers | tagcup:Old Timers' Night | 2 | sun
```

`campaign/story.txt`, two scenes at the end (draft words):

```
scene: gus-old-timers
when: accomplish:old-timers
old-gus: Wren, Ines, Hollis, Brask, Tink. Sunday, by the window.
old-gus: You've heard our stories. Now you get our decks. The real ones.
ines: Don't let the tea fool you, kid. We came to win.

scene: old-timers-clear
when: cupclear:Old Timers' Night
goat-control: Four hours would have been nicer. This will do.
old-gus: Same time next Sunday. Bring something better.
```

The poster is built in (`Camp/Posters.cs`), hidden in the Locker until `gus-old-timers` has been seen, earned when `old-timers-clear` has been seen. New Game+ wipes cup wins but not seen scenes, so it stays.

### 2.5 The rule: a hidden cup is never a source

**A cup with a `hidden:` line never counts as a source of decks, prices or meetings.** That is for good, found or not. Measured with the data in and no fix, the cup leaks four ways:

| # | Leak | Before, after | Fixed at |
|---|---|---|---|
| 1 | Six recipe rows named after the cup, for every save | 104, 110 rows | `RecipeBook.All` (`Camp/RecipeBook.cs:109`); `Wins` (`:152`); `JustUnlockedTag` (`:189`) returns none |
| 2 | Recipe pack prices, and house packs at half of them | `kozmo`, `radiant-typhoon` 1,500 to 1,000; `k9-vanquish-soul`, `kashtira`, `chaos-ritual`, `eldlich` 2,500 to 1,000 | the same `All`: a price comes from a deck's earliest place |
| 3 | Ines as your partner in a champion lap | `goat-control` becomes `chaos-ritual` | `ChampionDeckOf` (`Camp/Profile.cs:2214`); the `Seated` set (`:2125`); `Partners` (`:2667`) |
| 4 | Recipes given on load to a save from before the Champion's Circuit that is already in New Game+ | 64, 69 marks kept (70 if Ines was beaten); of them 16, 21 are numbered recipes | the same `All`, which `MigrateChampion` (`:2307`) reads |

Two more places that read every cup get the same skip: `CardUnlocks` (`Camp/CardUnlocks.cs:290`, `:349`, signature decks and where someone is met) and `Story.Events` (`Camp/Story.cs:390`, the "open:" event).

**Until the secret is found**, the cup is also not open and not listed: no map node, no count, no "New Tag Cup" line, no tooltip line.

Left as they are: `Camp/TagPartners.cs:86` (after three wins over Tink here he may bring `kozmo` as your partner, the rule for every tag opponent), and the plain lookups by name or index in `CalendarEvents`, `LiveDuels`, `BossMusic`, `CalendarSchedule` and `Guests`.

### 2.6 Economy

The cup follows circuit index 10: a win pays 150 + 75 x 10 = 900 DP. No code in `RecordTag` changes, there is no new ledger kind, and every sum goes through `Profile.Earn`.

| Result | DP | Ledger |
|---|---|---|
| First win of a match | 900 + 200 = **1,100** | `tag` |
| First clear, once a save | **3,800** + 1 Card Token | `tag.prize` |
| The whole first clear | 3 x 1,100 + 3,800 = **7,100** + 1 token | |
| The same with borrowed decks | **5,450** | |
| A later lap | 3 x 375 = **1,125** + 1 token, no prize | `tag` |
| Rematch; loss; conceded | **150**; **50**; **0** | `tag`; `tag.loss`; none |

Nothing here can be repeated for a gain: the prize is paid once, and a rematch pays the rate of every cleared match. A champion lap grows from 47,935 to **49,060** DP, under its 80,000 ceiling; clear tokens go from 47 to **48** a lap.
The three secrets pay 0 DP and 0 tokens. Leak 2 would have made the cup worth DP, by making packs cheaper; X5c guards it.

### 2.7 What an old save sees and gets

**On load: nothing.** No find, recipe, stamp, price, scene, poster, token or DP. The saved list of cup names gains the eighth. Then:

| Save | What happens |
|---|---|
| From before the Champion's Circuit, first lap | Migrates as today: nothing kept that wasn't before |
| From before it, in New Game+ | Keeps the same 64 marks as today (16 of them numbered recipes), not 69 (corrected 2026-12-30: the 64 is every mark the load adds, not recipes alone) |
| Migrated already, any lap | Nothing changes. Ines still brings `goat-control` in a champion lap |
| All four stories already found | `old-timers` is found at the next **real win** (tag or one-on-one), not on load, not by a loss or a concession |
| Found, Golden Age not cleared in this lap (New Game+ too) | The cup shows on the map, locked, until that circuit is cleared |
| Not found | "Tag Cups cleared" stays x of 7. Found: x of 8 |
| Already won this week, loaded on R4 | Its weekdays count: they are saved today |
| Packs bought earlier the same Saturday, on R3 | No mark, so that day's packs don't count. Buying one more does |
| A mod removes or misnames the secret | The cup stays hidden, and one problem is logged |

## 3. Parts

A, B and C build at the same time against the stubs (section 4). D1 and D2 follow, side by side. No file is in two parts. D1 is small: one agent may take both.

### 3.1 The file table

| Part | Agent | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose | `Camp/Profile.cs`, `Camp/RecipeBook.cs`, `Camp/CardUnlocks.cs`, `Camp/Story.cs`, `Camp/Posters.cs`, `Camp/TournamentShelf.cs`, `Camp/LastCall.cs`, `Camp/CareerStats.cs`, `Acc` |
| **B** data | general-purpose | `campaign/accomplishments.txt`, `campaign/circuits.txt`, `campaign/calendar.txt`, `campaign/story.txt`, `campaign/shop.txt` |
| **C** harness | general-purpose | `Harness/SecretsTest.cs`, `Harness/Arbitrage.Secrets.cs`, `Harness/Arbitrage.Champions.cs`, `Harness/Arbitrage.Calendar.cs`, `Harness/CampaignTest.cs`, `Harness/CareerTest.cs`, `Harness/CalendarTest.cs` |
| **D1** Unity, duel side | Unity Architect | `UI/DuelController.cs`, `UI/DuelController.ClimbCheck.cs`, `UI/DuelController.CalendarCheck.cs` |
| **D2** Unity, screens and check | Unity Architect | `UI/CampaignScreen.cs`, `UI/ShopScreen.cs`, `UI/ScorebookScreen.Career.cs`, `UI/CampaignState.Secrets.cs`, `UI/DuelController.SecretsCheck.cs` |

No new file.

**What differs from the design, and why**

| Design | Now | Why |
|---|---|---|
| `tpack` reads the saved count and today's set (6.1); "no save line of its own" (7) | A second mark, `tpack:<code>`, on the same kind of line | The count doesn't name the set, and the set can change during the day (2.2) |
| Only the counter's pack counts | Last Call's "Last Tournament Pack" counts too (`Camp/LastCall.cs:252`, `:554`) | It is a pack of today's set, sold on Saturdays only, and `EnterBlocked` (`Camp/WeekendCup.cs:606`) doesn't look at the time left, so its buyer can still enter |
| `SecretFacts.FreshFromCounter`, bound by the app | No new fact | The profile, the deck and the shipped `BaseCode` are enough |
| Three conditions, the second and third apart | One copy must meet both | "A card of the set" and "a copy from that set" would be two loops for the same thing |
| `IsHidden(cup)` | `TagCup.Hidden`, `IsTagCupListed`, `ListedTagCups` | Same rule, less to pass around |
| The loader reports a bad `hidden:` | `Circuits.HiddenCupProblems(Accomplishments)`, logged by `BindSecrets` | `Circuits` has no problem list and loads before the secrets do. A bad line fails closed: the cup stays hidden |
| `Partners` not mentioned | Also skips | Nothing changes today, all six are seated elsewhere. It keeps the rule whole for mods |
| The note stands on the pack's **row** | On the pack's **page**, under WHY THIS SET | The row is 64 high and its two lines are used: "5 left today, TU06, 2011" is the second. The page is where the pack is bought, so nobody buys without passing it |
| The note shows on Saturdays | Only once the Weekend Cup is open to the save | Before that it can't be acted on |
| Pencil ticks in `CalendarChip.cs` | A line of text in the tooltip, built in `CampaignScreen.cs` | `CalendarChip` only shows strings it is given |
| `CampaignState.Calendar.cs`, `CampaignState.cs`, `.Scouting.cs`, `.Qa.cs`, `.AlleyCheck.cs` in Unity's lists | No edit | Each asks `IsTagCupOpen` already, looks a cup up by name or index, or reads data the hidden cup doesn't have |
| Tests in `RecipeStampsTest`, `ChampionsTest`, `WallStudy` | No edit | They pass with the data in; step `leaks` covers stamps. `WallStudy.cs:186` loops all cups, which is wanted |
| Not mentioned | `Arbitrage.Calendar.cs:269` | Its Q5 rows compare finds with and without a calendar. `all-week` can only be found with one (probe) |
| Not mentioned | The Found card gets a second line naming the cup | Otherwise the only sign of a new node is the node. R3 does the same for its guest |

**Also no edit:** `Camp/CardRenumbers.cs` (section 5), `Camp/Secrets.cs`, `Camp/TagPartners.cs`, `Camp/GameCalendar.cs`, `UI/CalendarChip.cs`, `campaign/daytime.txt`; `CupClearScenes` (`Camp/Profile.cs:2287`), which serves only saves from before
the Champion's Circuit, and none of those can have seen `old-timers-clear`.

### 3.2 Part A: engine

**`Camp/Profile.cs`**

```csharp
// TagCup
public string HiddenUntil = "";                       // the secret's id, from "hidden: secret:<id>"; "" = an ordinary cup
public bool Hidden => HiddenUntil.Length > 0;
// Circuits
public bool IsTagCupListed(int cup, Profile profile); // in range, and (not Hidden, or Secrets.Found(profile, HiddenUntil))
public IReadOnlyList<int> ListedTagCups(Profile profile);
public IReadOnlyList<string> HiddenCupProblems(Accomplishments data); // "<cup>: hidden: <x> names no secret"
```

- `Parse`: `case "hidden" when cup != null`. `secret:<id>` with `Accomplishments.ValidId` gives the id; anything else is kept as `"?" + value`. No find is ever called that, so the cup stays hidden.
- `IsTagCupOpen`: `IsTagCupListed` replaces the range test; the rest stays.
- Skip hidden cups in `Seated`, `ChampionDeckOf` and `Partners`. `RecordTag`, `Migrate` and `TagPrizeKey` don't change.

**`Camp/RecipeBook.cs`, `CardUnlocks.cs`, `Story.cs`**: the skips of 2.5. Test `Hidden`, never `IsTagCupListed`: the skip doesn't end when the secret is found.

**`Camp/TournamentShelf.cs`**

```csharp
public const string FreshPrefix = "tpack:";
public static void MarkFresh(CalendarState state, PackSet set);    // Bought["tpack:<set.Info.Code>"], today, Count + 1
public static bool FreshToday(Profile profile, IReadOnlyList<uint> deck, Func<uint, uint> baseCode); // 2.2
```

`Buy` calls `MarkFresh` after its own count. `FreshToday` reads `profile.Calendar`: marks of today only. The product's own count and `Left` must not change.

**`Camp/LastCall.cs`**: in `Buy`, after the `Spend` succeeded (`:554`), `if (offer.Kind == LastTp)` mark each set in `sets`. The Box end and the bag don't count.

**`Acc`**: `"tpack"` in `Flags` (`:197`) and `SecretFlags` (`:199`); in `Met` (`:1253`), beside `"scouted"`: false when `context.Loaner`, or when `FreshToday(profile, MainDeck + ExtraDeck, Facts.BaseCode)` is false. On a `day` or `week` entry it is refused, as every secret flag.

**`Camp/CareerStats.cs`**: `public IReadOnlyList<int> WonDays(int week)`: the weekdays won, 0 for Monday, in order; empty when `ChallengeWeek != week`. The set is only emptied when the next duel is counted, so without that test Monday's tooltip would show last week.

**`Camp/Posters.cs`**, before `midnight-bill`, which must stay last:

```csharp
new Poster { Id = "old-timers", Title = "Old Timers' Night", Tagline = "Same time next Sunday", Card = 0, Ink = "#8A6A2F",
    HiddenUntil = "gus-old-timers", Unlock = "Win Old Timers' Night", Earned = (c, p) => p.Seen.Contains("old-timers-clear") },
```

**A's test:** C's steps `tpack`, `tagcup` and `leaks`. On its own, A must leave every shipped test passing with today's data but one: `CampaignTest`'s poster line (3.4).

### 3.3 Part B: data

- The three entries, the title (after `title: homework`), the poster line (after `poster: ryos-night`): 2.1.
- The cup, the calendar line and the two scenes: 2.4.
- `campaign/shop.txt`, at the end: one `pool: footer` with the 4 plain lines from Gus, then

```
pool: footer
hint: all-week
day: mon
old-gus: Win every day this week and I'll put a star on the calendar.

pool: footer
hint: old-timers
found: first-page
found: four-hours
old-gus: Hear the rest of our old stories and I'll get the whole crowd in.
```

- Document `hidden:` at the top of `circuits.txt`'s Tag Cup block (`:431`) and `tpack` at the top of `accomplishments.txt`.

**B's test:** `--texts-check`; C's steps `data` and `grammar`. B's data needs A's code: with the stubs alone the cup would be an ordinary open one, so B's checks wait for A.

### 3.4 Part C: harness

`SecretsTest.Breaks` gains `bigweek tpack oldtimers tagcup leaks`. The four `Meeting` fixtures below are the ones to get right:

- `all-week`: its `Make` fills `windays` with the six other days and sets the weekday. `Ready` runs only for events.
- `counter-fresh`: its `Make` buys through `TournamentShelf.Buy` or calls `MarkFresh`, adds a copy with the set code, and builds a `mode:weekend` context. Weekday 5.
- `old-timers`: its `Make` writes the four finds.
- `throwback`, met in the data's order on one save, now finds `[throwback, old-timers]`. Write that as the expected result, not as a skipped check.

| Step | Asserts | `--break` expectation |
|---|---|---|
| 1 `data` (extended) | 40 entries with exact scope, need, tag, pays, find; 12 titles and 10 posters; `HintIds` gains `all-week` and `old-timers`; 15 hints to 60 plain at most; `LateRecord` extended by the 6 new footers, after the old ones; `old-timers` stands after its four stories | as R1 |
| 2 `grammar` (extended) | `tpack` on a `week` entry is one problem; `hidden: secret:nobody`, `hidden: yes` and `hidden:` with a bad id on a cup are each one `HiddenCupProblems` line and leave the cup unlisted with every secret found; the shipped files give none | as R1 |
| 4 `once`, 7 `save`, 8 `listing` (extended) | over 40; still two tokens; an R3 save writes the same bytes | as R3 |
| 19 `bigweek` | through a real calendar: found on the seventh day's win, tag wins count; not with one day lost or played with the calendar off; not seven in a row over two weeks; not again next week. `WonDays` lists the days, and is empty for another week | the week never resets |
| 20 `tpack` | found with the card in the main deck, in the Extra Deck, with another art, after save and load, after the shop's year moved the set, with two sets bought, with Last Call's pack. Not: no pack today; no copy of that set; the card not in the deck; only in the side deck; a loaner; a loss; Locals; Sunday's cut; the next day. The product's own count is right after each buy. For the six sets of the design's table, a real pack's copies carry the set's code | the bought pack isn't needed |
| 21 `oldtimers` | found by the duel that finds the fourth story, whichever is fourth; on a save with all four, by the next real win, tag or not; not on load, a loss, a concession, or with three; once only; both scenes queued | the order in the file ignored: found one duel late |
| 22 `tagcup` | unfound: not open, not listed, no `InProgress`, `ListedTagCups` 7 with Golden Age cleared. Found: listed; open after the clear; blocked Monday to Saturday, free on Sunday, free without a calendar; closed and still listed after New Game+; open after the next clear. The poster: hidden, then waiting, then earned, and still there after New Game+ | open without the find |
| 23 `leaks` | the shipped circuits against the same text without the cup, **found and unfound**: the same recipe rows (104), pack and house prices, `ChampionDeckOf` for every partner, `Partners`, signature circuits, story events at every clear; the pre-Champion New Game+ save keeps the same recipes and stamps; a save's DP, tokens and `Seen` don't change on load | the cup is a source |

**The arbitrage rows**

| Row | File | Check |
|---|---|---|
| X1 | `Arbitrage.Secrets.cs:39` | wants 40 |
| X2/X3 | same | no edit; needs the three fixtures, on both saves alike |
| X5 | same, new | Unfound: `IsTagCupOpen` is false for the cup. Found: the first clear pays exactly 7,100 and 1 token; 200 rematches 150 each; a second clear no prize; three later laps 1,125 and 1 token each. Control: a cup whose prize pays every lap is caught |
| X5b | `Arbitrage.Champions.cs:78`, and `:13`, `:77` | clear tokens 47 becomes 48; the lap 49,060, exactly 1,125 more than without the cup, under 80,000 |
| X5c | `Arbitrage.Secrets.cs`, new | with and without the cup, every deck has the same recipe pack and house pack price. Control: the same cup without its `hidden:` line changes six |
| X5d | same, new | finding each of the three moves DP and tokens by 0 |
| Q5 | `Arbitrage.Calendar.cs:269` | compare listed finds only: leave out `Def.Hidden` on both sides. The DP comparison stays as it is |

**Edits to existing tests**

| File | Edit |
|---|---|
| `CampaignTest.cs:78` | 7 Tag Cups become 8 |
| `CampaignTest.cs:201` | `everything.Seen` gains `old-timers-clear` |
| `CampaignTest.cs:216-217` | the ink-only posters gain `old-timers`, in both lines and in the message |
| `CareerTest.cs:258-268` | hidden 37 becomes 40. The listed counts must not change |
| `CalendarTest.cs:228-241` | `want` gains `("old-timers", "tagcup:Old Timers' Night", 2, false)`; `wantCount` 11 becomes 12 (its break, 10, becomes 11); a third gated event, Sunday |

**C's test:** every `--break` must fail its step.

### 3.5 Part D1: Unity, duel side

- `UI/DuelController.cs`, "Tag Cups cleared: x of N" (`:1933`): count and total over `ListedTagCups(profile)`.
- The same file, "New Tag Cup: ..." after a circuit's clear (`:7701`): only cups for which `IsTagCupListed`. A save that found the secret first gets the line when it clears Golden Age.
- `UI/DuelController.ClimbCheck.cs:420`: skip `Hidden` cups. It builds "decks still met", which must match `RecipeBook.All`.
- `UI/DuelController.CalendarCheck.cs:112`: 11 events become 12.

**D1's test:** `-climbcheck`, `-calendarcheck`, `-championscheck`; the mutants `cupcount` and `cupnews`, read here through `CampaignState.SecretsMutant`, fail their rows in D2's check.

### 3.6 Part D2: Unity, screens and the check

**`UI/CampaignScreen.cs`, the map** (`:1784`). Loop over `ListedTagCups(profile)`; `t` stays the cup's own index. When an earlier listed cup has the same `After`, put this one on the other side: `at.x = from.x > MapWidth / 2 ? from.x + 210 : from.x - 210`.
Here that is x 685 of 800 (calculated). The selection guard (`:159`) needs no edit.

**The same file, the day chip's tooltip** (`:3407`). After the time-left line, always while the calendar runs: "Won this week: Mon ✓ · Tue ✓ · Thu ✓", from `Career.WonDays(c.Week)`; no line when it is empty. It never says how many are missing. The next loop (`:3431`) names the
day and says it "is tonight", which would read "Quiet Sunday is tonight: start Old Timers' Night ...". For a cup that is `Hidden`, use the words file's own line instead; Friday's stays.

**`UI/ShopScreen.cs`, the Tournament Pack's page** (`:1281`). Under "At the counter today only", a second WHY THIS SET line, dim: Gus's note. Only when the product's page is shown, `Career.Find("counter-fresh")` exists and isn't found, and `_state.Cup?.IsOpen(profile) == true`.
Show it even when none are left: the packs may be in the player's hands. Redraw after a purchase as today. No other row or page changes.

**`UI/ScorebookScreen.Career.cs:558`**: "Tag Cups cleared" over `ListedTagCups`, both numbers.

**`UI/CampaignState.Secrets.cs`**

- `BindSecrets`: log each `Circuits.HiddenCupProblems(Career)` line beside `CheckNames`'s.
- The Found card: when a Tag Cup's `HiddenUntil` is one of the finds, add a line naming the cup and its day. R3's `SecretGuest` line for Bryony (`:169`) shows only on a card with one find. `old-timers` nearly always comes with the fourth story, so this line must show with several finds too.
- `SecretRewardWord` (`:206`): "Tag Cup" for that entry, as "Guest" for Bryony's.

**`UI/DuelController.SecretsCheck.cs`**: row 0 wants 40. New rows, after R3's 31:

| Row | Proves | Mutant(s), each must fail the row |
|---|---|---|
| 32 | Golden Age cleared, secret unfound: 7 nodes, no tooltip line on a Sunday, "x of 7" in the results and the Scorebook, no "New Tag Cup" line for it at that clear, no poster in the Locker. The six pack prices and the recipe rows as without the cup | `cupleak`, `cupcount` |
| 33 | A win that finds the fourth story: the Found card with both names and the cup's line, then both scenes; the node is there and overlaps neither the Advanced cup, its label nor a circuit (rectangles compared, and a screenshot); refused on Saturday with its day named; on Sunday a real duel starts from the cup's screen and costs 2. Found first and Golden Age cleared later: the "New Tag Cup" line | `cupside`, `cupnews`, `cupword` |
| 34 | A Saturday: the note on the pack's page; not on another set's page, not before the Weekend Cup is open, not once found. A pack bought through the real button, its card put in the deck, a Weekend Cup win through the results path: found, and the title in the Locker | `freshnote`, `freshgate` |
| 35 | The tooltip names exactly the days won; empty on a new week before the first duel; the seventh day's win finds All Week Long and its poster hangs. Old Timers' Night cleared: `old-timers-clear` plays, the poster is earned, no recipe row and no "Recipe unlocked" line | `wondays`, `wonstale` |

9 new mutants, 64 in all. `cupcount` and `cupnews` are read in D1's files (and `cupcount` in the Scorebook), the rest in D2's.

**D2's test:** the whole check.

## 4. Stubs

One commit, made by the coordinator when the owner says commits are fine. It must build in the harness and in Unity, and every test must still pass.

| File | Stub |
|---|---|
| `Camp/Profile.cs` | `TagCup.HiddenUntil`, `Hidden`; `IsTagCupListed` returning the range test; `ListedTagCups` returning every index; `HiddenCupProblems` empty |
| `Camp/TournamentShelf.cs` | `FreshPrefix`; `MarkFresh` empty; `FreshToday` false |
| `Camp/CareerStats.cs` | `WonDays` empty |

After the stubs only the part named in 3.1 edits a file.

## 5. Save lines

**No new kind of line.**

| What | Kept as | Registered |
|---|---|---|
| The three finds | `acc <id> ...` | `KeysWithoutIds`, already |
| The set bought today | `calendarbought <day> <n> tpack:<code>` | `calendarbought` is in `KeysWithoutIds` (`Camp/CardRenumbers.cs:237`), already |
| Weekdays won | `careerweekset <week> windays ...` | already |
| The cup's wins, prize, scene | as any Tag Cup's: `MatchWins`, `prizes:`, `Seen` | already |
| The poster | derived from `Seen` | |

A set code is not a card id, so no renumber touches it, and neither `IdFields` nor `KeysWithoutIds` changes. An older build reads `calendarbought` lines for any thing and keeps them for the day. Proof wanted: `--renumber-test`, step 20's save and load, and an R3 save with the same bytes after load and save.

## 6. Text slots

A Narrative Designer writes these into `SECRETS-R4-WORDS-2026-12-30.md`. The words in 2.1, 2.4 and 3.3 are drafts. **Rule for all: a hint never names the secret, the reward or a number still to do.**

| Slot | File, key | Speaker | Longest allowed |
|---|---|---|---|
| 3 names | `accomplishments.txt`, `acc:` | none | 32 |
| 3 descriptions | the same, `text:` | none | 70 |
| 3 notes | the same, `hidden:`, first field; each quotes its hint | Gus | 70 |
| 1 title | the same, `title: counter-fresh` | none | 22 |
| 1 poster, title and tagline | the same, `poster: all-week` | none | title 22, tagline 45 |
| 4 plain footers, true at any hour, day and point of the story | `shop.txt`, `pool: footer` | Gus | 110 |
| 2 hint footers | the same, `hint: all-week`, `hint: old-timers` | Gus | 110 |
| Scene, the find | `story.txt`, `gus-old-timers` | Gus, Ines (others welcome) | about 105 a line, 5 lines |
| Scene, the clear | `story.txt`, `old-timers-clear` | Wren (`goat-control`), Gus | the same |
| Cup name and blurb | `circuits.txt`, `tagcup:`, `blurb:` | none | name 24, blurb 115 |
| Poster title, tagline, unlock line | `Camp/Posters.cs`, `old-timers` | none | 22, 45, 40 |
| The pack page's note | `UI/ShopScreen.cs` | Gus | 90. Draft: "Folks open these at the counter and play 'em the same night. Win with one, I'll remember it." is 92: trim it |
| The tooltip's days won | `UI/CampaignScreen.cs` | none | one line: "Won this week: Mon ✓ · Tue ✓" |
| The tooltip's line for a cup that is on all day | the same | none | 90 |
| The Found card's line for the cup; the Scorebook's reward word ("Tag Cup") | `UI/CampaignState.Secrets.cs` | none | 48; 12 |

The cup's name is used in `circuits.txt`, `calendar.txt` and `story.txt`'s `cupclear:`. Changing it means changing all three, and it can't change after release: the prize mark is saved under it.

Two facts to keep: the clear scene plays in any part of a Sunday, and a player will often lose this cup first.

## 7. Traps

1. **Copies carry a set code only when the card texts and the printings are both loaded** (`Camp/Profile.cs:465`). A test that sets only `Collection.Printings` gets copies with an empty `Set`, and `tpack` can never pass. Set `Collection.Texts` too (this cost the probe a run).
2. **`AfterDuel` finds no duel secret without stats.** Pass a `DuelStats`, even a plain one.
3. **`Hidden` and "not listed" are two rules.** Using `IsTagCupListed` for the skips of 2.5 brings all four leaks back the moment the secret is found. Step `leaks` runs both ways for this.
4. **The cup must be last in `circuits.txt`, and its name final.** Wins are saved by position, the prize by name.
5. **The calendar line must stand above `tagcup:*`** and its name must match the cup's: an unknown target turns the whole calendar off. A's and B's work must land together.
6. **`midnight-bill` stays the last poster** (`UI/DuelController.AlleyCheck.cs:1688`, `Harness/AlleyTest.Invitational.cs:463`, `Harness/CareerTest.cs:1907`).
7. **The day turns after `AfterDuel`,** and `Turn` clears the marks. Don't read them later in the results.
8. **`Bought` also holds the product's count.** Keep the prefixes apart: `product:` and `tpack:`. Anything that sums `Bought` would count a pack twice.
9. **`Collection.All` is long.** `FreshToday` must return early when no set is marked today, which is every duel but a Saturday's.
10. **Entry locks the deck.** Buy, open, swap the card in, then enter. A check that enters first can't pass.
11. **`numbered: footer 70`.** New footers only at the end of `shop.txt`.
12. **The mutants that skip rows of `RecipeBook` can't live in Unity.** The leaks are proven in the harness; row 32 only looks at the result.
13. **`ChampionsCheck` and the harness's veterans win every cup by index** (`UI/DuelController.ChampionsCheck.cs:253`), the hidden one too. That is harmless, but a count of "all Tag Cups" there may say 7 where the data says 8.
14. **CPUs aren't touched.** Difficulty comes from the decks and from when the cup opens (D4).
15. LF endings; no `bin/` or `obj/` under `src/`; no card pictures; the owner's save is read or copied only; one Unity at a time (`mkdir build/.unity-lock`).

**Depends on R3** (its Unity parts were still changing):

| R4 needs | From R3 | If it moves |
|---|---|---|
| The entry `throwback`, a duel entry found by a win; file order; finds written at once | committed | |
| `DuelContext.ExtraDeck`, filled with base codes in `UI/DuelController.Career.cs` | engine committed, Unity in progress | without it, an Extra Deck card doesn't count in the app |
| `BindSecrets` with `CheckNames` and its logging; `SecretGuest`, `SecretGave`, `SecretRewardWord` as instance methods | in progress | D2's two edits follow whatever shape they take |
| `-secretscheck` rows 0 to 31, 55 mutants | in progress | renumber R4's rows |
| `CalendarCheck.cs:112` at 11 events; `ScorebookScreen.Career.cs` "Guests beaten" beside "Tag Cups cleared" | in progress | |
| `UI/DuelController.cs`, `CampaignScreen.cs`, `ShopScreen.cs` committed before D1 and D2 start | in progress | **start D only after R3's Unity commit** |

### Added after the review (2026-12-30)

- **A bad `hidden:` line fails closed only after the check has run.** `Circuits.HiddenCupProblems(data)` remembers the cups it names, and `IsTagCupListed` refuses them whatever the save has earned. Whoever loads both files must call it once, before a save is read. In the app that is `BindSecrets` in `CampaignState.Secrets.cs`: call `Circuits.HiddenCupProblems(Career)` and log each line, **above** the early `if (ReferenceEquals(Career, Accomplishments.Empty)) return;` (below it, a mod with no `accomplishments.txt` would skip the check). `-secretscheck` needs a row, with a mutant that removes the call, showing a cup behind `hidden: secret:trapsmith` staying off the map on a save that earned everything.
- **`all-week` counts a day won by the alley's turn cap.** `week.windays` is shipped and feeds the weekly challenges, so it is left as it is: seven cap-won days alone find nothing, and one real win in that week then finds the secret. Owner decision D5 below.
- **`kozmo` has a hand-written scouting entry** (`campaign/scouting.txt`), which also shows for Captain Mae's circuit match.

## 8. Verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/secrets
H="dotnet build/bin/secrets/Ygo.Harness.dll"      # run both blocks with bash: zsh doesn't split $H
$H --secrets-test
for s in data grammar edges once losses keepsake save listing triggers guard counters decks looks gift events week bryony names \
  bigweek tpack oldtimers tagcup leaks; do
  $H --secrets-test --break $s && echo "MUTANT PASSED: $s"; done
for t in career calendar campaign renumber weekend daytime road deckbuilding champions ladder full-strength album tag; do $H --$t-test || echo "FAILED: $t"; done
$H --texts-check
$H --road-check                 # read its text: it exits 0 even with problems
for o in Secrets Champion Calendar Daytime Weekend Concede; do $H --arbitrage --only $o || echo "FAILED: $o"; done
$H --arbitrage
python3 tools/check_color_literals.py
```

App checks, one at a time, from a check build ([DEVELOPING.md, App checks](../DEVELOPING.md#app-checks)):

```bash
/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath unity \
  -buildTarget OSXUniversal -executeMethod ProjectSetup.BuildMac -buildout "build/qa-secrets/Duel Circuit.app" -logFile build/qa-secrets/build.log
APP="$PWD/build/qa-secrets/Duel Circuit.app/Contents/MacOS/Duel Circuit"
run() { OUT="$PWD/build/qa-secrets/checks/$1${2:+-$2}"; mkdir -p "$OUT/mods" "$OUT/out"
        "$APP" -mods "$OUT/mods" "-$1" "$OUT/out" ${2:+-secretsmutant $2} -mute -logFile "$OUT/log.txt"; }
run secretscheck
for m in cupleak cupcount cupside cupnews cupword freshnote freshgate wondays wonstale unbindbase extradeck guestword scene; do
  run secretscheck $m; done   # each must fail its row
for c in championscheck calendarcheck climbcheck shopcheck pickcheck tagcheck scorebookcheck alleycheck campaigncheck daytimecheck layoutcheck padcheck; do run $c; done
```

(The last four mutants are earlier stages', for code this stage touches.) Delete a check's folder before running it again. Last: load a **copy** of the owner's save. Expect the same DP, tokens, recipes and pack prices, no eighth cup unless it has the four stories and then
wins a duel, and the original unchanged byte for byte.

Then Code Reviewer, one fix round, Evidence Collector, Technical Writer (`docs/DEVELOPING.md`; `docs/MODDING.md`, "Secrets (data)" at `:836` for `tpack`, and the Tag Cup format for `hidden:`).

**After shipping**, measure the cup for the "Stuck?" advice, in the background from a harness copy: `--wall-study --every-wall --only "Old Timers" --games 40 --seed 1 --write`. Look at the diff of `campaign/wall-advice.txt`: only this cup's rows may change.

## 9. Not verified

- **No R4 code is in the repository.** Part A and B's changes were tried in a scratch copy of `src/` and `campaign/`, built and tested there. No Unity code was written or run.
- **Needs the app:** the node's place and its label; the note's fit on the pack's page; the tooltip's length on a late Sunday; the Found card with two finds from one duel.
- **Last Call's mark** compiled but was not exercised by a probe. Step 20 must.
- **The new steps, rows and mutants** are designed, not written.
- How often players will find each. No player data exists.
- **Win rates come from a CPU stand-in**, 40 duels an option: about 15 points either way, and the best of twelve options flatters the best. The Fall Format, champion lap and easier roster's figures are the design's, not rerun.

**Probes run (2026-12-30, scratch copies; the repository's code and data were not changed).**

| Probe | Result |
|---|---|
| Leaks, today's engine with the cup | recipes 104 to 110; `kozmo`, `radiant-typhoon` packs 1,500 to 1,000 (house 750 to 500); the other four 2,500 to 1,000 (1,250 to 500); Ines `goat-control` to `chaos-ritual` in a champion lap; the pre-Champion New Game+ save keeps 69 recipes, not 64, and 21 stamps, not 16; first-lap and migrated saves: none |
| Leaks, trial engine | 104 to 104; all six prices unchanged; Ines `goat-control`; 64 and 64; stamps equal; the cup not open |
| `old-timers`, committed engine | three stories and a plain win: nothing. The fourth story's duel finds `throwback, old-timers`. All four already: loss no, conceded win no, tag win yes, again no. DP and tokens 0 |
| `all-week`, committed engine | found on the seventh day's win. Not the next Monday, not seven in a row over two weeks, not with the calendar off on Thursday, not with Thursday lost |
| `tpack`, trial engine | found: card in the main deck, in the Extra Deck, after a reload, after the counter's set moved from TU06 to OP12, with two sets bought. Not: no pack today, no copy of that set, card not in the deck, Locals, a loss, the next day. After two buys "3 of 5 left", as it should |
| 5 real packs from each of TP7, TU06, TU08, OP12, OP23, UP02 | 45 cards each, all 45 with a copy of that set; one in the deck finds it |
| Today's set by shop year, 2005 to 2026 | changes at 16 of 21 steps |
| The cup's pay | 1,100, 1,100, 4,900: 7,100 and 1 token; rematch 150; loss 50; conceded 0; next lap 1,125 and 1 token; loaner 5,450 |
| Trial engine, today's data | every harness test passes but the poster count |
| Trial engine and data | the only failures are the ones 3.4 edits. Weekend, renumber, full-strength, deckbuilding, road, ladder, champions, tag, capsule and texts tests pass |
| `--arbitrage --only Champion`, trial | 49,060 DP a lap, 48 tokens; fails only on "want 47" |
| `--arbitrage --only Calendar`, trial | two Q5 rows fail; the one difference is `all-week` on day 6. With 3.4's edit both pass; DP a duel is 400.0 with and without |
| `--arbitrage --only Secrets`, trial | X1 ("want 37") and X2 (no fixtures for the three yet) fail; every ledger total equal; the rest pass |
| `--only Daytime`, `Career`, `Concede`, trial | pass; the concede loop runs on this cup, its "last Tag Cup" |

**The wall study, rerun with the design's command** (roster A, Golden Age just cleared, 12 options a match, 40 duels each, 17 minutes):

| Match | Best option | Won |
|---|---|---|
| 1 | borrowed `six-samurai`, partner Kit with `dragon-ruler` | 50% |
| 2 | borrowed `dragon-ruler`, partner Ignatia with `dragon-ruler` | 27% |
| 3 | Mekk-Knight Evolved, partner Ignatia with `dragon-ruler` | 37% |

The same as the design's three figures.

## 10. Owner decisions

**Open.** Recommendation first; the build starts on the first option of each.

- **D1. What Fresh Off the Counter asks for.** A pack bought that day, and a card of that set in your deck / any card of today's set in your deck. The second would be found by accident: in 2026, 62 of the 91 built-in decks legal by then already hold one.
- **D2. A poster for winning Old Timers' Night.** Yes, ink only, no DP / no: the prize, the token and the scene only.
- **D3. The champion lap's decks.** The same six in every lap / stronger ones in a champion lap. The same decks fit the story, but a player with a top deck then wins 80 to 95% of the matches. Stronger ones need a new roster and another study.
- **D4. How hard the cup is when it first opens.** Keep the chosen roster / use the easier roster / open the cup later. CPUs always play at full strength, so the only levers are which decks they bring and when the cup opens.
  **Decided (owner, 2027-01-01): keep the chosen roster.** Measured after shipping, 40 games an option, the best pairing wins 50% of match 1, 25% of match 2 and 42% of match 3.

  | Option | Match 1 | Match 2 | Match 3 | All three at the first try | Duels to finish |
  |---|---|---|---|---|---|
  | Chosen roster, Golden Age just cleared | 50% | 27% | 37% | about 5% | about 8 |
  | Easier roster, same moment | 60% | 47% | 57% | about 16% | about 5 or 6 |
  | Chosen roster, after Fall Format | 77% | 77% | 77% | about 47% | about 4 |

  A lost match is played again and matches won stay won, so 5% is the chance of a clean sweep, not of ever winning. The cup is optional and never closes. The easier roster is `kozmo + six-samurai`, `radiant-typhoon + magistus-fairy-tail`, `chaos-ritual + zombies`: it drops the decks of Brask, Hollis and Gus.
  Opening it after Fall Format (`after: Expert Series: Fall Format`) makes a player who has the secret wait six circuits, and raises the first clear from 7,100 to 10,475 DP (calculated), so section 2.6 and X5 would change with it.

- **D5. A day won by the alley's turn cap counts for All Week Long.** Recommended: **yes, as built** (the day counter is shipped and shared with the weekly challenges; the finding duel itself must still be a real win). Alternative: only days with a real win count, which needs a second counter beside `week.windays`.

**Decided (owner, 2026-12-29).** Fresh Off the Counter is for a Weekend Cup Saturday; four stages, of which this is the last.

**Decided (owner, 2026-12-01).** Normal Tag Cup pay (decision 13); Sundays only; no recipe for winning the cup; secrets pay no DP; nothing granted on load.
