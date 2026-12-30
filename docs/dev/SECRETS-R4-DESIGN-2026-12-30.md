# Secrets R4: the big week, and Old Timers' Night (JAK-60, design, 2026-12-30)

The last stage of the secrets: `counter-fresh`, `all-week`, `old-timers`, and the Tag Cup the third one opens. Design only.
Read with [SECRETS-REFRESH-2026-12-29.md](SECRETS-REFRESH-2026-12-29.md) and [SECRETS-SPEC-2026-12-01.md](SECRETS-SPEC-2026-12-01.md)
(S5). Where this page differs from either, this page wins. The code read is commit `f7a3231` (R1 and R2 shipped).

`Camp/` = `src/Ygo.Engine/Campaign/`, `UI/` = `unity/Assets/Scripts/`, `Harness/` = `src/Ygo.Harness/`, `Acc` = `Camp/Accomplishments.cs`.
**(measured)** = run for this page. **(calculated)** = arithmetic from the data. **[PLACEHOLDER]** = a guess, with how to measure it.

Changelog: v1, 2026-12-30.

## 1. What changed from the earlier plans

1. **Hiding the cup takes four fixes, not one.** Adding the cup's data the plain way also shows six locked recipe rows, cuts six
   decks' pack prices, and hands Ines a stronger deck as your partner (section 4, measured).
2. **R4 needs no new engine scope.** `old-timers` works as an ordinary duel entry placed last in the file (section 6.3, measured).
   R4 needs one thing from R3: the entry `throwback`.
3. **`counter-fresh` needs a tighter check.** The planned one, "a card of today's set is in your deck", is met by accident: in
   2026, 62 of the 91 built-in decks legal by then already hold one (measured). R4 asks for a pack bought today.
4. **The `all-week` hint moves from Sunday to Monday.** The week runs Monday to Sunday, so on Sunday it is too late to act on.
5. **The old win-rate table was too kind.** It let the player borrow decks that only the hidden cup itself had unlocked (section 3).
6. **The cup's place on the map is taken.** The Advanced Tag Cup already hangs off the same circuit (section 2.6).

## 2. Old Timers' Night

### 2.1 What the player should feel

*You listened to the old crowd's stories. Now they trust you enough to stop going easy.* The decision is what to bring: which deck,
which partner, and whether to play tonight or come back stronger.

### 2.2 Who plays, with what

| Match | They play | Deck ratings |
|---|---|---|
| 1 | Tink `kozmo` + Captain Brask `k9-vanquish-soul` | 1613 + 1673 |
| 2 | Shepherd Wren `radiant-typhoon` + Professor Hollis `kashtira` | 1674 + 1828 |
| 3 | Ines `chaos-ritual` + Old Gus `eldlich` | 1896 + 1764 |

The same decks in every lap. This is the roster of the first spec. It was measured against an easier one and kept (section 3).

All five regulars and Gus are already in the game, and so is every deck. Wren is the character id `goat-control`.

### 2.3 Format, day and hours

| Rule | Value | Why |
|---|---|---|
| Format | Three tag matches, best of one | Every Tag Cup works this way. No new format code |
| Day | Sundays, any part of the day | "Sunday, by the window." It is Quiet Sunday |
| Time | 2 of the day's 4 | Same as every Tag Cup. The Weekend Cup's final day also costs 2, so both fit in one Sunday (calculated) |
| Entry fee | None | No Tag Cup has one |
| Losing | Play the match again. Once started, the cup can go on until it is won or 8 duels are played that day | The calendar's `event-duels 8` rule |
| Rematches | Any day, as single duels | As every Tag Cup |
| CPUs | Full strength. No ban list for them | Owner rule |

**Regulars' hours don't block it.** In `daytime.txt`, Hollis is in the shop in the morning and Wren and Ines in the afternoon. No single
part of the day has everyone. Those hours only decide who is seen in the shop: no duel waits on them. The story covers it: Gus
"gets the whole crowd in". So no `slot-event:` line and no change to `daytime.txt`.

### 2.4 When it opens

Both must hold:

- the secret `old-timers` is found (kept for good, also through New Game+), and
- the Golden Age Championship is cleared in this lap.

As with other cups, a match already won this lap also keeps it open. Until the secret is found, no screen, count, map or list shows it.

### 2.5 What it pays, and what the player keeps

