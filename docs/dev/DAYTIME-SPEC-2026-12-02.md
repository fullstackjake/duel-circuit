# The day at Gus's and the Weekend Cup: build spec, 2026-12-02

The build of [DAYTIME-CONCEPT-2026-12-02.md](DAYTIME-CONCEPT-2026-12-02.md) (the concept),
[DAYTIME-ECONOMY-2026-12-02.md](DAYTIME-ECONOMY-2026-12-02.md) (the economy) and
[DAYTIME-REALITY-CHECK-2026-12-02.md](DAYTIME-REALITY-CHECK-2026-12-02.md) (the check), with the owner's answers of
2026-12-02 (section 0). It extends [CALENDAR-SPEC-2026-12-01.md](CALENDAR-SPEC-2026-12-01.md) (the calendar spec) and
copies its structure. Where this page and those three documents disagree, this page wins; section 2 says where and why.
The code wins over all of it. `Camp/` is `src/Ygo.Engine/Campaign/`, `UI/` is `unity/Assets/Scripts/`, `Harn/` is
`src/Ygo.Harness/`. Line numbers are from this working tree on 2026-12-02 and will drift.

**What I found in the tree (2026-12-02).** Calendar Stage 2 is committed while this page was written: engine `5feda94`,
data `2278920`, harness `dcbfd9e`, review fixes `cd189c0`, the game's screens and `-calendarcheck` rows 11-16 `d9337a9`,
docs `15b06ae`. The only uncommitted calendar change is the calendar spec's own record: build-time defaults 25 to 34
(decision 25 is the held day: single duels may run past the day's time while an event holds it). A harness built from this
tree into `build/bin/daytime-spec` passes `--calendar-test` 102 of 102. So every stage below can start once that spec
record is committed; nothing waits on Stage 2 code.

**Stages (section 11).** D1: slots, hours, look and lines, First Light, the Midnight Open at Late. D2: Last call and
Overtime. D3: the Weekend Cup and the weekend slot the Regional Season will plug into. Each ships whole and can be pushed
alone, in that order.

## 0. Decided (owner)

Built on as written; not reopened here.

1. **Decided (owner, 2026-12-02): time-of-day slots cover all four ideas:** the shop keeps hours; slot-only events; Last
   call and Overtime; look and lines.
2. **Decided (owner, 2026-12-02): strictness is "mostly open".** A few named things are tied to a time of day; everything
   else works any time.
3. **Decided (owner, 2026-12-02): the weekend event is a weekly Weekend Cup** (Saturday rounds, Sunday finals), built so
   the Regional Season can plug into the same slot later.
4. **Decided (owner, 2026-12-02): Overtime stays, at a flat price.** Sold in Late only when no event holds the day. Its job
   is enough time to enter one more event or play one more duel today. Priced by the player's highest band, 250 to 1,500
   DP (the economy's table). It buys timing, not profit.
5. **Decided (owner, 2026-12-02): Weekend Cup money follows Locals: packs are the prize.** Entry 300 to 3,000 DP by
   division; DP back 90 / 65 / 40 / 15 / 0 % of the entry; prize Tournament Packs 4 / 3 / 2 / 1 / 1, plus 1 for a 3-0
   Saturday (the economy's table, with its fix that prize packs come from the division's era set).
6. **Decided (owner, 2026-12-02): the Midnight Open becomes Late only at cost 1.** Once entered it can be finished any
   time, also on a later day, for 1 time. An Open already running in an old save is never blocked.
7. **Decided (owner, 2026-12-02): the Weekend Cup's room is drawn from decks you've beaten,** in a division you choose
   from those you've cleared (section 18, decision 1).
8. **Decided (owner, 2026-12-02): the Weekend Cup opens after the Rookie Cup** (section 18, decision 2).
9. **Decided (owner, 2026-12-02): First Light covers every single duel** (circuit matches, guests, Ladder seats and
   rematches), not the alley's tables or the Road (section 18, decision 3).
10. **Decided (owner, 2026-12-02): Last call sells five kinds of deal,** "One short" included, priced as 5.1 (section 18,
    decision 4).

**Standing taste (binds every rule here).** Some farming by playing is fine. Close only what pays for not playing, pays
more the less you play, or is DP-positive in the buy/sell sense. No fear-of-missing-out rewards. More events will be added
later as data. The calendar spec's decisions 1-34 and every `CLAUDE.md` owner rule bind: CPUs at full strength; every DP
change through `Profile.Spend`/`Earn` with a ledger kind, nothing DP-positive; old saves load; no card pictures; original
characters only.

## 1. What the player gets

### 1.1 Stage D1: the parts of the day

- **The day has four parts: Morning, Afternoon, Evening, Late.** A part is where you are in today's time, read from the
  time spent: nothing ticks while you browse or build. Morning at 0 spent, Afternoon at 1, Evening at 2, Late at 3 and on.
  The part changes only when a counted duel's result spends time. The chip shows it under the day's name.
- **The shop keeps hours.** Some regulars come in at certain times (Hollis in the Morning, Kit in the Evening, Rue Late...).
  Hours decide who is around and what they say, never whether you can duel, partner or use a counter.
- **First Light.** Your first single duel started in the Morning, you call the toss: go first or second. Once a day.
- **The Midnight Open is Late only and costs 1 time.** Once entered, you finish it at any time, on any day, at 1 time a day.
- **The light changes.** The map is pale in the Morning, plain in the Afternoon, warm in the Evening, deep blue Late.
  The shop's header names the part: `GUS'S CARDS · FRIDAY · LATE`. Gus's strip line changes with the part.

### 1.2 Stage D2: Last call and Overtime (two DP sinks)

- **Last call.** From Late, Gus offers one deal a day, fixed at the day's start: a card one of your decks is short of, the
  last 3 packs of a box, an unmarked bag of 3 old packs, a binder page of 3-9 cards from one year, or on Saturday one more
  Tournament Pack. Buy it or leave it. Every kind comes back; nothing is unique.
- **Overtime.** In Late, when nothing holds the day, buy one more time for today at a flat price by your highest band
  (250 to 1,500 DP). Once a day. It buys timing, not profit: the duel it buys pays the same tomorrow.

### 1.3 Stage D3: the Weekend Cup

- **Every Saturday, Gus's Weekend Cup.** 8 seats: you and 7 CPUs from a room you pick (a division: each band whose circuit
  you have cleared, in any lap, and the Library room). The room is drawn from decks you have already beaten there.
- **Saturday: three rounds by record,** best of one, no rematches. Win 2 of 3 and you are in Sunday's top four. Takes 3
  time.
- **Sunday: the top four.** Semi-finals best of one, the final best of three. Takes 2 time.
- **Money as Locals: packs are the prize.** Every placement pays less DP than the entry; the packs are Tournament Packs of
  the room's era. Pay is earned as you go: making the cut pays 3rd-4th at once; Sunday adds the rest.
- **Gus's board** lists your past Weekend Cups (only weeks you entered).

### 1.4 A sample week (post-Library player; D1 plain, *D2 in italics*, **D3 in bold**)

| Day | Morning | Afternoon | Evening | Late |
|---|---|---|---|---|
| Mon | Circuit rematch, First Light: went first (1) | Guest duel (1) | Locals (2): title in 3 duels, the day ends with it (Late skipped, 4.1) | |
| Tue | Ladder seat (1) | Alley table (1) | Circuit match (1) | *Last call: Unmarked bag, skipped. Overtime (1,500): two alley tables* |
| Wed | Library cup (3): Hollis is in; 4 matches and a loss | | | *Last call: Box end, bought*; a guest duel during the hold (decision 25) |
| Thu | Borrowed Road run: the whole day, Late from the first stop | | | *Last call: Binder page, bought*; the run ends |
| Fri | Circuit match, First Light: called second (1) | Tag Night (2): Kit is in from the Evening | | The Midnight Open (1): two rounds, out; Rue at the door |
| Sat | 5 Tournament Packs; **Weekend Cup, Master room (3): 2-1, into the cut** | | | *Last call: Last Tournament Pack*; an alley table during the hold |
| Sun | **Top four (2): semi won, final 1-2: 2nd** | | A slow game by the window (1) | Close up (*Last call skipped*) |

## 2. What the code says today, and where this page overrules

1. **New keys never go into `calendar.txt` or `shop.txt`.** `CalendarSchedule.Parse` reports any unknown key as a
   problem (`Camp/CalendarSchedule.cs:157-159`), and any problem turns the whole calendar off
   (`UI/CampaignState.Calendar.cs:220-243`, the log line at :232). `ShopVoice.Parse` reads an unknown `key:` as a speaker
   and makes it a line (`Camp/ShopVoice.cs:135-142`). So the concept's `event: midnight-open | bracket:midnight | 1 |
   late`, its `hours:` lines in `calendar.txt` and its `at:` gate in `shop.txt` would switch the calendar off, or show
   "at: late" as a line, in any build that reads a newer file. **Here:** three new files: `campaign/daytime.txt` (slots,
   hours, looks, slot gates, Last call, Overtime), `campaign/shop-hours.txt` (slot-gated shop lines, the `shop.txt` format
   plus `at:`), `campaign/weekend.txt` (the weekend block). A problem in one turns only its own feature off. An unknown key
   in them is a **note** (logged, skipped), never a problem, so a newer file in an older build loses only its new lines.
   `calendar.txt` and `shop.txt` are not edited by this page. `calendar.txt` keeps `midnight-open` at 3
   (`campaign/calendar.txt:43`); `daytime.txt` overrides it to 1 at Late (4.4), so `--calendar-test`'s check of cost 3
   (`Harn/CalendarTest.cs:238`) stays true.
2. **Overtime is sold only when nothing holds the day** (decision 4). The check's finding 1 stands for a hold: with decision
   25, single duels during a hold are already free. The concept's "adds at most one counted duel" and "may roughly break
   even" are replaced by the economy's words: "one more time today", "it buys timing, not DP" (economy 2.1, 2.4).
3. **The Midnight Open's gate is on a new entry only; its cost override lives in `daytime.txt`.** An entry already
   running finishes in any slot on any day at 1 time a day (decision 6; calendar decision 14 charges a resumed event again
   on each later day). What stops a re-entry marathon: every new entry needs Late, and after a knock-out at Late the day
   has turned (5.1 of the economy), unless Overtime was bought.
4. **The Weekend Cup has its own saved state (`Profile.Weekend`), beside `Profile.Bracket`, not in it.** "One bracket at a
   time" (`Camp/Brackets.cs:271-272`, `EnterBlocked` at :457-468 and :490-503) stays true for brackets and never blocks the
   cup, and the cup never blocks a bracket. Reused: `Brackets.Odds`, `Coin`, `SeriesOdds`, `BracketEntrant`, the `Bracket`
   tree for the four-seat cut (with `Brackets.OrderFor` learning 4), `Profile.OpenPack` at price 0, `TournamentShelf.For`,
   `Leveling`. New: rounds by record (`Swiss`), the room, the cup's state, save lines and live duel.
5. **Divisions and "beaten" read ever, in any lap.** `IsCleared` reads `MatchWins` (`Camp/Profile.cs:2456`), which New
   Game+ clears (`Camp/Profile.cs:1172`). The cup reads the Recipe Book instead (`RecipeBook.IsUnlocked`,
   `Camp/RecipeBook.cs:98-101`: kept across New Game+) and the Library's wins (never cleared). No new save state.
6. **Every placement, the title included, pays below the division's entry.** The concept allowed a title above it; the
   parser refuses any `pay` at or above `entry`, and `--arbitrage` D9 proves it for every division and path.
7. **Prize packs come from the division's era set, stamped at entry** (economy 4.4; check finding 17), not "this
   Saturday's set".
8. **A Saturday prize pack for 5th-8th needs all three rounds played as counted duels** (economy 4.1, 4.3).
9. **Last call's floors are written against the shop's own prices, and a bought copy's `Paid` is its share of the price
   paid** (economy 3.1; check finding 10). "One short" sells only what Make it yours could sell you now, from a snapshot of
   your saved decks taken at the day's start.
10. **First Light's once-a-day mark is taken when the toss is called,** not when the duel counts (check finding 7).
11. **A duel's start slot is not stamped on results in this build.** No reader exists (the secrets are not built). The
    rule for the secrets spec is in 15.12.
12. **The chip draws `day-time` pips (plus one for Overtime), not four** (`UI/CalendarChip.cs:66` draws 4 today), and
    `daytime.txt`'s slots are checked against `day-time` (check finding 13).
13. **The map's look is two overlay layers per band picture, not a tint of the picture** (`UI/CampaignScreen.cs:1465`
    already uses the tint for locked bands; check finding 18). The 0.6 s crossfade plays the first time the campaign screen
    shows a new slot, not when it changes (results are elsewhere).
14. **Gus's board lists only weeks you entered** (check finding 16).
15. **The weekend events' costs come from `weekend.txt`,** merged into the calendar's events in memory
    (`CalendarSchedule.WithOverlays`, 11.1), and a weekend phase holds the day **from entry**, not from its first counted
    duel (6.7).
16. **Character hooks follow the files** (check finding 15): Wren's character id is `goat-control`; Moth's lantern is a
    Friday thing (`hours: moth | evening,late | fri`); Kit's "every Friday" is a story line, so Kit's hours are Evening any
    day; Mika's night stream is new flavour for the Narrative pass to confirm.
17. **The Season seam is an interface and a data block,** with a `when:` field so the owner can decide later whether
    Season weekends live on calendar Saturdays (check finding 12; decision 9 below).

## 3. Every Reality Check finding, resolved

| # | Finding (severity) | Resolution | Where |
|---|---|---|---|
| 1 | Overtime has no job; paying during a hold buys nothing (HIGH) | Rule: Overtime is sold only in Late, when nothing holds the day, not on the first day, once a day (decision 4). Its job: one more time today when the day would otherwise turn at the next single, or leave too little for one more event. Text: "one more time", "buys timing, not profit". The free hold of decision 25 is accepted (calendar spec decision 25); Overtime never competes with it | 5.2 |
| 2 | The Late `event:` line turns the calendar off; the gate is bypassable by enter-Close up-replay (HIGH) | Data: the gate and the cost 1 live in `daytime.txt` (`slot-event:`), which the calendar parser never reads; `calendar.txt` unchanged. Code: `CalendarSchedule.WithOverlays` merges; a `daytime.txt` problem turns only slots off. Rule: the gate is on new entries; finishing later at 1 time is decided (decision 6). Re-entry needs Late each day, so at most one new entry a day without Overtime | 2.1, 4.4, 7.1 |
| 3 | The cup collides with "one bracket at a time"; bracket code is elimination-only (HIGH) | Decided here: own state `Profile.Weekend` beside `Profile.Bracket`. Reused and new parts listed. The rounds are a new `Swiss` (Season-ready: 8 or 16 seats, 3 or 4 rounds); the cut reuses `Bracket` at size 4 with a fixed `OrderFor(4)` | 2.4, 6, 11.3 |
| 4 | No division exists when the cup opens; New Game+ clears divisions (HIGH) | A division opens once one circuit of its own band was cleared in any lap, read from the Recipe Book (kept by New Game+). The Beginner room is open whenever the cup is (Beginner Circuit and Rookie Cup are Beginner circuits). The cup's opening is a sticky Seen key | 6.2 |
| 5 | The cup's pay could exceed its fee (HIGH) | Data rule in the parser: every `pay` below `entry`; arbitrage D9 over every division and path; prize copies Paid 0 | 6.6, 8.3 |
| 6 | Close up, a skipped Sunday and Saturday forfeits have nowhere to happen (MEDIUM) | `WeekendCup.OnDayStarted` settles at every turn (a result, Close up, load, after New Game+ all go through `GameCalendar.Turn` and raise `DayStarted`, `Camp/GameCalendar.cs:326-344`); `SettleStale` at load for a restarted or skipped calendar. Close up's prompt for weekend phases says the rounds are lost, not "picks up later" (`CalendarEvent.Resumes` false) | 6.7, 13 |
| 7 | Slot read at the wrong moment for results; First Light can be retaken (MEDIUM) | First Light's mark (`calendarfl <day>`) is taken when the toss screen offers the call. Start-slot stamping is deferred until a reader exists (secrets), with the rule written for that spec | 4.3, 15.12 |
| 8 | Late can be skipped; day 0 can open in Late (MEDIUM) | Accepted and stated: an event that spends past Late and ends turns the day; that day had no Late, no Last call, no Overtime (none of them is a reward for being on time). "The first day" is the `FirstDay` flag: while it is true the slot shows Morning and nothing slot-gated happens; First Light, Last call and Overtime also need `Day >= 1` | 4.1 |
| 9 | First Light turns a luck secret ("After You") into a routine (MEDIUM, plausible) | A First Light call is not "won the toss": `DuelController` reports it apart (`TossKind.FirstLight`); the secrets spec reads only `TossKind.Won`. Recorded default, decision 12 | 4.3, 18 |
| 10 | Last call's card floor is circular; pools can leak past the shop's era (MEDIUM) | Floors against `CopyPrice`, the box rate, the Pick's rate and card values (economy 3.1); `Paid` = share of the price. One short offers only cards Make it yours could sell now (`RecipeShop.InEra`, `Camp/DeckAccess.cs:176-181`), never tournament or import shelves; bags, boxes and binder pages draw only from `OnSale` real sets. Decks are read once, at the day's start | 5.1 |
| 11 | Overtime buys challenge payouts, not a duel (MEDIUM) | Accepted and bounded: the week still pays at most 1,500 and needs 20 counted duels; an Overtime duel counts toward the minimums like any counted duel. The price is not anchored to a duel's pay any more; it is decision 4's flat table. Arbitrage D8 proves the 75-a-duel bound at 35 time | 5.2, 8.3 |
| 12 | "The Season is a second block" is overstated; tying it to Saturdays is the owner's call (MEDIUM) | The seam is narrower and honest: an `IWeekendEvent` interface, the `Swiss` engine (16 seats, 4 rounds built and tested now), and a block whose drop, bye, points and Wild Card fields are reserved and refused until built. Tying the Season to calendar Saturdays is owner decision 9 | 6.10, 18 |
| 13 | The slot table only works at `day-time 4`; the chip draws 4 pips (LOW) | `DaytimeSchedule.Check`: slots start at 0, rise, and the last starts at or below `day-time - 1`; the chip draws `DayTime` pips | 4.1, 13 |
| 14 | The early Beginner room is thin and repeats faces (LOW) | Stated: a seat is a (character, deck) pair, never twice; a character may sit twice with two decks ("Ryo · Warriors"); short rooms fill with unbeaten decks of the room's own band, lowest rating first, marked "new face" | 6.3 |
| 15 | Some character hooks are wrong (LOW) | Fixed in the data: Wren is `goat-control`; Moth `fri`; Kit any day; the secrets footer "Wren and Ines were both in today" must read `hours:` when it is built (15.12) | 7.1 |
| 16 | Fear of missing out (LOW) | Board lists only weeks you entered; no streaks, no "only today, forever" deals; Last call never repeats a kind two days running but every kind returns; First Light gives a tool, not DP (economy 6: about 1%) | 5.1, 6.9 |
| 17 | Sunday prize set may differ from Saturday's (LOW) | The prize set is stamped at entry (`weekendprize`) | 6.6 |
| 18 | The map grade is a tint, not a grade (LOW) | Two overlays per band picture (a wash and a shade), from `look:` lines; they compose with the locked tint and mod maps; crossfade on the campaign screen's first show of a new slot | 4.5, 13 |

The check's seven questions: Q1 and Q2 are decisions 4 and 6; Q3 is decided in this page (own state, 2.4); Q4 is "ever,
any lap" (2.5, owner decision 8 records it); Q5 is decision 5 plus the parser rule; Q6 is owner decision 9; Q7 is owner
decision 12 (recorded default: no).

## 4. The rules: the parts of the day (Stage D1)

### 4.1 Slots

```
SlotsOn   = calendar running && daytime.txt loaded without problems && !FirstDay
Slot      = SlotsOn ? the last slot: line whose <from> <= Spent : (shown as the first slot, Morning)
```

| Spent today | Slot (shipped data) | Pips lit (of 4) |
|---|---|---|
| 0 | Morning | 4 |
| 1 | Afternoon | 3 |
| 2 | Evening | 2 |
| 3 or more (an event's overflow too) | Late | 1 or 0 |

- **The slot changes only when time is spent:** inside a counted result (`Camp/GameCalendar.cs:266-283`). Never mid-duel,
  never on a screen, never by itself.
- **A slot-gated thing checks the slot when it starts,** never later. Started in its slot, it always finishes.
- **Late is sticky** until the day turns: an event's overflow, a hold, Overtime all keep it Late. The chip's text while an
  event holds a spent day: `Late · running long`; after Overtime: `Late · overtime`.
- **Late can be skipped.** An event started in the Evening that spends past `day-time` and lets go in the same result turns
  the day at once (`Camp/GameCalendar.cs:311-324`): that day had no Late. Nothing is owed for it. (Check finding 8.)
- **The first day.** While `FirstDay` is true (a new save until the Beginner Circuit is cleared,
  `Camp/GameCalendar.cs:315-319`), slots are off: the chip says Morning and nothing slot-gated happens. First Light, Last
  call and Overtime also need `Day >= 1`, so day 0's remainder after the first day ends never has them.
- **Other `day-time` values** (2-8, `campaign/calendar.txt:4`): the slot lines are data. `Check` requires 1-8 slots, the
  first at 0, strictly rising, the last at most `day-time - 1`, ids unique, every slot a `rule:` or `slot-event:` names
  present. The shipped four assume 4.

### 4.2 Hours (presence, never access)

| Character id | Hours | Days | While in |
|---|---|---|---|
| `hollis` | Morning | any | his shop-hours lines; the Library advice line shows unprompted |
| `inka` | Morning | any | a Morning line at the No Limits table (post-game pools: `after:` gate) |
| `goat-control` (Shepherd Wren) | Afternoon | any | slow-game lines |
| `ines` | Afternoon | any | her shop-strip lines |
| `kit` | Evening | any | Kit's evening lines. **Kit partners you any slot** |
| `mika` | Evening | any | a "the room tonight" line (`after:` the Library) |
| `moth` | Evening, Late | Friday | the van's lantern line. **The van trades any slot, any day**, as today |
| `rue` | Late | any | a Late line at the alley door (`after:` The Black Market) |
| `old-gus` | all four | any | his lines shift through the day |

- `Daytime.InNow(calendar, daytime)` returns the character ids in now; the shop strip's tooltip names them ("In now: Kit,
  Mika"). Out of hours: no chair, no line, nothing refused.
- `shop-hours.txt` pools take `at: <slot>[,...]` and may also take `day:`, `after:`, `before:`, `band:` as in `shop.txt`.
  A pool whose speaker is out of hours never plays, even if its `at:` says otherwise (`Check` reports the mismatch).
- New hook `slotturn`: at most one line when the campaign screen first shows a new slot (4.5).

### 4.3 First Light (Morning)

| Rule | |
|---|---|
| What | Your first **single** counted duel of the day started while the slot is `first-light`'s (Morning): you choose who goes first. The toss screen shows no coin; it says "First Light: your call." |
| Which duels | Any single duel (no event id: `CalendarEvents.For*` returns null) of these modes: circuit (Champion's Circuit too), guest (one on one and tag), Champion's Ladder, a rematch of a won Tag Cup, Library cup or Every Era match. Not the alley's tables (No Limits included), brackets, the Weekend Cup, event duels, the Road, free play |
| Once a day | `TakeFirstLight()` writes `calendarfl <day>` and saves **when the toss screen opens with the call**. A concession, a quit (`Left`) or a reload does not give it back. A check run with `_autoToss` never takes it |
| Wrong time | Not offered: the toss is a normal coin. If today's First Light is unused and the slot is past Morning, the toss screen's subtitle adds "First Light is a morning thing. Tomorrow." (never on the first day, never twice a day) |
| Not | No DP, no rating, no CPU touched. A best-of-three game 2-3 keeps its "loser chooses" rule (`UI/DuelController.Toss.cs:57-66`) |
| Secrets | The call is `TossKind.FirstLight`, not `TossKind.Won` (owner decision 12) |

Code: `CoinToss(..., leftChooses: true)` already makes you the chooser (`UI/DuelController.Toss.cs:66`). The circuit,
guest and ladder versus paths pass `leftChooses: _campaign.FirstLightToss(eventId, mode) ? true : null`
(`UI/DuelController.cs:1133`, `.Guests.cs:179,204`, `.Ladder.cs:107`, and the rematch paths of `UI/DuelController.cs:1287,
1481, 1593` when the match is won).

### 4.4 The Midnight Open (Late, cost 1)

| Case | Rule |
|---|---|
| New entry, slot not Late | Refused. Baz's chalkboard row and the entry dialog read `Late only · in 2 time` (time until Late: `from - Spent`) or `Late only · after this duel` (1). `GameCalendar.SlotBlocked("bracket:midnight")` |
| New entry, Late | Allowed. Cost 1 at its first counted duel (the `slot-event:` cost). It takes your last time and runs long, as events do |
| An Open already entered (any day, old saves included) | Never gated. Each later day it costs 1 at its first counted duel that day (calendar decision 14 with the overridden cost). Close up, New Game+ and reloads change nothing |
| Knocked out at Late, no Overtime | `Spent` reaches 4, nothing holds: the day turns in that result. A new entry waits for tomorrow's Late |
| Knocked out with Overtime bought | `Spent` 4 of 5: you may enter again; the event is "already under way today" and free to its 8th duel (`Camp/GameCalendar.cs:405`), then 1 a duel. This is the old marathon, now bought with Overtime (economy 5.1) |
| Enter at Late, Close up, play tomorrow | Allowed (decision 6). One new entry a day at most without Overtime, because every entry needs 3 time spent first |
| `daytime.txt` missing or broken | No gate, and the cost is `calendar.txt`'s 3, as today |
| Gate placement | `UI/BracketScreen.cs:978-983` (`EnterAlleyClicked`) refuses on `SlotBlocked`; the chalkboard row and the entry dialog show it. Never in `Brackets.EnterAlley` or `EnterBlocked` (calendar trap 13.13) |

### 4.5 Look and lines

- **The map:** each band picture (`UI/CampaignScreen.cs:1456-1465`) gets two full-size overlay `RawImage`s on top: a
  **wash** (white texture, `color` = the slot's wash colour at its alpha) and a **shade** (black at the slot's shade alpha).
  Normal alpha blending: a pale wash lightens, an amber wash warms, the shade darkens. They sit over the locked-band tint
  and any mod map, so they compose. Values from `look:` lines.
- **The crossfade:** `CampaignScreen` keeps the slot it last showed (memory only, not saved). When it opens with a
  different slot it crossfades both layers from the old values to the new over 0.6 s. First open after launch: no fade.
- **The chip:** under the day's name, the slot's name (Caption). The current pip takes the slot's `pip` colour. Hidden
  while slots are off.
- **The shop header:** `GUS'S CARDS · FRIDAY · LATE` (the plate at `UI/ShopScreen.cs:186`; shrinks as the day name does).
- **Lines:** `slotturn` pools in `shop-hours.txt` (one line per slot change shown, in the shop-voice strip); character
  presence lines with `at:`. No popups for slots; only the day turn gets the big notice.

### 4.6 How a new player learns it

The first time the campaign screen shows a slot other than Morning while `FirstDay` is false and `Day >= 1`, Gus in the
strip: **"Afternoon already. Each pip's a part of the day, and some folks keep hours."** (Seen `daytime:intro`, once a
save; an old save hears it once.) The chip's tooltip carries the rest: "Morning · Afternoon · Evening · Late. Each counted
duel moves the day on."

## 5. Last call and Overtime (Stage D2)

### 5.1 Last call

**When.** The deal is chosen at the day's start (`DayStarted`, after the Pick), at `Start` for day 0, and at load when
today's line is missing; saved as `calendarlast`. It is **shown** only while the slot is `lastcall`'s (Late) and
`Day >= 1`. One a day, bought or not. It goes when the day turns. Close up from Late forfeits it (its prompt says so).

**Kinds** (`lastcall:` lines; numbers from economy 3.1; every percentage is data):

| Kind | Weight | Off (data, range) | The deal | Price | Floor | Paid on each copy |
|---|---|---|---|---|---|---|
| `one-short` | 30 | 25 (0-25) | 1 Raw Near Mint copy of a card a saved deck needs more of | `max(CopyPrice, Round5((100-off)% x (CopyPrice + ServiceFee(1, PackPrice(eraBand)))))` | `CopyPrice(commonest)` | the price |
| `box-end` | 25 | 20 (0-20) | `lastcall-packs` (3) packs of one set on sale | `Round5(3 x P x (100-off)%)` (2.4 P at 20) | `2.4 x P` | `OpenPack(set, rng, price/3 (+rounding on the first))` shares |
| `bag` | 20 | 15 (0-15) | 3 boosters from one year bracket of the back catalog, sealed: sets shown as you open them | `Round5(3 x bracketPrice x (100-off)%)` | `2.55 x bracketPrice` | as above, each at its pack's third |
| `binder` | 25 | 10 (0-20) | `binder-min`-`binder-max` (3-9) Raw Near Mint copies from one shop year | `Round5(sum of values x (100-off)%)` | `0.8 x sum of values` | `Pricing.Shares(price, values)` |
| `last-tp` | 100, Saturdays only | 0 (0-0) | one more Tournament Pack past the counter's 5 | the counter's price (`TournamentShelf.Price`) | the counter's price | `OpenPack(set, rng, price)` |

- **Candidates** (all from saved state and the day's shelves, sorted by code or id before the seeded pick):
  - `one-short`: every card of every saved deck (main, extra, side) where owned copies < copies in that deck (at most 3),
    the card known with `Alias == 0`, and `RecipeShop.InEra(code, profile, shopYear, ...)` true. `CopyPrice` by its
    commonest printing (`Camp/DeckAccess.cs:170-178`). `eraBand` = the first band whose era is at or after the card's first
    printing year (Beginner 2005, Novice 2011, Intermediate 2015, Advanced 2019, Expert 2023, Master later). None: the
    kind is skipped by weight.
  - `box-end`: real sets in `OnSale` (`ShopShelves.Build`), not today's Pick, not an import, not a house pack.
  - `bag`: a year bracket (150 to 2008, 200 to 2013, 300 to 2018, 450 to 2022, 600 later) with at least 2 real non-rarity,
    non-house, non-import sets in `OnSale` at or below the Pick's `back` median; 3 sets drawn from it (repeats allowed).
  - `binder`: a shop year with real sets in `OnSale`; copies drawn from those sets' pools at their printing rarity.
  - `last-tp`: today's counter product sells (`Schedule.ProductToday`) and `TournamentShelf.For(shopYear)` has a set. It
    is one more pack past the counter's 5, whether or not the 5 were bought.
- **The choice:** kinds with a candidate today, minus yesterday's kind (read from the state before the turn clears it),
  weighted; `Seed(LastCallSalt)` picks the kind and then the candidate (`Hash.Mix(seed, 0x4B49u, k)`). Fixed and saved.
- **Buying:** `LastCall.Buy` checks the saved price against today's quote (refuses a stale one, as `GusPick.Buy` does),
  spends once (kinds in 8.2), adds the copies or opens the packs, marks it bought, and the caller saves.
- **Never DP-positive:** buy-only; never combined with the Pick's discount; one a day; every copy's `Paid` is its share of
  what was paid, so a sale returns at most half (`Camp/Profile.cs:428`); boxes and bags never undercut the box rate or the
  Pick (economy 3.1: best loops 50% packs, 32.5% straight and 50% graded for cards).
- **It never pays for not playing:** Late needs 3 time spent; Close up after one duel never reaches it.

### 5.2 Overtime

| Rule | |
|---|---|
| Buyable when | `SlotsOn`, the slot is `overtime`'s (Late), `Day >= 1`, `!Holding`, `TimeLeft >= 1`, not bought today. Otherwise the button is hidden (Late, holding: hidden with the chip tooltip "Overtime waits until <event> lets go"; it usually turns the day when it does) |
| What | `CalendarState.OvertimeDay = Day`: today's `DayTime` is `day-time + 1`. The chip shows 5 pips; the slot stays Late (`Late · overtime`) |
| Price | `overtime: <band> | <DP>` by the highest band reached: the band of the latest circuit whose recipe you've unlocked, any lap (`Daytime.ReachedBand`); the Library open or New Game+ with every band reached: the last band's line (Gauntlet, 1,500). Shipped: Beginner 250, Novice 400, Intermediate 500, Advanced 600, Expert 1,000, Master 1,250, Gauntlet 1,500 |
| Spent | `Profile.Spend(Ledger.Overtime, price)`, then `calendarot <day>`, then save. Not enough DP: hidden with "Overtime is <price> DP" in the tooltip |
| Once a day | A second buy is refused, also after a reload |
| Close up after buying | Allowed; nothing refunded. Its prompt adds "Your overtime goes with it." |
| Concession, quit, reload | Nothing refunded, nothing re-bought |
| Minimums, cap, 75 a duel | Unchanged. An Overtime duel is a counted duel like any. Weeklies still need 20 counted duels; the week pays at most 1,500 (arbitrage D8) |
| What it does with events | After buying, an event may start with 2 left (it may anyway with 1: overflow); a knocked-out bracket at `Spent` 4 of 5 leaves time for a re-entry. One unit, not one duel: an event started with it holds up to `event-duels` 8 |

### 5.3 Close up with D2

Close up's prompt keeps Stage 2's forfeit clauses first (`UI/CampaignState.Calendar.cs:306-319`), then adds, each only
when true: "Gus's last call goes with it." (an unbought deal shown today), "Your overtime goes with it." (bought, time
left). Weekend clauses are 6.7's.

## 6. The Weekend Cup (Stage D3)

### 6.1 Format

| | Saturday: the rounds | Sunday: the top four |
|---|---|---|
| Seats | 8: you and 7 CPUs | the top 4 by record |
| Duels | 3 rounds, best of one, paired by record, no rematches; a draw replays at the same table | semi-finals best of one; the final best of three (`Bracket.FinalBestOf` 3) |
| The rule to remember | **Win 2 of 3 and you're in.** With 8 seats, 3 rounds and strict pairing, exactly one player ends 3-0, three 2-1, three 1-2, one 0-3 (check, "What holds up"). Tiebreaks only seed the cut | lose the semi: 3rd-4th; lose the final: 2nd |
| Time | event `weekend:weekend-cup.rounds`, cost 3, Saturday only | event `weekend:weekend-cup.cut`, cost 2, Sunday only |
| Starts | entry on Saturday, any slot | your semi on Sunday, any slot |
| CPU tables | `Brackets.Odds` (Elo, matchups), `Coin` from the entry's seed; settled when your table of the round is decided | the same; the best-of-three final uses `SeriesOdds` |

- **Entry:** the division's fee (`Profile.Spend(Ledger.WeekendEntry, entry)`), a saved deck of yours legal for the
  division (no loaners, no rentals), locked until you are out. **One entry a week.** Entry is refused while a road duel is
  live (`LiveDuels.RoadBlocked`).
- **Duels pay no DP and no repeat pay;** EXP as a repeat Library duel; level-ups pay tokens (`Leveling.AddExp(..., payDp:
  false)`, the brackets' rule, `Camp/Brackets.cs:829`). They are counted duels: `CareerMode.Weekend`.

### 6.2 Opening and divisions

| Thing | Rule (all read from saved state; nothing new saved) |
|---|---|
| The cup opens | `opens:` names a circuit (Rookie Cup). Open once every deck of that circuit is beaten in any lap (`RecipeBook.IsUnlocked`), or the save already has Seen `weekend:open`. The first Saturday the campaign screen shows with it open plays the `weekend` scene and adds `weekend:open` (sticky). Never on the first day |
| A band division | Open once every deck of **one** circuit of its own band (the division's first source) is beaten in any lap. The Beginner room is therefore open whenever the cup is |
| The Library division | Open while `Profile.LibraryOpen` |
| New Game+ | Changes nothing: recipes are kept (`RecipeBook.KeptKey`), Library wins are never cleared, `weekend:open` is sticky |
| Old saves | Computed the same way at their first Saturday; a save past the Rookie Cup sees the cup and its scene on its next Saturday |

### 6.3 The room ("decks you've already beaten")

```
pool(d)   = (character id, deck) pairs from every match of every circuit of d's sources (a band) and every Library cup
            match (source "library"), each pair once, rated in deck-ratings.txt (an unrated deck is skipped)
beaten(p) = RecipeBook.IsUnlocked for a circuit pair; Library.HasWon for a Library pair (any lap)
own       = pool of d's first source;  top = the upper half of own by rating (ceil)
seed      = Hash.Mix(Collection.Salt, WeekendSalt ^ (uint)divisionIndex, (uint)Week)
draw      = list sorted by (character, deck) ordinal, then a Fisher-Yates shuffle on Hash.Mix(seed, 0x524Fu, i)
seats     = 2 from draw(beaten ∩ top), then up to 7 from draw(beaten, all sources) not yet seated
short     = unbeaten pairs of own, lowest rating first, then of the other sources: shown "new face"
never     = the same pair twice. A character may sit twice with two decks: "Ryo · Warriors"
```

- The room is drawn **at entry** (the entry dialog previews the same draw) and saved. Every CPU plays at full strength with
  its own deck. Difficulty moves only by which decks sit in the room and which room you pick.
- Seeds 1-8 for the board: by rating, you seed 1 (display only; round 1 pairing is a seeded shuffle).

### 6.4 Rounds by record, standings and tiebreaks (`Swiss`, shared with the Season)

```
Pair(round 0): seats ordered by Hash.Mix(seed, 0x5A15u, seat); tables (o0,o1), (o2,o3), ...
Pair(round r): groups by wins, high first; inside a group by Hash.Mix(seed, 0x5A15u + r, seat);
               walk top-down: each unpaired seat takes the first later unpaired seat it has not met;
               none: backtrack depth-first to the latest choice with another option (the lowest floats down)
               no valid pairing at all: throw (Check proves 8/3 and 16/4 always pair; --weekend-test step 3)
Decide(table, winner)                      a draw is never decided: the table replays (Attempt++)
CPU tables of round r: Coin(Hash.Mix(seed, 0xC014u, r), table) < Odds(a, b, matchups) -> a wins
Standings: wins; then OMW% (mean of each opponent's win share, each at least 1/3); then OOMW%;
           then head-to-head between exactly two tied who met; then Hash.Mix(seed, 0x7B1Eu, seat)
Cut(n): the first n of the standings by record (8/3: exactly the 3-0 and the 2-1s), seeded in standings order
```

### 6.5 Sunday's top four

- A `Bracket` of size 4 (not `Profile.Bracket`): seeds 1v4 and 2v3 (`Brackets.OrderFor(4)` = `{1, 4, 2, 3}`; today
  `OrderFor` gives any size but 16 the 8-seat order, `Camp/Brackets.cs:311`), `FinalBestOf` 3, its coins from
  `Hash.Mix(seed, 0xC07u)`. Your semi decided: the other semi is coined; your final decided: done.
- You are not in the cut: Sunday has nothing of yours; the cut is coined at the Saturday-to-Sunday turn, for the board.

### 6.6 Pay and packs (pay as you go)

| When | DP (`Ledger.Weekend`) | Prize packs |
|---|---|---|
| Round 3 decided (played or settled): in the cut | the `3rd-4th` pay | the `3rd-4th` packs (2); +`sweep-pack` (1) if 3-0 with all three rounds played |
| Round 3 decided: out at 1-2 / 0-3 | the `5th-7th` / `8th` pay (15% / 0%) | 1, **only if all three rounds were played as counted duels** |
| Semi lost | nothing more | nothing more |
| Final lost | `2nd - 3rd-4th` | `3 - 2` = 1 more |
| Final won (title) | `1st - 3rd-4th` | `4 - 2` = 2 more; first title in this division: `first-title` Card Tokens (1), Seen `weekend:token:<division>` (kept by New Game+) |
| Skipped Sunday | nothing more: equals losing the semi, never more | |

- Totals per placement are the division's `pay` and `packs` lists; every one is below the entry (parser).
- **Prize packs** are Tournament Packs of `TournamentShelf.For(division era)`, stamped at entry (`weekendprize`). They are
  **held at the counter** (`weekendowed <seed> <set>`) and opened on the cup's screen ("Collect"), each with
  `OpenPack(set, new Random(seed), 0, out _)`: shares 0, refund cap 0, copies sell for 0. A pack owed survives any number
  of weeks. Opening never happens inside a turn.
- Outside the weekly 1,500 cap, as Locals' pay is (economy 4.5).

### 6.7 Edge cases

| Case | Rule |
|---|---|
| Entered, no round played yet | The rounds hold the day **from entry** (`CalendarEvent.HoldsFromEntry`): singles cannot turn Saturday while your rounds are unplayed. Close up warns |
| Lose on Saturday | You never leave before round 3. Placement and pay at round 3 |
| Make the cut, skip Sunday | Kept: 3rd-4th as paid. At the Sunday-to-Monday turn (`OnDayStarted`): your unplayed cut matches are lost, the rest coined, the board written |
| Close up on Saturday with rounds unplayed | Prompt: "The Weekend Cup's rounds are Saturday only. Close up anyway? Your unplayed rounds count as losses." At the turn: each unplayed round is a loss (not played: no Saturday pack), CPU tables coined, round 3's pay as above |
| Close up on Sunday mid-cut | Prompt: "The Weekend Cup's top four is Sunday only. Close up anyway? Your unplayed matches count as losses; you keep what you've won." |
| Concede a round or cut match | A loss (as a conceded Locals game is). Spends no time (calendar 3.1). Not "played": no Saturday pack |
| Quit mid-duel, relaunch | `liveduel weekend <round or 10+m> ...` settles as a loss (`DuelEnd.Left`), spends nothing, not played. The cup goes on |
| Reload between results | Everything was in the result's save; nothing re-rolls (section 10) |
| A save that starts mid-week | New saves start Wednesday on the first day; the cup can't open before the Rookie Cup. Old saves start Friday: the cup appears day 1 if open |
| The calendar is off | No cup: nothing to enter. An entry already saved is kept untouched until the calendar runs again, then `SettleStale` |
| New Game+ mid-cup | The cup carries on; the room and deck stay as saved. `AfterNewGamePlus` turns nothing new |
| Start over | A new save: no `weekend` lines. The dated backup keeps the old ones |
| Calendar restarted (an older build dropped `calendar*` lines) | `SettleStale` at load: an entry whose day is not today and not ahead settles every unfinished phase as forfeits |
| The Midnight Open on Saturday Late, or Locals on Sunday | Allowed: the cup is not `Profile.Bracket` |
| Deck edited or sold from | The locked deck can't be edited or deleted while the cup has a match of yours (the deck editor asks `WeekendCup.DeckLocked`); copies stay sellable as today (the Sell desk already refuses copies a saved deck needs) |
| A week with no entry | Nothing owed, nothing shown |

### 6.8 Stage 2 and the Scorebook

- `CareerMode.Weekend` (appended last to `Camp/Accomplishments.cs:12`): `mode:weekend` becomes valid data.
- **Weekend Table** (`campaign/accomplishments.txt:422-426`): `need: won mode:locals,alley,bracket,ladder,weekend`; text
  "Win a Locals, Alley, bracket, Ladder or Weekend Cup duel". `ModeOpen("weekend")` = the cup is open.
- **Big Week** (`bigevent`): the title's result sets `DuelContext.BigEvent` (economy 4.5). Sunday is the week's last day,
  so it pays only if the week already has 20 counted duels.
- No per-division Scorebook titles in this build (16).

### 6.9 Gus's board

`weekendboard <week> <division> <placement 0-4> <champion id or you>` for every week you entered; the cup screen lists the
last 12, newest first: "Week 12 · Novice room · 2nd · won by Tink". Weeks you did not enter are not shown.

### 6.10 The seam for the Regional Season

- **One weekend event a week.** `WeekendSlot.For(profile, week)` returns the first registered `IWeekendEvent` that claims
  the week: a Season (later) claims the weeks you registered for it; the cup claims every week. A claimed week shows only
  its claimer's entry.
- **Calendar side, fixed now:** each block makes two calendar events, `weekend:<id>.rounds` and `weekend:<id>.cut`, with
  `Days`, `Cost`, `HoldsFromEntry = true`, `Resumes = false`; `CalendarEvents.InProgress` for kind `weekend` asks the
  `WeekendSlot`. A Season needs no calendar code: one block in `weekend.txt` and one `IWeekendEvent`.
- **Engine side, built once:** `Swiss` (8 or 16 seats, 3 or 4 rounds, tested at both), standings and tiebreaks as
  `SEASON-SPEC` section 2 lists them, a cut of 4 with semis best of 1 or 3, a phase split across two days.
- **Reserved, refused until built:** `drop: yes`, byes, `field: season`, `register: season`, `entry: stage`, `pay: points`,
  a Wild Card week, `when: any`. The parser reports "not built yet: <key> <value>" as a problem for that block.
- **Season time, honestly:** 4 rounds at cost 4 take a Saturday; the Regional may need both days; the `cost` fields hold it.
  Whether the Season should be tied to calendar Saturdays at all (about 105 in-game weeks to Stage 7, check finding 12) is
  owner decision 9.

## 7. Data formats and content

### 7.1 `campaign/daytime.txt` (new; written by part B1, header as below)

```
# Duel Circuit: the day at Gus's (docs/dev/DAYTIME-SPEC-2026-12-02.md). Read by DaytimeSchedule.Parse, beside
# campaign/calendar.txt. A missing file, or a problem in it, turns the day's parts off and nothing else: the calendar
# keeps running as calendar.txt says. LF only. "#" starts a comment. A key this game doesn't know is skipped with a note
# (a newer file in an older game loses only its new lines); --daytime-test fails on notes too.
#   slot: <id> | <name> | <from> | <line>
#            a part of the day, from when <from> time of today is spent. The first from 0, then rising; the last runs to
#            the day's end (past day-time too) and starts at most at day-time - 1. Name at most 12 characters, line at most 70.
#   look: <slot> | <wash #RRGGBB> <alpha 0-0.40> | <shade 0-0.50> | <pip #RRGGBB>
#            the map's colour over the band pictures (a wash, then a shade) and the chip's pip colour, one per slot
#   hours: <character id> | <slot>[,<slot>...] [| <weekday>,...]
#            who is in at Gus's then: presence and lines only; nobody's duel, partner or counter waits on it
#   slot-event: <event id> | <slot>[,<slot>...] | <cost>
#            an event of calendar.txt that starts only in those slots, at this cost (1-4 or day) instead of calendar.txt's.
#            "Starts": a new entry, or a match not won yet. Anything already under way finishes in any slot, on any day,
#            at this cost. Never on what the campaign needs (Library cups, Every Era, a needed Tag Cup).
#   rule: <name> <value>
#            first-light <slot or off> | lastcall <slot or off> | overtime <slot or off>
#            | lastcall-packs 3 (1-5) | binder-min 3 (1-12) | binder-max 9 (binder-min-12)
#   lastcall: <kind> | <weight 0-100> | <percent off> [| <weekday>,...]
#            kinds: one-short (0-25 off) | box-end (0-20) | bag (0-15) | binder (0-20) | last-tp (0; sat only)
#   overtime: <band> | <DP>
#            the price of one more time today by the highest band reached (100-5000). Every band in circuits.txt needs
#            one; post-game pays the last band's.
#
# How to add a slot-only event: give it its event: line in calendar.txt as usual, then one slot-event: line here, then
# run --daytime-test. A new Last call kind or a new rule needs code first.

slot: morning | Morning | 0 | Gus unlocks the door. Coffee's on.
slot: afternoon | Afternoon | 1 | The after-lunch crowd. Binders out.
slot: evening | Evening | 2 | The tables fill up.
slot: late | Late | 3 | Last tables. Gus is counting the till.

look: morning | #EAF2FF 0.16 | 0.00 | #F3E7B3
look: afternoon | #FFFFFF 0.00 | 0.00 | #E2B13C
look: evening | #FF9A3C 0.16 | 0.10 | #E07A2E
look: late | #26346E 0.30 | 0.22 | #9DB4FF

hours: hollis | morning
hours: inka | morning
hours: goat-control | afternoon
hours: ines | afternoon
hours: kit | evening
hours: mika | evening
hours: moth | evening,late | fri
hours: rue | late
hours: old-gus | morning,afternoon,evening,late

slot-event: midnight-open | late | 1

rule: first-light morning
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

The colours are first guesses; the owner tunes them by eye in `-daytimecheck`'s screenshots (one data line each). Stage D1
ships the D2 lines too (the D1 parser knows every key; D1 code ignores `lastcall:` and `overtime:`).

**`DaytimeSchedule.Parse` problems:** a known key with a bad shape or value; an unknown slot id; slots not starting at 0
or not rising; two `look:`/`overtime:` lines for one slot/band; a `lastcall:` percentage out of its kind's range;
`last-tp` with days other than `sat`; `binder-min > binder-max`; a text over its length. **Notes:** unknown keys.
**`Check(calendar, circuits, library, roster)`:** the last slot's `from` at most `day-time - 1`; every `rule:` slot
exists; a `slot-event:` naming no event of `calendar.txt`, or naming a Library cup, Every Era or a needed Tag Cup
(`CalendarSchedule.NeededTagCups`); an `hours:` id not in the roster; a band of `circuits.txt` without an `overtime:` line.

### 7.2 `campaign/shop-hours.txt` (new; part B1)

```
# Duel Circuit: the shop's lines by part of the day (docs/dev/DAYTIME-SPEC-2026-12-02.md 4.2, 4.5). The format of
# campaign/shop.txt, read by ShopVoice.Parse and merged into its pools, plus one gate:
#   at: <slot>[,...]       the pool plays only in those parts of the day (campaign/daytime.txt's slot ids)
# A pool's speakers must be in at those times (daytime.txt's hours:), or --texts-check reports it. Plays never while the
# day's parts are off. Hook slotturn: one line when the campaign screen first shows a new part of the day.
# Hooks here: footer, slotturn, arrival. LF only.

pool: slotturn
at: afternoon
old-gus: Afternoon already. Each pip's a part of the day, and some folks keep hours.
```

Contents: section 14 (lines). The first `slotturn` pool's first line is the intro line of 4.6 (`before: daytime:intro`
is code, not data: the intro always plays first).

### 7.3 `campaign/weekend.txt` (new; part B3)

```
# Duel Circuit: the weekend at Gus's (docs/dev/DAYTIME-SPEC-2026-12-02.md section 6). Read by WeekendSchedule.Parse.
# A missing file, or a problem in a block, turns that weekend event off and nothing else. LF only. "#" comments.
# A key this game doesn't know is skipped with a note; --weekend-test fails on notes.
# One block per weekend event, from "weekend:" to the next "weekend:". One weekend event runs a week: the first block
# in file order that claims the week. Keys:
#   weekend: <id>              starts a block; one word
#   name: <text>               at most 24 characters
#   opens: <circuit name>      open once every deck of that circuit was beaten, in any lap
#   when: weekend              every week's Saturday and Sunday (the only value built)
#   seats: <n>                 8 or 16: you and n-1 CPUs
#   rounds: <n> | cost <c> | <weekday>
#                              n rounds by record, best of one, no rematches, draws replayed; cost 1-4 or day
#   cut: <n> | semis bo<k> | final bo<k> | cost <c> | <weekday>
#                              the top n (4) by record on that day; k 1 or 3
#   field: room                drawn from decks you've beaten in the division (the only value built)
#   register: any              any saved deck of yours legal for the division (the only value built)
#   drop: no                   no dropping between rounds (the only value built)
#   first-title: tokens <n>    Card Tokens for your first title in each division (0-5)
#   sweep-pack: <n>            prize packs more for winning every round, all played (0-2)
#   division: <id> | <name> | <sources> | <era> | entry <dp> | pay <list> | packs <list>
#              sources: band names of circuits.txt and/or "library", the first is the division's own band;
#              era: the year whose Tournament Pack pays the prizes;
#              pay and packs by place: 1st, 2nd, out in the cut, then each record below the cut, best first
#              (8 seats, 3 rounds: 1st, 2nd, 3rd-4th, 1-2, 0-3). Every pay is below the entry.
#
# How to add a weekend event: one block. A new field:, register:, entry kind or when: needs code first.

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
division: novice | Novice room | Novice | 2011 | entry 450 | pay 400,300,200,50,0 | packs 4,3,2,1,1
division: intermediate | Intermediate room | Intermediate | 2015 | entry 600 | pay 540,400,250,100,0 | packs 4,3,2,1,1
division: advanced | Advanced room | Advanced | 2019 | entry 1000 | pay 900,650,400,150,0 | packs 4,3,2,1,1
division: expert | Expert room | Expert | 2023 | entry 1500 | pay 1350,1000,600,200,0 | packs 4,3,2,1,1
division: master | Master room | Master | 2026 | entry 2500 | pay 2250,1600,1000,400,0 | packs 4,3,2,1,1
division: gauntlet | Gauntlet room | Gauntlet,Master | 2026 | entry 3000 | pay 2700,1950,1200,450,0 | packs 4,3,2,1,1
division: library | Library room | library | 2026 | entry 1000 | pay 900,650,400,150,0 | packs 4,3,2,1,1
```

The pay lists are the economy's table 4.1 (90 / 65 / 40 / 15 / 0 % of the entry, to the nearest 50, halves to even).
**Problems:** a bad shape; `seats` not 8 or 16; more rounds than
log2(seats); a cut larger than the players who can reach its record; pay or packs of the wrong length;
any `pay >= entry`; a reserved value (6.10); two blocks with one id; two divisions with one id. **Check:** `opens:` names a
circuit; every source is a band or `library`; `TournamentShelf.For(era)` returns a set (needs the card data: harness
`--weekend-test --tournament`).

### 7.4 `campaign/accomplishments.txt` (D3, part B3)

`weekend-table`'s `need:` and `text:` as 6.8; the file header's mode list gains `weekend`.

### 7.5 `campaign/story.txt` (D3, part B3)

Scenes `weekend` (the cup opens: Gus, 3-5 lines, `place: shop-floor`) and `weekendwin` (first title: Gus, 2-3 lines).
Triggers `weekend`, `weekendwin` added to `Story.cs`'s trigger doc and `CampaignTest.TriggerOk`.

## 8. The economy

### 8.1 Why nothing is DP-positive

- **D1 adds no DP source.** Slots, hours, looks, First Light and the Midnight Open's time pay nothing. First Light raises
  win odds on one duel a day: about +1% DP a duel in a first lap, +5% at a wall, about 0 post-game (economy 6). Closing up
  after one duel gets First Light every duel: bounded at about 3,015 DP an hour, below the full-day rematch farm's 3,350
  (economy 6). Within the owner's taste; not closed.
- **The Midnight Open at Late, cost 1:** the Open stays a sink in every row of economy 5.2; the change removes the free
  marathon day; the marathon now needs Overtime (a bigger sink). Per-entry DP unchanged.
- **Last call is buy-only;** every copy's `Paid` is its share of the price; the sale rule returns at most half
  (`Camp/Profile.cs:428`); packs open through `OpenPack(set, rng, price)` with refund cap `price / 2`
  (`Camp/Profile.cs:1257-1281`). Best loops: at most 50% (packs), 32.5% straight and 50% graded (cards).
- **Overtime's true return is 0:** the duel it buys pays the same tomorrow (economy 2.1).
- **The Weekend Cup:** every placement's DP is below the entry (parser); prize copies are Paid 0 and sell for 0; duels pay
  no DP. Net per weekend: -185 / -119 (Beginner, average / strong) to -1,787 / -1,049 (Gauntlet), plus 2.2 / 3.4 packs
  (economy 4.2, computed).
- **No price reads the slot** except Overtime's band table and the Midnight Open's time. The Sell desk, the van and the
  used market never read slot, hours or weekend state.

### 8.2 Ledger kinds (part A of each stage adds them; `LedgerCheck`'s mix gains them the same day)

```csharp
// D2 (Camp/Profile.cs, static class Ledger)
/// <summary>The day at Gus's (docs/dev/DAYTIME-SPEC-2026-12-02.md), sinks: Overtime; Last call's One short and Binder page;
/// Last call's packs (Box end, Unmarked bag, the Last Tournament Pack).</summary>
public const string Overtime = "calendar.overtime", LastCallCard = "lastcall.card", LastCallBinder = "lastcall.binder",
    LastCallPacks = "packs.lastcall";
// D3
/// <summary>The Weekend Cup: its entry (a sink) and its placement pay (a source, outside the calendar's weekly cap).</summary>
public const string WeekendEntry = "weekend.entry", Weekend = "weekend";
```

Prize packs and the first-title tokens move no DP and need no kind.

### 8.3 `--arbitrage` loops (`Harn/Arbitrage.Daytime.cs`, `--only Daytime`; `Harn/Arbitrage.Weekend.cs`, `--only Weekend`)

| # | Stage | Loop | Expected |
|---|---|---|---|
| D11 | D1 | The Midnight Open entered in Late: once; re-entered with and without Overtime (D2 rows skip until D2 lands); an entry from an old-save fixture resumed in the Morning; entry refused in Morning, Afternoon, Evening | per-entry DP unchanged from today; never positive; the day turns when you're out unless Overtime was bought; a resumed entry spends 1 |
| D12 | D1 | First Light: 70 days calling the toss vs the coin (seeded duel outcomes from the toss model), full days and Close up after one duel | prints DP a duel; the close-up player's DP an hour stays below the full-day player's |
| D1 | D2 | One short: every rarity at every era band, at the quote | sold at once at most 32.5%; graded to 10s at most 50%; quote never under `CopyPrice`; `Paid` = the price |
| D2 | D2 | Box end: every set that can be drawn | at most 50%; quote = `Round5(2.4 x P)`; never today's Pick; shares sum to the price |
| D3 | D2 | Unmarked bag: every year bracket | at most 50%; no house, rarity or import set; shares sum to the price |
| D4 | D2 | Binder page: every shop year | at most 31.25% straight, at most 50% graded; price at least 0.8 x the values |
| D5 | D2 | Last Tournament Pack on a Saturday; again after a reload; on other days | one a Saturday; refused after reload and on other days; at most 50% |
| D6 | D2 | One day: 10 Pick packs, Last call, Overtime; sell everything; Close up | DP back below DP in; Overtime refunds 0 |
| D7 | D2 | Overtime: then Close up; then concede; on the first day; twice a day; reload 50 times; while holding | 0 DP back; refused on the first day, the second time and while holding; one `calendarot` line |
| D8 | D2 | A week of 35 time (Overtime daily) beside the 28-time twin, full stats | calendar DP never above 75 a counted duel; a counted duel pays the same with or without Overtime |
| D9 | D3 | Every division x every path (3-0 to 0-3; semi and final won or lost; Sunday skipped; Close up before each round; concessions; a quit settled at load), first title and repeat | every placement's DP below the entry (at most 90%); skip Sunday = lose the semi; an abandoned round never pays more than playing it; prize copies Paid 0, refund 0, sell for 0; the token once per division |
| D10 | D3 | 5 counter Tournament Packs + the cup's prize packs of the same set, 10 weeks | at most 50% of the DP paid back (prize copies add 0) |

`--arbitrage` with no `--only` runs both files; the total stays "0 DP-positive".

### 8.4 DP per hour (the calendar spec's 8.3, extended; economy 4.6, 2.2, 5.2; estimates as marked there)

| Loop | DP an hour | A counted duel | vs champion lap (2,620) |
|---|---|---|---|
| Normal play, first lap (calendar 8.3) | about 9,370 | | |
| Champion lap (calendar 8.3) | about 2,620 | 437 | 1.0x |
| Rematch farm, full days (calendar 8.3) | about 3,350 | | 1.28x |
| New Game+ early farm, level 40 (calendar 8.3) | about 4,760 | | 1.82x |
| First Light, Close up after one duel, rematch farm | at most about 3,015 | | below 1.28x |
| Overtime every day: early / mid / post-game | 3,629 / 5,861 / 755 (was 4,173 / 6,645 / 2,619) | | lower in every case |
| Midnight Open day: one Open + 1 single (before) | -2,424 / -2,112 | | sink |
| Midnight Open day: 3 singles + one Open (before and after) | -1,242 / -1,084 | | sink |
| Midnight Open day: 3 singles, Overtime, the marathon, 1 single (after) | -2,742 / -2,402 | | sink |
| Weekend Cup duels, Beginner room, average / strong | -255 / -133 | -42 / -22 | sink |
| Weekend Cup duels, Master room, average / strong | -2,040 / -980 | -340 / -163 | sink |
| Weekend Cup duels, Gauntlet room, average | -2,457 | -409 | sink |
| A cup weekend, post-game, Master room, average / strong | 145 / 398 | 24 / 66 | 0.06x / 0.15x |
| Last call, every deal bought, a week: rich / early | about -6,500 / -2,100 a week | | sink |

The biggest farm is unchanged: the New Game+ early farm (1.82x). Nothing here pays more the less you play, except First
Light's small edge on Close up after one duel, bounded below the full-day farm.

### 8.5 Estimates kept as data, not constants

Every Overtime price (`overtime:`), every Last call weight and discount (`lastcall:`), the pack count of box-end and bag
(`lastcall-packs`), the binder size (`binder-min`/`binder-max`), every Weekend Cup entry, pay and pack list, the sweep pack
and the first-title tokens (`weekend.txt`), the slot boundaries (`slot:`) and the looks. The ranges in the parsers are
the safety rails: `lastcall:` off percentages can never reach the 50% break-even; `pay < entry` always.

## 9. Save format and migration

All new `calendar*` lines are read by `CalendarState.ReadLine` through the existing prefix route
(`Camp/Profile.cs:1623`); `weekend*` lines by a new `WeekendState.ReadLine` on a new `else if` beside it;
`Profile.Save` calls `Weekend.Write(sb)` after `Calendar.Write(sb)` (`Camp/Profile.cs:1409`). No new key equals an existing
`case` (checked: no key starts with `weekend` today).

| Line | Stage | Meaning | Written |
|---|---|---|---|
| `calendarfl <day>` | D1 | First Light taken today | today's only |
| `calendarlast <day> <kind> <price> <bought 0/1> <payload>` | D2 | today's Last call; payload by kind: `one-short <code>`, `box-end <set code>`, `bag <code>,<code>,<code>`, `binder <year> <code>:<rarity>,...`, `last-tp <set code>` | today's only |
| `calendarot <day>` | D2 | Overtime bought today | today's only |
| `calendarlastwas <day> <kind>` | D2 (as built) | yesterday's Last call kind, for today's choice | today's only |
| `calendarbought <day> 1 lastcall` | D2 (as built) | today's deal was bought (the existing purchases line; older builds keep it) | today's only |
| `weekend <block> <week> <day> <division> <seed> <deck name...>` | D3 | the entry (deck name last, may hold spaces) | while an entry is this week's or unfinished |
| `weekendprize <set code>` | D3 | the prize set stamped at entry | with the entry |
| `weekendseat <i> <character or you> <deck> <elo>` | D3 | the room, 8 lines | with the entry |
| `weekendtable <round> <table> <a> <b> <winner seat or -1> <played 0/1>` | D3 | each paired table | with the entry |
| `weekendcut <m> <winner slot or -1> <games a> <games b> <last loser>` | D3 | the top four's matches | with the entry |
| `weekendpaid <dp> <packs>` | D3 | pay and packs already given (pay as you go) | with the entry |
| `weekendlive <match> <attempt>` | D3 | your table's replay count | with the entry |
| `weekendowed <seed> <set code>` | D3 | a prize pack held at the counter | until collected |
| `weekendboard <week> <division> <placement> <champion>` | D3 | Gus's board | always |
| `liveduel weekend <round, or 10 + cut match> -1 0 0 -` | D3 | a cup duel live (`Camp/LiveDuels.cs:182-192`'s line) | while live |

- **A default state writes nothing:** a `new Profile()` save re-saves byte for byte.
- **An older build loading a newer save** drops every one of these lines (unknown `calendar*` keys return false,
  `Camp/GameCalendar.cs:196-197`; unknown keys are ignored, `Camp/Profile.cs:1617-1624`); a `liveduel weekend` settles to
  nothing (`Camp/LiveDuels.cs:144`'s `default: return null`). What is lost: today's First Light mark, today's Last call
  and Overtime (DP already spent), a running cup (entry already spent), owed prize packs. Accepted, as calendar trap 13.14
  (it needs an older build installed); written in the player docs' "going back to an older version" note.
- **An old save on a new build** sees: slots from its `Spent` (no migration; it opens in its right slot); no First Light
  used; no Last call yet (chosen at load: `EnsureToday`); no Overtime; no cup until its next Saturday with the cup open.
  An open Midnight Open continues in any slot (4.4). Gus's intro line plays once (4.6).
- **New Game+** keeps every line. **Start over** writes none.

## 10. Determinism

| What | Seed | Fixed when |
|---|---|---|
| Last call (kind, then candidate) | `GameCalendar.Seed(LastCallSalt = 0x4C415354u)` = `Hash.Mix(Salt, salt, Day)` | the day's start; saved (`calendarlast`) |
| Last call's packs on opening | `Hash.Mix(Seed(LastCallSalt), 0x9ACCu, k)` per pack | from the saved line |
| The room | `Hash.Mix(Salt, WeekendSalt = 0x5745454Bu ^ divisionIndex, Week)` | the entry dialog previews it; saved at entry |
| Pairing order, coins, tiebreak coin | `Hash.Mix(entry seed, 0x5A15u + r, seat)`, `Coin(Hash.Mix(seed, 0xC014u, r), table)`, `Hash.Mix(seed, 0x7B1Eu, seat)` | from the entry seed and your results |
| Your duels | `Hash.Mix(seed, 0xD0E1u, round * 16 + attempt)` (as `Brackets.DuelSeed`) | the same on reload |
| Prize packs | `Hash.Mix(seed, 0x9A1Bu, k)` per pack, saved in `weekendowed` | at the pay step |
| First Light, slots, Overtime | no randomness: read from `Spent`, `calendarfl`, `calendarot` | |

Inputs are saved state only, sorted by code or id before any seeded pick, so shop visits and list order change nothing.
A reload re-reads the same lines. Nothing re-rolls.

## 11. Parts, by stage

Engine code in namespace `Ygo.Engine.Campaign`, `src/Ygo.Engine/Campaign/`, C# 9, netstandard2.1. Every new `.cs` under
`src/Ygo.Engine/` or `unity/` needs a two-line `.cs.meta` with a new 32-hex guid. Parts may add members; changing a listed
one must be said in the report.

### 11.0 Order and what each stage needs from the calendar

- **Before D1:** the calendar spec's record (decisions 25-34) committed by its session; nothing else. Calendar Stage 2's
  code is committed (`15b06ae`).
- **D1, then D2, then D3,** each reviewed, fixed, evidenced and documented before the next starts (they edit some of the
  same files: `GameCalendar.cs`, `CampaignState.Calendar.cs`, `CampaignScreen.cs`).
- **Within a stage:** A (engine), B (data and lines) and C (harness) start together; C builds against the signatures
  below and retries until A compiles. The Unity parts start when the stage's harness test passes its engine steps.
  Each Unity part creates its check file with an empty coroutine in its first hour so the other's registration compiles.
  One Unity at a time (`mkdir build/.unity-lock`, retry every 30 s, `rmdir` right after).
- **D3 also needs a UI Designer pass** (Opus, design only, an hour or two) on the Weekend Cup screen's exact layout before
  part E3 starts; section 13.3 is the brief.
- **Then for each stage:** Code Reviewer (Opus), one fix round to the authors, Evidence Collector (Opus) on a fresh build,
  Technical Writer (Sonnet) for `docs/PLAYING.md`, `docs/CAMPAIGN.md`, `docs/MODDING.md` (the add-a-slot-event and
  add-a-weekend-event recipes), `docs/DEVELOPING.md` (checks).

### 11.1 Stage D1 parts

| Part | Agent (model) | Owns (touch nothing else) |
|---|---|---|
| **A1** engine | general-purpose (Opus) | new `DaytimeSchedule.cs`, `Daytime.cs` (+ `.meta`); edits in `GameCalendar.cs` (`Daytime`, `SlotsOn`, `Slot`, `SlotBlocked`, First Light, `FirstLightDay` on `CalendarState`, `calendarfl`), `CalendarSchedule.cs` (`WithOverlays`), `CalendarEvents.cs` (`CalendarEvent.Slots`, `BaseCost`, `HoldsFromEntry`, `Resumes`), `ShopVoice.cs` (`at:` gate, `Slot` func, `Merge`, hook `slotturn`), `Story.cs` (trigger doc only if needed) |
| **B1** data and lines | general-purpose (Sonnet) | new `campaign/daytime.txt`, `campaign/shop-hours.txt` |
| **C1** harness | general-purpose (Opus) | new `Harn/DaytimeTest.cs`, `Harn/Arbitrage.Daytime.cs`; edits in `Harn/Program.cs` (`--daytime-test`, `--slot`), `Harn/Arbitrage.cs` (register, `--only Daytime`), `Harn/CampaignTest.cs` (`DaytimeTest` as a section; `--texts-check` reads `shop-hours.txt`) |
| **D1** Unity: the day on screen | Unity Architect (Opus) | edits in `UI/CampaignState.Calendar.cs` (load `daytime.txt` and `shop-hours.txt`, overlays, `Voice.Slot`, `FirstLightToss`, `InNow`, `SlotLine`), `UI/CampaignState.cs` (the load call), `UI/CalendarChip.cs` (slot line, N pips, pip colour), `UI/CampaignScreen.cs` (map wash and shade, crossfade, intro line, `slotturn`, chip tooltip), `UI/ShopScreen.cs` (header slot); new `UI/DuelController.DaytimeCheck.cs` (+ `.meta`) |
| **E1** Unity: duels | Unity Architect (Opus) | edits in `UI/DuelController.Toss.cs` (First Light screen text, `TossKind`), `UI/DuelController.cs` (the circuit, tag-rematch, cup-rematch and round-rematch toss calls; check registration of `-daytimecheck`), `UI/DuelController.Guests.cs`, `UI/DuelController.Ladder.cs` (toss calls), `UI/BracketScreen.cs` (Late gate on Enter and the chalkboard row), `UI/DuelController.Brackets.cs` (the gate line beside the cost line); new `UI/DuelController.FirstLightCheck.cs` (+ `.meta`) |

```csharp
// ---------------- DaytimeSchedule.cs (new) ----------------
public sealed class DaySlot { public string Id = "", Name = "", Line = ""; public int From; }
public sealed class SlotHours { public string Character = ""; public IReadOnlyList<string> Slots = Array.Empty<string>(); public IReadOnlyList<int> Days = Array.Empty<int>(); }
public sealed class SlotLook { public string Slot = "", Wash = "#FFFFFF", Pip = "#E2B13C"; public float WashAlpha, Shade; }
public sealed class SlotEvent { public string EventId = ""; public IReadOnlyList<string> Slots = Array.Empty<string>(); public int Cost; public bool WholeDay; }
public sealed class LastCallKind { public string Kind = ""; public int Weight, Off; public IReadOnlyList<int> Days = Array.Empty<int>(); }
public sealed class DaytimeSchedule
{
    public const string FileName = "daytime.txt";
    public static readonly DaytimeSchedule Empty;
    public bool IsEmpty { get; }
    public IReadOnlyList<DaySlot> Slots { get; }
    public IReadOnlyList<SlotHours> Hours { get; }
    public IReadOnlyList<SlotLook> Looks { get; }
    public IReadOnlyList<SlotEvent> SlotEvents { get; }
    public string FirstLightSlot { get; }  public string LastCallSlot { get; }  public string OvertimeSlot { get; }   // "" = off
    public int LastCallPacks { get; }  public int BinderMin { get; }  public int BinderMax { get; }
    public IReadOnlyList<LastCallKind> LastCallKinds { get; }
    public IReadOnlyDictionary<string, int> OvertimePrices { get; }       // band name -> DP
    public IReadOnlyList<string> Problems { get; }
    public IReadOnlyList<string> Notes { get; }                           // unknown keys, skipped
    public static DaytimeSchedule Parse(string text);
    public static DaytimeSchedule Load(string campaignDir);               // missing file: Empty
    public IReadOnlyList<string> Check(CalendarSchedule calendar, Circuits circuits, Library? library, IEnumerable<string> characterIds);
    public DaySlot SlotAt(int spent);                                     // the last slot with From <= spent
    public DaySlot? Slot(string id);
    public SlotLook? LookFor(string slotId);
}

// ---------------- CalendarEvents.cs (CalendarEvent gains, defaults keep today's behaviour) ----------------
public sealed class CalendarEvent
{   // existing: Id, Target, Name, Cost, WholeDay, Days
    public IReadOnlyList<string> Slots = Array.Empty<string>();  // new entries start only in these slots; empty: any
    public int BaseCost;                                          // calendar.txt's cost before an overlay (0: same)
    public bool HoldsFromEntry;                                   // holds the day while InProgress on its Days, spent or not (weekend phases)
    public bool Resumes = true;                                   // false: never picks up on a later day (Close up's prompt)
}

// ---------------- CalendarSchedule.cs ----------------
/// <summary>A copy of this schedule with the day's slot gates and costs (daytime.slot-event lines) and extra events (the
/// weekend blocks') merged; this schedule unchanged. A null or empty overlay adds nothing.</summary>
public CalendarSchedule WithOverlays(DaytimeSchedule? daytime, IReadOnlyList<CalendarEvent>? extraEvents);

// ---------------- GameCalendar.cs ----------------
public sealed class CalendarState { /* existing */ public int FirstLightDay = -1; }   // "calendarfl"; IsDefault, Write, ReadLine, AfterLoad learn it
public sealed class GameCalendar
{
    public DaytimeSchedule Daytime { get; set; }               // Empty until the app sets a checked one: slots off
    public bool SlotsOn { get; }                               // !Off && !Daytime.IsEmpty && !FirstDay
    public DaySlot? Slot { get; }                              // null when !SlotsOn
    public string SlotLabel { get; }                           // "Evening", "Late · running long", "Late · overtime"; "" off
    /// <summary>Null, or "Late only · in 2 time" / "Late only · after this duel" when a new entry of a slot-gated event
    /// can't start now. Never for an event already under way (the caller passes only new entries).</summary>
    public string? SlotBlocked(string eventId);
    public bool FirstLightOpen { get; }                        // SlotsOn, Day >= 1, slot == FirstLightSlot, FirstLightDay != Day
    public bool TakeFirstLight();                              // FirstLightDay = Day; false when !FirstLightOpen. The caller saves
    public bool FirstLightMissed { get; }                      // SlotsOn, Day >= 1, slot past it, FirstLightDay != Day
}
// Holding also counts events with HoldsFromEntry whose Days hold today and whose _inProgress(id) is true (no CalendarEventDay needed).
// CloseUpPrompt: an event with Resumes == false uses its own words (6.7) instead of "It picks up on a later day...".

// ---------------- Daytime.cs (new) ----------------
public static class Daytime
{
    public const string IntroSeen = "daytime:intro";
    /// <summary>Whether a duel about to start gets First Light: a single duel (eventId null) of mode circuit, guest, ladder,
    /// tag (a won Tag Cup match), cup (a won Library match) or final (a won round), and FirstLightOpen.</summary>
    public static bool FirstLightFor(GameCalendar? calendar, string? eventId, CareerMode mode);
    public static IReadOnlyList<string> InNow(GameCalendar? calendar);   // character ids in now (hours:), ordinal order
    /// <summary>The band whose price Overtime charges: the band of the latest circuit with any recipe unlocked (any lap);
    /// the last band when the Library is open. "" with no circuits.</summary>
    public static string ReachedBand(Profile profile, Circuits circuits);
}

// ---------------- ShopVoice.cs ----------------
// Pool gate "at: <slot>[,...]" (Pool.Slots); public Func<string?>? Slot { get; set; } (null or "" while slots are off:
// at:-gated pools never play); public void Merge(ShopVoice other) (pools appended, problems appended);
// hook const SlotTurnHook = "slotturn".
```

**Unity side (D1's `CampaignState.Calendar.cs`, read by E1):**

```csharp
public DaytimeSchedule Daytime { get; }                            // Empty while off
public bool FirstLightToss(string? eventId, CareerMode mode);      // Daytime.FirstLightFor; when true it also TakeFirstLight() and Save()
public string? FirstLightMissedLine();                             // "First Light is a morning thing. Tomorrow." once a day, or null
public string? SlotBlocked(string eventId);                        // Calendar?.SlotBlocked
public IReadOnlyList<string> InNow();                              // Daytime.InNow
```

`LoadCalendar` order: calendar checked as today, then `daytime.txt` parsed and checked (problems logged; any problem keeps
`Daytime` empty, the calendar stays on), then `Schedule = schedule.WithOverlays(daytime, weekendEvents)`.

### 11.2 Stage D2 parts

| Part | Agent (model) | Owns |
|---|---|---|
| **A2** engine | general-purpose (Opus) | new `LastCall.cs`, `Overtime.cs` (+ `.meta`); edits in `GameCalendar.cs` (`DayTime` with Overtime, `OvertimeDay`, `LastCall` on `CalendarState` with their lines, the turn keeping yesterday's kind for the choice), `Profile.cs` (four `Ledger` sinks) |
| **B2** lines | general-purpose (Sonnet) | `campaign/shop-hours.txt` (Last call pools by kind and weekday, Overtime lines) |
| **C2** harness | general-purpose (Opus) | `Harn/DaytimeTest.cs` (steps 11-16), `Harn/Arbitrage.Daytime.cs` (D1-D8, D11's Overtime rows), `Harn/LedgerCheck.cs` (four sinks, the mix) |
| **D2** Unity: Overtime and Close up | Unity Architect (Opus) | `UI/CampaignState.Calendar.cs` (Last call chosen at `DayStarted`/load/start, `BuyOvertime`, Close up clauses), `UI/CampaignScreen.cs` (the Overtime button, prompts), `UI/CalendarChip.cs` (the 5th pip), `UI/DuelController.DaytimeCheck.cs` (rows 9-14) |
| **E2** Unity: Last call in the shop | Unity Architect (Opus) | `UI/ShopScreen.cs` (the Last call row in `TODAY AT GUS'S`, its confirm and opening), new `UI/DuelController.LastCallCheck.cs` (+ `.meta`) |

```csharp
// ---------------- LastCall.cs (new) ----------------
public sealed class LastCallOffer { public int Day; public string Kind = "", Payload = ""; public int Price; public bool Bought; }
public sealed class LastCallShop                       // what the day's choice and the purchase read
{
    public ShopShelves Shelves = null!; public PackSet? Pick; public TournamentShelf? Tournament; public CalendarProduct? Product;
    public PackCatalog Catalog = null!; public PrintingIndex Printings = null!; public ICardDataProvider Cards = null!;
    public Circuits Circuits = null!; public int ShopYear; public IReadOnlyList<Deck> SavedDecks = Array.Empty<Deck>();
}
public sealed class LastCallPurchase { public LastCallOffer Offer = null!; public List<List<(Pull pull, bool isNew, Added added)>> Packs = new(); public List<CardCopy> Copies = new(); public int Refund; }
public static class LastCall
{
    public const uint Salt = 0x4C415354u;
    public const string OneShort = "one-short", BoxEnd = "box-end", Bag = "bag", Binder = "binder", LastTp = "last-tp";
    /// <summary>Today's deal, chosen and written to State.LastCall (5.1); null and "-" when no kind has a candidate.</summary>
    public static LastCallOffer? Choose(GameCalendar calendar, Profile profile, LastCallShop shop, string? yesterdayKind);
    public static bool EnsureToday(GameCalendar calendar, Profile profile, Func<LastCallShop?> shop);
    public static LastCallOffer? Shown(GameCalendar? calendar);            // the offer while the slot is lastcall's and Day >= 1
    public static int Quote(LastCallOffer offer, Profile profile, LastCallShop shop);   // today's price by 5.1
    public static string? BuyBlocked(Profile profile, GameCalendar calendar, LastCallOffer offer, LastCallShop shop);
    public static LastCallPurchase? Buy(Profile profile, GameCalendar calendar, LastCallShop shop);  // spends, adds, marks; caller saves
    public static string Title(LastCallOffer offer, LastCallShop shop);   // "One short · <card>", "Box end · <set>", "Unmarked bag", ...
}

// ---------------- Overtime.cs (new) ----------------
public static class Overtime
{
    public static int Price(GameCalendar calendar, Profile profile, Circuits circuits);   // overtime: line of ReachedBand
    public static string? Blocked(GameCalendar calendar, Profile profile, Circuits circuits);   // null when buyable (5.2)
    public static bool Buy(GameCalendar calendar, Profile profile, Circuits circuits);   // Spend(Ledger.Overtime), OvertimeDay = Day; caller saves
}

// ---------------- GameCalendar.cs ----------------
// CalendarState: public int OvertimeDay = -1; public LastCallOffer? LastCall;   ("calendarot", "calendarlast")
// GameCalendar.DayTime => Schedule.DayTime + (State.OvertimeDay == State.Day ? 1 : 0)   (TimeLeft, CostOf, TurnIfDue, CostText follow)
// GameCalendar.OvertimeToday { get; }   public string? YesterdayLastCallKind { get; }   (set inside Turn before the clear)

// ---------------- Profile.cs ----------------
// Ledger: Overtime, LastCallCard, LastCallBinder, LastCallPacks (8.2)
```

**Unity side (D2's `CampaignState.Calendar.cs`, read by E2):** `LastCallShop? LastCallShop()`; `LastCallOffer?
LastCallShown()`; `LastCallPurchase? BuyLastCall()` (saves); `int OvertimePrice()`; `string? OvertimeBlocked()`; `bool
BuyOvertime()` (saves).

### 11.3 Stage D3 parts

| Part | Agent (model) | Owns |
|---|---|---|
| **A3** engine | general-purpose (Opus) | new `Swiss.cs`, `WeekendSchedule.cs`, `WeekendCup.cs` (+ `.meta`); edits in `Brackets.cs` (`OrderFor(4)` only), `CalendarEvents.cs` (`InProgress` kind `weekend` through a `WeekendSlot`), `LiveDuels.cs` (kind `weekend`, its settle, `ModeOf`), `Accomplishments.cs` (`CareerMode.Weekend` appended), `Profile.cs` (`Profile.Weekend`, Save/Load route, two ledger kinds), `Story.cs` (trigger doc `weekend`, `weekendwin`) |
| **B3** data and lines | general-purpose (Sonnet) | new `campaign/weekend.txt`; `campaign/accomplishments.txt` (Weekend Table, header modes); `campaign/story.txt` (`weekend`, `weekendwin`); `campaign/shop-hours.txt` (cup pools) |
| **C3** harness | general-purpose (Opus) | new `Harn/WeekendTest.cs`, `Harn/Arbitrage.Weekend.cs`; edits in `Harn/Program.cs` (`--weekend-test`), `Harn/Arbitrage.cs` (register, `--only Weekend`), `Harn/LedgerCheck.cs` (two kinds), `Harn/CampaignTest.cs` (`TriggerOk`, section), `Harn/CareerTest.cs` (the mode count) |
| **D3** Unity: cup state and duels | Unity Architect (Opus) | new `UI/CampaignState.Weekend.cs`, `UI/DuelController.Weekend.cs`, `UI/DuelController.WeekendCheck.cs` (+ `.meta`); edits in `UI/CampaignState.Calendar.cs` (`WeekendSlot` into `inProgress`, overlays, `OnDayStarted` -> settle, `ModeOpen("weekend")`, the note's cup lines), `UI/CampaignState.cs` (load, `SettleStale`, the live settle), `UI/DuelController.cs` (check registration) |
| **E3** Unity: the cup's screens | Unity Architect (Opus) | new `UI/WeekendScreen.cs` (+ `.meta`); edits in `UI/CampaignScreen.cs` (the Weekend Cup button in the status strip, Close up prompt clauses), the `DeckEditor` partial that saves and deletes decks (the locked deck's notice; E3 names the file: `UI/DeckEditor.*.cs` is split in many) |

```csharp
// ---------------- Swiss.cs (new; shared with the Season) ----------------
public sealed class SwissTable { public int Round, Table, A, B, Winner = -1; public bool Played; }   // seats; Played: your table ended in a counted duel
public sealed class SwissStanding { public int Seat, Wins, Losses, Rank; public double Omw, Oomw; }
public sealed class Swiss
{
    public const double OmwFloor = 1.0 / 3;
    public Swiss(int seats, int rounds, uint seed);              // seats even, 2^rounds <= seats
    public int Seats { get; }  public int Rounds { get; }  public uint Seed { get; }
    public IReadOnlyList<SwissTable> Tables { get; }
    public int CurrentRound { get; }                             // the first round with an undecided table, or Rounds
    public IReadOnlyList<SwissTable> Pair(int round);            // 6.4; idempotent (returns the saved tables when paired)
    public void Decide(SwissTable table, int winnerSeat, bool played);
    public IReadOnlyList<int> CoinRound(int round, Func<int, int, double> oddsAWins);   // decides the CPU tables; returns them
    public IReadOnlyList<SwissStanding> Standings();
    public IReadOnlyList<int> Cut(int size);
    public bool Met(int a, int b);
    public void Write(StringBuilder sb, string key);             // "<key> <round> <table> <a> <b> <winner> <played>"
    public bool ReadLine(string[] parts);
}

// ---------------- WeekendSchedule.cs (new) ----------------
public sealed class WeekendDivision { public string Id = "", Name = ""; public IReadOnlyList<string> Sources = Array.Empty<string>(); public int Era, Entry; public int[] Pay = Array.Empty<int>(), Packs = Array.Empty<int>(); }
public sealed class WeekendBlock
{
    public string Id = "", Name = "", Opens = "", When = "weekend", Field = "room", Register = "any";
    public int Seats = 8, Rounds = 3, RoundsCost = 3, RoundsDay = 5, CutSize = 4, SemisBestOf = 1, FinalBestOf = 3, CutCost = 2, CutDay = 6;
    public bool RoundsWholeDay, CutWholeDay;
    public int FirstTitleTokens, SweepPack;
    public IReadOnlyList<WeekendDivision> Divisions = Array.Empty<WeekendDivision>();
    public string RoundsEventId => "weekend:" + Id + ".rounds";
    public string CutEventId => "weekend:" + Id + ".cut";
}
public sealed class WeekendSchedule
{
    public const string FileName = "weekend.txt";
    public static readonly WeekendSchedule Empty;
    public IReadOnlyList<WeekendBlock> Blocks { get; }           // only blocks without problems
    public IReadOnlyList<string> Problems { get; }  public IReadOnlyList<string> Notes { get; }
    public static WeekendSchedule Parse(string text);
    public static WeekendSchedule Load(string campaignDir);
    public IReadOnlyList<string> Check(Circuits circuits, Library? library, TournamentShelf? tournament);
    public IReadOnlyList<CalendarEvent> CalendarEvents();        // two per block (6.10)
}

// ---------------- WeekendCup.cs (new) ----------------
public interface IWeekendEvent
{
    WeekendBlock Block { get; }
    bool ClaimsWeek(Profile profile, int week);
    bool InProgress(Profile profile, GameCalendar? calendar, string eventId);
    /// <summary>At every turn (inside DayStarted, before the caller saves): settles phases whose day has passed.</summary>
    WeekendNews? OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Matchups? matchups);
}
public sealed class WeekendSlot
{
    public WeekendSlot(IReadOnlyList<IWeekendEvent> events);     // priority order: a Season first (later), the cup last
    public IWeekendEvent? For(Profile profile, int week);
    public bool InProgress(Profile profile, GameCalendar? calendar, string eventId);
}
public sealed class WeekendNews { public string Summary = ""; public int Dp, PacksOwed, Tokens; public List<string> Events = new(); }   // for the campaign note
public sealed class WeekendResult { public DuelReward Reward = new(); public bool Replay, Out, NextGame, MadeCut, Title; public int Placement = -1, Game; public WeekendNews? Paid; public List<string> Events = new(); }
public sealed class WeekendEntry
{
    public string Block = "", Division = "", Deck = "", PrizeSet = "";
    public int Week, Day; public uint Seed;
    public BracketEntrant[] Seats = Array.Empty<BracketEntrant>();
    public Swiss Rounds = null!; public Bracket? Cut;
    public int PaidDp, PaidPacks, LiveMatch = -1, Attempt;
}
public sealed class WeekendState                                 // Profile.Weekend; saved (section 9)
{
    public const string Prefix = "weekend";
    public WeekendEntry? Entry;
    public List<(int week, string division, int placement, string champion)> Board = new();
    public List<(uint seed, string set)> Owed = new();
    public bool IsDefault { get; }
    public void Write(StringBuilder sb);
    public bool ReadLine(string key, string[] parts, string rest);
}
public sealed class WeekendCup : IWeekendEvent
{
    public const uint Salt = 0x5745454Bu;
    public const string OpenSeen = "weekend:open", StoryEvent = "weekend", TitleEvent = "weekendwin";
    public static string TokenSeen(string division) => "weekend:token:" + division;
    public WeekendCup(WeekendBlock block, Circuits circuits, Library? library, IReadOnlyDictionary<string, double> ratings);
    public WeekendBlock Block { get; }
    public bool IsOpen(Profile profile);                                     // 6.2
    public IReadOnlyList<WeekendDivision> OpenDivisions(Profile profile);    // 6.2
    public List<BracketEntrant> Room(Profile profile, WeekendDivision division, int week);   // 6.3 (the preview = the entry's)
    public string? EnterBlocked(Profile profile, GameCalendar? calendar, WeekendDivision division, string deck);
    public WeekendEntry? Enter(Profile profile, GameCalendar calendar, WeekendDivision division, string deck, TournamentShelf tournament);
    public (int match, BracketEntrant opponent, bool cut)? YourNext(Profile profile, GameCalendar? calendar);
    public uint StartYours(Profile profile);                                  // the duel seed; sets LiveMatch; 0 when none
    /// <summary>Your duel at your current table (winner 0 you, 1 them, 2 draw), its end, then the CPU tables and pay as 6.4-6.6.
    /// Null when no match of yours. The caller counts the calendar (event id from EventFor) and saves.</summary>
    public WeekendResult? RecordYours(Profile profile, Library library, int winner, DuelEnd end, Matchups? matchups);
    public string? EventFor(Profile profile);                                // RoundsEventId or CutEventId of your current match
    public bool DeckLocked(Profile profile, string deck);
    public List<List<(Pull pull, bool isNew, Added added)>> Collect(Profile profile, TournamentShelf tournament);   // opens owed packs
    public WeekendNews? SettleStale(Profile profile, GameCalendar? calendar, Matchups? matchups);   // at load (6.7)
    // IWeekendEvent members as above
}

// ---------------- other edits ----------------
// Brackets.OrderFor(int size) => size == 16 ? Order16 : size == 4 ? Order4 : Order;   public static readonly int[] Order4 = { 1, 4, 2, 3 };
// CalendarEvents.InProgress(Profile, Circuits, Library?, string target, WeekendSlot? weekends = null, GameCalendar? calendar = null): kind "weekend" -> weekends?.InProgress
// LiveDuels: public const string Weekend = "weekend"; Settle(..., WeekendCup? weekend = null); ModeOf("weekend") = CareerMode.Weekend
// Accomplishments: enum CareerMode { ..., Road, Weekend }  (appended last)
// Profile: public WeekendState Weekend = new WeekendState();  Ledger.WeekendEntry, Ledger.Weekend
```

**Unity side (D3's `CampaignState.Weekend.cs`, read by E3):** `WeekendCup? Cup { get; }` (null while the calendar or
`weekend.txt` is off); `bool CupShownToday()` (Saturday or Sunday with the cup open, or an entry of yours unfinished, or
owed packs); `string? CupEnterBlocked(WeekendDivision d, string deck)`; `WeekendEntry? EnterCup(WeekendDivision d, string
deck)` (saves); `IReadOnlyList<SwissStanding> CupStandings()`; `List<...> CollectCupPacks()` (saves); `string? CupNews`
(the latest settle's summary for the campaign note). D3's `DuelController.Weekend.cs` owns the versus screen, the toss
(no First Light), the live duel, the result branch: `wasUnwon` not needed; `Cup.EventFor` read **before** `RecordYours`;
then `CampaignState.AfterDuel(..., career: context with Mode Weekend and BigEvent on a title, dayEvent: thatEventId)`.

## 12. Tests (each fails without its part)

### 12.1 `--daytime-test [--break <step>,...] [--slot <id>]` (C1, C2; also a section of `--campaign-test`)

| Step (`--break`) | Stage | Part | Asserts |
|---|---|---|---|
| 1 `data` | D1 | B1 | `daytime.txt` and `shop-hours.txt` parse with 0 problems and 0 notes; `Check` 0; 4 slots at 0-3; 9 `hours:` lines with roster ids; the `slot-event` for `midnight-open` at `late`, 1; the rules; 5 Last call kinds at 7.1's numbers; 7 Overtime prices |
| 2 `grammar` | D1 | A1 | fixtures, one problem each: slots not from 0, not rising, last past `day-time - 1`; a `look:` alpha 0.5; an unknown slot in `hours:`/`at:`/`rule:`; a `slot-event:` on `library-cup`, `every-era`, an unknown event; `lastcall: one-short | 30 | 26`; `last-tp` on `fri`; `binder-min 10` with `binder-max 9`; an unknown key gives a note, not a problem |
| 3 `slots` | D1 | A1 | `Slot` at Spent 0-6; off on `FirstDay` and with `Daytime` empty; `SlotLabel` "Late · running long" while holding past 4 |
| 4 `overlay` | D1 | A1 | a broken `daytime.txt` leaves the calendar running and `--calendar-test`'s schedule untouched; `WithOverlays` sets the Open's cost 1 and slots `late`, `BaseCost` 3; the old `calendar.txt` parser fed `daytime.txt`'s keys reports problems (proof the file must stay separate) |
| 5 `gate` | D1 | A1 | `SlotBlocked("bracket:midnight")` "Late only · in 2 time" at Spent 1, "after this duel" at 2, null at 3 and 5; null for every other event; null while slots are off |
| 6 `open` | D1 | A1 | an Open entered at Late spends 1 at its first counted duel; a knock-out at Spent 4 turns the day; resumed the next Morning it spends 1 and is not gated; an old-save fixture with an Open running loads and resumes in the Morning |
| 7 `firstlight` | D1 | A1 | `FirstLightOpen` only at Morning, `Day >= 1`, unused; `TakeFirstLight` once; a conceded and a `Left` duel after taking it don't give it back; survives reload; `FirstLightFor` false for alley, bracket, event duels and the Road, true for a circuit single, a guest, a ladder seat, a won-match rematch |
| 8 `hours` | D1 | A1 | `InNow` per slot and weekday (Moth only Friday Evening/Late); an `at:` pool plays only in its slot; never while slots are off; a pool whose speaker is out reported |
| 9 `save` | D1 | A1 | `calendarfl` round-trips; a default state writes nothing; an older-build fixture (the line removed) loads with First Light unused |
| 10 `wiring` | D1 | C1 (source scan) | `TakeFirstLight(` only in `UI/CampaignState.Calendar.cs`; `SlotBlocked(` only in `UI/CampaignState.Calendar.cs`, `UI/BracketScreen.cs`, `UI/DuelController.Brackets.cs`; no `SlotBlocked`/`Slot` read in `Camp/Brackets.cs`, `Camp/GradeEconomy.cs`, `Camp/MothsVan.cs`, `SellPrice`; every circuit/guest/ladder toss call passes `FirstLightToss`; a probe file shows each form caught |
| 11 `lastcall` | D2 | A2 | `Choose` the same on 50 reloads and after shop visits; never yesterday's kind; never today's Pick set; `last-tp` only on Saturdays with the product; One short only for a card a saved deck is short of and `InEra`; none when no candidate |
| 12 `prices` | D2 | A2 | 5.1's formulas and floors on the economy's worked examples (3.2): 40, 175, 640, 1,840; 360 / 1,440 / 5,040; 385 / 510 / 765 / 1,150; 385 and 1,225; 250 and 900 |
| 13 `buy` | D2 | A2 | one buy a day; a stale quote refused; shares sum to the price; refund cap price / 2; the ledger kinds; not shown before Late |
| 14 `overtime` | D2 | A2 | price per band, post-game the Gauntlet's; refused while holding, before Late, on the first day, twice; `DayTime` 5 after; the day turns at Spent 5; Close up after it refunds nothing |
| 15 `closeup` | D2 | A2 | the prompt's clauses, in order after Stage 2's |
| 16 `save2` | D2 | A2 | `calendarot`, `calendarlast` round-trip; today's only |

### 12.2 `--weekend-test [--break <step>,...] [--tournament]` (C3; also a section of `--campaign-test`)

| Step | Asserts |
|---|---|
| 1 `data` | `weekend.txt` parses, 0 problems, 0 notes; `Check` 0; 8 divisions at 7.3's numbers; every pay below its entry |
| 2 `grammar` | fixtures: a pay equal to the entry; seats 10; a reserved value (`drop: yes`); a missing `opens:` circuit; a list of the wrong length; an unknown key is a note |
| 3 `swiss` | 10,000 seeded random 8/3 and 16/4 tournaments: never a rematch; always paired; 8/3 always ends 1 / 3 / 3 / 1 by record; the same seed gives the same tables |
| 4 `standings` | tiebreak order on hand-built fixtures (OMW floor, OOMW, head-to-head, coin) |
| 5 `cut` | `OrderFor(4)` seeds 1v4, 2v3; the final best of three; your semi decided coins the other |
| 6 `rooms` | a fresh save after the Rookie Cup: Beginner room only, 7 distinct pairs, "new face" seats when short; a champion-lap fixture (New Game+, `MatchWins` empty): every band room open; never one pair twice; the preview equals the entry |
| 7 `open` | the cup closed before the Rookie Cup, open after; `weekend:open` keeps it open after New Game+; the Library room only with `LibraryOpen` |
| 8 `enter` | fee spent under `weekend.entry`; refused: not Saturday, a second entry this week, too little DP, a road duel live, a loaner deck; a bracket running does not block, and the cup does not block a bracket |
| 9 `calendar` | the merged events (cost 3 Saturday, 2 Sunday); entry holds Saturday before any duel; the rounds' 3 duels spend 3 once; Sunday holds while you're in; `StartBlocked` on other days; Close up prompts as 6.7 |
| 10 `settle` | Close up before each round: forfeits, no pack, the right pay; Sunday skipped: 3rd-4th kept, board written; a load with the calendar restarted settles; nothing settles twice |
| 11 `pay` | every division x every path: DP and packs as 6.6, totals = the lists, the token once per division |
| 12 `packs` | owed packs open at price 0 from the stamped set (`--tournament` with the card data); copies sell for 0 |
| 13 `live` | a quit mid-round settles as a lost, unplayed round; spends no time |
| 14 `save` | every 9 line round-trips; default writes nothing; an older-build fixture drops them and loads |
| 15 `seam` | a fixture second `IWeekendEvent` that claims week 3 hides the cup that week only |
| 16 `stage2` | `mode:weekend` valid; Weekend Table met by a cup win on Saturday; `BigEvent` on a title |
| 17 `wiring` | source scan: `WeekendCup.RecordYours(` only in `UI/DuelController.Weekend.cs` and `Camp/LiveDuels.cs`; the cup branch passes a context and `dayEvent`; `Profile.Bracket` never read in `WeekendCup.cs` |

**`--arbitrage --only Daytime` / `--only Weekend`:** 8.3. **`LedgerCheck`:** the six kinds placed.

### 12.3 App checks (absolute scratch folders, empty absolute `-mods`, `-mute`, fast; rows fail when broken)

**`-daytimecheck <folder>` (D1, D2):**
1. A day-1 save: chip shows `Morning`, 4 pips in the Morning pip colour; tooltip lists the four parts. Screenshot.
2. Results through `AfterDuel` with contexts: Afternoon, Evening, Late; the map's wash changes on each campaign-screen show
   (screenshots, the crossfade sampled mid-way); Gus's intro line once, a `slotturn` line once per slot.
3. The shop header `GUS'S CARDS · <DAY> · LATE`; an `at: late` line plays only in Late.
4. A Tag Night started in the Evening on a Friday holding past 4: `Late · running long`.
5. First day: slots hidden, Morning; no First Light offered.
6. Layout at 1280x720, 1600x900, 1920x1080, 2560x1440: chip with the slot line and 5 pips (`DebugLongWallet`), nothing
   below `UiTheme.Floor`.
7. Old-save fixture: opens in its slot; the original unchanged byte for byte.
8. `daytime.txt` broken in a temp `-mods` copy: the calendar chip still shows, no slot line.
9. (D2) Late, nothing holding: the Overtime button with its price; buy: 5 pips, `Late · overtime`, DP down by the price.
10. (D2) Overtime hidden while Tag Night holds; hidden before Late; refused on day 0.
11. (D2) Close up after Overtime and with an unbought Last call: both clauses after Stage 2's.
12. (D2) Reload after buying: one `calendarot`, no second buy.
13. (D2) A Late reached by an event that ends at Spent 4: the day turns; no Overtime offered.
14. (D2) Layout of the strip with Overtime at the four sizes.

**`-firstlightcheck <folder>` (E1):** a Morning circuit match's toss screen says "First Light: your call", both buttons
work, `calendarfl` written at the screen; a concession then a second match: a normal coin; Afternoon: the subtitle line
once; an alley table in the Morning: normal coin; the Midnight Open's chalkboard row greyed `Late only · in 3 time` in the
Morning, Enter refused; at Late, Enter works and the cost line reads "Takes 1: ..."; a running Open resumes in the
Morning.

**`-lastcallcheck <folder>` (E2):** Late: the Last call row first in `TODAY AT GUS'S` with Gus's line and the price;
before Late: the footer teaser; each kind bought on a fixture day (forced through a debug hook): DP and copies as 5.1;
Saturday: Last Tournament Pack beside the counter's 5; reload: bought stays bought; layout at four sizes.

**`-weekendcheck <folder>` (D3, E3):** the cup's first Saturday: the `weekend` scene; the entry screen with open rooms,
fees and the room preview; enter: DP down; three rounds through results with contexts (win, loss, win): standings, "into
the top four", +pay and "2 Tournament Packs at the counter"; Sunday: semi won, final 1-2: 2nd, +difference; Collect
opens the packs (flat-colour fixture cards); a Close up on Saturday with rounds unplayed (warning, then forfeits on the
next campaign screen's note); quit mid-round and relaunch: settled; the board; Weekend Table offered and met on a
Saturday; the Midnight Open entered on Saturday Late while in the cup; layout at the four sizes with screenshots.

Existing checks rerun after each stage: `-calendarcheck`, `-pickcheck`, `-campaigncheck`, `-championscheck`, `-tagcheck`,
`-layoutcheck`, `-rewardscheck`, `-roadcheck`, `-alleycheck`, `-laddercheck`, `-finalcheck`, `-careercheck`,
`-scorebookcheck`, `-shopcheck`. Harness: `--calendar-test`, `--career-test`, `--campaign-test`, `--champions-test`,
`--road-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage`.

### 12.4 How to verify (each stage)

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/daytime
dotnet build/bin/daytime/Ygo.Harness.dll --daytime-test
dotnet build/bin/daytime/Ygo.Harness.dll --daytime-test --break gate      # must FAIL on step 5's line (each name in turn)
dotnet build/bin/daytime/Ygo.Harness.dll --weekend-test --tournament      # D3
dotnet build/bin/daytime/Ygo.Harness.dll --arbitrage --only Daytime
dotnet build/bin/daytime/Ygo.Harness.dll --arbitrage --only Weekend       # D3
dotnet build/bin/daytime/Ygo.Harness.dll --arbitrage
dotnet build/bin/daytime/Ygo.Harness.dll --calendar-test
dotnet build/bin/daytime/Ygo.Harness.dll --campaign-test
dotnet build/bin/daytime/Ygo.Harness.dll --career-test
dotnet build/bin/daytime/Ygo.Harness.dll --texts-check
```

App: a fresh build into `build/qa-daytime`; the checks of 12.3; a load of a copy of the owner's save (expected: its slot
from `Spent`, no DP change; the original compared byte for byte).

## 13. Screens

Reference pixels on the 1920x1080 canvas, `UiTheme` roles, nothing below `UiTheme.Floor` (14). Fixed boxes shrink to fit
or cut with "…"; nothing wraps in a row.

### 13.1 The day (D1, D2)

- **The chip** (status row, 1486, 1020, 260x46, as built): `FRI` (Label, bold, `T.Gold`), the day's name (Small, y 4-24,
  cut at 120), the slot (Caption, `T.TextMuted`, y 24-42): `Evening`, `Late · running long`, `Late · overtime`. Pips
  right-aligned: `x = 260 - 10 - n x 14`, n = `DayTime` (5 with Overtime); lit = time left, the next pip to go in the
  slot's `pip` colour. Tooltip adds: "Evening · 2 of 4 time left today" / "Late: Gus's last call is on" (D2) / "In now:
  Kit, Mika".
- **Overtime** (D2): a button `Overtime · 1,500 DP` (220x46, Label, shrinks to Small) between the chip and Close up, only
  while buyable; the strip moves the chip left by 234 then. Confirm (inside the note, as Close up's): "One more time
  today for 1,500 DP? It buys time, not prizes." Second click: buys.
- **The map:** 4.5. **The shop header:** `GUS'S CARDS · FRIDAY · LATE`.
- **The toss screen** (E1): First Light title `FIRST LIGHT`, subtitle "Your first duel of the morning: you call it.";
  the coin is hidden; the two buttons as when you win the toss. Missed: the normal screen, subtitle line 2: "First Light
  is a morning thing. Tomorrow."
- **The Midnight Open:** the chalkboard row's button replaced by `Late only · in 2 time` (Small, right, 220, `T.TextDim`);
  hover: "Baz opens the Midnight Open at Late. Each counted duel moves the day on." The entry dialog: the same line above
  Enter, Enter disabled.

### 13.2 Last call (D2, E2)

- The first row of `TODAY AT GUS'S` in Late: a `LAST CALL` chip (84x22, `T.Warn`), the title ("One short · Dark Magician",
  "Box end · <set> · 3 packs", "Unmarked bag · 3 packs", "Binder page · 6 cards from 2005", "Last Tournament Pack · <set>"),
  the price with the shop's own price struck when lower ("640 DP" over "850"), Gus's line (Small, dim, cut at 560).
  Button: `Buy · 640 DP`. Bought: `Bought` (disabled) for the rest of the day.
- Before Late: the section's footer "Gus does a last call before closing." (Small, dim).
- One short's tooltip: "Your deck <name> needs 3; you have 2." Bag's: "Sealed. You'll see the sets when you open them."

### 13.3 The Weekend Cup (D3, E3; the UI Designer's brief)

- **Entry point:** a `Weekend Cup` button (180x46, Label) in the status strip left of the chip, shown when
  `CupShownToday()`; on Friday its tooltip only: "Tomorrow: the Weekend Cup at Gus's."
- **WeekendScreen** (full panel, the bracket screen's frame): header `WEEKEND CUP · SATURDAY` / `· SUNDAY`; three tabs:
  - **Enter** (Saturday, no entry this week): room list (name, fee, the room's era set, "pays 4 packs to the winner"),
    the preview of the 7 seats (name · deck, "new face" tag), your deck picker (own legal decks), cost line ("Takes 3 of
    today's 4"), `Enter · 300 DP`. Blocked text from `CupEnterBlocked`.
  - **Rounds** (Saturday and after): the table of 8 by rank (rank, name, deck, record, OMW%), your row in gold; the rounds'
    tables; "Round 2 of 3 · your table: Tink (Spellcasters)"; `Duel!` (opens the versus). Sunday: the top four's tree
    (two semis, the final with games).
  - **Board**: the last 12 weeks you entered.
  - **Collect** button when packs are owed: "Collect 2 Tournament Packs".
- **Notes on the campaign screen** (the existing note box): "Weekend Cup: 2-1. Into Sunday's top four. +100 DP. 2
  Tournament Packs at the counter." / "Weekend Cup: your unplayed rounds were lost. 1-2: 5th-7th, +50 DP." / "Weekend Cup:
  you didn't play Sunday. You keep 3rd-4th."
- **Wrong-time texts:** not Saturday: `Saturdays · in 3 days`; entered: `One entry a week`; not open: "Gus's Weekend Cup
  opens after you clear the Rookie Cup."

## 14. Lines (original, all-ages; drafted by part B of each stage on Sonnet; the owner reviews)

| What | How many | Who | Stage |
|---|---|---|---|
| Intro line (4.6) | 1 | Old Gus | D1 |
| `slotturn` pools, one per slot | 3 a slot, 12 | Old Gus (brisk Morning, chatty Afternoon, busy Evening, tired Late) | D1 |
| Presence lines with `at:` | 2-3 each, about 22 | Hollis, Inka, Wren, Ines, Kit, Mika, Moth (Friday), Rue | D1 |
| `footer` pools with `at:` | 2 a slot, 8 | Old Gus, Kit | D1 |
| Chip, tooltip, toss, gate texts | about 12 | none | D1 |
| Last call pools by kind (`lastcall:<kind>` hooks, `day:` gates allowed) | 3 a kind, 15 | Old Gus | D2 |
| Overtime confirm and tooltip texts | about 5 | none | D2 |
| Scenes `weekend` (3-5) and `weekendwin` (2-3) | 2 scenes | Old Gus (Kit allowed) | D3 |
| Cup pools (`hook: weekend:enter`, `weekend:cut`, `weekend:board`) | 3 each, 9 | Old Gus, Mika (post-Library) | D3 |
| Cup screen strings and notes | about 25 | none | D3 |

Samples (voice only): Old Gus, Late: "Last tables. I'm counting the till, so don't make me count it twice." Kit, Evening:
"Off work, on the mat. Who's partnering?" Old Gus, `weekend`: "You've won one of mine. Come Saturday, there's one every
week."

## 15. Traps

1. **Never add keys to `calendar.txt` or `shop.txt`.** Older parsers turn the calendar off or read a key as a speaker
   (section 2.1). New data goes in `daytime.txt`, `shop-hours.txt`, `weekend.txt`.
2. **A `daytime.txt` or `weekend.txt` problem must never turn the calendar off.** Check them after the calendar and keep
   their results separate.
3. **The slot is read from `Spent` at the moment something starts,** never stored per duel in this build.
4. **The Late gate is for new entries only,** and lives in `UI/BracketScreen.cs` and `CampaignState`, never in
   `Brackets.Enter*` (calendar trap 13.13). An Open under way is never gated.
5. **First Light is taken at the toss screen,** not at the result. `_autoToss` checks never take it.
6. **`DayTime` changes with Overtime:** every reader of `Schedule.DayTime` inside `GameCalendar` must use `DayTime`.
   `CostOf`'s whole-day cost uses it too.
7. **Overtime only when `!Holding`.** Test with Tag Night and with a weekend phase holding from entry.
8. **Last call's price is quoted from today's state and checked at buy;** a stale quote is refused (as `GusPick.Buy`).
   `Paid` = share of the price paid. Never write `PackSet.Price`.
9. **Last call never touches tournament or import shelves for packs** (except `last-tp`, the counter's set). One short
   uses `InEra`.
10. **The cup is not `Profile.Bracket`.** Never set it; never read it in `WeekendCup.cs`.
11. **Settle inside `DayStarted`, before the caller saves,** and again at load (`SettleStale`). Never open packs there:
    owe them.
12. **Secrets, later:** `at:<slot>` conditions must read a start slot stamped on the live duel when Duel! is pressed (the
    `LiveDuel` record), never the slot at the result; "Wren and Ines were in" must read `hours:`; First Light is
    `TossKind.FirstLight`, not a won toss.
13. **`CareerMode.Weekend` goes last in the enum;** check every `switch` over `CareerMode` (grep) and `CareerTest`'s mode
    count.
14. **Read the cup's event id before `RecordYours`:** after it your match moved on (as calendar trap 13.4).
15. **`OrderFor(4)`:** without it a four-seat bracket is seeded as eight (`Camp/Brackets.cs:311`).
16. **`LedgerCheck` reflects every `Ledger` constant:** add the constants and their mix entries the same day.
17. **An older build drops every new line on save** (section 9). Accepted.
18. One Unity at a time; app checks muted, fast, one at a time, fresh absolute `-mods`; never write under the game's own
    save folders; the owner's save read or copied only. LF only; no `bin/`/`obj/` under `src/`; harness builds in
    `build/bin/<name>`; no card pictures (tests make flat-colour files).

## 16. Deliberately not built

- **A ticking clock, a "wait" or "take a break" action** (concept E; calendar decision 9).
- **Hours that gate duels, guests, partners or the van.**
- **A start slot stamped on results, and `at:` Scorebook conditions:** for the secrets spec (trap 15.12).
- **Slot icons drawn as art:** the current pip takes a colour; a later art pass may add icons and a lit-window layer.
- **More slot-only events:** the format holds them (one line each).
- **Per-division Scorebook titles** for the cup (concept B.4): a later Scorebook pass; the first-title token is built.
- **A weekly Gauntlet or Library division before the post-game:** divisions open as bands are cleared.
- **The Regional Season, drops, byes, Season Points, the Wild Card:** only the seam (6.10).
- **The Champion's Circuit decks as a room source:** one data word later (`division:` sources), after its decks are
  confirmed rated.
- **Cosmetics at Last call; Morning bonuses; cup streaks.**

## 17. Estimate (agent-hours, guesses)

| Stage | Parts | Hours |
|---|---|---|
| D1 | A1 6-8, B1 2-3 (+ the owner's read of about 45 lines), C1 5-6, D1 6-8, E1 5-6; review / fix / evidence 2 / 2 / 3; docs 1 | about 32-40 |
| D2 | A2 6-8, B2 1-2, C2 5-6, D2 3-4, E2 4-5; review / fix / evidence 2 / 2 / 2-3; docs 1 | about 26-33 |
| D3 | UI Designer 2; A3 12-15, B3 2-3, C3 8-10, D3 8-10, E3 8-10; review / fix / evidence 3 / 3 / 4; docs 1-2 | about 51-62 |

## 18. Owner decisions

Recommendation first, one alternative each. Building can start on these defaults. **[feel]** marks the ones that change
what the player feels; the short form for the owner is decisions 1, 2, 3, 4, 9.

**Decided (owner, 2026-12-02): decisions 1, 2, 3 and 4, each as recommended** (recorded in section 0, items 7-10).
Decision 9 waits until the Season is built. The rest stand as defaults until the owner says otherwise.

1. **[feel] The room is drawn from decks you've beaten there, in a division you choose** (concept 8) / a fixed authored
   field per band.
2. **[feel] The cup opens after the Rookie Cup** (concept 10) / after the Library opens (post-game only).
3. **[feel] First Light covers every single duel but the alley's tables and the Road** (circuit, guests, Ladder,
   rematches) / circuit matches only.
4. **[feel] Last call sells five kinds, "One short" included, priced as 5.1** (economy 2, 3; concept 6) / packs only, at
   the Pick's 15%.
5. **A slot is time spent** (Morning 0, Afternoon 1, Evening 2, Late 3 and on; changes only at a result) (concept 1) / a
   ticking clock. Recorded default; decisions 1-2 of section 0 rest on it.
6. **Late can be skipped by an event that spends past it and ends:** nothing is owed (4.1) / an event's spend stops at
   Late's first unit so Late always shows once.
7. **A Saturday prize pack for 5th-8th needs all three rounds played** (economy 6) / pay by record however it was reached.
8. **"Cleared" and "beaten" read ever, in any lap** (check Q4; 6.2) / this lap only (a champion starts each lap in the
   Beginner room).
9. **[feel] The Season, when built, takes the weekend slot only on weeks you register, and its progress counts weekends
   entered** (concept 12) / the Season stays outside the calendar and runs any day (the seam's `when: any`). Decide when
   the Season is built.
10. **Cup duels pay no per-duel DP (the brackets' rule)** (economy 7) / the Library's rematch 150 a win, with every entry
    raised so the title still pays less.
11. **The cup counts for Weekend Table and Big Week** (economy 8) / neither.
12. **A First Light call is not "won the toss" for the secret "After You"** (check Q7) / it counts.
13. **Prize packs wait at the counter until you press Collect** (6.6) / they open on the results screen of the duel that
    earned them (settled forfeits still owe them).
14. **Gus's board lists only weeks you entered** (check finding 16) / every week with the CPU winner.
15. **A weekend phase holds the day from entry** (6.7) / from its first counted duel, as other events (then singles after
    entering could end Saturday and forfeit the rounds).
16. **One short is priced by the card's era band** (economy 2) / by your band.
17. **No "wait" action** (concept 9) / a "take a break" that spends 1 time with no duel and pays nothing.

**Build-time defaults (D1, 2026-12-02; chosen while building, the code won over this page; the owner may change any):**

18. **The Open can be re-entered at Late without Overtime while another event holds the day** (Tag Night on a Friday, a
    Library cup): the held day does not turn (calendar decision 25), the Open is "already under way today", so the day's
    later entries spend no time. Every entry still pays its fee, so it stays a sink paid by playing. Left open / charge
    each new entry and refuse a second one a day.
19. **Gus's slot lines show in the campaign screen's day note box.** The campaign screen has no shop-voice strip (4.5
    said "the shop-voice strip"). No line on a day-turn open (the day turn has its own).
20. **On the first day the chip shows no slot line and the map is plain** (4.1 said "the chip says Morning").
21. **The gate lives in `BracketScreen.NewEntryGate`; the chalkboard row is drawn in `UI/CampaignScreen.Alley.cs`,**
    not `BracketScreen.cs` (4.4, 11.1). The row keeps its colours; only the button becomes the dim line (12.3 said
    "greyed").
22. **The cost line reads "Takes 1 of today's 4" / "Takes 1 of the 1 left today"** (`CostText`'s wording; 12.3 said
    "Takes 1: ..."). The toss title is `FIRST LIGHT` with 13.1's subtitle (4.3's "First Light: your call." is not used).
23. **`-mods` cannot override campaign data** (true for `calendar.txt` and `shop.txt` too), so `-daytimecheck` row 8
    breaks `daytime.txt` in memory through the real load path.
24. **`hours:` ids are checked against the whole `personalities/` folder,** not the duel roster (Inka and Moth have no
    built-in deck and are not in it).
25. **The Open's event id is `bracket:midnight` in code;** `slot-event:` lines name `calendar.txt`'s id
    (`midnight-open`); `SlotBlocked` takes either.
26. **Unknown `rule:` names and Last call kinds are notes,** like unknown keys. `SlotsOn` also needs `daytime.txt` free
    of problems. An unreadable file is one problem, never a throw. `last-tp` must say `sat`.
27. **"First Light is a morning thing" is remembered in memory only:** after a relaunch it can show once more that day.
    The board's Rematch button gets First Light like the versus screen does.
28. **Not built in D1:** "Hollis's Library advice line shows unprompted" (4.2); the `slot:` line's fourth field (its
    `<line>`) is parsed and length-checked but shown nowhere; `TossKind` is reported but nothing reads it yet.

**Build-time defaults (D2, 2026-12-02; chosen while building, the code won over this page; the owner may change any):**

29. **[feel] One short carries its era's whole service fee for one copy** (5.1's formula, as decided in section 0 item
    10). Measured: a Beginner-era Common is 40 DP, a Novice-era Common 145, an Advanced-era Common 555, a Master-era
    Common 1,680, a Master-era Secret 1,950. Left as decided / cap the fee share for Commons and Rares, or price One
    short by the copy's value plus a flat finder's fee.
30. **[feel] The Last Tournament Pack shows on about half of Saturdays,** not every Saturday: its weight is 100 against
    the other four kinds' 100 together, and never the day after itself (7.1's data; the economy's "50"). Left as the
    data says / weight it so every Saturday with the counter open has it.
31. **A bought deal is also marked in the day's purchases** (`calendarbought <day> 1 lastcall`), which older builds keep:
    if `calendarlast` is lost, the same deal comes back bought. Removing both lines by hand re-offers the deal at full
    price (still a sink; accepted).
32. **Yesterday's kind is saved** (`calendarlastwas <day> <kind>`, today's only), so a choice made at load still avoids
    it (5.1 said "read from the state before the turn clears it").
33. **A deal whose price no longer matches its saved price is "Gone for today":** refused for the rest of the day, the
    saved price shown on the disabled button. The saved price is never re-quoted. No shipped path moves a quote mid-day.
34. **The binder's price never rounds under its floor:** `max(Round5(values x (100-off)%), the next multiple of 5 at or
    above values x 80%)`. Shipped prices unchanged.
35. **The day's choice re-picks** another kind when the picked one can't be priced, instead of no deal that day.
36. **Box end may draw rarity sets** (5.1's "real sets in OnSale"); the bag never does. Both use `lastcall-packs`.
    The bag's sets come from the Pick's `back` candidates, grouped by booster-price bracket, at least 2 sets a bracket.
37. **One short leaves out loaner decks,** counts owned copies against `min(3, copies in that deck)`, and a card with no
    known first year pays the last band's fee. A Binder page draws distinct cards of one shop year at a rarity each was
    printed at there; values are Raw Near Mint (`Pricing.Basis`).
38. **A 4th identical Raw copy from One short or a Binder page sells on arrival** under `refund.pack`, at most half the
    price, as a pack's does. No new ledger kind.
39. **Overtime's reasons when it can't be bought are the engine's** (`Overtime.Blocked`): the button is hidden; "Overtime
    waits until <event> lets go" and "Overtime is <price> DP" show in the chip's tooltip. The confirm adds "Click Sure?
    to buy." The button sits at x 1526 (14 from Close up), the chip moves to 1252 while it shows.
40. **Close up's D2 clauses live in `CampaignState.CloseUpForfeit()`** after Stage 2's (`Stage2Forfeit()`).
41. **Signatures beyond 11.2:** `LastCallShop.Daytime`; `Choose(..., forceKind)` (checks only); `Buy(..., shownPrice)`;
    `Quote(..., calendar)`; `LastCallPurchase.Sets`; `LastCall.Thing`, `MarkedToday`, `Hook`, `SinkOf`, `EraBand`,
    `CloseUpLine`; `Overtime.CloseUpLine`, `Hook`; `ShopVoice.OvertimeHook`, `LastCallHookPrefix` (a `lastcall:<kind>`
    pool falls back to `lastcall`). `UI/CalendarChip.cs` needed no edit (it already drew `DayTime` pips).
42. **The screen's titles add the counts** ("Box end · <set> · 3 packs", "Binder page · 6 cards from 2003"); the struck
    price is computed on the screen and shown only when higher than Gus's (One short at its floor shows none).
43. **With `rule: lastcall off` a deal is still chosen and saved,** never shown. Harmless; noted.
44. **Hand-edited saves:** a future-day `calendarot`, `calendarlast` or `calendarlastwas` line hides today's (the reader
    keeps the latest day, the load drops it), so Overtime can be bought again at full price. A sink; as D1's
    `calendarfl`. Pack contents are fixed by the day's seed; a foil's grade still depends on the collection's next copy
    id, as for every pack (section 10 holds for contents, not grades).

**Build-time defaults (D3, 2026-12-02; chosen while building, the code won over this page; the owner may change any):**

45. **Decided (owner, 2026-12-03): Intermediate's 1st place pays 540 of 600, exactly 90%** (`weekend.txt`, the tests
    and the docs follow). As built it was 550: **Intermediate's 1st place paid 550 of 600, which is 91.7%, above the decided "at most 90%".** It is
    7.3's own number: 90% is 540, and the economy rounds to the nearest 50. It stays below the fee, and no other room is
    above 90%. Left as the data says / write 540 (exactly 90%) or 500 in `weekend.txt` (one number; `--weekend-test`
    step `data` pins the list and must follow).
46. **Decided (owner, 2026-12-03): keep both. A cup win also meets two existing challenges** (6.8, decision 11): Weekend Table (100 DP, a Saturday
    daily) and Big Week (600 DP, a weekly: 20 counted duels and a title). A title week can so pay up to 700 DP more:
    net +400 (Gauntlet) to +650 (Beginner) against -50 to -300 for the cup alone (`--arbitrage`, `WEEKEND-CHALLENGES`).
    That DP is calendar challenge pay, inside the 1,500 weekly cap, earned by winning, and any Locals, Alley, bracket or
    Ladder win meets the same two. Left as decided / the cup counts for neither. Big Week's text now names the cup.
47. **Pairing is fewest-floats-first, not 6.4's plain walk.** The plain "first later unpaired seat" walk broke 1 / 3 / 3 / 1
    on 5.6% of seeds (section 19 had taken the proof unchecked). The engine tries a pairing inside the record groups
    first and lets a seat float only when none exists. Measured: 8 seats / 3 rounds always end 1 / 3 / 3 / 1, 16 / 4 always
    1 / 4 / 6 / 4 / 1, never a rematch, on 60,000 tournaments.
48. **A room's rules are those of the last circuit of its own band;** the Library room uses the Gauntlet's. Only decks you
    built can enter (no loaners, no edits of a partner's deck). This answers section 19's "unknown".
49. **Skipping Sunday gives slightly more packs per unit of time** (0.58 against 0.54 at a 0.55 win rate), never more DP or
    more packs. Not closed.
50. **Close up's wording is split:** the calendar event asks ("The Weekend Cup's rounds are Saturday only. Close up
    anyway?") and `WeekendCup.CloseUpLine` adds the clause. The cup's clause comes first in `CloseUpForfeit()`. When
    another event's question is the prompt (the Midnight Open, Tag Night), the cup's own question and clause are added
    after it, so neither warning is lost.
51. **The entered deck can't be saved over, deleted or renamed** until you are out (6.7 said edited or deleted; the entry
    is saved by deck name). Save as new makes a copy.
52. **An entry whose event or room is no longer in `weekend.txt` is dropped once stale** (its week over, or its day
    past): no pay, no board line, nothing taken back, owed packs kept. While its week runs it can't be played and holds
    nothing. An entry another registered event owns is left alone.
53. **Pay and packs may never rise going down the places** (parser), beside "every pay below the entry"; `cut` other
    than 4 and the keys `byes`, `wildcard`, `points`, `stage` answer "not built yet".
54. **A finished entry stays until its week ends.** Out on Saturday: the top four is coined at the Saturday-to-Sunday
    turn and the board written then. No entry on the calendar's first day.
55. **Cup note lines are kept in memory only** (a relaunch drops unshown ones); the `weekend` scene is queued at load, at
    each turn and after each result, and plays on the next campaign-screen open. `weekendwin` is raised on every title;
    the scene plays once.
56. **Screens (13.3), where the code won** (`docs/dev/WEEKEND-CUP-UI-2026-12-02.md` sections 11 and 12): entering is one
    click, no "Sure?", as Locals; too little time left is not a block (the cost line turns to the warning colour); on
    Friday the line "Tomorrow: the Weekend Cup at Gus's." is in the chip's tooltip (there is no button to hover);
    `Duel!` reads `Duel: Round 2`, `Duel: Semi-final`, `Duel: Final, game 2`; the `OMW%` column is `OPP. WINS`; the
    versus screen has no deck arrows; "Prize cards sell for nothing" shows on the Enter tab and in the pack opening;
    the calendar events are named "Weekend Cup rounds" and "Weekend Cup top four".
57. **Files beyond 11.3's lists:** `ShopVoice.cs` (the three `weekend:` hooks), `ShopScreen.cs` (opening owed packs with
    the shop's view), `CalendarChip.cs`, `DeckEditor.cs` and `DeckEditor.Names.cs` (the lock), `CampaignState.LiveDuel.cs`,
    `DuelController.WeekendCheck.Screens.cs`. Unity scripts sit flat in `unity/Assets/Scripts/`, not under `UI/`.
58. **Hand-edited saves:** a lowered `weekendpaid` line makes the cup pay up to the placement again (never above the
    room's 1st pay). A deck name with a leading or trailing space is trimmed on load and is then not locked (the deck
    editor never saves such a name). Accepted, as decision 44.

## 19. What was verified, what was taken unchecked, what is unknown

**Verified in code (this tree, 2026-12-02):**
- The calendar's count, hold, turn, Close up, prompt, gate, cost text and weekday parsing
  (`Camp/GameCalendar.cs:241-441`); `CalendarState`'s lines and prefix routing (`:79-200`, `Camp/Profile.cs:1623`).
- `CalendarSchedule.Parse`: unknown key -> problem (`:157-159`); events, costs 1-4 or `day`, weekdays only
  (`:229-267`); `Check` and `NeededTagCups` (empty) (`:299-336`). The app turns the calendar off on any problem
  (`UI/CampaignState.Calendar.cs:220-243`).
- `ShopVoice.Parse`: `day:` and `band:` gates; any other `key:` becomes a line (`Camp/ShopVoice.cs:98-145`).
- Brackets: one at a time, entry checks, `OrderFor` 8/16 only, odds, coins, series odds, `RecordYours` paying no DP per
  duel with token level-ups, `Finish`, save lines (`Camp/Brackets.cs:271-311, 457-503, 614-660, 774-834, 873, 999`).
- `LiveDuels`: kinds, `Settle`'s `default: return null`, the save line (`Camp/LiveDuels.cs:57-192`).
- `Profile`: `SellPrice` (`:428`), `NewGamePlus` clears `MatchWins` (`:1163-1176`), `OpenPack(set, rng, price)` refund
  cap `price / 2` (`:1257-1281`), Save order (`:1403-1409`), `IsCleared` (`:2456`), `LibraryOpen` (`:1017`).
- `RecipeBook.IsUnlocked` with kept keys (`Camp/RecipeBook.cs:98-101`); Make it yours' prices and `InEra`
  (`Camp/DeckAccess.cs:146-181, 206-225`); `CareerMode` (`Camp/Accomplishments.cs:12`); Weekend Table's entry
  (`campaign/accomplishments.txt:422-426`).
- Unity: the chip's 4 pips (`UI/CalendarChip.cs:66-79`); the map paint (`UI/CampaignScreen.cs:1456-1465`); the toss's
  `leftChooses` (`UI/DuelController.Toss.cs:57-90`); the toss call sites (`UI/DuelController.cs:1133, 1287, 1481, 1593`,
  `.Guests.cs:179, 204`, `.Ladder.cs:107`, `.Alley.cs:384`); the alley entry (`UI/BracketScreen.cs:978-983`); the entry
  cost line (`UI/DuelController.Brackets.cs:52-65`); `ModeOpen` and `CloseUpForfeit` (`UI/CampaignState.Calendar.cs:276-319`).
- Data: `campaign/calendar.txt` (header, `midnight-open` cost 3 at :43); circuits and bands (`campaign/circuits.txt`,
  the Gauntlet one circuit of 4 at :390-399); character ids (`personalities/`: `hollis`, `inka`, `goat-control` for Wren,
  `ines`, `kit`, `mika`, `moth`, `rue`, `old-gus`).
- Run: a harness from this tree in `build/bin/daytime-spec`: `--calendar-test` 102 of 102.

**Taken from the three inputs, not re-checked:** every economy number (prices, pay tables, DP an hour, the week table,
First Light's gains, the Open's before/after rows, the measured 49.0-49.8% loops); the check's proof that 8/3 strict
pairing always pairs without rematches and ends 1/3/3/1; `TournamentShelf.For(year)` returning the sets the economy names
for each era (Tournament Pack 7, Turbo Pack Six, ..., Ultimate Tournament Pack 2); the `SEASON-SPEC` rules quoted in 6.10.

**Unknown (the build names them):**
- The exact deck-legality check the cup uses for a division (the one Locals or a circuit match of the band uses); part A3
  names it.
- Whether 16/4 strict pairing always pairs without rematches (step 3 proves or refutes it before the Season relies on it).
- The colours of 7.1 on real screens; the chip's fit with the slot line and 5 pips at 1280x720.
- Which `UI/DeckEditor.*.cs` partial saves and deletes decks, for the locked-deck notice (E3 names it).
- Last call's real average prices per band (economy 3.3 is an estimate; `--arbitrage` D1-D4 print them).
- Win rates in cup rooms (economy's 0.55 / 0.75 are estimates; D9 prints the seeded placements).
- Sound: never heard (checks run muted).

## 20. As built (D1, 2026-12-02; Linear JAK-66; committed locally, not pushed)

**Commits (on `277f5c5`):** `cdc41d3` engine, `40c0848` data and lines, `b722e5f` harness, `3813b65` review fixes
(engine, harness), `6c99059` the game, then the docs and this record.

**What is in.** `campaign/daytime.txt` and `campaign/shop-hours.txt` (46 lines). `DaytimeSchedule`, `Daytime`,
`GameCalendar`'s slots, `SlotBlocked` and First Light (`calendarfl`), `CalendarSchedule.WithOverlays`, `ShopVoice`'s
`at:` pools. In the game: the slot on the chip with `DayTime` pips, the map's wash and shade with the crossfade, the shop
header, Gus's intro and `slotturn` lines, the First Light toss (`ShowCoinToss(noCoin, subtitle2)`), the Open's Late gate on
the chalkboard, in the entry dialog and at Enter. The D2 and D3 lines of `daytime.txt` are parsed and unused. No DP
source or sink was added; no CPU was touched.

**Deviations from this page:** build-time defaults 18 to 28 (section 18). Members added beyond 11.1:
`CalendarEvent.CloseUpLine` and `Copy()`, `DaytimeSchedule.KeepsHours`, `Daytime.IsIn`, `ShopVoice.SpeakerIn` and
`SlotProblems`, `BracketScreen.NewEntryGate`, `TossKind`.

**Review (independent, Opus):** no blocker. Fixed in the one fix round: the board's Rematch skipped First Light (and the
wiring scan now classifies every `CoinToss(` call); coin sounds on the First Light screen; the map's look after a redraw
that is not an Open; "CLOSED" squeezed on the chip; an unreadable data file thrown. Recorded, not changed: default 18.

**Verified on fresh builds (Evidence pass, Opus; logs under `build/qa-dt1-evidence/`):**
- Harness: `--daytime-test` 46 of 46; each of the 10 `--break` names fails exactly one check; `--calendar-test` 102 (103
  with `--tournament`); `--career-test` 104; `--champions-test` 44; `--road-test` 95; `--campaign-test`,
  `--nolimits-test`, `--deckbuilding-test`, `--texts-check` pass; `--arbitrage` 0 DP-positive, D11's rows: per-entry DP
  the same before and after (-1,000 / -1,500 / -1,900 / -2,200 / -2,400), time 3 -> 1, re-entry refused until the next
  Late, an old save's Open resumed in the Morning ungated; D12: the close-up player 2,494 DP an hour, the full-day player
  2,886.
- Seven mutations in a scratch tree each caught by `--daytime-test`. Awkward inputs (CRLF, 1 / 8 / 9 slots, `day-time`
  2, unknown key, empty file, `calendarfl` past, future, negative, garbage, doubled): nothing threw.
- App: `-daytimecheck` 13 ok, `-firstlightcheck` 16 ok, `-calendarcheck` 29, `-campaigncheck` 453, `-pickcheck` 51,
  `-scorebookcheck` 16, `-careercheck` 31, all 0 FAIL. `-alleycheck` 226 ok, 4 FAIL, the four older rows of JAK-64 and
  JAK-58 (row 23's chalkboard line was updated to accept the gate's line).
- The owner's save: 99 hash lines (save, recipes, replays) identical before and after; a copy loads in the Morning with
  no bracket blocked. On that copy's first load DP went 6,029 -> 6,629 with no calendar kind moved: taken to be the
  Scorebook's one-time back-fill (JAK-57), not confirmed by ledger kind.

**Seen in the screenshots:** Evening and Late are clearly different and the map stays readable at Late. Morning is only
a little paler than Afternoon on the sunset map art: `look: morning` is the line to tune by eye. The First Light screen
leaves the coin's space empty. The chalkboard's "Late only · in 3 time" is small.

**Not verified:** sound (all runs muted); Windows; resolutions beyond the four; reduced motion; the guest, Ladder and
won-match rematch tosses played in the game (only the circuit match and the board's Rematch were; the rest is the
harness test and the wiring scan); the regulars' `at:` lines and the "In now" tooltip seen on screen; hover tooltips;
the crossfade in motion; an older build loading a save with `calendarfl`.

## 21. As built (D2, 2026-12-02; Linear JAK-67; committed locally, not pushed)

**Commits (on `b65ee82`):** `39619db` engine, `875dde5` lines, `b3b8536` harness, `5754c44` review fixes (engine,
harness, lines), `638513c` the game, then the docs and this record.

**What is in.** `LastCall.cs` and `Overtime.cs`; `GameCalendar`'s `DayTime` with Overtime, `calendarot`, `calendarlast`,
`calendarlastwas`; four ledger sinks (`calendar.overtime`, `lastcall.card`, `lastcall.binder`, `packs.lastcall`); 18 lines
for Gus in `shop-hours.txt` (hooks `lastcall:<kind>`, `overtime`). In the game: the Last call row first in `TODAY AT
GUS'S` in Late (chip, title, price with the shop's own struck, Gus's line, `Buy · N DP`, `Bought`), the footer before
Late, the deal chosen at the day's start, at the start and at load; the `Overtime · N DP` button on the day strip with
its two-click confirm, 5 pips and `Late · overtime`; Close up's two clauses. No DP source was added; no CPU was touched;
`daytime.txt` is unchanged.

**Deviations from this page:** build-time defaults 29 to 44 (section 18).

**Review (independent, Opus):** nothing DP-positive. Fixed in the one fix round: **the "Sure?" confirm of Overtime could
never be finished with a real mouse** (the note was dismissed on the press, the button fires on the release), and Close
up's had the same fault since the calendar stage whenever it asked twice (a hold or a forfeit clause); a deal sold twice
after its line was lost; yesterday's kind kept in memory only; the binder price up to 2 DP under its floor at the rail;
no re-pick when a kind can't be priced; a "price moved: look again" that could never be satisfied; two app-check rows
that could not fail; the pack count written into two of Gus's lines.

**Verified on fresh builds (Evidence pass, Opus; logs under `build/qa-dt2-evidence/`):**
- Harness: `--daytime-test` 80 of 80; each of the 16 `--break` names fails exactly one check; `--calendar-test` 102;
  `--career-test` 104; `--champions-test` 44; `--road-test` 95; `--campaign-test`, `--nolimits-test`,
  `--deckbuilding-test`, `--texts-check` pass; full `--arbitrage`: "No buy -> sell loop is DP-positive."
- 16 mutations in a scratch tree, all caught; one (the binder floor removed at the rail) only by `--arbitrage` D4, not by
  `--daytime-test`. Awkward inputs (hostile save lines, payloads, prices, data ranges, empty and loaner-only decks, DP at
  0, the price, the price - 1): nothing threw, nothing was free, nothing sold twice, every DP move had a ledger kind.
- App: `-daytimecheck` 25 ok, `-lastcallcheck` 65 ok, `-firstlightcheck` 16, `-calendarcheck` 29, `-campaigncheck` 453,
  `-pickcheck` 51, `-scorebookcheck` 16, `-careercheck` 31, all 0 FAIL. `-shopcheck` 171 ok, 4 FAIL and `-alleycheck`
  226 ok, 4 FAIL: the same rows as the older logs (JAK-64, JAK-58 and the shop's four). The Overtime and Close up rows
  click through a virtual Input System mouse (press, then release two frames later) and failed on the unfixed code.
- The owner's save: 61 hash lines identical before and after. A copy loads on day 0 with a Last call chosen and unbought
  (never shown before day 1), no Overtime, nothing owed; DP 6,029 -> 6,629 by `accomplish.backfill 600` alone (this
  confirms D1's guess). A pre-calendar save from November loads with its DP and ledger unchanged.

**Measured (economy 3.3 and 3.1 were estimates; `--arbitrage --only Daytime`, 70 days a band, every deal bought):**

| | A deal | A week | The economy's estimate |
|---|---|---|---|
| Rich (post-game) | 876 | 6,130 | about 940 / 6,500 |
| Early (Beginner-Novice) | 403 | 2,820 | about 300 / 2,100 |

By band, a deal: Beginner 320, Novice 485, Intermediate 518, Advanced 608, Expert 905, Master 854, Gauntlet 899. Early
runs above the estimate because a Novice-era One short carries the 150 fee (a Common is 145, not 40).

| Kind | Best back | Mean back | The economy's estimate |
|---|---|---|---|
| One short, sold at once / graded to 10s | 25.0% / 50.0% | 10.2% / 28.8% | 32.5% / 50% |
| Box end | 50.0% | 44.2% | 49-50% |
| Unmarked bag | 49.9% | 47.9% | 49-50% |
| Binder page, sold at once / graded | 27.9% / 50.0% | 27.7% / 42.2% | 31.25% / 50% |
| Last Tournament Pack | 50.0% | 33.3% | 49-50% |

Overtime: 0 DP back after Close up or a concession; a 35-time week pays the same 1,500 calendar DP as a 28-time week
(42.9 a duel against 53.6, never above 75). Every worked price of economy 3.2 came out of the real code unchanged.

**Seen in the screenshots:** each of the five kinds' rows reads cleanly and the bag names no set; the struck price is
small; One short at its floor shows no struck price; a deal "Gone for today" shows only a grey button, the reason is in
the tooltip; during a Tag Night hold the strip has no Overtime button; at 1280x720 the chip fits 5 pips and
`Late · overtime`.

**Not verified:** a physical mouse or trackpad (the rows use a virtual Input System mouse); sound (all runs muted);
Windows; hover tooltips seen on screen (read from their components); a real duel played in the fifth unit of time; the
keyboard path of the two confirms; a 4th-copy sale from a Last call pack in the app (the binder's was); a quote that
really moves mid-day; an older build loading a save with the D2 lines; the evidence game build reused the project's
player data ("script-only build"), so its `shop-hours.txt` wording was not re-read from that build.

## 22. As built (D3, 2026-12-02; Linear JAK-68; committed locally, not pushed)

**Commits (on `fefd140`):** `32794c2` engine, `a5b0ca3` data, lines and the screen design, `cf4c056` harness, `5c7bf55`
review fixes (engine, harness, data), then the game, the docs and this record.

**What is in.** `campaign/weekend.txt` (one block, 8 rooms). `Swiss.cs` (rounds by record for 8 or 16 seats, standings,
tiebreaks, the cut), `WeekendSchedule.cs` (the parser and its rails), `WeekendCup.cs` (rooms, entry, results, pay as you
go, owed packs, settles, the board, `IWeekendEvent` and `WeekendSlot`). Two ledger kinds: `weekend.entry` (sink) and
`weekend` (source, outside the weekly challenge cap). `CareerMode.Weekend`. Story scenes `weekend` and `weekendwin`;
Gus's pools `weekend:enter`, `weekend:cut`, `weekend:board` (9 lines, one of them Mika's after the Library). In the game:
the `Weekend Cup` button on the day strip, `WeekendScreen` (Enter, Rounds, Board), the cup's versus and duels, Collect
through the shop's pack-opening view, the note lines, Close up's clauses, the locked deck. No CPU, playbook, deck or
ban-list file was touched: difficulty moves only by which decks are seated.

**The Season seam (6.10), as built.** `WeekendSlot.For(profile, week)` returns the first registered `IWeekendEvent`
that claims the week; the cup claims every week. Each block of `weekend.txt` makes two calendar events
(`weekend:<id>.rounds`, `weekend:<id>.cut`, holding from entry), and `CalendarEvents.InProgress` routes kind `weekend`
to the slot's owner of that event id: no calendar code is needed for a second event. `Swiss` is tested at 16 seats and
4 rounds (always 1 / 4 / 6 / 4 / 1, floats the least possible), semis best of three are built, and a 16-seat cup runs
through `WeekendCup` in a test fixture. **A second `weekend:` block would take:** (1) the block in `weekend.txt`, after
`field: season` / `register: season` stop answering "not built yet" in `WeekendSchedule.ParseKey`; (2) a
`SeasonEvent : IWeekendEvent` (`ClaimsWeek` true on registered weeks, `InProgress`, `OnDayStarted`), which can reuse
`Swiss(16, 4, seed)` and the four-seat cut; (3) registering it before the cup: `new WeekendSlot(new IWeekendEvent[] {
season, cup })`. **What the seam does not cover yet (the game side):** `CampaignState.ApplyWeekend` builds a
`WeekendCup` for every good block, and the strip button, `WeekendScreen` and the note read only the first; the Season
needs its own event built there and its own screen. `--weekend-test` step `seam` proves a second event claiming week 3
hides the cup that week only.

**Deviations from this page:** build-time defaults 45 to 58 (section 18). Members beyond 11.3 are listed in the engine's
summaries (`Swiss`: `TablesIn`, `TableOf`, `WinsOf`, `LossesOf`, `Done`; `WeekendBlock`: `Division`, `Places`,
`CutOffset`; `WeekendSlot`: `Owner`, `Owns`, `OnDayStarted`; `WeekendCup`: `EntryOf`, `CurrentMatch`, `RulesCircuit`,
`IsNewFace`, `CloseUpLine`, `PlacementText`, `DeckProblem`, `IsOrphan`, `Slot`).

**Review (independent, Opus):** nothing DP-positive; no step pays twice; skipping never beats playing. Fixed in the one
fix round: the entered deck could be renamed, which stranded the entry (decision 51); an entry whose event or room was
gone from `weekend.txt` blocked the cup for good (52); a modded pay list could pay 0-3 above 1-2 (53); three test rows
that could not fail. Recorded, not changed: decisions 45, 46 and 49. The engine and harness fixes were made by one
fresh agent, not the original builders, to save usage.

**Verified on fresh builds (Evidence pass, Opus; logs under `build/qa-dt3-evidence/`):**
- Harness: `--weekend-test --tournament` 86 of 86; each of the 17 `--break` names fails exactly one check;
  `--daytime-test` 80; `--calendar-test` 102; `--career-test` 104; `--champions-test` 44; `--road-test` 95;
  `--campaign-test`, `--nolimits-test`, `--deckbuilding-test`, `--texts-check` pass; full `--arbitrage`: "No buy -> sell
  loop is DP-positive.", no FAIL line.
- The pairing proof (step `swiss`): 8 seats and 3 rounds always pair, never a rematch, always end 1 / 3 / 3 / 1, and the
  cut holds exactly four players, every one 2-1 or better, a player who wins 2 of 3 always among them (30,000
  tournaments, three odds modes, every pattern of your results).
- 12 of 13 mutations in a scratch tree caught (a placement at the fee, a skipped Sunday paying 2nd, a concession counted
  as played, prize packs at a price, the hold removed, the plain pairing walk, `Profile.Bracket` read, a second settle
  paying again, `Enter(` called from the screen, the orphan drop removed, the deck lock off, Collect not removing owed
  packs). Not caught: the sweep pack ignoring "played" (no path in play reaches it). Awkward inputs (empty, CRLF and
  duplicate-block data; DP at the fee, one under, 0; entry at Saturday Late and after Overtime; 30 hostile save edits):
  nothing threw, nothing was free, every DP move had a ledger kind.
- App, on the evidence build: `-daytimecheck` 25, `-lastcallcheck` 65, `-firstlightcheck` 16, `-calendarcheck` 29,
  `-campaigncheck` 453, `-pickcheck` 51, `-scorebookcheck` 16, `-careercheck` 31, all 0 FAIL; `-shopcheck` 171 ok, 4
  FAIL and `-alleycheck` 226 ok, 4 FAIL, the same rows as D2's logs (JAK-64, JAK-58). `-weekendcheck` there: every game
  row ok; 11 FAILs, all from a faulty two-size screenshot helper in the check (it resized without laying the screen out
  again). Helper corrected; on the next fresh build (`build/qa-dt3-final`): **`-weekendcheck` 116 ok, 0 FAIL.** The
  baseline app checks were not rerun on that last build (it differs only in check code). Close up, Enter, Collect and
  the cup button are clicked through a virtual Input System mouse (press, then release).
- `weekend.txt` and `shop-hours.txt` inside the built app equal the repo's byte for byte.
- The owner's real folders: 14,969 hash lines identical before and after. A copy of the save loads in the game: DP 6,029
  -> 6,629 by `accomplish.backfill 600` alone, no `weekend` line, nothing owed; it is past the Rookie Cup and on a Friday,
  so the cup opens on its next day. A pre-calendar save loads with DP unchanged and no cup.

**Measured (`--arbitrage --only Weekend`, 20,000 weekends a room through the real cup code; the economy's 4.2 numbers
were estimates):**

| Room | Net DP a weekend, win rate 0.55 (estimate) | Net DP, 0.75 (estimate) | Packs, 0.55 / 0.75 (estimate 2.24 / 3.43) |
|---|---|---|---|
| Beginner | -185 (-185) | -119 (-119) | 2.24 / 3.43 |
| Novice | -268 (-269) | -157 (-158) | 2.24 / 3.43 |
| Intermediate | -349 (-348) | -199 (-200) | 2.24 / 3.44 |
| Advanced | -598 (-596) | -352 (-350) | 2.23 / 3.42 |
| Expert | -895 (-898) | -528 (-526) | 2.25 / 3.42 |
| Master | -1,481 (-1,484) | -870 (-873) | 2.24 / 3.43 |
| Gauntlet | -1,787 (-1,787) | -1,060 (-1,049) | 2.24 / 3.42 |
| Library | -595 (-596) | -352 (-350) | 2.24 / 3.43 |

Placements at 0.55: 1st 18%, 2nd 13.5%, 3rd-4th 26%, 1-2 33%, 0-3 9%; at 0.75: 53%, 10%, 21%, 14%, 1.5%. About 4.4 and
5.3 duels a weekend. The win rates themselves stay guesses: with odds from deck ratings, a deck at the room's median
takes the title 4% to 12% of weekends (net -199 Beginner to -2,004 Gauntlet), one at the room's best 21% to 38%. No
room and player is DP-positive from the cup alone. With the two challenges of decision 46 a title week nets +400 to
+650. Prize copies: Paid 0, refund 0, sell for 0; graded and sold they return less than the grading fees. Counter plus
prize packs of one set return 19% to 48% of the counter's DP.

**Seen in the screenshots (opened by the architect at 1280x720 and 1920x1080):** the Enter tab shows the room, the seven
seats with a `new face` tag, the whole pay table below the fee and the cost line before the one-click `Enter`; the
standings mark the top four with a gold line and your row in gold; the tree shows your path, the final's games as pips
and the pay ladder; prize packs open as card backs with "Prize cards sell for nothing"; the strip holds the cup button,
Overtime, the chip and Close up without overlap at four sizes. No card picture in any shot. On the Enter tab the two
gold lines (sweep pack, first-title token) are small. A room can seat one character twice with two decks, told apart
only by the deck column.

**Not verified:** a real cup duel played on the board (versus, toss, results: every result came through the check's
hook into the same `RecordCupResult`); the best-of-three toss where the last game's loser chooses; a title and the
`weekendwin` scene in the app; New Game+ mid-cup and Start over in the app (harness only); the cup's first-Saturday
scene on the owner's save copy in the game (harness only); a player resizing the window with the cup screen open; card
faces in prize packs (no `-pics` run); hover tooltips on screen; a physical mouse or trackpad; sound (all runs muted);
Windows; an older build loading a save with `weekend*` lines.
