# Weekend Cup and Midnight Open: a finish bonus (spec, 2026-12-24)

Linear JAK-156. The design and the owner's decisions are in
[WEEKEND-MIDNIGHT-PAY-2026-12-24.md](WEEKEND-MIDNIGHT-PAY-2026-12-24.md) (§2.5 with the W2 retune, §3.5). This page
fixes the rules, the interfaces, the save lines, the ledger kinds and the words, so the parts can be built side by side.
`Camp/` = `src/Ygo.Engine/Campaign/`, `Har/` = `src/Ygo.Harness/`, `Uni/` = `unity/Assets/Scripts/`.

## 1. What the player gets

- **Weekend Cup.** Play all three Saturday rounds out and Gus pays a finish bonus when round 3 is decided: the entry
  less 50, plus W for each Saturday win. A conceded round, a duel left mid-way or a round lost to Close up loses the
  whole bonus. Placement pay, packs, the sweep pack, the token and Sunday are unchanged.
- **Midnight Open.** Play every game out and Baz pays 2,400 back when you are knocked out or crowned. Placement pay
  becomes 3,050 / 1,350 / 700 / 300 / 0 (champion, finalist, semi, quarter, round of 16; retuned from the design's
  4,000 / 1,800 / 900 / 400 / 0 after D14 measured the shipped field, §2.3). A conceded or left game loses
  the whole bonus and keeps the placement. The entry (2,500), the Contraband Packs and the token are unchanged.
- The Alley Brawl, the Invitational and Locals are unchanged (their finish is 0).

## 2. Rules

### 2.1 Weekend Cup

| Room | Entry | W | finish list (0-3, 1-2, 2-1, 3-0) |
|---|---|---|---|
| beginner | 300 | 900 | 250,1150,2050,2950 |
| novice | 450 | 850 | 400,1250,2100,2950 |
| intermediate | 600 | 800 | 550,1350,2150,2950 |
| advanced | 1000 | 700 | 950,1650,2350,3050 |
| expert | 1500 | 600 | 1450,2050,2650,3250 |
| master | 2500 | 600 | 2450,3050,3650,4250 |
| gauntlet | 3000 | 500 | 2950,3450,3950,4450 |
| library | 1000 | 950 | 950,1900,2850,3800 |

1. **Paid when round 3 is decided** (`WeekendCup.AfterRounds`), once an entry, under `Ledger.WeekendFinish`
   (`weekend.finish`), if `AllPlayed(e)` (every round of yours ended Natural, TurnCap or YataLock). The amount is
   `FinishFor(division, Saturday wins)`. It is added to `WeekendEntry.PaidFinish`, never to `PaidDp`.
2. **Missed** (rounds done, not all played; Close up and day-pass forfeits included): nothing; `WeekendNews.FinishMissed`
   is set.