Pay is the normal Tag Cup pay (decision 13, 2026-12-01). The sums are in section 5. For winning, the player keeps:

- the prize and 1 Card Token (the token again each lap);
- the scene `old-timers-clear`;
- **a poster, "Old Timers' Night"** (new here; no DP).

**No recipe, ever.** These are the decks they never show anyone.

### 2.6 Data

`campaign/circuits.txt`, **last** among the Tag Cups. Saves store a cup's wins by its position, so the end is the safe place.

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

`campaign/calendar.txt`, above the `tagcup:*` line:

```
event: old-timers | tagcup:Old Timers' Night | 2 | sun
```

`Camp/Posters.cs`: one poster, `Id "old-timers"`, title "Old Timers' Night", tagline "Same time next Sunday", ink only (`Card = 0`),
`HiddenUntil = "gus-old-timers"`, earned when the scene `old-timers-clear` has been seen. (Cup wins are wiped by New Game+; a seen
scene is not.) Put it **before** `midnight-bill`: `DuelController.AlleyCheck.cs:1688` expects that poster last.

`campaign/story.txt`: the two scenes `gus-old-timers` and `old-timers-clear`, as written in SECRETS-SPEC 4.6 and 10.

**Map.** `UI/CampaignScreen.cs:1748` puts a cup 210 px beside the circuit it follows, on the open side. Both this cup and the Advanced
Tag Cup follow the Golden Age Championship, so they would be drawn on top of each other. A second listed cup at the same circuit goes
on the other side. For this circuit that is x 685 of 800 (calculated), clear of the next node. Check the name label in a screenshot.

**Music.** The eighth cup gets the theme `tagcup` in the fourth key, the same as the Advanced Tag Cup's. Nothing to build.

### 2.7 Edge cases

| Case | What happens |
|---|---|
| Secret found on a weekday | The cup appears, reading "Sundays · in N days" |
| Secret found, New Game+ started | The cup shows again once the Golden Age Championship is cleared again |
| Calendar off | Playable any day |
| Cup under way, 8 duels played | The day may close. Matches won stay won |
| The player's partner is Wren, Ines or another opponent | Refused for the match that person plays in, as in every cup |
| A mod removes the secret's entry | The cup stays hidden. The loader reports a `hidden:` line that names no secret |

## 3. Difficulty, measured

### 3.1 The result

Each figure is the best option a player has at that point: their deck, and the partner with that partner's deck. 40 duels an option,
the same seeds, every CPU at full strength **(measured)**.

| Roster | When | Match 1 | Match 2 | Match 3 | All three at the first try | Duels to finish |
|---|---|---|---|---|---|---|
| **A (chosen)** | It can first open: Golden Age just cleared | 50% | 27% | 37% | 5% | 8.3 |
| **A** | Expert band: Fall Format cleared | 77% | 77% | 77% | 47% | 3.9 |
| **A** | Champion lap: every recipe kept | 95% | 90% | 80% | 68% | 3.4 |
| C, easier | Golden Age just cleared | 60% | 47% | 57% | 16% | 5.5 |

The last two columns are calculated from the first three. A lost match is simply played again.

Roster C is `kozmo + six-samurai`, `radiant-typhoon + magistus-fairy-tail`, `chaos-ritual + zombies`.

**With your own deck** (the Mekk-Knight Evolved starter) and the best partner, roster A gives 32 / 25 / 37% at opening, 55 / 67 / 55%
in the Expert band and 77 / 70 / 62% in the champion lap. **With your own deck, and Gus with `zombies` as partner,** it stays at 17 to 32% throughout.

### 3.2 What it means

- **Roster A is right.** At opening it is a wall, but it is optional and no match is hopeless. One
  band later a prepared player wins about three in four. That is a fair, hard night.
- **Preparing is what helps.** The partner is worth as much as the deck. From worst to best choice, match 3 goes from 17% to 77% in the
  Expert band.
- **It gets gentler with a top deck late on.** At 95 / 90 / 80%, match 1 is then a warm-up. For scale, the Master Tag Cup's best options
  are 71 / 65 / 75% in `campaign/wall-advice.txt` (32 duels each). Decision 3 covers this.
- Roster C is kinder at opening. But it swaps out three of the six decks, Brask's, Hollis's and Gus's, and by the Expert band it
  would no longer be hard (that last part is a guess: C was measured only at opening).
