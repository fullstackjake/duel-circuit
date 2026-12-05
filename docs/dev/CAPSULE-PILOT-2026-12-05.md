# Gus's Time Capsule (JAK-54): the pilot, 2026-12-05

The pilot of [CAPSULE-SPEC-2026-11-30.md](CAPSULE-SPEC-2026-11-30.md) section 6, run as stage T0 with no change to the
game. **Verdict: go. The CPUs play sealed piles well enough to build the mode as designed; no rung of the fallback
ladder applies.** Every number below is measured unless it says guess. The build spec is
[CAPSULE-BUILD-SPEC-2026-12-05.md](CAPSULE-BUILD-SPEC-2026-12-05.md).

## What ran

- 24 sealed decks from box c2002 (LOB, MRD, MRL, 4 packs each) and 12 from box c2020 (ETCO, ROTD, PHRA), made by a
  scratch tool through the real `PackCatalog.Open` and `AutoDeck.Build` (`Banlist.None`), kept only if they pass the
  buildable gate (Level pass section 2). c2002 rejected 1 pile of 25 (under 40 playable cards); c2020 rejected 0 of 12.
- Each deck played 300 duels, both seats at skill 1.0 with the turn planner and no playbook (`--rate-decks --skilled`'s
  bot), prompt cap 6,000: c2002 twice (seeds 1 and 2, 3,600 duels each), c2020 once (seed 1, 1,800 duels). 9,000 duels,
  3 h 22 min, 01:12 to 04:34, one run at a time on a 10-core Apple-silicon Mac.
- Core `ocgcore` 11.0, CardScripts `5b613bfc`, repo `main` at `8043c61`.

## Results against "a box passes"

| Measure | c2002 seed 1 | c2002 seed 2 | c2020 seed 1 | Threshold | Verdict |
|---|---|---|---|---|---|
| Engine errors | 0 of 3,600 | 0 of 3,600 | 0 of 1,800 | ≤ 1% | Pass |
| Prompt-cap timeouts | 0 (most prompts in a duel: 1,893) | 0 (1,715) | 0 (2,099) | ≤ 1% | Pass |
| Draws | 0 | 0 | 0 | ≤ 2% | Pass |
| Mean turns (median 11 in all three) | 14.5 | 14.6 | 13.4 | ≤ 22 | Pass |
| Duels at 40+ turns | 4.1% | 4.5% | 2.8% | ≤ 5% | Pass; c2002 is close to the limit |
| Duels at 22+ turns (no threshold) | 13.8% | 13.5% | 9.8% | | |
| Longest duel | 72 turns | 72 | 72 | | |
| Rating spread, SD (online Elo / fit) | 134 / 121 | 116 / 108 | 91 / 87 | ≥ 50 | Pass |
| Odd/even halves of one run, online Elo | r 0.95, 2 of 24 over 85 | r 0.90, 3 of 24 | r 0.83, 2 of 12 | r ≥ 0.7, ≤ 10% of decks over 85 | r passes; the count fails in seed 2 (12.5%) and c2020 (16.7%) |
| Odd/even halves of one run, maximum-likelihood fit | r 0.96, 0 of 24 | r 0.93, 1 of 24 | r 0.92, 1 of 12 | the same | Pass |
| Going first wins | 49.1% | 50.4% | 49.6% | | No first-player edge |
| CPU seconds a duel (mean / 95th / longest) | 4.6 / 12.3 / 31 | 4.6 / 12.4 / 29 | 6.3 / 14.1 / 198 | | |
| Duels an hour, as run | 3,257 | 3,304 | 1,546 (only 6 duels a round) | spec's guess 3,000-4,000 | In range for c2002 |

**Two-run reliability on c2002** (the same 24 decks, seeds 1 and 2):

| Rating method | r | Mean difference | Largest | Decks over 60 | Decks over 85 | Verdict |
|---|---|---|---|---|---|---|
| Online Elo, what `--rate-decks` prints | 0.90 | 50 | 120 | 8 of 24 | 3 of 24 (12.5%) | Fails "≤ 10% over 85" by one deck, and fails the two-run "over 60" rule |
| Maximum-likelihood fit of the same duels | 0.98 | 22 | 68 | 1 of 24 | 0 of 24 | Pass |