3. **Catch-up (W6).** An entry whose rounds were already done before this update and all played, with `PaidFinish == 0`
   and a non-empty finish list, is paid at the next `Settle` (a load's `SettleStale` or a turn). New-code entries never
   reach it (they pay at round 3). An entry mid-Saturday at the update just pays at round 3 as usual.
4. Placement pay (`weekend`) and every other rule stay as today. "Every pay is below the entry" stays for placement.

**Parser** (`WeekendSchedule.ParseDivision`): the division line takes an optional 8th part `finish <list>`.
- Absent: `Finish` empty, no bonus (old mods, other events).
- Present: exactly `Rounds + 1` numbers, each 0-`MaxEntry`; never falls with a better record; each step at most 2,000;
  `finish[0] + pay[last] < entry` (a played 0-3 nets below 0). Any breach is a problem (the block is turned off).
- `campaign/weekend.txt`'s format comment documents it.

### 2.2 Midnight Open

1. `AlleyEconomy.OpenPay = { 3050, 1350, 700, 300, 0 }`, `OpenFinish = 2400`, `BrawlFinish = 0`,
   `InvitationalFinish = 0`. `campaign/alley-events.txt`'s Midnight Open block: `pay: 3050 1350 700 300 0` and a new key
   `finish: 2400` (parsed by `BackAlley` into its bracket data; `--alley-test` checks it equals `OpenFinish`; the other
   blocks have no `finish:` and read 0). The header rule in `AlleyEconomy.cs` becomes "no path without a played win is
   DP-positive".
2. `Brackets.RecordYours(..., Matchups? matchups = null, DuelEnd end = DuelEnd.Natural)`: when
   `!GameCalendar.Counts(end)` and the game is decided as a loss or win (not a draw), set `b.Forfeited = true` before
   any pay. `end == Left` forces winner 1 (as the cup does).
3. **Knockout** (in `RecordYours`, where placement is paid): if `FinishFor(b.Kind) > 0`: when `!b.Forfeited && !b.Loaned`,
   `Earn(Ledger.AlleyFinish, finish)` and `result.Finish = finish`; else `result.FinishLost = true`.
4. **Title** (in `Brackets.Finish`, `place == 0`): the same, into `reward.Finish` / `reward.FinishLost`. A done bracket
   whose knockout already paid never pays again (only the title pays in `Finish`).
5. `SettleAbandoned` passes `DuelEnd.Left`. `LiveDuels.Settle`'s bracket line passes `DuelEnd.Left`.
6. **M5:** an Open under way at the update has no `bracketforfeit` line, so its earlier games count as played and it
   finishes under the new table.

### 2.3 The D14 retune (lead, 2026-12-24)

D14 measured the design's table on the shipped field (`Brackets.Odds`, 20,000 entries a row). The shipped field is
softer than the design's Ev9 field model: a 1,900 deck takes the title 29.8% of the time (Ev9: 20%) and netted
+1,609 an entry against the design's +1,202, outside the ±150 the design asks for (§4 of the design doc: "or the
placement list is retuned"). The placement list was scaled by 0.76 and rounded to 50: **3,050 / 1,350 / 700 / 300 / 0**.
Measured: the 1,900 deck +1,204 an entry (2,039 an hour normal, 4,078 fast); the 1,947 deck +1,460 (design +1,505;
2,297 / 4,594); the best case +2,950 in 5 duels, 7,080 an hour at the fastest. The finish (2,400), the entry, the
round of 16's 0 and every worst case are unchanged: a played round-of-16 exit nets -100, a conceded one -2,500.

| | Champion | Finalist | Semi | Quarter | Round of 16 |
|---|---|---|---|---|---|
| Played out | +2,950 | +1,250 | +600 | +200 | -100 |
| With a conceded or left game | +550 | -1,150 | -1,800 | -2,200 | -2,500 |

## 3. Interfaces (stubs already in the tree; build them out, keep the signatures)

```csharp
// Camp/Profile.cs, class Ledger
public const string WeekendFinish = "weekend.finish";
public const string AlleyFinish = "alley.finish";

// Camp/WeekendSchedule.cs, WeekendDivision
public int[] Finish = Array.Empty<int>();

// Camp/WeekendCup.cs
WeekendEntry.PaidFinish                          // int
WeekendNews.Finish                               // int: of Dp, the finish bonus paid now
WeekendNews.FinishMissed                         // bool: round 3 decided, the bonus lost
public static int WeekendCup.FinishFor(WeekendDivision d, int wins)
public bool WeekendCup.FinishAlive(WeekendEntry e)   // every decided Saturday round of yours played (false for null)

// Camp/AlleyEconomy.cs
public static int OpenFinish = 2400, BrawlFinish = 0, InvitationalFinish = 0;  // OpenPay = { 3050, 1350, 700, 300, 0 }

// Camp/Brackets.cs
Bracket.Forfeited                                // bool, saved
BracketResult.Finish, BracketResult.FinishLost   // int, bool (a knockout's)
BracketReward.Finish, BracketReward.FinishLost   // int, bool (a title's)
public static int Brackets.FinishFor(string kind)
public static BracketResult? Brackets.RecordYours(Profile profile, Library library, Bracket b, int winner, bool loaner,
    Matchups? matchups = null, DuelEnd end = DuelEnd.Natural)
```

`WeekendNews.Dp` and `DuelReward.Dp` (the cup's `reward.Dp`) are all DP paid now, finish included. The Open's
`BracketResult.Reward.Dp` and `BracketReward.Dp` stay placement only; the finish is in `.Finish`.

## 4. Save lines

- `weekendpaid <dp> <packs> [<finish>]`: the third number is `PaidFinish`. Written when any of the three is above 0;
  an old two-number line reads `PaidFinish = 0`. Already in `KeysWithoutIds`; `--renumber-test` reruns.
  Decided in the fix round after the evidence pass: a third field that is present but not a positive number (junk,
  negative, overflow, a decimal or `0`) counts as settled (`FinishSettled`), and a settled entry saves its third field
  as `0`. The load-time catch-up pays only when the save has never earned `weekend.finish`, since older builds never
  paid it; so a deleted or two-number line on an entry already paid at round 3 earns nothing more.
- `bracketforfeit 1`: written right after the `bracket` line only when `Forfeited`; read sets it. Add it to
  `CardRenumbers.KeysWithoutIds` (beside "bracket"). `--renumber-test` covers it. (The `bracket` line ends in a name
  with spaces, so it can't take a field.)
- Both lines must round-trip byte for byte, and a save without them must load as before.

## 5. Ledger kinds

| Kind | Source/sink | Earned only in |
|---|---|---|
| `weekend.finish` | source | `WeekendCup` (round 3 and the catch-up), at most once an entry |
| `alley.finish` | source | `Brackets.RecordYours` (knockout) and `Brackets.Finish` (title), Midnight Open only |

No other kind changes. Nothing earns `weekend*` except `weekend` and `weekend.finish`.

## 6. Words

Engine summaries (`·` joins parts, as today):
- Cup, round 3 played out: `Finish bonus +2,950 DP (all three rounds played)`; the placement's own `+X DP` part shows
  placement only. Missed: `No finish bonus: a round wasn't played out`. Catch-up: `Weekend Cup: finish bonus +X DP
  (all three rounds played)`.
- Open, played out: `Finish bonus +2,400 DP (every game played out)`. Lost:
  `No finish bonus: a game was conceded or left`.

Screens (Unity; exact text, fit by the screen's own shortening rules):
- `Uni/WeekendScreen.cs` pay rows: a row `Play all three rounds` with `+250 to +2,950 DP back` (that room's finish[0]
  to finish[last]); during Saturday, a line `Finish bonus at 1-1: +X DP so far` while `FinishAlive`, or
  `Finish bonus lost: a round wasn't played out` once it isn't. The Saturday result line comes from the engine summary.
- `Uni/BracketScreen.cs` and `Uni/CampaignScreen.Alley.cs` pay rows (Midnight Open only): `Play every game out: +2,400
  DP back when you're done.` After a forfeit: `Finish bonus lost: a game was conceded or left.`
- `Uni/DuelController.Brackets.cs`: passes `end: CareerDuelContext.EndOf(reason)` to `RecordYours` (as
  `DuelController.Weekend.cs:186` does); the leave path goes through `SettleAbandoned` (Left).

## 7. Parts and owners

| Part | Owner | Files (touch nothing else) |
|---|---|---|
| A. Weekend engine, data and its checks; LedgerCheck; Concede | general-purpose (Opus) | `Camp/WeekendSchedule.cs`, `Camp/WeekendCup.cs`, `campaign/weekend.txt`, `Har/WeekendTest.cs`, `Har/Arbitrage.Weekend.cs`, `Har/LedgerCheck.cs`, `Har/Arbitrage.Concede.cs` |
| B. Open engine, data and its checks | general-purpose (Opus) | `Camp/AlleyEconomy.cs`, `Camp/Brackets.cs`, `Camp/LiveDuels.cs` (the one call), `Camp/BackAlley.cs` (the `finish:` key), `Camp/CardRenumbers.cs` (one key), `campaign/alley-events.txt`, `Har/Arbitrage.cs`, `Har/Arbitrage.Daytime.cs`, `Har/Arbitrage.NoLimits.cs`, `Har/AlleyTest*.cs`, `Har/BracketStudy.cs`, `Har/AlleyProbe.cs` |
| C. Screens and app checks | Unity Architect (Opus) | `Uni/WeekendScreen.cs`, `Uni/DuelController.Weekend*.cs`, `Uni/DuelController.Brackets.cs`, `Uni/BracketScreen.cs`, `Uni/CampaignScreen.Alley.cs`, `Uni/DuelController.AlleyCheck*.cs` |

`Camp/Profile.cs` holds only the two constants (done). JAK-160 edits other parts of `Profile.cs`, `GradeEconomy.cs`,
the Grading Desk screen and `RarityHunt.cs`: never touch them.

## 8. Checks that change (design doc §2.4 and §3.4 list them with file:line)

- **WeekendTest:** `Rig.DpBack` sums `weekend` and `weekend.finish`; `Want` adds the bonus on all-played paths; step 1
  checks each room's finish list and the parser's new refusals (each with a fixture that fails without the rule); new
  paths `WCC` (1 win then 2 concessions) and "3-0 with round 3 thrown"; the save round-trip of the third number and the
  old two-number line; the catch-up.
- **Arbitrage.Weekend:** D9's below-entry checks read `weekend` only; a played 0-3 nets exactly -50 in every room;
  every path with no played win nets at most -50; no conceded path earns `weekend.finish`; the twin rule stays. D10's
  `allIn < 1` reads `weekend` only (the 50% pack rule stands). The measured table adds a player `e p=0.50` and
  replaces "no room and player is DP-positive" with **D13**: per room, c median and e at 10-minute duels (note below
  2,000), b (p 0.75) at 5-minute duels (note above the room's ceiling: 5,000, or 10,000 in master, gauntlet, library),
  FAIL if the best case (a 3-0 title, 6 duels at 5 minutes) is above 10,000 an hour, FAIL if e or b is more than 60
  from the design doc's expected D13 table (§2.5 W2 retune). Skipping Sunday never pays more (stays).
  WEEKEND-CHALLENGES prints the finish beside the best placement.
- **LedgerCheck:** the scripted weekend expects `weekend` and `weekend.finish`; the scripted Open title adds 2,400 under
  `alley.finish`; `wantSources` adds both; the alley key count 7 becomes 8; the news allowance for the bonus; new: no
  `weekend*` source but the two, `alley.finish` only for `midnight`.
- **Arbitrage.Concede:** the cup and the Open: 200 conceded and 200 left rounds/games earn no finish and no EXP.
- **Arbitrage.Daytime D11:** each placement played out pays the table (+2,950 / +1,250 / +600 / +200 / -100); each
  conceded twin pays placement only (+550 / -1,150 / -1,800 / -2,200 / -2,500); re-entry rows: each entry nets its
  table; three thrown entries with Overtime in a day is negative. **D14**, the Open's band row: N seeded entries through
  the real `Brackets` code on the shipped field (your deck at 1,900 and 1,947, `Brackets.Odds`), plus a fixed-odds row
  (p 0.711 a round match, q 0.537 a final game: the design's Ev9 par); prints net an entry, duels an entry, DP an hour at
  10 and 5 minutes; FAIL if the fixed-odds row is more than 150 from the exact Ev9 model computed from the shipped
  table (+888 an entry at 3,050 / 1,350 / 700 / 300 / 0); FAIL if the 1,900 row (par) is more than 150 from the
  design's +1,202 an entry; the 1,947 row is a note against +1,505; FAIL if the best case (a title in 5 duels at 5
  minutes) is above 20,000 an hour, a note above 10,000.
- **Arbitrage.cs alley loops, NoLimits loop 8, AlleyTest, BracketStudy, AlleyProbe:** as design §3.4. The Brawl and
  Invitational keep every old guard; the Open's played placements pay their table exactly; the sequence search counts
  a sequence DP-positive only above the Open's table; loop 8 checks the Brawl and Invitational only, and the Open's
  title at exactly +2,950 (the table's champion + finish - entry).
- **Source scans** (a test that fails without the code): `DuelController.Brackets.cs` passes `end:` to `RecordYours`;
  `SettleAbandoned` passes `DuelEnd.Left`; only the two sites earn `alley.finish`; only `WeekendCup` earns
  `weekend.finish`.
- **App checks:** `-weekendcheck` (the finish row in the pay rows, a 1-2 played out with its bonus, the concession row
  showing the bonus lost; the place-at-or-above-entry problem stays for placement) and `-alleycheck` (the Open's pay
  rows with the finish line; a knockout's +2,400; a conceded game losing it). Screenshots for each new row.

## 9. Verify

Harness (`build/bin/<name>`): `--weekend-test`, `--arbitrage --only Weekend`, `--arbitrage --only Daytime`, the full
`--arbitrage`, `--alley-test`, `--campaign-test`, `--renumber-test`, `--texts-check`, `--deckbuilding-test`,
`--career-test`, `--calendar-test`, `--daytime-test`. None may report a failure. App: `-weekendcheck`, `-alleycheck`
on a fresh check build, with the Unity lock.

## 10. Owner decisions (defaults chosen; recommendation first)

1. **Catch-up for a cup whose Saturday finished before the update:** pay the bonus at the next load or turn if all three
   rounds were played (chosen, W6 read literally) / no bonus for it.
2. **`RecordYours`'s new parameter is a trailing optional `DuelEnd end = DuelEnd.Natural`** (chosen: 50 call sites
   untouched; a source scan holds the app to passing it) / a required parameter before `matchups`.
3. **The cup's result line shows the bonus as its own part** (`Finish bonus +X DP (all three rounds played)`) rather
   than one summed `+X DP` (chosen).
4. **A loaner in an alley bracket** (it can't happen: the alley refuses loaners) pays no finish bonus (chosen) / half.
5. **D13 compares an exact p 0.50 player** (new row `e`) with the doc's p 0.50 figures, and shows c median beside it
   (chosen), because c median is a deck rated at the room's median seat, not exactly p 0.50.
6. **The Open's placement list after D14** (§2.3): 3,050 / 1,350 / 700 / 300 / 0 so par on the shipped field is the
   design's +1,202 an entry (chosen, as the design's §4 asks) / keep 4,000 / 1,800 / 900 / 400 / 0 and accept par
   +1,609 an entry (2,727 an hour), still inside the end-game band.
7. **A conceded or left bracket loss earns no EXP, in every bracket kind, Locals included** (chosen in the build: the
   cup's rule, and the Concede loop's "no finish and no EXP") / EXP on every result, as before, except the Open.
8. **The alley data check for a kind with a finish** (`BackAlley.cs` `BracketProblems`, chosen in the build): ALLEY-ECONOMY
   E7's "a title pays at most 300 DP a duel" applies only to kinds without a finish (the Open's 3,050 title would break
   it). A kind with a finish must instead: pay its last place played out below the entry (last pay + finish < entry),
   never pay a better place less, and net its title at most 1,666 a duel (the end-game flag, 20,000 an hour at 12 duels
   an hour) / keep E7 for every kind and cap the Open's title at 1,500.