- **A player who finds the secret at once will most likely lose first.** Gus's closing line, "Bring something better", already fits. The "Stuck?"
  advice will name the best partner once the cup is measured into it (section 8).

### 3.3 Why the old table was wrong

The refresh reported 80 / 72 / 57% for the first lap at opening. In that run the study counted the hidden cup's own decks as already
unlocked, so its "player" borrowed `kashtira` and `chaos-ritual`. That is leak 1 of section 4, inside the measuring tool. For this page
the cup is skipped as a source, as the fix will do. The honest opening figures are 50 / 27 / 37%.

### 3.4 How it was run

The harness was a scratch copy of `src/` with one change: a Tag Cup whose name starts with "Old Timers" is skipped in
`RecipeBook.All`, in the `Seated` set and in `ChampionDeckOf`. `$S` is
`/private/tmp/claude-501/s/117498721440/scratchpad/secrets-r4design`. Each `--circuits` file is `campaign/circuits.txt` plus the cup after
the circuit named in the table.

```
dotnet $S/build/h/Ygo.Harness.dll --wall-study --every-wall --only "Old Timers" --games 40 --seed 1 --circuits $S/a.txt       # A at opening. Stopped after its three matches
dotnet $S/build/h/Ygo.Harness.dll --wall-study --games 40 --seed 1 --every-wall --only "A-fall" --circuits $S/a.txt           # A, Expert band
dotnet $S/build/h/Ygo.Harness.dll --wall-study --games 40 --seed 1 --ngplus --only "Old Timers" --circuits $S/a-ng.txt         # A, champion lap
dotnet $S/build/h/Ygo.Harness.dll --wall-study --games 40 --seed 1 --every-wall --only "C-golden" --partners 1 --circuits $S/bc.txt  # C at opening
```

Once the fix is built, the plain harness gives the same without a patch: `--wall-study --every-wall --only "Old Timers" --games 40 --seed 1`,
then the same with `--ngplus`. Two limits:

- **40 duels is about ±15 points**, and "best of 9 to 15 options" flatters the best one. Read the table as wall, fair, easy.
- The first-lap run after the last Master circuit gave the same figures as the champion lap in matches 1 and 2. It plays the same decks
  and seeds, so it is not a second proof. Its third match was not run.

## 4. The leaks, and what an old save gets

### 4.1 What leaks if the data simply lands

Measured with the shipped engine and a copy of `circuits.txt` holding the cup.

