# Economy targets: DP an hour by band (Economy Designer, 2026-12-23)

Design only, no code. Turns the owner's targets (2026-12-23) into rules that every paying mode reports against. Read
with [CALENDAR-ECONOMY-2026-12-01.md](CALENDAR-ECONOMY-2026-12-01.md) §3 (the planned rates),
[ENDGAME-ECONOMY-2026-11-25.md](ENDGAME-ECONOMY-2026-11-25.md) §2-3 (the one-time pools) and
[CAPSULE-PAY-PROPOSAL-2026-12-23.md](CAPSULE-PAY-PROPOSAL-2026-12-23.md) (the first mode rescaled to these bands).
`Camp/` = `src/Ygo.Engine/Campaign/`, `Har/` = `src/Ygo.Harness/`. Paces: normal play 6 duels an hour, a farm 12
(CALENDAR-ECONOMY §3; `Har/Arbitrage.Daytime.cs:248`). All rates are estimates unless marked (measured).

## 1. The bands

| Band | Floor: average player, entry setting | Ceiling: skilled player, top setting | Applies to |
|---|---|---|---|
| **Average** | 2,000 DP/h at 6 duels an hour | 5,000 DP/h at 12 duels an hour | the main circuits' repeat play, Library, Ladder, Locals, the alley, the day's bonuses |
| **End game** | 2,000 DP/h at the setting a par player picks | 10,000 DP/h at the top setting | Champion's Circuit and New Game+, Time Capsule, Weekend Cup, Midnight Open, Invitational, No Limits, the Road |

**The variables that move a player from floor to ceiling.** Each mode must say which of these it uses and how much
each one is worth an hour:
- **Skill against par:** the Elo gap to the mode's par opponent (the capsule's pile par, a circuit's deck rating).
  It is the main variable in the end-game band.
- **Chosen level:** a tape, a room or a rung, picked by the player. A harder level must pay more for a strong player.
  For a par player it must pay about the same, so that pushing up is never a trap.
- **Stunts:** the Scorebook's in-duel accomplishments, paid at the end of a won duel (§4).
- **Calendar and time of day:** the day's and week's challenges (at most 1,500 a week, `campaign/calendar.txt:36`),
  First Light, Overtime.
