# Gus's Time Capsule: paying players (Economy Designer, 2026-12-23)

Design only, no code. Answers the owner (2026-12-23): "Let's look into paying players. I'd argue this is one of the more
difficult game modes because of the nature of randomness. You can't brute force your way with a perfect deck."
Read beside [CAPSULE-ECONOMY-2026-11-30.md](CAPSULE-ECONOMY-2026-11-30.md) (why it pays nothing),
[CAPSULE-BUILD-SPEC-2026-12-05.md](CAPSULE-BUILD-SPEC-2026-12-05.md) §3.7 and §5 (the count and the guards) and
[CAPSULE-T6-RUNS-2026-12-12.md](CAPSULE-T6-RUNS-2026-12-12.md) (the measured boxes). `Camp/` = `src/Ygo.Engine/Campaign/`,
`Har/` = `src/Ygo.Harness/`, `Uni/` = `unity/Assets/Scripts/`.

**(model)** = the `--capsule-sim` Elo model on the shipped vaults (no duels played). **(guess)** = an assumption.
**(measured)** = a run whose output is quoted.

## Revised 2026-12-23: rescaled to the owner's bands

The owner set targets later the same day, and they are decisions. End-game modes pay 2,000-10,000 DP an hour,
depending on skill and setting. Losing is OK and should still pay a little. Finishing all five rounds is rewarded. Lump
sums are counted apart. See [ECONOMY-TARGETS-2026-12-23.md](ECONOMY-TARGETS-2026-12-23.md). This section replaces the
options and decisions below. The facts in §2 (today's cost, the record distributions, the 70-minute sitting) and the
unmeasured list in §5 still hold.

### R1. Summary

- **Each round pays as it lands.** A win pays more at higher tapes. A loss that was played out pays a little.
- **The finish pays a bonus** for every round that was played out. It is paid only when round 5 is settled.
- **A winning night pays a prize.** 4 or more wins pays a large prize, and a 5-0 pays an extra on top.
- **Gus holds a deposit** beside the seat. He returns it when round 5 is settled. Leaving the box early loses it. This
  stops strong players from quitting after a loss to fish for a 5-0 (R5).
- **The result, at a 70-minute sitting (model):**
  - A par player makes **about 2,000-2,400 DP an hour at every tape**, so pushing up is never a trap.
  - A player 200 Elo above par makes about **6,500** an hour at Tape 4, and one 300 above makes about **8,600**.
  - No sitting can pay more than **18,100** (a 5-0 at Tape 4). At the 50-minute floor that is at most **19,900 an hour**,
    under the 20,000 flag (2× the end-game ceiling).

### R2. The table

| Tape | Seat (kept) | Deposit (held, back at the finish) | Each win | Each played loss | Finish bonus (all 5 played) | 4+ wins prize | 5-0 extra |
|---|---|---|---|---|---|---|---|
| 0 | 700 | 750 | 600 | 50 | 400 | 900 | 2,000 |
| 1 | 900 | 1,250 | 650 | 50 | 550 | 1,700 | 3,000 |
| 2 | 1,100 | 2,250 | 700 | 75 | 650 | 3,000 | 4,500 |
| 3 | 1,300 | 3,000 | 750 | 75 | 800 | 4,500 | 6,000 |
| 4 | 1,500 | 3,500 | 800 | 100 | 900 | 6,500 | 6,700 |

- **"Played" means the duel ended `Natural`, `TurnCap` or `YataLock`** (`enum DuelEnd`, `Camp/Accomplishments.cs:15`). A
  `Conceded` or `Left` loss is a loss for the record and the seating, but it pays nothing and takes its fifth of the
  finish bonus with it. A draw replays the seat and pays nothing, as today.
- **The finish bonus is paid at the finish** as one fifth for each round played out. Five played rounds get the full
  bonus.
- **The prizes read the record**, whatever the ends: a 4-1 with a conceded loss still gets the 4+ prize.
- **The free seat** (Tape 0, under 700 DP) holds no deposit. It pays nothing as the rounds land. At the finish it pays the
  whole sitting's table less the 700 it didn't charge, never below 0. A forfeit on it pays nothing.
- **A `pay-max 18100` rule** goes in `capsules.txt`: no sitting may pay more (a guard for mods and future tapes).

**What each record pays, all five played (gross, then net after the seat):**

| Tape | 0-5 | 1-4 | 2-3 | 3-2 | 4-1 | 5-0 |
|---|---|---|---|---|---|---|
| 0 | 650 (-50) | 1,200 (+500) | 1,750 (+1,050) | 2,300 (+1,600) | 3,750 (+3,050) | 6,300 (+5,600) |
| 1 | 800 (-100) | 1,400 (+500) | 2,000 (+1,100) | 2,600 (+1,700) | 4,900 (+4,000) | 8,500 (+7,600) |
| 2 | 1,025 (-75) | 1,650 (+550) | 2,275 (+1,175) | 2,900 (+1,800) | 6,525 (+5,425) | 11,650 (+10,550) |
| 3 | 1,175 (-125) | 1,850 (+550) | 2,525 (+1,225) | 3,200 (+1,900) | 8,375 (+7,075) | 15,050 (+13,750) |
| 4 | 1,400 (-100) | 2,100 (+600) | 2,800 (+1,300) | 3,500 (+2,000) | 10,700 (+9,200) | 18,100 (+16,600) |

A played-out 0-5 pays back almost the whole seat but stays a little below it. Throwing duels without conceding therefore
never pays. Any single real win puts the night in profit.

### R3. Expected DP a sitting and an hour

These are averaged over the three boxes' `--capsule-sim` distributions (§2; `grid.txt`, 4,000 runs a cell), with all
five rounds played. The script is `econ/final2.py` in the scratchpad. The first number in each cell is net a sitting,
the second DP an hour at 70 minutes.

| Tape | -100 | **par** | +100 | +200 | +300 | +400 |
|---|---|---|---|---|---|---|
| 0 | +1,614 / 1,383 | **+2,296 / 1,968** | +3,077 / 2,637 | +3,821 / 3,275 | +4,416 / 3,785 | +4,845 / 4,153 |
| 1 | +1,647 / 1,412 | **+2,506 / 2,148** | +3,588 / 3,075 | +4,696 / 4,025 | +5,666 / 4,857 | +6,368 / 5,458 |
| 2 | +1,742 / 1,493 | **+2,829 / 2,425** | +4,235 / 3,630 | +5,786 / 4,959 | +7,073 / 6,063 | +8,091 / 6,935 |
| 3 | +1,631 / 1,398 | **+2,835 / 2,430** | +4,574 / 3,921 | +6,690 / 5,734 | +8,597 / 7,369 | +10,110 / 8,665 |
| 4 | +1,559 / 1,336 | **+2,830 / 2,425** | +4,877 / 4,180 | +7,535 / 6,459 | **+10,024 / 8,592** | +12,038 / 10,318 |

- **The best tape is Tape 4 from +100 upward.** At par, Tapes 2-4 are within 5 DP an hour of each other. A par player
  loses nothing by pushing and gains nothing by it either. Below par, every tape pays 1,340-1,490.
- **At 50 minutes**, the best tape gives 2,090 / 3,401 / 5,852 / 9,042 / 12,029 / 14,446 an hour from -100 to +400.
- **The ceiling:** a 5-0 every sitting at Tape 4 nets 16,600. That is 14,229 an hour at 70 minutes and 19,920 at 50.
  The pay-max bounds it, whatever the pace.
- **Against the band** (end game, 2,000-10,000): par sits on the floor, +300 near the ceiling, and nothing reaches the
  20,000 flag.

### R4. Telling a played loss from a conceded one

- `CapsulePlay.RecordDuel(Profile, Capsules, int winner)` (`Camp/CapsulePlay.cs:441`) gets only the winner today. It needs
  the end as well: `RecordDuel(Profile p, Capsules data, int winner, DuelEnd end)`.
- The Unity call (`Uni/CampaignState.Capsule.cs:82`) passes the duel's end, the same value the Scorebook gets.
  `SettleLive` and `Forfeit` settle a live duel as `Left`.
- The run must remember which losses were played, so that the finish bonus survives a save and load. **Write a conceded
  or left loss as `C` in `Results`.** It counts as a loss everywhere that reads `Results`. Old saves hold only `W` and `L`
  and load unchanged. Every reader of `Results` and the Log must learn `C`.
- **Effect on loss pay:** only a played loss pays (50-100) and counts toward the finish bonus. Conceding a round costs at
  most 100 + 180 = 280 at Tape 4 against playing it out. That is about what 8 minutes of play is worth at par, so
  conceding a hopeless position is the player's call. It never earns.

### R5. Forfeits, the deposit, and what is kept

- **A forfeit before round 5 is settled** loses the seat and the deposit, and gets no finish bonus and no prize. **The
  per-round pay already landed is kept (recommended).** Each was a played duel paid as it landed. Taking it back would
  need a `Spend` under a source kind and a second path. And keeping it never makes leaving better than staying.
- **Why the deposit.** Without it, the 5-0 extra makes "quit after the first loss and buy a new seat" the best play for
  anyone 200 or more Elo above par, at every tape. The walk in `econ/forfeit2.py` (the pairing's offsets and clamps,
  Gus at about 0.33) runs on this table without the deposit. It finds that at +200 and above, restarting beats playing
  on per duel after any early loss: 6 states at Tape 0 and 17 at Tape 4, `L` and `LL` among them. Skilled players would
  never finish, the opposite of the owner's "finishing should be rewarded".
- **With the deposit** (`econ/final2.py`), restarting never beats playing on, at any tape, from any state, for gaps up
  to +300. At +400 there is one state at each tape where it does. A player that strong earns about 10,300 an hour either
  way.
- **What a forfeit costs:**
  - forfeit after round 1 lost: -1,400 / -2,100 / -3,275 / -4,225 / -4,900 at Tapes 0-4;
  - forfeit from 4-0: +950 / +450 / -550 / -1,300 / -1,800, against +3,050 to +9,200 for playing round 5 and losing it.

### R6. Worst cases (all exact from the table)

| Case | Net a sitting, Tapes 0-4 |
|---|---|
| **Five concessions or quits** (the capsule finishes and the deposit comes back) | **-700 / -900 / -1,100 / -1,300 / -1,500**, the seat. Free seat: 0 |
| Forfeit at any point before round 5 | the seat plus the deposit, less any landed round pay (R5) |
| A played-out 0-5 (throwing duels) | -50 / -100 / -75 / -125 / -100 |
| One real win and four concessions | -20 / -140 / -270 / -390 / -520 |
| Four wins and one concession | +2,920 to +8,920 (280 less than playing it out at Tape 4) |
| The ceiling: a 5-0 at Tape 4 | +16,600 (14,229 an hour at 70 minutes, 19,920 at 50) |
| **The free seat** | Pays the table less 700 at the finish. Its edge over a paid seat of the same record is never negative and is above 0 only where the table is under the seat: at most 20 with a win, 50 played out, 700 for five concessions; about 0.3-0.5 DP a sitting at par (measured, `--capsule-sim`). It is offered under 1,450 DP, so it can pay more than once in a dip: a 1-4 (500) or a 2-3 (1,050) leaves it open. A free forfeit costs nothing and pays nothing, and fishing (quit after a loss, sit again free) doesn't pay: quitting at the first loss makes 37% less than playing out at par (4% less at +300), and the best quitting policy is at most 4% above playing out (C5f, 14 minutes a round and no build time, the reading kindest to fishing) |

- **Built 2026-12-24 (JAK-153 review):** the free seat's line is no longer a rule. It is derived as Tape 0's seat plus
  its deposit, 1,450 as shipped, so no DP leaves a player with no capsule to play: below 1,450 the free seat, at it a paid
  Tape 0. A `free-below` rule in a mod's file is now a Problem. With the line there, fishing was measured (row above): it
  stays within 10% of playing out, so no guard was added. A paid sitting that can't be seated (an update or a mod left its
  box no pool) returns its deposit when left, under `capsule.deposit.back` in `Forfeit` (a fourth Earn site).
  A saved deposit above its tape's current one (a hand-edited save, or an update that lowered the deposit) is cut to the
  tape's when the rules first read the sitting, and the sitting goes on: only the cut deposit comes back, so no save is
  DP-positive and lowering a deposit never drops a player's open sitting.
