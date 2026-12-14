# Gus's Time Capsule (JAK-54): stage T6's runs, 2026-12-12 to 2026-12-14

Stage T6 measured all eight boxes ([build spec](CAPSULE-BUILD-SPEC-2026-12-05.md) section 6; gates in the
[capsule spec](CAPSULE-SPEC-2026-11-30.md) section 6, generator limit 15%). Every number is measured. One run at a
time on the 10-core Mac, each inside the shared `build/.unity-lock`, from one harness copy built once
(`build/bin/capsule-t6`); core 11.0, CardScripts `5b613bfc`. Vaults: `--capsule-vault <box> --date 2026-12-12`
(48 pools, builder `sealed-2`, the box's default seed). Rating: `--capsule-rate --per-pair 6 --seed 1` (6,768 duels).
Audit: `--capsule-audit --seed 1` defaults (500 audit duels, 48 x 40 pilot duels). Sim: `--capsule-sim` levels 0-4
on the Elo model (2,000 runs), level 0 with `--rating-error`, `--career 20`, and `--duels --runs 50`. Nothing was
tuned: no CPU, builder rule, gate or pairing number changed.

## 1. Result

**Ships: c2002, c2020, c2017.** c2008 passed every gate but is **held** (section 3). c2004, c2007, c2010 and c2012
fail. Three boxes meet the owner's floor (section 5, decision 1).

| Box | Rejects | Jaccard | Rating SD | Fit error | Halves r / apart | 40+ turns | Errors / timeouts / draws | Idle turns | Missed lethal | Pilot piles held | Sim L0 model / duels | Verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| limit | ≤ 15% | ≤ 0.20 | ≥ 50 | | ≥ 0.7 / ≤ 10% | ≤ 5% | ≤ 1% / ≤ 1% / ≤ 2% | ≤ 5% | ≤ 1% | ≥ 46 of 48 | 2.8-3.3 | |
| c2002 | 11.1% | 0.126 | 116 | 22.2 | 0.93 / 1 | 3.15% | 0 / 0 / 0 | 0.0% (0) | 0.0% | 46 | 3.28 / 3.30 | **PASS** (sim on the band's edge, read inclusive) |
| c2020 | 0% | 0.172 | 109 | 22.0 | 0.94 / 1 | 0.68% | 0 / 0 / 0 | 0.0% (1) | 0.0% | 46 | 3.19 / 2.96 | **PASS** |
| c2017 | 0% | 0.175 | 93 | 21.6 | 0.92 / 2 | 1.86% | 0 / 0 / 0 | 0.3% (24) | 0.0% | 47 | 3.17 / 3.16 | **PASS** |
| c2008 | 0% | 0.165 | 98 | 21.7 | 0.91 / 3 | 0.81% | 0 / 25 (0.37%) / 0 | 0.1% (6) | 0.0% | 46 | 3.14 / 3.14 | gates pass; **HELD** (section 3) |
| c2004 | 0% | 0.159 | 110 | 22.1 | 0.91 / 4 | 0.56% | 0 / 0 / 1 | 0.0% (2) | 0.0% | **45** | 3.20 / 3.18 | **FAIL**: random pilot |
| c2007 | 0% | 0.178 | 90 | 21.5 | 0.89 / 2 | 0.46% | 0 / 0 / 0 | 0.0% (0) | 0.2% | **40** | 3.27 / 3.14 | **FAIL**: random pilot |
| c2010 | 0% | 0.170 | 86 | 21.4 | 0.90 / 3 | 0.99% | 0 / 0 / 0 | 0.7% (43) | 0.0% | **38** | 3.12 / **3.40** | **FAIL**: random pilot, sim (duels) |
| c2012 | 0% | 0.171 | 70 | 21.0 | 0.84 / 2 | 1.17% | 0 / 0 / 0 | 0.0% (1) | **1.2%** (6) | 48 | 3.12 / **2.76** | **FAIL**: missed lethal, sim (duels) |

- Determinism: `--per-pair 1 --seed 1` twice gave 1,128 identical rows (all but the time column) in every box.
- The sim gate has two readings (Elo model, real duels); I took the stricter: both must be inside 2.8-3.3. The real
  duels are 50 capsules (SE 0.13-0.18). Audit errors: 0 of 2,420 in every box; c2008's audit had 5 timeouts.
- Every passing box holds the random-pilot gate at or one above its limit. Its misses are piles at 77.5-87.5%.
- Mean turns 11.8-14.4 everywhere (limit 22). Going first won 47.2-50.0%.

**Sim by level, Elo model (mean wins; Level pass predicted 3.15 / 2.99 / 2.79 / 2.50 / 2.39):**

| Box | L0 | L1 | L2 | L3 | L4 | L0 rating error | L0 career 20 | seats met in the previous capsule |
|---|---|---|---|---|---|---|---|---|
| c2002 | 3.28 | 3.08 | 2.94 | 2.70 | 2.47 | 3.27 | 3.21 | 6.5% |
| c2020 | 3.19 | 3.03 | 2.89 | 2.64 | 2.47 | 3.19 | 3.14 | 10.7% |
| c2017 | 3.17 | 3.03 | 2.85 | 2.61 | 2.42 | 3.17 | 3.12 | 5.0% |
| c2008 | 3.14 | 3.01 | 2.85 | 2.61 | 2.44 | 3.15 | 3.07 | 0.0% |
| c2004 | 3.20 | 3.03 | 2.89 | 2.67 | 2.47 | 3.22 | 3.13 | 11.1% |
| c2007 | 3.27 | 3.06 | 2.94 | 2.69 | 2.50 | 3.27 | 3.16 | 9.7% |
| c2010 | 3.12 | 2.99 | 2.83 | 2.60 | 2.45 | 3.13 | 3.05 | 0.0% |
| c2012 | 3.12 | 2.99 | 2.83 | 2.59 | 2.43 | 3.11 | 3.05 | 1.4% |

The pairing and level numbers in `capsules.txt` were not retuned: every passing box's level 0 sits inside the band and
levels fall by 0.13-0.25 a step. Seat repeats (Level pass target ≤ 6%, not a gate) run from 0.0% to 11.1%; nobody
traced why two boxes read exactly 0.0%.

## 2. Slow duels and wall clock

| Box | Rating duels over 2 min (slowest, s) | Audit over 2 min (slowest, s) | Determinism (each of 2) | Rate | Audit |
|---|---|---|---|---|---|
| c2002 | 0 (48) | 0 (42) | 10 min | 58 min (7,015/h) | 11 min |
| c2020 | 13 (3,255) | 3 (2,364) | 23 min | 2 h 12 min (3,068/h) | 47 min |
| c2017 | 49 (781) | 3 (177) | 28 min | 2 h 35 min (2,618/h) | 25 min |
| c2008 | 20 (13,409) | 5 (3,662) | 37 min | 4 h 11 min (1,616/h) | 1 h 02 min |
| c2004 | 1 (123) | 0 (48) | 8 min | 44 min (9,128/h) | 9 min |
| c2007 | 0 (43) | 0 (17) | 8 min | 45 min (9,002/h) | 10 min |
| c2010 | 0 (73) | 0 (48) | 11 min | 1 h 05 min (6,266/h) | 13 min |
| c2012 | 1 (136) | 0 (54) | 12 min | 1 h 11 min (5,746/h) | 13 min |

Each sim took 2-5 minutes of running and 15-35 minutes with lock waits. The whole pass ran 22:18 on 2026-12-12 to
01:00 on 2026-12-14, sharing the machine with three Unity agents.

## 3. c2008: the slow-duel check (owner decision 2)

All 20 of c2008's rating duels over 2 minutes are prompt-cap timeouts (6,000 prompts, 3-31 turns). A scratch program
(`build/capsule/t6/replay/`, linking the measuring harness; no repository code) replays a rating duel exactly as
`CapsuleRate.Play` does and times every CPU decision. It ran alone under the lock.

- Control: pools 0 vs 8 game 0 replayed to the same winner, 7 turns and 205 prompts as its CSV row; slowest decision
  208 ms.
- **The slowest duel (pools 0 vs 29 game 1, seed 229296669), alone: 3,224 s wall, 31 turns, the prompt cap, as in the
  rating row (13,409 s there under load).** 2,621 Battle Phase prompts and 2,605 select/unselect prompts, all from the
  seat going first; the Battle prompts took 3,213 of the 3,224 s. 2,151 decisions over the 900 ms budget, the longest
  1,899 ms, none over 2 s. No answer was retried.
- **Reading:** a real loop, not contention. One CPU cycles in its Battle Phase, each step over 1 s, until the cap. A
  player facing it would wait close to an hour. So c2008 is held (`ships no`); the CPU was not changed.
- The other four slow duels were not replayed (stopped to give the machine back once the first one settled it).

## 4. Decision 3: level 2's toss rule

**Open: second-seed numbers pending.** The splits are in each vault's `elo` lines (seed 1). The second-seed ratings
needed to say whether they repeat were **deferred until after the usage reset (2026-12-17)**; the owner will be
asked then. The data keeps the spec's default (`level: 2 | ... | toss cpu`). When run:
`build/capsule/t6/seed2.sh <box>` per box (about 1 h for c2002, 2.2 h c2020, 2.6 h c2017), then
`python3 build/capsule/t6/splits.py <box>/t6-rate-seed1.csv <box>/t6-rate-seed2.csv`.

## 5. Owner decisions

1. **Decided (owner, 2026-12-13):** if only three boxes pass, the capsule ships with three. No candidates beyond the
   eight; no gate, builder rule or CPU tuned to pass a box.
2. **Decided (owner, 2026-12-13):** c2008 ships only after a check of its slow duels, replayed alone; if a real player
   would wait, it is held and the CPU is not changed. Result: held (section 3).

## 6. Open

- c2008's Battle Phase loop: a CPU bug for a ticket (pools 0 vs 29, seed 229296669, aFirst 1 reproduces it).
- c2020's slowest duel (pools 29 vs 35 game 3, seed 683041259), replayed alone, stopped at the 20-minute cap after 1,526 of its 1,763 decisions: no loop (a normal prompt mix), but 68 decisions over 900 ms and single Main Phase decisions up to 73 s. A player would wait.
- c2017's slowest duel (pools 5 vs 6 game 4, seed 155865957), alone: 399 s (781 under load), 67 turns, 2,139 prompts, the same result as its row; no loop; 133 decisions over 900 ms, the longest 6.7 s, mostly late in the duel. A player waits a few seconds a move late on, never stuck.
- Decision 3 (section 4). Two seeds were not compared for any gate.
- Not measured: the four boxes that failed were not re-run on another seed (the spec's ladder says a spare, and none
  is left); load effects on later eras beyond the determinism pairs; anything about humans; Windows.

## 7. Files

Repository: `campaign/capsule-vault/c2002.txt`, `c2020.txt`, `c2017.txt` (written by `--capsule-vault --write`, then
`--capsule-rate --write` resuming the finished CSVs with 0 duels; each byte-identical to its measured scratch vault);
`campaign/capsules.txt` (`ships no` to `ships yes` on the three `box:` lines, nothing else); this report; and, with the
coordinating session's go-ahead (2026-12-14), test code in `src/Ygo.Harness/CapsuleCheck.cs` and `CapsuleTest.cs` (section 8).
Scratch, under `build/capsule/<box>/`: `t6-<box>.txt`, `t6-vault.log`, `t6-det1/2.csv`, `t6-rate-seed1.csv/.log`,
`t6-audit-seed1.csv/.log/.idle.txt`, `t6-sim-model.log`, `t6-sim-duels.log`; `c2008/t6-replay.log`. Scripts in
`build/capsule/t6/`.

## 8. The test fix and the checks

Setting `ships yes` failed all four capsule checks: tests assumed no box ships, and fixtures parsed the real
`capsules.txt` with only a c2002 vault, so the real shipping boxes had none. Fixed in test code only (no engine, Unity,
CPU, rule or gate change):
- `CapsuleCheck.OnlyShips(text, box)`: a fixture ships only its own box and sets every other box line to `ships no`.
  Used by `FixtureData` (so the capsule check, `--arbitrage --only Capsule` and LedgerCheck's capsule part) and by the
  capsule check's re-rated-vault row. `CapsuleCheck.HasShippedVault(root, box)`: the vault file exists, loads with no
  problems and is rated.
- `CapsuleTest.cs`: the box-line row and the real-file row now check the real rule (a box says `ships yes` exactly
  when its vault loads and is rated); the unlock row says the real file is open exactly when a box ships; the bad-file
  rows start from a base whose one box line says `ships no`.

**The checks, real tree** (fresh build `build/bin/capsule-t6fix`, each inside the lock, 2026-12-14):

| Check | Last line |
|---|---|
| `--capsule-test` | Capsule test: all 135 checks passed. |
| `--capsule-check` | Capsule check: all 17 checks passed. |
| `--arbitrage --only Capsule` | No capsule loop is DP-positive or pays. |
| `--campaign-test` | All campaign checks passed. |
| `--calendar-test` | All 106 calendar checks passed. |
| `--career-test` | All 105 Career checks passed. |
| `--daytime-test` | All 80 daytime checks passed. |
| `--texts-check` | All texts checks passed. |

**Each fixed row still fails when its feature breaks** (a scratch root with a copied `campaign/`; nothing in the
repository changed):

| Mutation | Result |
|---|---|
| c2008 says `ships yes`, no vault | `--capsule-test` 2 fail (the box-line row: "wrong on c2008"; the real-file row); `--capsule-check` 3 fail |
| c2017 has its vault but says `ships no` | `--capsule-test` 2 fail ("wrong on c2017"; the real-file row) |
| nothing ships, no vaults | `--capsule-test` 135 pass, `--capsule-check` 14 pass, the arbitrage passes: the fixtures don't depend on real boxes |
| `--break unlock` | the unlock row fails (1) |
| `--break parse` | the bad-file row fails (1) |