- **Streaks:** a record inside a sitting (the capsule's 4-1 and 5-0), a Ladder sitting.

**Rules for every band.**
- A mode's ceiling is checked at the fastest pace (12 duels an hour, or a 50-minute sitting). Its floor is checked at
  normal pace.
- Not playing never pays. A concession, a quit or a forfeit earns no win pay, loss pay, stunt pay or finish bonus.
  (The calendar's standing rule also holds: no loop pays more per duel the fewer duels a day you play.)

## 2. The lump-sum rule

Every mode reports two numbers, never added together:
1. **Repeatable DP an hour.** What the mode pays again and again: rematch wins, repeat pay, losses, record and finish
   bonuses, the calendar. This number is held to the band.
2. **One-time total.** First wins, prizes, first-time accomplishments, career tiers and level-ups. These are paid once a
   save, whatever the pace. `Har/Arbitrage.Daytime.cs:253` already prints them apart ("not counted").

**One-time pools today** (ENDGAME-ECONOMY §2; Scorebook from `--arbitrage` C10a):

| Pool | DP |
|---|---|
| First wins (83 circuit + 21 tag) | 150,179 |
| Circuit and Tag Cup prizes | 127,200 |
| Guests | about 27,000 |
| Level-ups, first lap | about 20,000 |
| Post-game: Library first wins and the Every Era final | about 83,000 |
| Post-game: Ladder 13,000, Ilse and Vera 20,000, level DP about 10,000 | about 43,000 |
| Scorebook first-time pay and tiers, across the save | 51,850 |
| **Total** | **about 500,000** |

The first lap's "about 9,370 DP an hour" (CALENDAR-ECONOMY §3) is almost all of this pool. Every first-lap win is a
first win. Under this rule the first lap's repeatable rate is only its losses and calendar, a few hundred an hour.

## 3. Every paying mode against its band

"Fits" means the repeatable rate sits inside the band at the right pace. The last column names one change for an
outlier. Those modes are flagged here, not redesigned.

| Mode | Planned repeatable DP/h | Source | Band | Fits? | One change for an outlier |
|---|---|---|---|---|---|
| Main circuits, first lap | a few hundred repeatable; about 9,370 with the lumps | CALENDAR-ECONOMY §3 | Average | yes (lump-sum) | none |
| Rematch farm, 12/h | about 3,350 | CALENDAR-ECONOMY §3 | Average | yes | none |
| Rematches at normal pace, 6/h | 900-1,350 | CALENDAR-ECONOMY §3; `Library.RepeatWinDp` 150 (`Camp/Library.cs:46`) | Average | **below the floor** | stunts (§4) add 120-270; raising the repeat win from 150 to 250 adds about 600 more |
| Ladder rematches | up to 3,600 at 12/h (capped at 300 a duel) | `Har/Arbitrage.Ladder.cs:104-148` | Average | yes | none |
| First Light | up to 3,015 | DAYTIME-SPEC 8.4 | Average | yes | none |
| Overtime, early / mid / post-game | 3,629 / 5,861 / 755 | DAYTIME-SPEC 8.4:704-723 | Average | mid **over** by 17%; post-game **below** | mid: trim the multiplier until mid is 5,000 or less; post-game: base it on the champion's win pay |
| Alley: stakes, Brawl, Open | not measured. Brawl and Open pay below their entries (900 against 1,000; 1,500 against 2,500) plus packs | `Camp/AlleyEconomy.cs:17, 73-77` | Average | **unknown, likely below** | value the packs in the report before changing pay |
| Champion lap | about 2,620 | CALENDAR-ECONOMY §3; `ChampionShare` 0.25 (`Camp/Profile.cs:2114`, 2217) | End game | yes (at the floor) | none |
| New Game+ early farm | about 4,720 | CALENDAR-ECONOMY §3 | End game | yes | none (the "1.8× a champion lap" watch ends with the new flag, §6) |
| New Game+ lap re-pay | about 10,000 (222k a lap) | ENDGAME-ECONOMY §3 | End game | yes, **at the ceiling for anyone** | none needed. Note: skill does not move it |
| Weekend Cup | with the finish bonus (JAK-156), a weekend played out nets about 1,355-1,410 in the five low rooms (Beginner to Expert) and about 1,725-1,745 in Master, Gauntlet and Library, at a 0.50 win rate (D13): about 2,000-2,500 DP/h at par, under 10,000 DP/h at best | WEEKEND-OPEN-PAY-SPEC-2026-12-24 (D13); WEEKEND-MIDNIGHT-PAY-2026-12-24 §2.5; `campaign/weekend.txt` | **By room:** Average in Beginner, Novice, Intermediate, Advanced and Expert; End game in Master, Gauntlet and Library | yes | none (the finish is the entry less 50, plus 500-950 a Saturday win by room) |
| Midnight Open | the 1,900 deck nets about +1,204 an entry, 2,039 DP/h at par; the best case +2,950 an entry, about 7,080 DP/h (D14). Pay 3,050 / 1,350 / 700 / 300 / 0 plus a 2,400 finish bonus for every game played out | WEEKEND-OPEN-PAY-SPEC-2026-12-24 (D14); `campaign/alley-events.txt`; `Camp/AlleyEconomy.cs` | End game | yes | none |
| Invitational, No Limits | not measured (entry 3,000; stake 2,500) | `Camp/AlleyEconomy.cs:81, 91` | End game | **unknown** | measure first |
| Road | pays Miles, never DP; fare 600 + 200 × RR | `campaign/road.txt:253` | End game | **below in DP** (by design) | report Miles at their shop value. If that is below the floor, add a DP finish bonus for a full run |
| Time Capsule | today about -420 (-490 a sitting, measured `--arbitrage` C10b) | `Camp/CapsulePlay.cs` | End game | **below** | the revised proposal: par 2,000-2,400; +300 Elo about 8,600; at most 18,100 a sitting (19,900 an hour at 50 minutes) |
| Calendar challenges | at most 1,500 a week on top of any mode | `campaign/calendar.txt:36` | variable | yes | none |
| Scorebook repeat pay | at most 75 a won duel, about 650 an hour at 12/h | `Camp/Accomplishments.cs:567-573` | variable | yes | §4 |

## 4. Stunts: "a little bit of a DP bump"

**Today.** Repeat pay is `min(slots × unit, half the win's DP in units, unit × eligible)`, with unit 25, slots 3 and
share 2 (`campaign/accomplishments.txt:31-34`; `Camp/Accomplishments.cs:567-573`). On a 150 rematch the half-the-win
share binds at 75. The 17 repeatable entries all repeat at `dp:25`. Measured: 2.26 repeat-eligible entries are met per
win, and 2.16 are paid with the cap, so about **54 a won rematch** (CAREER-ECONOMY §2.2, 68 wins). Pay comes only on a
natural won duel with stats. A concession or a quit has no stats and gets nothing (`Accomplishments.cs:595-601`).

| Choice | Rules | Added a won duel | Added an hour at 6 / 12 wins | Max a rematch |
|---|---|---|---|---|
| (a) Bigger repeat pay | unit 50, share 1 (share 2 would cap a rematch at 50) | +54 | +324 / +648 | 150 |
| (b) More slots | slots 5, nothing else | about +3 (the share binds on a 150 win) | +20 / +40 | 75 (unchanged) |
| **(c) A capped stunt total (recommended)** | share 1 (stunts are capped at the win's DP), slots 4. Each entry carries its own repeat amount: 25 for common stunts, 50 for hard ones, 100 for rare ones (20 traps in a duel) | +20 to +45 (guess: it depends on which entries are rated 50 or 100) | +120-270 / +240-540 | 150 |

(c) is recommended because it pays the stunt, not the volume. The owner's rare examples pay 4× a common one, the cap
keeps the total within the win, and the rematch farm stays inside the band: about 3,600-3,900 an hour at 12/h, at
most about 4,250 (300 a duel plus the calendar's 54). The
format already reads `repeat: dp:<n>` for each entry (`accomplishments.txt:21`). `RepeatPay` must sum each paid entry's
own amount, highest first, instead of `unit × count`.

**Per-card stunts ("summon <card>").** Yes, they deserve a new check, but not a new stat key. Add a need form
`card:<code>[,<code>...]` that holds when you played any listed card this duel. It reads `DuelStats.Plays`, which is
keyed by base code and counts only your own plays (`Camp/DuelStats.cs:37`, :374). Rules:
- Pay only on a won natural duel. A concession or quit already gets none.
- The flag `own` is required (no loaner, lent or rental deck). The owner's point is your own favourite cards.
- The check reads the base code, so every printing and renumber of the card counts.
- One-on-one only unless the entry says `tag: yes`. It shares the 4 slots and the cap, so it never stacks past the win.
- The lists are written by the designer (a themed set of cards). The player does not choose them: a card the player
  names would be a card they always play, which is just a flat raise.
- "Summoned" in the strict sense would need a per-code summon count. `Plays` (summoned, set or activated) is close
  enough for a first version.

Capsule duels pass no `Reward` and get no repeat pay (CAPSULE-PAY §2). Keep it that way: the capsule's own table
already pays for skill.

## 5. Rarity hunting: the price of a favourite card's top printing

From the code's prices: special orders cost 1.5 × the basis (`Camp/GradeEconomy.cs:329-331`). The bases are Starlight
2,500, Ghost 1,500, QCSR 900, other premium 600, Secret 400. A slab 9 is worth 2 × the basis and a slab 10 6 × (15,000
for a Starlight). Pull odds are for one given card at its top rarity, computed from `cardinfo.json` (scratch).

| Way to get it | DP | Hours at 2k / 5k / 10k |
|---|---|---|
| Order a Raw Near Mint Starlight (Ghost, QCSR, Secret) | 3,750 (2,250; 1,350; 600) | 1.9 / 0.75 / 0.4 |
| Three Starlight copies for a deck | 11,250 | 5.6 / 2.3 / 1.1 |
| Grade an ordered Starlight to slab 9 (true 8; a +1 comes 10% of the time at 2,500 a try) | about 29,000 | 14 / 6 / 3 |
| Pull an ETCO-era Starlight (1 in 320 packs at 450) | 115,000 (boxes) to 144,000 | 58-72 / 23-29 / 12-14 |
| Gem Mint 10 Starlight (pull until true 9 or better, 40% of foil pulls; then about 9 tries at 2,500) | about 310,000-380,000 | 155-190 / 62-76 / 31-38 |
| Gem Mint 10 QCSR, LEDE-era (1 in 550 packs at 600) | about 670,000-830,000 | 335-415 / 134-166 / 67-83 |
| An LOB Secret, pulled (1 in 14 packs at 150) | about 2,100 | 1 / 0.4 / 0.2 |

The hunt has three tiers. Ordering a top printing costs about an hour of end-game play. A slab 9 costs a day's play.
A pulled Gem Mint 10 is the prestige sink, tens to hundreds of hours.

**Unknown:**
- Whether players accept an order as the hunt or want to pull the card.
- How many favourite cards a player hunts.
- The used market's real chance of a given slab-10 printing: 7 slabs a refresh, 5% at 10, a refresh every 5 duels, 4
  wishlist slots.
- Whether cracking a slab to regrade costs anything (assumed free).
- `--campaign-sim` counts copies, never printings, so no study has priced this sink yet.

## 6. What replaces the 5,240 DP/h flag

The old flag, "a repeatable farm above twice a champion lap" (5,240 DP/h, CALENDAR-ECONOMY §3:271), lives only in the
doc. No harness line checks it. **Replace it with twice the band's ceiling: 10,000 DP/h for the average band and 20,000
for the end-game band.** Check repeatable DP only, at the fastest pace.

It should live in one table in the harness, `Har/Arbitrage.cs`: a `Bands` list of mode, band, floor and ceiling, and
a `Band(mode, dpAnHour)` row helper. The helper fails above 2× the ceiling and prints a note below the floor. These
loops call it: `Arbitrage.Daytime` D12 (it already prints DP an hour, :297), `Arbitrage.Calendar` Q5, `Arbitrage.Ladder`
(beside its 300-a-duel guard, which stays) and `Arbitrage.Capsule` (new C12). Each mode's exact guards stay as they are.
The band row is a second net, not a replacement for "0 DP-positive".

## 7. Owner decisions (recommendation first)

**Decided (owner, 2026-12-23): every recommendation below, as written.**

1. **The bands.** **Average 2,000-5,000, end game 2,000-10,000. Floors are checked at normal pace, ceilings at the
   fastest pace (recommended).** The other choice checks both at 6 duels an hour, which makes farms look smaller.
2. **Lump sums.** **Report repeatable DP an hour and the one-time total apart, always (recommended).**
3. **Stunts.** **(c) a stunt total capped at the win's DP, 4 slots, entries rated 25/50/100 (recommended)** / (a) unit 50
   / keep today's 75 cap.
4. **Per-card stunts.** **A `card:` check with designer lists, own deck, won natural duels (recommended)** / a
   player-chosen favourite card / none.
5. **Rarity hunting.** **Accept today's prices: orders are the one-hour hunt, a pulled Gem Mint 10 the prestige sink
   (recommended).** Ask a builder to make `--campaign-sim` count printings so the sink is measured. The other choice is
   cheaper grading for a true-9 copy if 155+ hours at the floor is too long.
6. **The flag.** **2× the band ceiling, in one harness table, failing above it (recommended)** / print only.
7. **The outliers.** **Fix the Weekend Cup and Midnight Open first, with a finish bonus about the entry, each in its own
   pass (recommended).** Then post-game Overtime, rematches at normal pace and the Road's Miles value.

Not measured: every human Elo gap; the stunt mean under (c); sitting and duel lengths (all guesses); alley, Invitational
and No Limits DP an hour; the Road's Miles value. What to run: the Scorebook's fitting measure (CAREER-ECONOMY §2.2) with
(c)'s ratings, then `--arbitrage` with the band rows. Neither takes hours.

## 8. As built (JAK-155, 2026-12-25)

Decisions 1, 2 and 6 are in the harness. Decision 5 (rarity hunting) is JAK-160's, in `Har/Arbitrage.Grade.cs`, untouched.

**The table.** `Har/Arbitrage.cs` holds the bands (`AverageFloor` 2,000, `AverageCeiling` 5,000, `EndGameFloor` 2,000,
`EndGameCeiling` 10,000; `EconomyBand.Fail` is twice the ceiling). The one `Bands` list gives each row its band, its
normal and fastest pace with the doc they come from, the game function that pays it, what the calendar adds, and its
mutant. The row helper is `Band(id, normal DP/h, fastest DP/h, one-time DP, verdict)`. A row fails above twice its
ceiling. It also fails when it measured nothing (no duel or sitting counted, a rate that is NaN or infinite, or both
rates exactly 0), because such a row proves nothing. A negative rate is real data and only warns. Under the floor at normal pace, or above the ceiling but within twice it at the fastest pace, prints a
`BAND warning` line and does not fail. The one-time total is printed beside the rate and never added to it. An
`--arbitrage` run that measures a band row ends with an "Economy bands" table of the rows it ran, then each row's paces,
pay path and calendar note. A run that measures none (`--only Road`, `Grade`, `Album` and the like) prints no table.
In the full run the closing line names the failing band rows apart from the loops that are DP-positive. The Weekend Cup's D13 reads its floor and ceilings from the same constants. Its stricter best-case line (10,000
an hour) stays as it was.

**The rows.** The "0 DP-positive" checks and each mode's own guards are unchanged. The band rows are a second net.

| Id | Row (file) | Band | Normal pace (floor) | Fastest pace (ceiling) | Pace from | Paid through | Repeatable DP/h, normal / fastest | One-time DP | Today |
|---|---|---|---|---|---|---|---|---|---|
| `d12` | Daytime D12, the rematch farm with First Light (`Arbitrage.Daytime.cs`) | Average | 6 duels an hour (10 min), the coin, full days | 12 an hour (5 min), the best of the four runs | this doc's header, CALENDAR-ECONOMY §3 | the win as `Circuits.RepeatWinDp` in the reward; the Scorebook and calendar by `Accomplishments.AfterDuel` with the `GameCalendar` | 1,790 / 3,632 | 13,550 (Scorebook first-time pay and tiers) | warning: under the floor |
| `d14` | Daytime D14, the Midnight Open (`Arbitrage.Daytime.cs`; it held the 20,000 flag inline before) | End game | par, the 1,900 deck, 10 min a duel | a title in 5 duels, 5 min a duel | WEEKEND-OPEN-PAY-SPEC D14 | `Brackets.EnterAlley`, `RecordYours`, `Finish` (`Brackets.PayFor`, `FinishFor`) | 2,039 / 7,080 | 0 | ok |
| `q5` | Calendar Q5, one counted rematch win a day on a cleared save (`Arbitrage.Calendar.cs`) | Average | 6 duels an hour (10 min) | 12 an hour (5 min) | this doc's header, CALENDAR-ECONOMY §3 | `Circuits.Record`, then `Accomplishments.AfterDuel` with the `GameCalendar` | 1,787 / 3,574 | 7,150 (first-time Scorebook pay) | warning: under the floor |
| `ladder` | the Ladder, the best of 200 rematches and Ilse's sitting farmed, top level (`Arbitrage.Ladder.cs`) | Average | 6 duels an hour (10 min) | 12 an hour (5 min) | this doc's header, CALENDAR-ECONOMY §3 | `Ladder.Record`, then `Accomplishments.AfterDuel` with `CareerMode.Ladder`, as `DuelController.Ladder` does | 1,800 / 3,600 | 30,100 (first climbs, visitors, the prize 16,200; Scorebook first-time pay 13,900) | warning: under the floor |
| `c12` | Capsule C12, a sitting (`Arbitrage.Capsule.cs`) | End game | par (gap 0) at its best tape, a 70-min sitting (14 min a duel) | the most any sitting nets, a 50-min sitting (10 min a duel) | CAPSULE-PAY-PROPOSAL §2 | `CapsulePlay.SittingPay` (pay-max applied) less the seat; par over C11's walk (`CapsuleWalk`, shared with C11) | 2,663 / 19,920 | 0 | warning: above the ceiling, under 20,000 |

The paces differ by row: the Capsule's fastest pace is 10 minutes a duel, the other rows' 5. That is an owner question.
The band table prints each row's pace beside its rate.

Inputs, measured:
- Q5's 70 duels pay 28,000 DP: 10,500 rematch wins, 10,350 repeat pay and 7,150 one-time. The calendar pays 0 at one
  duel a day, because the daily needs 2.
- The Ladder pays 300 a rematch duel: 150 ladder DP and 150 Scorebook repeat pay. Ilse's sitting pays 237.5 a duel (125 +
  112.5).
- Every win in Q5 and the Ladder is played with full stats (every stunt met), so the Scorebook's part is the most it pays.
- The Capsule's par net a sitting by tape (model) is +2,415 / +2,485 / +3,107 / +3,057 / +2,928. The most a sitting can
  net is 16,600 (Tape 4, 5-0). Pay-max never bites on the shipped table: Tape 4's 5-0 pays 5 x 800 + 900 + 6,500 + 6,700
  = 18,100, exactly pay-max. With pay-max at 99,999 the par stays +2,928 and the best sitting 16,600. Under the c12
  mutant, Tape 4's par reads +2,972. That rise comes from the mutant's 5-0 extra (+2,000 at about a 2.2% chance of a
  5-0, so about +44), not from pay-max.
- C12's fastest rate is the best sitting's net over the harness's 50-minute sitting: 16,600 x 60 / 50 = 19,920 an hour.
  The fail line, 20,000 an hour, is a net of 16,667, so the shipped table sits 67 DP of net under it. Four things move
  it: Tape 4's entry (the base entry plus four entry steps), its 5-0 pay (round pay, finish and prizes, together with
  pay-max), and the 50-minute constant in `Arbitrage.Capsule.cs`.

**Calendar pay.** D12 and Q5 count the calendar's challenges. D14, the Ladder and the Capsule do not: their duels can
also meet the day's and week's challenges, at most 1,500 a week on top of any mode (`campaign/calendar.txt`).

No row fails on real data. Three average-band rows sit under the 2,000 floor at normal pace: D12 (1,790), Q5 (1,787)
and the Ladder (1,800). That matches §3's "rematches at normal pace: below the floor". The Capsule's ceiling sits at
19,920 an hour, 80 under the fail line. Changing any of these is an owner decision. The harness changes no DP.

**Mutants.** `--band-break <id,...>` (or `BAND_BREAK=<id,...>`) turns on a row's mutant. Each pays the mode over twice
its ceiling through a game input, and fails its row. Every `--band-break` on the command line is read, and they add up
with `BAND_BREAK`. The run fails on any of these:
- an unknown id;
- a flag with no value (last, or followed by another flag);
- a value or a `BAND_BREAK` that names no id;
- a mutant whose row did not run under that `--only`.

No automated check asserts that a mutant run fails: a person runs it and reads the exit code and the FAIL line.
- `d12`: the rematch win paid 2,000 in the reward the Scorebook reads. It also fails D12's "the close-up player's DP
  an hour stays below the full-day player's" row. At 2,000 a win the win rate outweighs the calendar: the close-up player
  calls every duel and wins more often, and the full-day player's extra pay is the calendar's, which no longer
  outweighs that. No other row fails.
- `d14`: the champion's pay 10,000 higher in `AlleyEconomy.OpenPay`, the table `Brackets.PayFor` reads, for the best-case
  run only.
- `q5`: the rematch win raised to 450 in the reward `Circuits.Record` hands back. The extra is paid through
  `Circuits.PayDuel`, and the Scorebook's repeat pay reads the raised win. It applies on both saves, so Q5's twin check
  holds.
- `ladder`: the same at 450 on `Ladder.Record`'s reward. It reads 10,200 an hour and fails. Without the Scorebook's
  repeat pay it would read 5,400 and only warn.
- `c12`: pay-max 30,000 and Tape 4's 5-0 extra 2,000 higher, in a copy of the capsule data. `--capsule-break c12` (or
  `CAPSULE_BREAK=c12`) does the same, with the same banner and `[mutant on]` tag.