The duels are fine; the online Elo is the noisy part (it depends on the order results arrive in). The fit's standard
error is 22 Elo a deck at 300 duels, and 16 with both runs pooled. This is what the capsule spec planned: the vault is
rated with the fit, never with `--rate-decks`.

**c2020** has one seed, so there is no two-run number for it; its odd/even halves under the fit pass (above).

## What the pilot can't settle

| Gate | Why not | Settled by |
|---|---|---|
| Idle Main Phase turns ≤ 5% | No detector exists | T3's audit finding |
| Each pile beats a random pilot in ≥ 90% of 40 duels | Not run (not in the pilot's recipe) | T3 |
| Missed lethal ≤ 1% | The audit can't take a deck folder yet | T3 |
| The fit as built | The pilot's fit is a scratch script on the logged duels, not the harness code | T2 |
| The sealed builder's gain | The builder doesn't exist; these piles are plain `AutoDeck.Build` | T2 with T1's builder |
| `--capsule-sim` mean of 2.8-3.3 wins | Needs the rules and a rated vault | T5, T6 |
| Anything about humans | No human played | A playtest |
| The other six boxes | Not run | T6 |

## Verdict

**Go.** On both the easiest era and the one the design feared most, skilled CPUs finish every duel, in normal
lengths, with no errors, and the piles differ enough in strength (SD 87-121 against the 50 needed) for the pairing
windows to work. The pairing model assumed a spread of 100 and a rating error of 25; measured 87-121 and 22.

- **Fallback ladder:** none applies. Rung 2 (a stricter curve) is the one to watch for c2002, whose long-duel share is
  4.1-4.5% against a 5% limit on 24 piles; 48 piles could land either side.
- **c2020 did not fail,** so nothing is cut: all eight boxes stay candidates and the ticket's "at least four at launch"
  looks safe. It still has to pass its full run, and its piles carried 15-card Extra Decks that the plain builder
  doesn't check for summonability.
- **Plan change the numbers force:** `--capsule-rate` must not copy `--rate-decks`' loop (it waits for each round's
  slowest duel: about 4 of 10 cores busy), and must use the fit.

## Two things the pilot turned up

1. **A pile's first/second split is noise.** Going second minus going first, per deck: SD 2.8 points in c2002 and 5.1
   in c2020, both *below* the sampling noise of the measurement (4.1 and 5.8), and c2002's seed-1 and seed-2 splits
   correlate at −0.27. Level 2's rule ("every CPU calls the toss, using both decks' splits") would have the CPU call on
   noise and would cost the player about nothing in these two boxes, not the Road's 4.5 points. See build spec, owner
   decision 3.
2. **CPU think time has a long tail in c2020:** one 30-turn duel took 198 CPU seconds, two more over 60. Mean 6.3 s a
   duel is fine. Whether a player would wait on single turns is not known (nobody watched a duel).

## Deviations from the recipe

1. **The runs used a scratch copy of `--rate-decks`' loop, not the flag itself.** The flag prints no draws, no timeouts
   and no turn distribution, and counts a timeout as a draw. The copy (`build/capsule-pilot/tool-src/Program.cs`, mode
   `rate`) is the same loop line for line, plus one CSV row a duel. Checked: on 10 rounds with seed 1 the real flag and
   the copy print the same 24-row table, digit for digit (`equiv-flag.log`, `equiv-tool.log`); and the full run's first
   120 duels match that 10-round run's row for row (winner, turns, prompts).
2. **The generator applies the buildable gate** (the recipe doesn't say so; the vault will).
3. **The maximum-likelihood fit, the first/second analysis and the CPU-time numbers are extras** from the logged duels
   (`analyse.py`).
4. No harness flag was added and no game file changed.

## Files (uncommitted, under `build/capsule-pilot/`)

`tool-src/` (the scratch tool) and `tool/` (built); `root-c2002/`, `root-c2020/` (each `decks/*.ydk`, `pools/*.txt` with
the 12 opened packs, a `vendor` link and a harness copy in `bin/`); `gen-*.log`; `c2002-seed1.csv/.log`,
`c2002-seed2.csv/.log`, `c2020-seed1.csv/.log`; `equiv-*.log`; `analyse.py`; `run-pilot.sh`; `chain.log`. The harness
build is `build/bin/capsule-pilot`.
