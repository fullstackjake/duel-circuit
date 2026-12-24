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
