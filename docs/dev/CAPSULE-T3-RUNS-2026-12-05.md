# Gus's Time Capsule (JAK-54): stage T3's runs, 2026-12-05

Stage T3 built `--capsule-audit` ([build spec](CAPSULE-BUILD-SPEC-2026-12-05.md) 3.5, "Fixed at T3"), then ran it on
two boxes. Every number here is measured unless it says guess. One run at a time on a 10-core Apple-silicon Mac from
its own harness copy; core 11.0, CardScripts `5b613bfc`; vaults made with `--capsule-vault <box> --date 2026-12-05`
(48 pools, builder `sealed-2`), kept in scratch, none committed. Seats: skill 1.0 with the planner and no playbook.

## 1. The two trial audits (defaults: 500 audit duels, 48 x 40 random-pilot duels, seed 1)

| Gate | Limit | c2002 | c2020 |
|---|---|---|---|
| Idle Main Phase turns | <= 5% of counted turns | 6 of 6,594, **0.1%**, pass | 40 of 5,974, **0.7%**, pass |
| Missed lethal | <= 1% of audit duels | 0 of 500, pass | 0 of 500, pass |
| Random pilot: piles winning >= 90% of 40 | >= 46 of 48 | **46**, pass (on the limit) | **46**, pass (on the limit) |
| Engine errors | <= 1% | 0 of 2,420, pass | 0 of 2,420, pass |
| Timeouts | (information) | 0 | 0 |
| Mean turns (audit / pilot) | (information) | 13.2 / 11.4 | 11.9 / 9.6 |
| Held-summon turns | (information, no gate) | 12 of 6,594, 0.2% | 286 of 5,974, 4.8% |
| Wall time | | 11 min 20 s (12,801 duels an hour) | 46 min 47 s; 23 min 22 s for the first 2,400 duels |

The piles under 90% against the random pilot: c2002 pile 1 (35 of 40) and pile 46 (34); c2020 pile 35 (33) and
pile 39 (34). One more miss in either box would flag it; with 40 duels a pile, a true 93% pile misses about one time
in six (guess from the binomial), so this gate is noisy at its edge.

c2020's wall time is one duel: an audit duel between piles 29 and 35 (32 turns, 1,008 prompts) took 2,365 seconds on
its own. The next slowest took 274 seconds. c2002's slowest took 42 seconds.

## 2. Are the idle turns real?

The independent test pass replayed 11 flagged turns by hand (all 6 of a 400-duel c2002 run, 5 of 15 of a 200-duel
c2020 run) with its own narrator: **11 truly idle by the rule, 0 false.** It also read 13 unflagged turns where a
Level 4 or lower monster stayed in hand: each had a play, rightly unflagged. The code review replayed one more and
agreed. Nobody read the other 29 c2020 turns of the trial run by hand.

**c2002: all 6 are turn 1, going first, empty fields, and Upstart Goblin is in the hand every time.** The CPU answers
its first prompt with "end turn": no summon, no Set, no Goblin. Five of the six:

| Game, turn | Pile | Hand |
|---|---|---|
| 159, turn 1 | 22 | Giant Soldier of Stone, Cyber Jar, Upstart Goblin, Whiptail Crow, Winged Dragon, Guardian of the Fortress #1 |
| 167, turn 1 | 25 | Flash Assailant, Giga-Tech Wolf, Remove Trap, Upstart Goblin, Magical Labyrinth |
| 13, turn 1 | 26 | Heavy Storm, Upstart Goblin, The 13th Grave, Flash Assailant, Man-Eater Bug |
| 176, turn 1 | 41 | Beaver Warrior, Upstart Goblin, Uraby, Time Wizard, Upstart Goblin |
| 132, turn 1 | 22 | Destroyer Golem, Upstart Goblin, Witch of the Black Forest, Terra the Terrible, Upstart Goblin |

**c2020: every one of the 40 offers was Machina Resavenger (28) or Gouki Iron Claw (19); in 29 of 40 the CPU's own
field was empty.** Five:

| Game, turn | Pile | Board (own vs theirs), LP | Hand |
|---|---|---|---|
| 318, turn 11 | 1 | 0 vs 3 monsters, 700 vs 7900 | Soldier Gaia the Fierce Knight, Ancient Warriors - Fearsome Zhang Yuan, Link Burst, Gouki Iron Claw, Infernity Paranoia |
| 435, turn 7 | 4 | 0 vs 2, 4900 vs 8000 | Gouki Iron Claw x2, Link Burst x2, Noctovision Dragon |
| 294, turn 16 | 5 | 0 vs 2, 300 vs 7500 | King Beast Barbaros, Machina Resavenger, Curse of Dragon, the Cursed Dragon |
| 33, turn 6 | 9 | 0 vs 2, 4200 vs 8000 | Myutant Arsenal, Myutant Blast, Machina Resavenger |
| 352, turn 9 | 14 | 0 vs 1, 7000 vs 6400 | Noctovision Dragon, Gouki Iron Claw, Link Burst |

Both cards have an effect that works from the hand (guess at the cause: the CPU's card roles mark them as cards to
keep in hand, so it never Normal Summons or Sets them, even as a blocker). Nobody traced the CPU code.

The full lists: `build/capsule-t3/c2002/audit-seed1.idle.txt`, `build/capsule-t3/c2020/audit-seed1.idle.txt`
(uncommitted scratch).

## 3. What the numbers do and do not say

- No gate fails, so no rung of the capsule spec's fallback ladder applies to either box.
- The idle rule is strict: a turn with any play is not idle. c2020's held-summon share (4.8%) is the wider view:
  turns where a free Normal Summon was passed up while something else was played. It has no gate; some of it is
  right play.
- Two seeds were not compared: each box has one audit run.
- The six boxes between 2002 and 2020 are not measured.

## 4. For the owner

Neither is needed for a box to pass. Both are CPU play, and CPUs play at full strength, so a fix is to how the CPU
plays, never a handicap. Nothing was tuned.

1. **The turn-1 pass with Upstart Goblin in hand** (c2002: 6 times in 500 duels, about 1 duel in 80). A plain CPU
   bug: it affects any deck with that card, in every mode. Recommended: file it and fix it in the CPU, then rerun
   `--capsule-audit c2002` and the usual bot comparison.
2. **Machina Resavenger and Gouki Iron Claw kept in hand on an empty field** (c2020: 40 turns in 500 duels).
   Recommended: file it; look at it after the boxes are measured, since it moves a few turns in a hundred duels.
3. **One c2020 duel took 39 minutes.** In the game a human sits opposite such a CPU. Recommended: T6 lists every
   duel over two minutes per box, and U1 does not ship before the slowest are looked at.

## 5. Checks behind this stage

One code review (Opus): 8 findings, 1 confirmed bug (a Special Summon onto the opponent's field was not a play) and
1 confirmed test gap, fixed in one round with 6 lesser points; one left as a known imprecision (an optional trigger
picked from a forced chain list). One independent test pass (Opus): no defect; 49 self-test rows, 36 break names each
failing its row; `--audit --games 60 --seed 1` the same before and after (sorted lines; 22 findings in 15 games).
The stop-and-resume and run-twice checks were done by the architect, not independently: a 196-duel run killed after
20 seconds and resumed, the same run uninterrupted, and a third run gave identical rows apart from the time column
and the same report.