| # | Leak | Who is hit | Before → after |
|---|---|---|---|
| 1 | **Recipe book rows.** It lists the six decks with "Old Timers' Night" as their source | Every save | 104 → 110 rows |
| 2 | **Pack prices.** A deck's recipe pack takes its price from the earliest place the deck appears | Every save | `kozmo`, `radiant-typhoon` 1,500 → 1,000 DP; `k9-vanquish-soul`, `kashtira`, `chaos-ritual`, `eldlich` 2,500 → 1,000 DP. House packs: 750 and 1,250 → 500 |
| 3 | **Ines as your partner.** In a champion lap she brings `chaos-ritual` instead of `goat-control` | Every save in a champion lap that has beaten her | |
| 4 | **Free recipes on load** (the refresh's leak) | See 4.2 | Five recipes, or six if she was beaten |

### 4.2 The recipe leak, exactly

The refresh said old saves get the recipes on load. It is narrower. `MigrateChampion` runs once per save, on saves from before the
Champion's Circuit (2026-11-30). For a save already in New Game+ it keeps every recipe whose owner the player has beaten.

| Save | Recipes handed out on load (measured) |
|---|---|
| Already loaded once since the Champion's Circuit | none |
| From before it, first lap | none |
| From before it, in New Game+ | `tink kozmo`, `brask k9-vanquish-soul`, `goat-control radiant-typhoon`, `hollis kashtira`, `old-gus eldlich`, and `ines chaos-ritual` if she was beaten |

### 4.3 The fix: a hidden cup is never a source

Two rules. One is permanent and one ends when the secret is found.

**Permanent.** A cup with a `hidden:` line never counts as a place to get a deck, a price or a meeting. Skip it in:

| Where | Stops |
|---|---|
| `RecipeBook.All` (`Camp/RecipeBook.cs:109`) | leaks 1, 2 and 4, and stamps |
| `RecipeBook`'s match lookups (`:152`, `:189`) | a "recipe unlocked" line after a win |
| `Circuits`' constructor, the `Seated` set (`Camp/Profile.cs:2125`), and `ChampionDeckOf` (`:2214`) | leak 3 |
| `CardUnlocks` (`:290`, `:349`) | Ines's signature gifts moving to a later circuit |
| `Story.Events` (`Camp/Story.cs:390`) | an "open" event at the Golden Age clear |

**Until found.** `IsTagCupOpen` returns false. Every list and count goes through one new call, `Circuits.ListedTagCups(profile)`: the
map, the calendar tooltip, "Tag Cups cleared: x of N" (`UI/DuelController.cs:1929`, `UI/ScorebookScreen.Career.cs:558`), the "New Tag
Cup" line (`UI/DuelController.cs:7689`), the partner list, scouting and the QA pickers.

One thing stays as it is: after three wins with Tink as an opponent here, he may bring `kozmo` when he is your partner. That is the
shipped rule for every tag opponent.

### 4.4 What an old save sees and gets with the fix

- **On load: nothing.** No recipe, stamp, price change, scene, poster or DP. The saved list of cup names gains the eighth name.
- Stories already found count. If a save already has all four, `old-timers` is found at its **next real win**, not on load.
- A save that has never cleared the Golden Age Championship can find the secret. The cup then waits for that clear.
- "Tag Cups cleared: 7 of 7" stays 7 of 7 until the secret is found. It then reads 7 of 8.

## 5. Economy

The cup follows the Golden Age Championship (circuit index 10, win pay `150 + 75 × 10 = 900`). All figures below come from
`Circuits.RecordTag` on a fresh save, past the level cap **(measured)**.

| Result | DP | Ledger kind |
|---|---|---|
| First win of a match | 900 + 200 tag bonus = **1,100** | `tag` |
| First clear, once per save | **3,800** + 1 Card Token | `tag.prize` |
| **Whole first clear** | 3 × 1,100 + 3,800 = **7,100** + 1 token | |
| The same with borrowed decks | 3 × 550 + 3,800 = **5,450** | |
| A later lap | 3 × 375 = **1,125** + 1 token, no prize | `tag` |
| Rematch | **150** | `tag` |
| Loss | **50**; conceded **0** | `tag.loss` |

**Is it DP-positive? No loop is.**

- The 7,100 is a one-time sum, like the other cups' first clears. The ledger mark for the prize is per cup name, so it is paid once.
- The only thing to repeat is a 150 DP rematch, the rate of every cleared match. At 12 duels an hour that is 1,800 DP, under the
  5,000 ceiling. Losing on purpose pays 50, less than winning.
- A champion lap grows by 1,125, from 47,935 DP (measured, `--arbitrage --only Champion`) to **49,060** (calculated), under its 80,000
  ceiling.
- It opens no recipe, so nothing can be bought cheaper and sold. Leak 2 **would** have broken this: that is why the price row is a test.
- The three secrets pay a title, a poster and a scene: 0 DP.

**What `--arbitrage` must check:**

| Row | Check |
|---|---|
| X5 (`Arbitrage.Secrets.cs`) | Secret not found: the cup's three matches can't be entered. Found: the first clear pays exactly 7,100 and 1 token; 200 rematches pay 150 each; a second clear pays no prize; three laps pay 1,125 and 1 token each |
| X5b (`Arbitrage.Champions.cs`) | Clear tokens 47 → **48** a lap; each lap 1,125 DP more than without the cup; still under 80,000 |
| X5c (new) | With and without the cup in the data, every deck has the same recipe pack and house pack price |
| X5d (new) | Finding each of the three secrets moves DP and tokens by 0 |

No new ledger kind. `RecordTag` doesn't change.

## 6. The three secrets

All three parse on today's engine with no problems **(measured)**, except for `counter-fresh`'s one new word, `tpack`.

### 6.1 `counter-fresh`: Fresh Off the Counter

```
acc: counter-fresh | duel | Fresh Off the Counter
text: On a Saturday, win a Weekend Cup round with a card pulled that day
need: won mode:weekend tpack
pays: title:counter-fresh
hidden: Gus: Win with one, I'll remember it. | the Tournament Pack's row, Saturdays
find: few

title: counter-fresh | Fresh Off the Counter
```

**`tpack`, defined.** All three hold:

1. at least one Tournament Pack was bought today (the calendar already saves this count);
2. your main or Extra Deck holds a card of today's Tournament Pack set (R3 adds `DuelContext.ExtraDeck`);
3. you own a copy of that card printed in that set (the copy already carries its set code; checked on all 163 cards of the six sets).

It doesn't prove the very copy came out today: an owner of last week's copy who buys one pack also passes. That is fair play.

**Why not the planned check** ("a card of today's set in your deck")? The set is fixed for each shop year, and the sets are full of
staples.

| Shop year | Set | Price | Built-in decks legal by then that already hold one (measured) |
|---|---|---|---|
| 2005 | Tournament Pack 7 | 250 | 2 of 2 |
| 2011 | Turbo Pack 6 | 300 | 11 of 18 |
| 2015 | Turbo Pack 8 | 300 | 7 of 33 |
| 2019 | OTS Pack 12 | 700 | 23 of 51 |
| 2023 | OTS Pack 23 | 900 | 13 of 69 |
| 2026 | Ultimate Tournament Pack 2 | 900 | 62 of 91 |

**`on:sat` is left out.** Cup rounds are only played on Saturday and the cut only on Sunday, when no pack is sold. If R3 ships `on:`,
adding it changes nothing.

**How it plays.** Entry is only open on Saturday, and the entered deck is locked. So: buy, open, swap the card in, then enter. A player
who enters first has to wait a week. The hint must be read before entering, and the shop is where decks are bought, so that is likely.

**Where the hint goes.** The note on the Tournament Pack's row (`UI/ShopScreen.cs`), Small and dim, Saturdays, while unfound:

> Gus: Folks open these at the counter and play 'em the same night. Win with one, I'll remember it.

### 6.2 `all-week`: All Week Long

```
acc: all-week | duel | All Week Long
text: Win on all seven days of one week
need: won week.windays>=7
tag: yes
pays: poster:all-week
hidden: Gus: Win every day this week and I'll put a star on the calendar. | shop.txt footer
find: curious

poster: all-week | All Week Long | A star on Gus's calendar | #1F8A5A
```

Checked with a stand-in calendar **(measured)**: found on the seventh day's win itself; seven days in a row across two weeks don't count;
a day played with the calendar off breaks the week. A new save starts on a Wednesday, so its first chance is the second week.

**Hint**, at the end of `shop.txt`. On **Monday**, the one day it can still be acted on:

```
pool: footer
hint: all-week
day: mon
old-gus: Win every day this week and I'll put a star on the calendar.
```

The day chip's tooltip (`UI/CalendarChip.cs`) also gets a pencil tick under each weekday already won, always. It is useful without the
secret, and it shows an attentive player that the game is counting.

### 6.3 `old-timers`: Old Timers' Night

**Last entry in the file**, after `throwback`:

```
acc: old-timers | duel | Old Timers' Night
text: Hear the old crowd's four stories
need: won found:fortress found:first-page found:four-hours found:throwback
tag: yes
pays: scene:gus-old-timers
hidden: Gus: Hear the rest of our old stories and I'll get the whole crowd in. | shop.txt footer
find: few
```

Entries are checked in file order and each find is written at once. So the duel that finds the fourth story also finds this one, and
both scenes play. Checked **(measured)**: found with the fourth; a save that already has all four finds it at the next real win, tag
or single; a loss or a conceded duel does nothing; it is found once.

This replaces the planned event scope with a second pass after every find. R4 needs neither.

**Hint**, at the end of `shop.txt`:

```
pool: footer
hint: old-timers
found: first-page
found: four-hours
old-gus: Hear the rest of our old stories and I'll get the whole crowd in.
```

The planned opening, "Wren and Ines were both in today", is cut. It would be wrong in the morning, and `shop.txt` lines have no hours.

**Plain lines.** After R3 the file sits exactly at the allowed 1 hint to 4 plain lines (14 : 56). `all-week` makes 15 hints.
`old-timers` adds none to the most that can wait at once, because it waits only after `first-page`'s hint has stopped. So **4** plain
Gus lines are needed, written by the narrative pass. `--secrets-test` prints the count.

### 6.4 How likely is each without a guide?

No player data exists, so every "share of players" is a guess.

| Secret | What can be calculated | Share who find it unaided |
|---|---|---|
| `all-week` | See the table below. A lap is about 210 duels, or 7 to 8 full weeks | **60%** of players who play full days, 10% of those who close up early [PLACEHOLDER] |
| `counter-fresh` | One chance a week. Three rounds, so a player who wins half of theirs wins at least one round 88% of the time. The rare part is buying first and playing the card | **10%** [PLACEHOLDER] |
| `old-timers` | Needs four finds, two of them hard: beat Gus without attacking, and beat Wren in 30 turns or more (her duels average about 18.6) | **5%** [PLACEHOLDER] |

`all-week`: the chance that a given week works, by duels a day and win rate (calculated, each duel independent):

| Duels a day | 40% | 50% | 60% | 70% |
|---|---|---|---|---|
| 1 (closing up at once) | 0% | 1% | 3% | 8% |
| 2 | 4% | 13% | 30% | 52% |
| 3 | 18% | 39% | 63% | 83% |
| 4 (a full day) | 38% | 64% | 83% | 94% |

**How to measure the guesses.** Five testers who know nothing of the secrets play from the Rookie Cup for four in-game weeks. Read
their saves' `acc` lines and packs bought on Saturdays. **Broken looks like:** nobody has `all-week` after four full weeks, or more than
half have `counter-fresh` without having read the row's note. `old-timers` needs a whole lap, so ask the owner's own next run.

## 7. What R3 must leave in place

Read against [SECRETS-R3-SPEC-2026-12-30.md](SECRETS-R3-SPEC-2026-12-30.md), which already lists the first four under "Keep for R4".

| Needed | Why | In R3's spec? |
|---|---|---|
| **The entry `throwback`, with exactly that id**, in duel scope, found by a win | The fourth story. The only hard dependency | Yes |
| Entries checked in file order, each find written before the next is checked | Section 6.3 | Yes |
| New lines appended at the end of `accomplishments.txt`, `story.txt` and `shop.txt` | R4 appends to all three | Yes |
| The tests' expected lists as tables a stage can extend | R4 adds 3 secrets, 2 footer hints, 2 scenes, 1 title and 1 poster from the data | Yes |
| `DuelContext.ExtraDeck` | `tpack` reads it. Without it, `tpack` reads the main deck only | Yes |

**Nothing to add to R3.** No grammar and no save line. R3's `on:<day>` and `event` scope are for its own secrets; R4 uses neither, and
needs no second pass after a find. R4 has no save line of its own either: finds, week days, packs bought today, cup wins and copies' set
codes are all saved today.

Two names to keep apart: R3 marks a hidden guest with `hidden: yes`, and R4 marks a hidden cup with `hidden: secret:<id>`. R3's test step
is already called `week`, so R4's is `bigweek`.

## 8. Build outline

The interface everyone builds against:

```csharp
// Camp/Profile.cs
public sealed class TagCup { public string HiddenUntil = ""; }            // the secret's id; "" = an ordinary cup. From "hidden: secret:<id>"
public bool IsHidden(TagCup cup);                                          // it has a hidden: line (for good)
public IReadOnlyList<int> ListedTagCups(Profile profile);                  // indexes, unfound hidden cups left out
// Camp/TournamentShelf.cs
public bool FreshToday(Profile profile, GameCalendar? calendar, CalendarProduct product, int shopYear, IReadOnlyList<uint> deck); // 6.1: main + Extra
// Camp/Secrets.cs, SecretFacts
public Func<Profile, IReadOnlyList<uint>, bool> FreshFromCounter = (_, _) => false;   // bound in UI/CampaignState.Secrets.cs
```

| Part | Owns | Does |
|---|---|---|
| **A. Engine** | `Acc`, `Camp/Profile.cs`, `RecipeBook.cs`, `CardUnlocks.cs`, `Story.cs`, `Posters.cs`, `Secrets.cs`, `TournamentShelf.cs`, `TagPartners.cs` | `hidden:` on a cup, the two skip rules (4.3), `tpack`, the poster |
| **B. Data** | `campaign/circuits.txt`, `calendar.txt`, `accomplishments.txt`, `story.txt`, `shop.txt` | The lines in 2.6 and 6, and 4 plain footers |
| **C. Harness** | `SecretsTest.cs`, `Arbitrage.Secrets.cs`, `Arbitrage.Champions.cs`, `CampaignTest.cs`, `CareerTest.cs`, `CalendarTest.cs`, `ChampionsTest.cs`, `RecipeStampsTest.cs`, `WallStudy.cs` | Tests below. `CampaignTest.cs:78` expects 8 cups. Tokens 47 → 48 |
| **D. Unity, duel side** | `UI/DuelController.cs`, `.Scouting.cs`, `.Qa.cs`, `.SecretsCheck.cs`, `.AlleyCheck.cs`, `CampaignState.cs`, `CampaignState.Calendar.cs`, `CampaignState.Secrets.cs` | Counts and lists through `ListedTagCups`; binds the fact; the app check |
| **E. Unity, screens** | `UI/CampaignScreen.cs`, `CalendarChip.cs`, `ShopScreen.cs`, `ScorebookScreen.Career.cs` | Map node and its offset, pencil ticks, the row's note, the count |

A goes first, with its signatures stubbed on day one. Then B to E run side by side. C and D wait for B's data before their final run.

**Tests in `--secrets-test`**, each with a `--break` that must fail:

| Step | Proves |
|---|---|
| `bigweek` | `all-week` on the seventh win; not across two weeks; not with the calendar off |
| `tpack` | Each of the three conditions missing on its own fails; a Sunday cut match fails; other art of the card passes |
| `oldtimers` | Found with the fourth story; at the next real win on a save with all four; not on load, a loss or a concession |
| `tagcup` | Unfound: not open, not listed, no event. Found: open after the Golden Age clear, in each lap |
| `leaks` | With and without the cup: the same recipe rows (104), pack prices, champion partners, signature circuits, stamps. The old New Game+ save of 4.2 gains no recipe |

**App check, a new `-secretscheck` row after R3's last**, each with a `-secretsmutant`: before the find, the map, calendar tooltip and counts hold no trace;
the find plays `gus-old-timers`; the node appears beside the Advanced cup without overlap (screenshot); it is refused on Saturday and
starts on Sunday; the row's note shows on Saturday while unfound and goes after; the ticks match the days won; the poster is hidden,
then earned.

**Run at the end:** `--campaign-test`, `--deckbuilding-test`, `--texts-check`, `--secrets-test`, `--career-test`, `--champions-test`,
`--calendar-test`, `--daytime-test`, `--weekend-test`, `--renumber-test`, `--arbitrage`; `check_color_literals.py`; the app checks
`-secretscheck`, `-championscheck`, `-calendarcheck`, `-shopcheck`, `-pickcheck`, `-tagcheck`, `-scorebookcheck` and `-alleycheck`.

After shipping, measure the cup with `--write` so the "Stuck?" advice knows it. Do that only on an engine with the fix of 4.3.

## 9. Owner decisions

Recommendation first. **Bold** is what gets built if nothing is said.

- **D1. What Fresh Off the Counter asks for.** **A pack bought that day, and a card of that set in your deck** / any card of today's
  set in your deck, as first planned. The first keeps the secret true to its name. The second would be found by accident by many players
  in the last bands (62 of 91 decks).
- **D2. A poster for winning Old Timers' Night.** **Yes: ink only, no DP** / no, only the prize, the token and the scene. Without it,
  the win leaves nothing to look at. The cost is one poster entry and one check.
- **D3. The champion lap's decks.** **The same six decks in every lap** / stronger decks in the champion lap. The same decks keep the
  story true ("the decks they never showed you"), but a player with a top deck then wins 80 to 95%. Stronger decks need a new roster
  and another study.

**Already settled, and kept:** normal Tag Cup pay (decision 13, 2026-12-01); Sunday only; no recipe for beating the cup; secrets pay no
DP; Fresh Off the Counter on a Weekend Cup Saturday (2026-12-29).

## 10. Not verified

- **Every "share of players" in 6.4** is a guess. There is no player data.
- **Win rates come from a CPU stand-in**, not a person, and with a well-built starter deck as "your own deck".
- **Harder champion-lap decks** and roster C beyond the opening were not measured.
- **`tpack` is not built.** Only its three sources were checked: the set codes, the day's count and the decks' overlap.
- **The screens:** the map offset is calculated; nothing was run in Unity.
- **The leak fix** was tried in the measuring harness for three of its places, not in the game. The test step `leaks` is its proof.
- The tick marks' look on the day chip, and the 4 plain Gus lines, are for the UI and narrative passes.
