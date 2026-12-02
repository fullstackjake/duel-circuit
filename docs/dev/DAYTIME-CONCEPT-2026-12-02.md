# Daytime and the Weekend Cup: concept, 2026-12-02

Two additions to the week at Gus's (`CALENDAR-SPEC-2026-12-01.md`): **A. time-of-day slots** (Morning, Afternoon, Evening,
Late) and **B. a weekly Weekend Cup** (Saturday rounds, Sunday finals), built so the Regional Season (JAK-55,
`SEASON-SPEC-2026-11-30.md`) can later take the same two-day slot. Concept only: no code, numbers are `[PLACEHOLDER]`
until the Economy Designer sets them. The calendar spec and the code win where this page disagrees.

**Decided (owner, 2026-12-02), not reopened here:** the day's 4 time get names; the shop keeps hours; a few slot-only
events; two DP sinks, Last call and Overtime; light and lines change through the day; strictness "mostly open". A weekly
two-day Weekend Cup the Season can later plug into. `CLAUDE.md` owner rules bind throughout.

## 0. The one idea: a slot is a name for time spent, not a clock

Time is a budget. Nothing ticks while you think, browse the shop or sit in the deck editor. So a slot is **where you are
in today's budget**, read from `Spent`:

| Time spent today (`Spent`) | Slot | Pips lit (of 4) |
|---|---|---|
| 0 | **Morning** | 4 |
| 1 | **Afternoon** | 3 |
| 2 | **Evening** | 2 |
| 3 or more (including an event running past the day's 4) | **Late** | 1 or 0 |

- **The slot changes only when time is spent:** at a counted duel's result, as today. Never on its own, never mid-duel.
- **A slot-gated thing checks the slot when it starts,** never later. A thing started in its slot always finishes.
- **An event that costs 2 started in the Morning** spends 2 at its first counted duel: the chip jumps from Morning to
  Evening. While the event holds the day the slot reads what `Spent` says. Nothing is skipped by surprise: the cost line
  already says "Takes 2 of today's 4"; it gains "you'll be into the evening".
- **Late is sticky.** Once `Spent` reaches 3, the slot is Late until the day turns, however long an event holds it, and
  through any Overtime. "Late, running long" is the chip's text while an event holds a spent day.
- **The mapping is data,** so a changed `day-time` keeps working:

```
slot: morning   | Morning   | 0 | Gus unlocks the door. Coffee's on.
slot: afternoon | Afternoon | 1 | The after-lunch crowd. Binders out.
slot: evening   | Evening   | 2 | The tables fill up.
slot: late      | Late      | 3 | Last tables. Gus is counting the till.
```

`slot: <id> | <name> | <from Spent> | <tooltip, at most 70>`. The last line runs to the end of the day.

### 0.1 What happens to Late on whole-day events and Close up

- **A whole-day event** (an Every Era run, a Borrowed Road run) spends the rest of the day at its first counted duel:
  the chip goes straight to **Late, running long** and stays there until the run lets go. Late's things (Last call; the
  Midnight Open entry) are available during that hold. A whole-day day is a long night, not a lost one.
- **Close up** ends the day from whatever slot you are in. Whatever Late would have offered is gone with it. Close up
  still pays nothing. Its prompt adds one clause when it skips an unbought Last call: "Gus's last call goes with it."
- **The first day** (through the Beginner Circuit) shows Morning and never moves (time accrues but slots are hidden),
  so a new player meets slots on day two, with Gus's line (A.6).

## A. Time-of-day slots

### A.1 The shop keeps hours (presence, never access)