- `ladder-empty`: the Ladder's farms play no duel, as if `Ladder.Record` refused every challenge. The row measures
  nothing and fails.

D12's row places its win pay itself, from the `Circuits.RepeatWinDp` constant: no `Circuits.Record` runs in it. So its
mutant changes the harness's own sum (and the reward the Scorebook reads), and a change to `Circuits.Record`'s logic
would not move the row. Q5 and the Ladder do go through `Record`.

The rematch pay itself is a compile-time constant (`Library.RepeatWinDp`, read by `Circuits` and `Ladder`), so no data
file can raise it. The q5 and ladder mutants raise it in the reward the game's `Record` returns. The Scorebook's repeat
pay is capped at the win's DP, so a richer `accomplishments.txt` alone cannot reach the line.

**D14 and the alley file.** The game pays the Open from `AlleyEconomy`'s knobs (`Brackets.PayFor`, `FinishFor`). The
`pay:`, `finish:` and `entry:` lines in `campaign/alley-events.txt` are only checked against them (`BackAlley`'s
problems). D14 adds a row that fails when the file and the code disagree. Editing the file alone does not move the
game's pay, so it does not move the band row either.

**The old flag.** The 5,240 DP/h flag ("a repeatable farm above twice a champion lap", CALENDAR-ECONOMY §3) was never
in code. D14's inline 20,000 and C12's local 10,000 ceiling now read the table. The docs that still quote 5,240
(CALENDAR-ECONOMY §3, CAPSULE-PAY-PROPOSAL §3) are dated design notes and were left as written.
`--arbitrage --only Ladder` is new: the Ladder's loops and its band row alone.