- **No pay for not playing:** five concessions pay 0 and lose the seat at every tape. A conceded round earns nothing. A
  forfeit earns nothing and loses the deposit.
- **Draws:** pay 0 and replay, as today. The stretched-capsule calendar case (+200 a week with 48 forced draws) is
  unchanged.
- **The bank:** at +300 on Tape 4, 50 sittings make about +500k, three times the 150k median bank plan. The capsule
  becomes the skilled player's main income. The rarity hunt's prestige tier (ECONOMY-TARGETS §5: 300k+ for a Gem Mint
  10 Starlight) is the sink sized for that. See decision R8-6.

### R7. Guard changes, compared with the first list (§3, Option 1)

- **Ledger kinds.** The first list had one source, `capsule`. Now there are three sources and one more sink:
  - `capsule.round`: wins and played losses, in `RecordDuel`;
  - `capsule.finish`: the finish bonus and the prizes, in `Finish`;
  - `capsule.deposit.back`: the deposit's return, in `Finish`;
  - the new sink `capsule.deposit`, spent in `Start` beside `capsule.entry`.
  `Camp/Profile.cs:904-905` and the "no key starting with capsule is earned" check (`Har/LedgerCheck.cs:674-678`) change
  to "only these three are earned".
- **`CapsuleGuard`** (`Har/LedgerCheck.cs:1083`): `.Earn(` is allowed at exactly three sites, not one (four as built: the stranded sitting's deposit in `Forfeit`, see R6):
  - one in `RecordDuel` (`capsule.round`; never on a draw, never for `Conceded` or `Left`, never on the free seat);
  - two in `Finish` (one for each kind).
  `spendAt` gains `capsule.deposit` in `Start`. Unity capsule files still have no Earn.
- **The step guard** (`Har/Arbitrage.Capsule.cs:216`): DP may rise at a recording step by exactly the win or
  played-loss pay. At the finishing step it may rise by exactly the finish share, the prizes and the deposit. (The first
  list allowed the finish only.)
- **C1** grows from 32 W/L sequences to 243 W/L/C sequences a tape. Each must pay its table value, and none may pay
  above `pay-max`.
- **C2**: a forfeit at every point earns nothing more and loses the deposit. The live round-5 settle counts as `Left`:
  no loss pay, but the finish, the prizes and the deposit return are paid.
- **C5**: the free seat holds no deposit and pays only at the finish, the table less 700.
- **C9**: the `c9` break narrows to "earns other than the table's round pay at a recording, or the table at the finish".
- **C11** (new, as before but wider):
  - five concessions lose exactly the seat at every tape;
  - a played-out 0-5 is DP-negative;
  - a `C` pays nothing;
  - restarting never beats playing on per duel up to +300 (the walk, as a harness row over the pairing's Elo model).
- **C12** (new): the band row (ECONOMY-TARGETS §6). `pay-max` at a 50-minute sitting must stay at or under 20,000 an
  hour.
- **Save:** the run gains `Deposit` (a new save line: `IdFields` or `KeysWithoutIds`, `--renumber-test`) and the `C`
  letter. An old open run loads with deposit 0. It gets round pay for the rounds left, plus the finish bonus and the
  prizes.
- **`Har/CapsuleSim.cs:331, 505, 654`**: DP moves by -seat - deposit + round pay + (finish, prizes and deposit, if
  finished). `Har/CapsuleTest.cs` (:679, 785, 855, 1138, 1182): the three kinds equal the table.
- **Unity and text** (unchanged from the first list): the house rule (`Uni/CampaignScreen.Capsule.cs:586`), the app
  check's step 18 (`Uni/DuelController.CapsuleCheck.cs:196`, 616), the results screen's pay line, plus a deposit line on
  the seat-buying screen.

### R8. Owner decisions (recommendation first)

**Decided (owner, 2026-12-23): every recommendation below, as written (R2's table, the deposit, played losses only,
forfeits keep landed round pay, the free seat at the finish only, no weekly cap, no stunts in capsule duels, open
sittings finish under the new table with deposit 0).**

1. **The shape.** **Round pay plus a finish bonus plus a 4+ prize and a 5-0 extra, with a deposit (R2,
   recommended).** The other choices:
   - the same without the deposit: skilled players learn to quit after a loss (R5);
   - the first proposal's pay by record alone: par about +330 a sitting, 1,200-1,800 an hour at the top, below the band.
2. **Generosity.** **R2's table: par about 2,000-2,400 an hour, +300 about 8,600, at most 18,100 a sitting
   (recommended).**
   - The cheaper choice drops the 5-0 extra at Tape 4 to 4,000: +300 falls to about 7,800, and the ceiling to 16,700 an
     hour at 50 minutes.
   - The richer choice moves 1,000 from Tape 4's 5-0 extra to its 4+ prize. +300 rises to about 9,000 and par at Tape
     4 to about 2,550. The ceiling stays the same.
3. **Played against conceded losses.** **Only `Natural`, `TurnCap` and `YataLock` losses pay, and conceded losses are
   stored as `C` (recommended).** The other choice pays every loss. That is simpler, but five concessions would get 250-500
   back.
4. **Forfeits.** **Keep the landed round pay, lose the seat, the deposit, the bonus and the prizes (recommended)** /
   take back the landed round pay (a second path, and no gain in safety).
5. **The free seat.** **No deposit, pays at the finish only, the table less 700 (recommended).**
6. **The capsule as the skilled player's main income** (+500k over 50 sittings at +300). **Accept, with the rarity
   hunt as the sink (recommended)** / cap the capsule's pay at 110,000 a calendar week. That cap would touch 2.6% of a
   +300 player's weeks and 15% of a +400 player's, and leave par untouched (7 sittings a week at Tape 4, model).
7. **Stunts in capsule duels.** **None: the capsule passes no `Reward`, and its table already pays for skill
   (recommended)** / pay them with the round pay as the win's DP.
8. **A sitting open at the update.** **It finishes under the new table with deposit 0 (recommended)** / old rules for
   old runs.

**To run after building** (in addition to §5): `--capsule-sim` printing the new pay and net by tape at gaps 0, +200 and
+300 on all three boxes. They must match R3 within ±50. Then `--arbitrage --only Capsule` with C11 and C12. Not
measured: the deposit's effect on how players feel, the share of losses humans concede, the label-pick effect under
this table, and every human Elo gap (still the key unknown).

## Superseded: the first proposal (earlier on 2026-12-23)

Kept for the record. Options 1-3 and the Owner decisions in §4 are replaced by the revised section above. §2 and §5
still hold.

## 1. Summary

Pay the capsule **by the record, once, when the box is shut**, in multiples of the seat's own price: a 2-3 gives half
the seat back, a 3-2 the whole seat, a 4-1 twice the seat and a 5-0 four times the seat. Leaving early pays nothing. The
free seat pays the same table less the 700 it didn't charge.

At par (the Auto-build deck, piloted like a CPU) that turns Tape 0 from -700 a sitting into about **+330**. A player 100
Elo better than par makes about **+780 (670 DP an hour)**. The strongest players climb to the top tapes and make about
**1,200-1,800 DP an hour**. That is below a champion lap (2,620) and the rematch farm (3,350). The pay rewards beating
the pile's par, because the seating already cancels most of the pile's luck.

## 2. What the capsule costs and earns today

**The rules as shipped** (`campaign/capsules.txt:42`; `Camp/CapsulePlay.cs`):
- The entry is 700 + 200 × level (700 / 900 / 1,100 / 1,300 / 1,500), spent under `capsule.entry` (CapsulePlay.cs:127, 168).
- A frame costs 2,500 (`capsule.frame`, :575-581). It needs a 5-0 at that box and level; there is one frame a box,
  re-framed for a higher level.
- The free seat is offered at level 0 with under 700 DP, no capsule open and no alley stake held (:130-131). It makes
  no `Spend` call.
- Five rounds, always played. A draw replays the same seat (:452-456).
- A forfeit refunds nothing and writes no Log entry. The same capsule stays on the shelf (:549-561). A duel left live
  is settled as a loss, and settling round 5 finishes the capsule (:529-541).
- `CapsulePlay` never earns (:39-40). Nothing else earns for the mode, by design: the ledger kind comment says "No
  capsule source exists" (`Camp/Profile.cs:904-905`).
- **The only pay is the count** (owner decision 2026-12-05, "count like the Road"). A capsule takes the day
  (`campaign/calendar.txt:47`). Its duels then reach the day's and week's challenges and the Scorebook's first-time and
  tier pay. Repeat pay can't happen (the context's `Reward` is null). That pay is the same as any day's duels earn, so it
  is not capsule income.

**Measured, `--arbitrage --only Capsule` on this tree** (built to `build/bin/econ-capsule`, 2026-12-23; last line "No capsule
loop is DP-positive or pays."): C10b, one paid level-0 capsule a day for 28 days with first-times used up, has DP
falling **-3,400 / -3,400 / -3,700 / -3,400** a week. That is 4,900 of entries against calendar pay of at most 1,500 a
week (`week-cap 1500`, calendar.txt:36). In other words about **-490 a capsule** once the calendar is added. The same
results as free single duels earned the calendar 7,500 against the capsule's 5,700.

**Record distributions.** These come from `--capsule-sim <box> --level L --runs 4000 --gap G` on the three shipped vaults
(c2002, c2020, c2017), averaged (model). The gap-0 rows match T6's logs (`build/capsule/<box>/t6-sim-model.log`) within
about 1 point. Real duels at level 0 (50 capsules a box) gave means of 3.30 / 2.96 / 3.16 against the model's 3.28 / 3.19 /
3.17 (T6 §1).

| Level, gap | 0-5 | 1-4 | 2-3 | 3-2 | 4-1 | 5-0 | Mean | 4-1 or better |
|---|---|---|---|---|---|---|---|---|
| L0, -100 | 3.3% | 13.7% | 28.5% | 34.2% | 17.2% | 3.1% | 2.58 | 20% |
| **L0, par** | 0.9% | 5.5% | 18.1% | 33.3% | 32.1% | 10.1% | **3.21** | 42% |
| L0, +100 | 0.2% | 1.6% | 7.9% | 25.2% | 41.6% | 23.5% | 3.77 | 65% |
| L0, +200 | 0.1% | 0.4% | 2.9% | 14.3% | 41.4% | 41.0% | 4.20 | 82% |
| L1, par | 0.9% | 6.4% | 21.5% | 36.8% | 27.7% | 6.6% | 3.04 | 34% |
| L2, par | 1.3% | 8.3% | 24.5% | 37.1% | 23.8% | 5.1% | 2.89 | 29% |
| L3, par (Gus round 5) | 1.9% | 11.6% | 30.2% | 35.1% | 17.6% | 3.6% | 2.66 | 21% |
| **L4, par** | 2.4% | 14.9% | 34.1% | 32.5% | 13.9% | 2.2% | **2.47** | 16% |
| L4, +200 | 0.1% | 1.6% | 10.1% | 30.1% | 38.7% | 19.5% | 3.64 | 58% |
| L4, +300 | 0.0% | 0.4% | 4.0% | 19.0% | 42.3% | 34.3% | 4.06 | 77% |

"Gap" is the player's edge over the pile's par in Elo. Par is the Auto-build deck played by a full-strength CPU. +100
is the Level pass's "good builder" row (CAPSULE-LEVEL §3). For scale, at +300 a player wins about 82-85% of rounds 1-4 at
level 4 (model, c2002). Nobody has measured where real humans sit (§5).

**Today's net, per sitting:** -700 / -900 / -1,100 / -1,300 / -1,500 at levels 0-4, whatever the record, plus the
calendar's at most ~214 a day that any day earns. That comes to **-600 DP an hour at Tape 0 and -1,290 at Tape 4**
(70-minute sitting). Over 50 sittings: -35k for a player who stays at Tape 0, -69k for a par player who always
plays the top open tape (model).

## 3. The options

**Time per sitting: 70 minutes (guess).** That is the original economy pass's figure (CAPSULE-ECONOMY §1) and the build
spec's unmeasured "60-80 minutes a capsule" (BUILD-SPEC §8). It covers 12 display-only packs, a build, and five duels at the
game-wide ~10 minutes a duel (ENDGAME-ECONOMY §2, guess). For the worst case I use **50 minutes**: an Auto-build and quick
duels. Sealed duels are short, 11.8-14.4 turns on average (T6 §1). Tape 4 has no Auto-build, so 50 minutes is unlikely
there.

**What the capsule's pay is measured against** (DP an hour):

| Income | DP an hour | Source |
|---|---|---|
| Normal play, first lap | ~9,370 | CALENDAR-ECONOMY §3; DAYTIME-SPEC §8.4 |
| New Game+ early farm (level 40) | ~4,720-4,760 (1.8× a champion lap: "watch") | same |
| Rematch farm, full days, 12 duels an hour | ~3,350 | same |
| Champion lap | ~2,620 | same |
| Rematches at a normal 6 duels an hour (150 a win, `Camp/Library.cs:46`, plus up to 75 repeat pay) | ~900-1,350 | `campaign/accomplishments.txt:31-34` |
| Borrowed Road | a sink: fare 600-2,600 a run (`campaign/road.txt:253`); pays Miles, never DP (Profile.cs:902-903) | |
| Weekend Cup duels | -133 to -2,457 (packs aside); every placement pays below the entry (`campaign/weekend.txt:24`) | DAYTIME-SPEC §8.4 |
| **The flag: a repeatable farm above 2× a champion lap** | **5,240** | CALENDAR-ECONOMY §3 |

### Option 1 (was recommended; superseded by R2): "Gus pays by the record," once, at the finish

| Record | 0-5 | 1-4 | 2-3 | 3-2 | 4-1 | 5-0 |
|---|---|---|---|---|---|---|
| × the seat's price | 0 | 0 | ½ | 1 | 2 | 4 |
| Tape 0 (700) | 0 | 0 | 350 | 700 | 1,400 | 2,800 |
| Tape 1 (900) | 0 | 0 | 450 | 900 | 1,800 | 3,600 |
| Tape 2 (1,100) | 0 | 0 | 550 | 1,100 | 2,200 | 4,400 |
| Tape 3 (1,300) | 0 | 0 | 650 | 1,300 | 2,600 | 5,200 |
| Tape 4 (1,500) | 0 | 0 | 750 | 1,500 | 3,000 | 6,000 |
| Free seat (Tape 0, the table less 700, at least 0) | 0 | 0 | 0 | 0 | 700 | 2,100 |

- Paid once, in `CapsulePlay.Finish`, under a new source kind `capsule`, parallel to `weekend` and `weekend.entry`.
- A forfeit pays nothing, because a forfeit never reaches `Finish`. A round-5 duel settled as a loss finishes the
  capsule and pays the record as it stands.
- No pay for losses or draws.
- Flavour for free: a Tape 0 5-0 pays 2,800, which covers the frame it earns (2,500).

**Net per sitting** (pay − entry; model; calendar not included):

| Tape | -100 | par | +100 | +200 | +300 |
|---|---|---|---|---|---|
| 0 | -32 | **+330** | +744 | +1,138 | +1,457 |
| 1 | -159 | +266 | **+778** | +1,297 | +1,755 |
| 2 | -297 | +191 | +759 | +1,367 | +1,871 |
| 3 | -525 | -4 | +642 | **+1,371** | +2,019 |
| 4 | -752 | -206 | +512 | +1,356 | **+2,144** |
| **Best tape, DP an hour at 70 / 50 min** | -28 / -39 | **283 / 396** | **667 / 934** | **1,175 / 1,645** | **1,837 / 2,572** |

The best tape rises with skill: Tape 0 at par, Tape 1-2 at +100, Tape 3-4 at +200 and above. Each tape has a reason to
exist. At par the top tapes lose a little, which honestly tells the player they are pro tables.

**Against the rest of the game:**
- A par player earns about a third of a normal-pace rematch hour.
- At +100 the player earns about half to two-thirds of a normal-pace rematch hour, with no champion deck needed.
- A +300 player at Tape 4 earns 0.70× a champion lap (0.98× at 50 minutes). That is below the rematch farm.
- At +400 (model) the best is 2,408 an hour (3,371 at 50 minutes), still under the 5,240 flag.

**Over 50 sittings** (~58 hours; model; frames not included), playing the best open tape versus always the top open tape:

| Gap | -100 | par | +100 | +200 | +300 |
|---|---|---|---|---|---|
| Best open tape | -1.4k | +16.6k | +39.3k | +68.4k | +105.4k |
| Top open tape | -23.5k | -4.9k | +27.4k | +68.0k | +105.4k |

Today the same rows are -35k (Tape 0 only) and -69k (pushing). A strong player's 50 sittings make about half of a New
Game+ lap (~222k, ENDGAME-ECONOMY §2).

**Worst cases:**
- **A strong player grinding Tape 0.** Tape 0 is not their best tape. +300: +1,457 a sitting, 1,249 an hour (1,749 at
  50 minutes).
- **The ceiling: a 5-0 every sitting at Tape 4.** +4,500 a sitting, 3,857 an hour at 70 minutes. At 50 minutes it is 5,400
  an hour, at the flag. This needs winning every round, Gus's round included (Gus leaves par at least 0.30,
  `gus-floor`), and a hand build each time, because Tape 4 has no Auto-build. It is a bound, not a play pattern.
- **The free seat.** It pays the table less 700, so it can never pay more than a paid seat's net plus 700.
  - Its real edge over paying is the bad nights it doesn't charge for: **+108 a sitting at par, +219 at -100**, and +13
    at +200 (model).
  - It is only offered under 700 DP. Held stakes refuse it (`AnteLive`), so DP can't be hidden. The first 4-1 or 5-0 lifts
    DP to 700 or more and closes the seat. The free seat therefore gives at most one payout per real dip under 700. To dip
    again the player spends DP at real sinks.
  - Free-seat forfeit fishing (leave at the first loss, sit again free) is the one free retry left. Its best case is about
    80 DP a duel, the same as playing it out (~88). It still closes at the first payout.
- **Forfeit and re-pay.**
  - Each retry costs a full entry and a forfeit pays nothing, so no sequence is DP-positive.
  - An exact walk of the record states (scratch model with the pairing rules' offsets) asked when leaving and re-paying
    beats playing on, per duel spent. At par, only after 0-4. At +200, only after 0-2. A +200 player reaches 0-2 about
    2% of the time.
  - Leaving after a good start is never better: from 3-0 or 4-0, playing on is worth more than any restart.
- **Concede loops.** A concession is a loss. 0-5 and 1-4 pay nothing, so conceding every round loses the entry. Two
  real wins and three concessions lose half the seat. Three real wins and two concessions break even. **Any profit
  needs four real wins against full-strength CPUs.**
- **Draws.** A draw pays nothing and replays the same seat. The stretched-capsule calendar case (+200 in a week with 48
  forced draws, BUILD-SPEC §8) is unchanged.
- **The label choice.** The 3-label shelf is free and labelled before paying. Picking the best-starred label at Tape 0
  gives +460 a sitting against +330 for the first label. The worst-starred label gives +159 (model, `--pick best|worst`,
  three boxes). A +100 skill gap is worth +414. The clamp at the vault's ends makes a weak pile meet relatively stronger
  seats. That is real but small, and it is a choice, not a draw.

**What changes in the guards.** Every place that now asserts "the capsule earns nothing" changes:
- `Camp/Profile.cs:902-905`: add `Ledger.Capsule = "capsule"`, a source, and reword the "No capsule source exists" comment.
- `Har/LedgerCheck.cs`, `CapsuleGuard` (:1083):
  - `.Earn(` (:1097) stays forbidden except exactly one call, `Earn(Ledger.Capsule, …)` in `CapsulePlay.cs|Finish`. Add an
    `earnAt` map beside `spendAt` (:1125).
  - The probe gains forbidden forms: an Earn in `Finish` under another kind, a second Earn in `Finish`, `Ledger.Capsule`
    earned in `RecordDuel`/`Start`/`Forfeit`/`SettleLive`, and any Earn in a Unity capsule file.
  - The Unity rules (`CountCareer` sites, no Earn) stay.
- `Har/LedgerCheck.cs`, the rest:
  - `wantSources` (:596-602) gains `Ledger.Capsule`. The mix's level-0 5-0 (:330-359) now earns it (2,800).
  - The check at :674-678 changes from "no key starting with capsule is earned" to "only `capsule` is ever earned; never
    `capsule.entry` or `capsule.frame`".
  - The step-by-step proof (:364-439) allows exactly the table at the finishing step.
- `Har/Arbitrage.Capsule.cs`:
  - **The step guard's `capsule` rule** (:216): DP may rise only at a step that finishes a capsule, by exactly the table
    value, under `capsule`. Compute the table from the `capsules.txt` rules, never from `CapsulePlay`, as the prices are
    computed today.
  - **C0b** pins the pay table beside the prices.
  - **C1** asserts each level × 32 result sequences pays its table value once. Draw replays add nothing.
  - **C2**: a forfeit pays 0 at every point. The one exception is the live round-5 settle, which pays the 4-1/x-1 record.
  - **C3**: a quit at round 5 pays once.
  - **C4**: no second pay across a save and load.
  - **C5**: the free seat pays the table less 700, at least 0. "30 rides at 699" stays at 699 only for records of 3-2 or
    worse, and the first 4-1 closes the seat.
  - **C9**: the `c9` break ("a win that earns DP") narrows to "earns anywhere but the finish, or off the table".
  - **C10**: `mayPay` (:1086) gains `Ledger.Capsule`.
  - **C10a** is restated: the seat closes at the first 4-1 or 5-0, and free-seat pay never exceeds the table less 700.
  - **C10b's** "DP falls every week" no longer holds for winning records. Restate it as two rules:
    1. A week of 2-3 or worse records falls by at least half the entries less the calendar's cap.
    2. The twin comparison counts only the calendar's kinds, `capsule` left out.
  - **New C11**: forfeit-and-re-pay never beats playing on from 3-0 or 4-0. No record with a concession is pay-positive
    under four wins.
  - New break names: `pay-twice`, `pay-forfeit`, `pay-free`, `pay-table`.
- `Har/CapsuleSim.cs:331, 505, 654`: the invariant "DP fell by exactly the entry with nothing earned" becomes "DP moved by
  exactly −entry + the table". The sim should print mean pay and net by level, which is this proposal's table measured
  directly.
- `Har/CapsuleTest.cs:679, 785, 855, 1138, 1182` assert no capsule key is earned. Each becomes "only `capsule`, equal to
  the table".
- Unity and text:
  - The house rule "The capsule itself pays no DP, no cards and no tokens" (`Uni/CampaignScreen.Capsule.cs:586`) and its
    app check (`Uni/DuelController.CapsuleCheck.cs:196`) need new wording.
  - The app check's step 18, "no DP moved but the entries" (:616), changes.
  - The results screen needs a pay line. The Scorebook's capsule ledger labels need a third label.
  - The capsule spec's rules 2 and 7 ("no DP payout") and `docs/CAMPAIGN.md` need new wording.
- **Old saves:** no new save line. The run already saves `Free` and `Level`, and the table is read from `capsules.txt`.
  A sitting open at the update finishes under the new table (decision 6). A `capsules.txt` with no `pay` rule pays 0, so
  mods keep today's behaviour.

### Option 2: "A win pays as it lands," plus a 5-0 bonus

- Each win pays 0.4 × the seat, at the result: 280 / 360 / 440 / 520 / 600 at Tapes 0-4.
- A 5-0 adds 1 × the seat at the finish.
- On a free seat, the first 700 of the night's wins go to Gus. The deduction is computed from the record so far, with no
  new save field.

| Tape | -100 | par | +100 | +200 | +300 |
|---|---|---|---|---|---|
| 0 | +44 | **+269** | +519 | +762 | +966 |
| 2 | -93 | +229 | **+571** | +937 | +1,248 |
| 4 | -386 | +18 | +471 | **+977** | **+1,453** |
| **Best tape, DP an hour at 70 / 50 min** | 37 / 52 | 230 / 323 | 490 / 686 | 838 / 1,173 | 1,245 / 1,743 |

- **For:** the results screen shows "+280 DP" after each win, like any duel, and a night cut short still keeps its wins.
- **Against:**
  - It is flatter. It pays volume more than skill: at the best tape a +100 player earns 2.1× par's DP an hour here,
    against 2.4× in Option 1.
  - Tape 4 pays par about even, so pushing is free.
  - It needs two `Earn` sites (`RecordDuel` and `Finish`) and a per-result free-seat deduction. That gives the guards more
    to prove. A forfeit keeps the wins already paid, which is harmless: each was a real win.
- **Worst cases:** the ceiling is +3,000 a sitting (2,571 an hour, 3,600 at 50 minutes). The free seat's edge is +55 at
  par. Over 50 sittings: +13.5k at par, +71k at +300.
- **Guards:** as Option 1, but `Earn` is allowed in two named methods. C2 and C3 must assert that a forfeit or a quit
  keeps exactly the wins already paid. C1 checks per-result pay.

### Option 3 (cautious): "Seat back on a winning night"

- 3-2 gives the seat back (1×), 4-1 gives 1.5×, 5-0 gives 2.5×, paid at the finish.
- The free seat pays nothing, as today.

| Tape | -100 | par | +100 | +200 | +300 |
|---|---|---|---|---|---|
| 0 | -225 | **+48** | **+324** | +553 | +723 |
| 4 | -1,076 | -616 | -30 | +553 | **+1,024** |
| **Best tape, DP an hour at 70 / 50 min** | -193 / -270 | 41 / 57 | 278 / 389 | 544 / 762 | 878 / 1,229 |

- **For:** the capsule stays close to its original sink role for an average player (+2.4k over 50 sittings at par). The
  free seat stays inert.
- **Against:**
  - A good night barely pays.
  - The top tapes lose money below +200.
  - It reads as a refund, which is not the owner's "let's pay players".
- **Worst cases:** the ceiling is +2,250 a sitting (1,929 an hour). The free seat has no edge.
- **Guards:** as Option 1, and C5 stays almost as it is.

### What the original reasons for zero pay say now

CAPSULE-ECONOMY §1-§7 and CAPSULE-CONCEPT §5 gave these reasons:

| Reason then | Now |
|---|---|
| Nothing you pull leaves the table: no card, pack or kept pull (§5) | **Still holds**, untouched. Pay is DP by record, never a card |
| No reward that depends on what you pulled (§6 rule 4) | **Still holds** with a record table. Seating is relative to the pile's par, so pile luck mostly cancels (label choice ±150 DP against +414 for +100 skill). The table is fixed and shown before paying |
| No DP payout, "nothing to win back" beside an alley with stakes (concept §5) | **Weaker than it was.** The game already has paid-entry events that pay by result (Locals, the Weekend Cup, the alley's brackets). Paying on entry multiples is the same act. What keeps it fair is unchanged: the pile is chosen, labelled and fixed before paying, and never rerolled |
| A sink of ~20% of a 280k bank over 40-50 capsules, at the Road's DP an hour (§1, §9) | **No longer holds**, by the owner's choice. Only 3 of 8 boxes ship (T6), the capsule already shares its day with the calendar, and the owner now wants the mode to pay. Option 1 turns a planned ~35-70k drain into -5k (pushing) to +17k (best tape) at par. The frame (2,500 each, at most 15 with re-frames over 3 boxes) and the Album cover stay as sinks |
| The free seat creates 0 DP, so it can't be a farm (§2) | **Needs a new proof.** Option 1 makes it "the table less the seat", bounded and closing at the first payout (above) |
| Zero pay enforced in source: no `.Earn(`, `PayDuel`, `AddExp`, `AddWin` (§4) | **Still holds, with one named exception:** one `Earn` in `Finish`. No `PayDuel`, EXP, character wins or `DuelsPlayed`, so grading, the used market and drops stay untouched |
| No refund kind, ever (§8) | **Still holds.** Pay is a source for a result, not a refund. A forfeit still refunds nothing |

### What the pay rewards: skill against volume

- **Skill on a random pool.** Seats are centred on the pile's par, so a weak pile meets weak seats and a strong one meets
  strong seats. The pile is part of the puzzle, not the payout. What moves the record is the player's edge over the
  Auto-build deck: a better build from 108 cards and better play.
  - Under Option 1 each +100 Elo adds about +450 to +770 a sitting at the best tape, growing with skill.
  - The best label of three adds about +130.
  - A 300k bank or a champion binder adds nothing.
  - This is the owner's point: the capsule is the one mode where brute force can't buy the result. Circuits pay a
    champion deck 35 wins of 35 against the weakest seat (CAREER-ECONOMY §5).
- **Volume.** Pay still scales with sittings at a fixed skill, as every duel income does. A convex table (Option 1) makes
  volume pay well only for a player who beats par. A par grinder earns about 280-400 an hour, a third of normal-pace
  rematches. Option 2 pays volume more evenly. Option 3 pays it least.
- **Variance.** Duel luck stays: at par, a Tape 0 night pays 0 about 6% of the time and 2,800 about 10% of the time. The
  convex table makes that swing larger than Option 2's. The owner's "nature of randomness" argues for paying the mode at
  all. It also argues against a 5-0-only prize: Option 1's 2-3 and 3-2 steps keep an ordinary night from paying nothing.

## 4. Owner decisions (superseded by R8)

1. **Pay capsule players?** **Yes, by the record (Option 1)** / per win plus a 5-0 bonus (Option 2) / seat back on a
   winning night (Option 3) / keep zero pay (today: -700 to -1,500 a sitting).
2. **How generous (Option 1's multiples for 2-3 / 3-2 / 4-1 / 5-0).**
   - **½ / 1 / 2 / 4 (recommended)**: par +330 at Tape 0; best +300 is 1,837 an hour.
   - ½ / 1 / 2.5 / 4: about +110 more at par; best +300 is 2,109 an hour.
   - ½ / 1 / 2 / 3.5: about 40 less at par; best +300 is 1,617 an hour.
3. **The free seat.** **Pays the table less the 700 it didn't charge, never below 0 (recommended)**: an edge of +108 a
   sitting at par, closing at the first payout. Other choices:
   - pays nothing, as today: a broke player's 5-0 earns nothing.
   - pays the full table: no. Its edge would be +700 a sitting for anyone who stays under 700 DP.
4. **Leaving early.** **A forfeit pays nothing (recommended)**: one `Earn` site, and it matches the code, where a forfeit
   writes no Log. The other choice pays the record so far as if the rest were losses. That removes the penalty for leaving
   but needs a second pay path.
5. **Losses and draws.** **Pay nothing (recommended)**: this keeps every concession loop at a loss. The other choice is a
   circuit-style 50 a loss. Five fast concessions would then return 250 of the seat, and the guards would need a
   concession rule.
6. **A sitting already open when the update lands.** **It finishes under the new table (recommended)**: no migration, and
   the player paid the same entry. The other choice is a stamp on new sittings only: a new save field, `--renumber-test`.
7. **Higher tapes losing a little at par** (Tape 4: -206 a sitting). **Accept (recommended)**: they are for players who
   beat par, and each tape is someone's best. The other choice is steeper multiples at Tapes 3-4.
8. **The capsule's role in the bank.** **Accept that it becomes a small source** (+17k at par, +105k at +300 over 50
   sittings), with frames and the cover as its sinks (recommended). The other choice is Option 3, which keeps it near even
   for an average player.

## 5. Not measured, and what a builder must verify

**Not measured:**
- **Where humans sit against par.** This is the key unknown. Every gap row is the Elo model with a shifted pilot; no human
  has played a capsule for these numbers. The Level pass's best-of-K builder study (CAPSULE-LEVEL §8), which would give
  the building part of the gap, was never run. Playtest: a few players' records over about 10 sittings each, read from
  their capsule Logs.
- **Sitting length.** Both the 70 minutes and the 50-minute floor are guesses, and every DP-an-hour number scales with
  them. Read the time from `Start` to `Finish` in QA saves or app logs.
- **Real duels beyond Tape 0.** Only 50 real-duel capsules a box were played, at level 0 (SE 0.13-0.16 wins). Tapes 1-4
  and every gap are model only. The model sat within 0.25 wins of real duels at Tape 0.
- **Only three boxes.** c2008 is held, and four boxes failed (T6). A new box changes the averages a little; the boxes
  differ by under 0.15 wins at par.
- The calendar's interplay comes from the fixture vault (C10b), not a shipped box.
- The forfeit-timing walk used a simplified Elo model of the pairing (offsets and clamps, Gus at about 0.33). It agrees in
  sign with the sim's per-round chances but is not the sim.

**A builder must run and verify (after building the chosen option):**
- `--arbitrage --only Capsule` and the full `--arbitrage`. This means 0 DP-positive, the new C11, and every new break
  name failing its row. Then `--capsule-test`, `--capsule-check`, `--campaign-test` (LedgerCheck and `CapsuleGuard`),
  `--career-test`, `--calendar-test`, `--texts-check`.
- `--capsule-sim <box> --level 0-4 --runs 4000` on c2002, c2020 and c2017 at gaps 0 and +100, with the sim printing mean
  pay and net. The numbers must match this page's tables within ±30 DP. Minutes, Elo model.
- `--capsule-sim <box> --level L --duels --runs 50` for levels 1-4 on one box, as the first real-duel check above Tape 0.
  About 5-15 minutes a level, alone on the machine (the 900 ms planner budget, BUILD-SPEC §7).
- The app checks for the house rules, the results screen's pay line and step 18 (`DuelController.CapsuleCheck.cs`).
- Not to start without the owner: `--capsule-rate` or anything that re-rates a vault (hours). Nothing here needs it.

**Scratch used for this page** (not committed): the grid of 90 `--capsule-sim` runs with `--pick` variants, and the
scripts `model.py`, `final.py` and `forfeit.py`, in this session's scratchpad.