Strictness is "mostly open", so **hours decide who is around, what they say and whose tip you get, never whether you
can duel someone, partner them or use a counter.** A regular out of hours leaves an empty chair and a tooltip ("Hollis
comes in mornings"). Nobody's duel, unlock, prize or Tag Cup partner waits on a slot.

| Character (`personalities/`) | Hours | Why, from who they already are | What you get while they're in |
|---|---|---|---|
| Professor Hollis, the Patient | Morning | "Take your time. I certainly will." First in, tea, reading the lists | His line on the Library row; the existing Library advice line shows unprompted |
| Inka Moll, the Early Edition | Morning | Her title is the joke | A Morning line at the No Limits table (post-game) |
| Shepherd Wren, the Patient Flock | Afternoon | "Get comfortable": the long slow game after lunch | Old-story lines (the ones secrets count, `SECRETS-SPEC` S5) |
| Ines, Gus's Old Rival | Afternoon | She and Gus trade stories between the lunch and evening crowds | Her shop-strip lines |
| Kit, the Shop Regular | Evening | Comes in after work; "I'm here every Friday anyway" | Kit's shop lines. **Kit partners you any slot** |
| Mika, the Meta Queen | Evening (post-Library) | Her stream goes live at night | A "the room tonight" line over the brackets |
| Moth, Under the Counter | Evening and Late | "The lantern's up" (the calendar concept's own phrase) | The van's lantern art and Moth's night lines. **The van trades any slot**; by day its strip says "Hatch is half shut. Knock." |
| Rue Marchbanks, the Night Shift | Late (after The Black Market) | Their title; already an Alley Brawl out-of-towner | A Late line at the alley's door |
| Old Gus | All day | His shop | His lines shift: brisk Morning, chatty Afternoon, busy Evening, tired Late |

Why it's fun, not a chore: it costs nothing to miss someone, the faces change as your day goes, and the line you get is
the reward for being there. Data: `hours: <character> | <slot>[,<slot>] [| <weekday>,...]` in `calendar.txt`, and an
`at: <slot>[,...]` gate on `shop.txt` voice pools beside the existing `day:` gate.

### A.2 Slot-only things (three, no more)

| Thing | Slot | What it is | Wrong time: what the player sees |
|---|---|---|---|
| **First Light** | Morning | Your first single counted duel started in the Morning, you **call the toss** (go first or second). Circuit matches, guests, Ladder seats and rematches; not alley tables, brackets or events (they have their own rules). Once a day | The toss is a normal coin. The versus screen's toss line: "First Light is a morning thing. Tomorrow." Never shown on the first day |
| **The Midnight Open** | Late | Baz's 16-seat bracket, now entered only in Late, and its cost drops from 3 to 1 (it takes your last unit and runs long, as it always did) | Its row is greyed: `Late only · in 2 time`. A Midnight Open already entered (old saves included) is never gated: you finish it any slot |
| **Last call** | Late | One odd deal from Gus (A.3) | Not shown before Late. The shop's TODAY row footer: "Gus does a last call before closing." |

- **First Light** is the morning event "that rewards going first", made as a tool, not a new mode: the engine already
  lets the player call the toss (`RoadState.PlayerGoesFirst`, `Rated` "the player decides"), and `toss-advice.txt`
  already says which side helps at a wall. It answers walls with a tool, never by touching the CPU. It makes the Morning
  worth planning: play your hardest match first.
- **The Midnight Open at cost 1, Late only:** same time a day as before (3 singles + the Open, where it was the Open + 1
  single), but now it's the night's last thing, like its name. Data: `event: midnight-open | bracket:midnight | 1 | late`
  (the event line's weekday field also takes slot ids; names never collide).
- **Not slot-gated, on purpose:** every circuit, Library cup, Tag Cup (Tag Night stays Friday any slot), Locals, the
  Alley Brawl, the Invitational, the Road, Every Era, guests, the Ladder, every counter and the Weekend Cup.

### A.3 Last call (DP sink 1)

**When:** the first time the campaign screen or the shop shows Late today (`Spent >= 3`), Gus offers **one deal**, fixed
at the day's start with the day's other offers (`Seed(LastCallSalt)`) and saved. Buy it or not; it goes when the day
turns. Once a day, Overtime or not.

**What kinds of deal** (each a `lastcall:` data line: kind, weight, price rule, Gus's line):

| Kind | The deal | Why it's interesting |
|---|---|---|
| **One short** | A copy of a card one of your saved decks needs and you don't own enough of | Saves you chasing it in packs. The only deal that knows your decks: a real tool for building, which the owner wants |
| **Box end** | The last 3 packs of a box of a set on sale, a small discount, outside the Pick's 10-a-day | A cheap top-up of a set you're opening anyway |
| **Unmarked bag** | 3 packs from the back shelves, sold sealed: you learn the sets when you open them | The "odd" one: a gamble on old sets at a fair average price |
| **Binder page** | A fixed bundle of 3-9 cards from one shop year Gus is clearing out | A themed handful, good for era decks and the Library |
| **Last Tournament Pack** (Saturday only) | One more Tournament Pack past the counter's 5, at the counter's price | A Saturday Late treat; never cheaper than the counter |

**Why it can never be DP-positive:**
1. **Every deal is a purchase.** Last call never buys from you, never gives credit, never touches the Grading Desk.
2. **Price floors per kind,** checked by `--arbitrage`: a pack deal's discount stays inside the band the Pick already
   proved (`--arbitrage` best Pick loop 49.0% back); a card deal costs at least what selling that copy at once returns,
   times a margin the Economy Designer sets; a bundle costs at least the sum of its copies' sell prices times that margin.
3. **No stacking:** it never combines with the Pick's discount; one deal a day.
4. **It never pays for not playing:** you only reach Late by spending time.

**Day 100:** the pool is data and weighted; the same kind never comes two days running; "One short" changes as your
decks do; the bag and the binder page draw from the whole back catalog; Gus's lines rotate per kind and per weekday
(`lastcall-line:` pools with `day:` gates). No streaks, no "only today, forever" items: every kind comes back.

### A.4 Overtime (DP sink 2)

**What:** pay DP once a day for **one extra unit** of time. The day becomes 5 pips; the slot stays Late ("Late,
overtime").

| Rule | |
|---|---|
| When it can be bought | The slot is Late, the day hasn't turned, and it would leave you at least 1 unit to play (`Spent < DayTime + 1` after buying). Greyed otherwise |
| Limit | Once a day. Never on the first day |
| Price | Flat per band, from data (`rule: overtime <band> <price>`), set around one average duel's DP at that band [PLACEHOLDER] |
| An event holding the day | Allowed: the unit is added to today's `DayTime`, so when the event lets go you have a duel left. If the hold has already overrun so far that +1 still leaves nothing, it's greyed |
| Close up | Allowed after buying; nothing is refunded. The prompt says so |
| The minimums (2 a day, 20 a week) | Unchanged: they count duels. Overtime adds at most one counted duel a day |
| The 1,500 DP weekly cap and the 75-a-duel bound | Unchanged: a day pays its daily once (`accday`); more duels only lower calendar DP a duel (the same proof as decision 25) |
| Last call | Not offered twice: once a day |
| Save | `calendarot <day>`; old saves have none and load as "not bought" |

Why it's a sink and not a farm: it costs about what a duel pays, so it's for **finishing something** (one more Tag
Night match before Saturday, the daily's second duel, one more seat before the Weekend Cup), not for profit. Being
honest: a strong player who wins most duels may roughly break even on it. That is farming by playing, which the owner
accepts; it never pays for not playing and never pays more the less you play.

### A.5 Look and lines

- **The map's light:** four colour grades over the existing band maps (`art/map/*.jpg`), no new art: pale and cool in
  the Morning, neutral in the Afternoon, warm amber in the Evening, deep blue with a warm glow Late. Crossfade 0.6 s
  when the slot changes on screen. A later art pass may add a lit-window layer for Late.
- **The chip:** `SATURDAY · Tournament Day` gains the slot under it (`Evening`); the current pip is the slot's small
  generic icon (sun, high sun, low sun, moon). The tooltip names each pip.
- **The shop header:** `GUS'S CARDS · FRIDAY · LATE`. In Late, Last call's row sits at the top of `TODAY AT GUS'S`.
- **Close up's strip:** in Late, `Overtime · <price>` sits beside Close up.
- **Lines:** `at:` gates on shop-voice pools, character hours (A.1), Gus's Late lines; one `slotturn` line at most per
  slot change, in the existing strip. No notice-line popups for slots: only the day turn gets the big notice.

### A.6 How a new player learns it (one line)

On the first slot change after the first day, Gus in the strip: **"Afternoon already. Each pip's a part of the day,
and some folks keep hours."** The chip's tooltip carries the rest.

### A.7 What an old save sees

- The slot is computed from today's `Spent`: no migration. An old save in the middle of a day opens in its right slot.
- An open Midnight Open bracket continues any slot; only new entries are Late-only.
- No Last call or Overtime lines: "not offered yet today" and "not bought".
- The first load after this lands plays Gus's one line (A.6) and nothing else.

## B. The Weekend Cup

### B.1 Format

Gus's weekly tournament (the Rookie Cup's blurb already calls one "the shop's weekly tournament").

| | Saturday: the rounds | Sunday: the cut |
|---|---|---|
| Seats | 8: you and 7 CPUs | The top 4 |
| Duels | 3 rounds, best of one, paired by record (no rematches; draws replay, as brackets do) | Semi-final best of one, final best of three |
| The rule a player can remember | **Win 2 of 3 and you're in Sunday's top four.** With 8 seats and 3 rounds exactly four players finish 2-1 or better, so the cut never turns on a tiebreak. Tiebreaks only seed the cut | Lose the semi: 3rd-4th. Lose the final: 2nd |
| Time | An event costing **3** (`weekend:rounds`): Late is left for Last call, an alley table or the Midnight Open | An event costing **2** (`weekend:cut`): Sunday keeps 2 for slow games |
| Starts | Saturday only, any slot | Sunday only, any slot |
| CPU tables | Settled by the brackets' seeded odds and coin, fixed at entry (`Brackets.Odds`, `Coin`, `SeriesOdds`) | Same |

- **Entry:** a DP fee by division (below), any saved deck of yours legal for the division, chosen at entry and locked
  until you're out. One entry a week.
- **Divisions: you pick the room.** Every band you have cleared is a division (Beginner, Novice, ... Master, then
  Gauntlet and Library for post-game). Higher division, higher fee, better prizes. A player at a wall can enter a room
  they've beaten; a champion can enter the hardest room. Your choice, never the CPU's strength.

### B.2 Who you face (fits any point of the game, CPUs untouched)

- **The room is drawn from decks you have already beaten** in that division's circuit matches (character and deck,
  as `circuits.txt` / `library.txt` list them), seeded by `Seed(CupSalt, Week)` and saved at entry. Two seats come
  from the division's top half (its bosses), five from the rest. Every CPU plays at full strength with its real deck.
- **Too few beaten decks** (early game): the room fills from the division's own match list, easiest first by the
  harness's measured order. A player who just cleared the Beginner Circuit and the Rookie Cup meets Beginner faces.
- **Post-game:** the Gauntlet and Library divisions draw from Gauntlet, Library and Champion's Circuit decks you beat.
- **Difficulty moves only by which decks sit in the room.** Nothing reads your win rate to soften anyone.

### B.3 Edge cases

| Case | Rule |
|---|---|
| You lose on Saturday | You never leave before round 3: the rounds go on. 1-2 or 0-3 places 5th-8th, paid by record (small or nothing). Your Saturday ends when round 3 does |
| You make the cut, skip Sunday | Placement pay is earned as you go: making the cut pays 3rd-4th's prize at round 3's result. Sunday adds the difference for 2nd or 1st. A no-show keeps 3rd-4th and gets no more: nothing is paid for a match not played, and skipping never pays more than losing |
| Close up on Saturday with rounds unplayed | Warned each time: "The Weekend Cup's rounds are Saturday only. Close up anyway? Your unplayed rounds are lost." Unplayed rounds count as losses. The cut is decided by the coin-settled CPU tables |
| Close up on Sunday mid-cut | Same warning: unplayed cut matches are lost; you keep what you earned |
| Quit mid-duel and relaunch | The existing rule: the duel settles as a loss at load (`Left`), spends nothing; the cup goes on. Relaunching on the same day changes nothing else |
| The Saturday holds the day | The event rule (calendar 3.4): never cut off; the day turns when round 3 is done or after 8 of its duels |
| Enter Late on Saturday | Allowed: the rounds run long ("Late, running long"); Overtime is not needed |
| New Game+ mid-cup | The cup carries on as a bracket does |
| A week without Saturday play | No entry, nothing owed, nothing lost; the board records the CPU winner |

### B.4 What's at stake (kinds; numbers for the Economy Designer)

- **Entry fee** by division, and **placement DP** below the fee for every place but the title, as Locals is (1,000 in,
  900 for the title) [PLACEHOLDER]. The cup is a net DP sink.
- **Tournament Packs** as placement prizes (this Saturday's set), outside the counter's 5.
- **The board:** Gus's corkboard keeps every week's winner, yours and the CPUs' ("Week 12, Novice room: Tink"). A
  record, not a streak: missing weeks costs nothing.
- **Scorebook:** a title per division (first Weekend Cup won in that room); Weekend Cup duels count as counted duels.
- **Not at stake:** nothing outside the cup is locked behind it; no exclusive cards.

### B.5 Beside Saturday's Tournament Pack and Sunday

- **Saturday, Tournament Day:** buy your 5 Tournament Packs in the Morning, build, then enter. The Cup's pack prizes
  are the same set, so Saturday has one card story. Weekend Table (Stage 2's Saturday daily) and the cup line up.
- **Sunday, Quiet Sunday:** the cut takes 2 of 4; the window seat (the secrets' "By the Window") and Old Score keep the
  rest. A Road run (whole day) after the cut still works: it takes "the rest of today".

### B.6 When it first appears

The first Saturday after the **Rookie Cup** is cleared (Gus: "You've won one of mine. Come Saturday, there's one every
week."). It is never on the first day. Old saves past the Rookie Cup see it on their next Saturday, with the same scene.

### B.7 The seam for the Regional Season

The cup is the first user of a general **weekend slot**: one two-day event a week, Saturday phase and Sunday phase,
described by a data block. The Season is a second block, not a redesign.

```
weekend: weekend-cup
name: Weekend Cup
opens: Rookie Cup
seats: 8                    # Season weekend: 16
rounds: 3 | cost 3          # Saturday phase. Season weekend: 4
cut: 4 | semis bo1 | final bo3 | cost 2     # Sunday phase. Season: top 4, semis bo1 (bo3 at the Regional), final bo3
field: room                 # Season: season (its generator, SEASON-SPEC section 3)
register: any               # Season: season (once-per-season deck lock, overlap rule)
entry: division             # Season: stage (1,000 + 250 x (Stage-1))
pay: division               # Season: none (Season Points instead)
```

- **Calendar side, fixed now:** two event ids, `weekend:rounds` (Saturday-gated, cost from `rounds:`) and `weekend:cut`
  (Sunday-gated, cost from `cut:`); `CalendarEvents.InProgress` asks the weekend slot whether its phase is finished.
  These are the "small code change" `calendar.txt`'s header already predicts for "a Season weekend".
- **Engine side, built once for the cup:** pairing by record, standings with tiebreaks, a cut, a phase split across two
  days. The Season's weekends and Regional need exactly these (SEASON-SPEC section 2), plus 16 seats and a fourth round.
- **One weekend event a week.** When a Season is running, its weekend replaces the cup **for the weeks you register for
  it**; the cup is still there the other weeks. The Season counts weekends you enter, not calendar weeks (calendar
  concept 4.5), so missing a Saturday never breaks a season.
- **Season time, honestly:** 4 rounds cost 4 on Saturday (the whole day). The Regional may want both days for rounds
  and cut; the block's `cost` fields cover it.

## C. A sample week (a post-Library player, Novice-band divisions cleared through Master)

```
Day        Morning                    Afternoon                Evening                     Late
Mon List   Circuit rematch,           Guest duel (1)           Locals (2) -> runs into Late Last call: One short, bought
Day        First Light: went first (1)                         (title in 3 duels)          (during the Locals hold)
Tue        Ladder seat (1)            Alley table (1)          Circuit match (1)           Last call: Unmarked bag, skipped.
Throwback                                                                                  Overtime bought: 2 alley tables
Wed Trade  Library cup (3): Hollis is in; 4 matches, 1 loss -> Late after its first duel ->  Last call: Box end, bought; 1 guest duel
Thu Scout  Borrowed Road run: whole day -> Late, running long from the first stop      ->  Last call: Binder page, bought; run ends
Fri Tag    Circuit match, First Light  Tag Night (2), Kit in at Evening, 3 wins ->      Midnight Open (1): 2 rounds, out
           called second (1)                                                           (Rue's line at the door)
Sat Tourn. 5 Tournament Packs; WEEKEND CUP rounds, Master room (3): 2-1, into the cut  Last call: Last Tournament Pack;
           build                                                                       1 alley table
Sun Quiet  WEEKEND CUP cut (2): semi won, final 1-2: 2nd   Slow game by the window (1)  Close up (Last call skipped)
```

## D. Interplay

**Stage 2 challenges.**
- Minimums and the cap are untouched (A.4). Slots change no challenge text.
- First Light helps Opening Bell (Monday: win your first duel). It's a tool; fine.
- Weekend Table (`won mode:locals,alley,bracket,ladder`) does not name the cup's mode: question 7.
- `bigevent` (Big Week, 600) could include a Weekend Cup title: question 7.
- Close up's forfeit prompt gains Last call's clause; Stage 2's clauses keep priority.

**Secrets (hooks only, nothing designed):**
- `at:<slot>` as a Scorebook condition beside `on:<weekday>` (K13): "a Late win", "a Morning first try".
- The Monday guest's "buy the Pick before your first duel" (S4, `early-delivery`) is a Monday Morning; the slot names it.
- First Light used (`firstlight` flag); the Last call kind bought (`lastcall:<kind>` event, like `shopbuy:pick`).
- Weekend Cup results: a title by division, a 3-0 Saturday, a title from the 4th seed, a final won 2-1; the board.
- Character hours: whoever is in when something happens ("with Wren in the room").
- Not hooks: Overtime bought (secrets must never reward paying DP for time).

## E. Deliberately left out

- **A ticking clock** (minutes while you browse): breaks "time is a budget" and punishes deck building.
- **"Wait" or "take a break"** (spend time without a duel): it would make every slot gate a click. Decision 9.
- **Slot-gated duels with people** (a guest only at night): too easy to miss, and it would block unlocks. Hours are
  presence only.
- **A new Morning mode** (an "Early Table" where you always go first): First Light gives the same choice with no new
  mode or field.
- **Cosmetic oddities at Last call:** the game sells no cosmetics today; it would need art and a new store.
- **Rewards for being on time** (Morning bonuses, streaks of Weekend Cups): pays for showing up, not for playing.
- **A Sunday that needs Saturday's day held open:** the two phases are separate events, so neither day runs into the
  other.
- **A weekly Gauntlet/Library division before the post-game:** divisions open as bands are cleared, no sooner.

## Questions for the Economy Designer

1. **Overtime price** per band, and whether a flat price per band is right (versus a share of a band's average win).
   Show DP an hour with and without it at three points of the game.
2. **Last call price floors** per kind: the pack discount ceiling (inside the Pick's proven band?), the margin over
   sell price for "One short" and the binder page, the bag's price. Add `--arbitrage` loops for each kind and for
   Last call + Overtime + the Pick on one day.
3. **Weekend Cup fees, placement pay and Tournament Pack prizes** per division; pay for 5th-8th by record; whether cup
   duels pay the normal per-duel DP of a bracket duel.
4. **"Pay as you go"** (making the cut pays 3rd-4th at once): check it is never better to skip Sunday than to play it.
5. **The Midnight Open at cost 1:** does an alley grinder's DP an hour change (same time a day, different order)?
6. **The 75-a-duel bound with Overtime** (35 time a week at most): confirm it holds.
7. **Stage 2:** should the cup count for Weekend Table (`mode:weekend`) and its title for `bigevent`?
8. **Tournament Packs as prizes** outside the counter's 5: any effect on the Tournament Pack loop (49.0% back)?

## Risks

- **The Midnight Open feels like a chore** for players who only want it: three duels first. Mitigation: it is the only
  Late-only event; decision 2's alternative keeps it any time.
- **First Light pressure** ("I must play my hard match first"): mild, and it's a choice. If it reads as a chore, it
  could apply to the first duel of the day whatever the slot (that would drop the Morning's identity).
- **Overtime read as pay-to-play** in a free game. Mitigation: once a day, priced as a sink, never needed for anything.
- **Last call as fear of missing out:** a daily vanishing deal. Mitigation: every kind returns, nothing is unique, no
  streaks, and "One short" is the only save-specific one.
- **The cup field "from decks you've beaten" too soft for strong players:** they pick a higher division; the Gauntlet
  room is the hardest the game has. Too hard for early players: the Beginner room is their own circuit's decks.
- **Pairing, standings and a two-day phase are new code;** the cup is the place to pay for it once (the Season needs it
  anyway). Risk of the Season changing its round count later: the block's fields absorb it.
- **Old saves:** nothing new is required to load; new save lines (`calendarot`, `calendarlast`, the weekend slot) are
  dropped by older builds, the known trap 13.14.
- **Owner rules:** CPUs untouched everywhere (rooms are chosen by deck; First Light is the player's tool); every DP
  move is a `Spend` or `Earn` with a ledger kind (Overtime, Last call, cup fee, cup pay); Last call never buys from you.
  All characters named are existing originals; no real people or places.

## Owner decisions (recommendation first)

1. **A slot is time spent** (Morning 0, Afternoon 1, Evening 2, Late 3+; changes only at a result) / a ticking clock.
2. **The Midnight Open is Late only, cost 1** / it stays any slot at 3 and Late gets no event.
3. **The Morning's thing is First Light** (call the toss in your first single duel) / a new Morning mode where you
   always go first.
4. **Hours are presence and lines only** / hours also gate those characters' guest duels.
5. **Overtime: once a day, from Late, flat price per band** / a price that rises with each use in a week.
6. **Last call is buy-only, from a data pool of five kinds including "One short"** / packs only.
7. **Weekend Cup: 8 seats, 3 rounds by record on Saturday, top 4 on Sunday** / an 8-player single elimination split
   over two days (Locals' code, but a Saturday loss ends your weekend).
8. **The room is drawn from decks you've beaten, by a division you choose** / a fixed authored field per band.
9. **No "wait" action** / a "take a break" that spends 1 time with no duel and pays nothing.
10. **The cup opens after the Rookie Cup** / after the Library opens (post-game only).
11. **Skipping Sunday keeps what you earned on Saturday** / a no-show forfeits the cut's pay.
12. **One weekend event a week; a Season weekend you register for replaces the cup that week** / both run in the same
    week (each with its own time).

## What was verified and what was assumed

**Verified in the files:**
- The calendar's rules: 4 time, single duel 1, event costs and lines, `event-duels` 8, the hold, Close up after 1, the
  first day through the Beginner Circuit, whole-day events spend the rest of the day (at least 1), Stage 2's minimums,
  cap and the 75-a-duel bound, decision 25 (`CALENDAR-SPEC` sections 1, 3, 7, 16, 18; `campaign/calendar.txt`).
- `calendar.txt`'s header predicts "a Season weekend needs a small code change first".
- The Midnight Open: 16 seats, entry 2,500, final best of three (`campaign/alley-events.txt`). Locals: 8 seats, 1,000
  entry, 900/650/400/150 (`Brackets.cs`).
- Characters and titles: Hollis "the Patient", Inka Moll "the Early Edition", Shepherd Wren, Ines, Kit, Mika, Moth
  "Under the Counter" (not a duelist), Rue Marchbanks "the Night Shift" (Alley Brawl out-of-towner), Lux "the Monday
  After" (`personalities/`).
- `shop.txt` voice pools already have a `day:` gate; the Road saves a called toss (`RoadState.PlayerGoesFirst`);
  `Rated.cs` models "the player decides who goes first"; `toss-advice.txt` exists.
- The Rookie Cup's blurb ("The shop's weekly tournament"), the band list in `circuits.txt`.
- The Season's weekend: 16 seats, 4 rounds by points, top-4 cut, final best of three (`SEASON-SPEC` section 2).
- Secrets' Monday guest and `on:` conditions (`SECRETS-SPEC` S4, S5, K13).

**Assumed, not read:**
- That a second event can start while another holds the day (the Midnight Open during a Road hold relies on it).
- That the map is drawn from `art/map/*.jpg` per band and can take a colour grade.
- That brackets' seeded odds can settle a by-record round (they settle elimination tables today).
- That a duel can be offered "call the toss" outside the Road with little work.
- Whether bracket duels pay per-duel DP besides placement (the Economy Designer should read `Brackets.cs`).
- The state of Stage 2 in the tree today (being built in this checkout; not read).
- Every number marked `[PLACEHOLDER]` or left to the Economy Designer.
