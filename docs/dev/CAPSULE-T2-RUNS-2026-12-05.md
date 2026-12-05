# Gus's Time Capsule (JAK-54): stage T2's runs, 2026-12-05

Stage T2 built `--capsule-vault`, `--capsule-rate` and the fit
([build spec](CAPSULE-BUILD-SPEC-2026-12-05.md) 3.5, 3.6 and its "Fixed at T2" block), then ran them. Every number here
is measured unless it says guess. One run at a time on a 10-core Apple-silicon Mac, each from its own harness copy;
core 11.0, CardScripts `5b613bfc`. Both seats skill 1.0 with the planner and no playbook, as the pilot
([CAPSULE-PILOT-2026-12-05.md](CAPSULE-PILOT-2026-12-05.md)). Nothing here is committed as a vault: T6 measures and
ships boxes.

## 1. Trial run: c2002, 48 sealed-builder pools, 6 a pair

`--capsule-vault c2002` (seed 2002) then `--capsule-rate c2002 --per-pair 6 --seed 1`: 6,768 duels, 282 a deck,
07:40 to 08:38.

| Measure | Result | Limit | Verdict |
|---|---|---|---|
| Generator rejects | 6 of 54 piles, 11.1% | ≤ 2% at the time; ≤ 15% since T2b | **Failed** at 2%; passes at 15% (sections 4 and 7) |
| Mean Main-Deck Jaccard | 0.126 | ≤ 0.20 | Pass |
| Engine errors | 0 of 6,768 | ≤ 1% | Pass |
| Prompt-cap timeouts | 0 | ≤ 1% | Pass |
| Draws | 0 | ≤ 2% | Pass |
| Mean turns | 14.0 | ≤ 22 | Pass |
| Duels at 40+ turns | 216, 3.19% | ≤ 5% | Pass |
| Rating spread, SD of the fit | 115 (Elo 1231 to 1734) | ≥ 50 | Pass |
| Halves (each pair's even and odd games), r | 0.93 | ≥ 0.7 | Pass |
| Pools with halves over 85 apart | 1 of 48 | ≤ 10% | Pass |

Not gated: going first wins 49.0%; the fit's error 22.2 Elo a deck; the longest duel 72 turns; 95% of duels under
15.3 s. The audit's gates (idle turns, random pilot, missed lethal) are T3's and the sim's is T5's.

**Speed: 6,936 duels an hour, all 10 cores busy, 58.5 minutes for the box.** The build spec guessed 5,000-6,500.

**Against the pilot's 24 plain-builder piles:** spread 115 against 121 and 108 (two seeds); halves r 0.93 against 0.96
and 0.93; fit error 22.2 against 22; 40+ turn duels 3.2% against 4.1% and 4.5%; mean turns 14.0 against 14.5. The
48-pool sealed-builder box rates like the pilot did.

## 2. Does machine load change play? (c2002)

The CPU's `TurnPlanner.Combo` stops searching after 900 real milliseconds, so a loaded machine could play another line.
Checked: the same 1,128 duels (`--per-pair 1 --seed 1`) at 10 threads, at 10 threads again and at 4 threads.
**0 of 1,128 rows differ** (winner, turns, prompts), and they equal the same duels inside the full trial run. So on
c2002 the result does not depend on thread count or load. Not checked for later eras, where the CPU thinks longer
(c2020: 10.2 s a duel under full load, 95% under 27 s). 4 threads gave 4,127 duels an hour.

## 3. The sealed builder's gain

The pilot's piles, each built both ways (plain `AutoDeck.Build` and `BuildSealed`), all decks of a box in one vault
and one fit, so both builds sit on one scale. The gain is the mean over piles of sealed minus plain; its error is the
paired standard error (SD of the per-pile differences over the root of the number of piles). Computed by an
independent script (`build/capsule-t2/gain/gain.py`, the pilot's fit), not by `CapsuleFit`.

| | c2002 (2002) | c2020 (2020) |
|---|---|---|
| Piles, decks | 24, 48 | 12, 24 |
| Duels | 6,768 (6 a pair) | 4,416 (16 a pair: 12 piles need more games for the same error) |
| Errors, timeouts, draws | 0, 0, 0 | 0, 0, 0 |
| **Sealed minus plain, Elo** | **−0.5, error 7.4** | **−2.1, error 9.9** |
| The same without a pile's games against its own other build | +0.6, error 7.7 | −0.5, error 10.6 |
| Piles where sealed rated higher | 12 of 24 | 6 of 12 |
| Plain-against-sealed duels sealed won | 49.9% of 3,456 | 49.7% of 2,304 |
| A pile against its own other build, sealed won | 68 of 144 | 91 of 192 |
| Per-pile differences, range | −75 to +60 | −59 to +44 |
| Per-pile difference, even games against odd games, r | 0.41 | 0.11 |
| Speed | 6,300 duels an hour | 3,517 duels an hour |

**Reading: the gain is zero in both boxes**, to within about ±15 Elo in c2002 and ±20 in c2020. The per-pile
differences are mostly rating noise (a deck's own error is 18-22 Elo, and in c2020 a pile's difference does not
repeat between halves of the games).

**What differs in the decks.**
- c2002: the Main differs on 14 of 24 piles (1.0 card on average: ties by card id, a Ritual pair in 4 piles, one
  tribute swap; T1's numbers). The sealed Extra Deck is empty; the plain one holds 2-11 Fusions it cannot summon.
- c2020: the Main is the same on 10 of 12 piles (3 cards differ in all). The plain Extra Deck is 9-15 cards, the
  sealed 7-15. The sealed build drops 30 Fusions, 27 Xyz and 3 Synchros and keeps 77 Links, 39 Synchros and 8 Xyz.
- An audit of every c2020 Extra card against its Main (a Sonnet agent, read-only; counted by script, the 7 below
  checked by hand; `build/capsule-t2/gain2020/extra-audit.md`): of 124 kept cards 85 are plainly summonable, 32 doubtful
  (one or two fitting cards) and **7 impossible, all Links** that need an archetype or attribute the Main has none of
  (for example a Link needing a WIND Beast-Warrior of one archetype in a Main whose only ones are FIRE; Links needing a
  "Prank-Kids" or "Superheavy Samurai" monster in Mains with none). Of the 60 dropped cards the 30 Fusions are rightly
  dropped (no pile has a Fusion spell) and **11 could have been summoned**: 9 Xyz whose Rank has 2-4 fitting monsters
  where the rule asks for 5, and 2 Synchros in a Main with one Tuner.

**Recommendation for the owner: keep the sealed builder as it is (`sealed-1`).**
- It is not stronger, and not weaker. The capsule spec's rule was "ships only if it helps"; on playing strength it
  does not help, so that rule alone would ship the plain builder. The reason to keep it is not strength: it is the
  deck the player gets from Auto-build and sees in the seats, and it carries no Fusion that can never be summoned;
  the gate, the vault file, the fixtures and 70 checks are built on it; and it costs nothing in strength.
- Don't change a rule now for strength: with the Extra Deck differing by 5 cards a pile in c2020 the CPUs' results
  did not move, so tightening the Link rule or loosening the Xyz rule would not show up in ratings either.
- If a tidier Extra Deck is wanted, the two cheap rules are: a Link only when the Main holds its named material
  (removes the 7 impossible Links), and an Xyz at 2 fitting monsters of the Level, not 5 (recovers 9 of the 11).
  Either changes `SealedVersion` and every vault, so it must happen before T6 measures a box, not after.

## 4. The generator's rejects on c2002

| Source (c2002 piles) | Rejected | Why |
|---|---|---|
| T2's 48-pool vault, seed 2002 | 6 of 54 (11.1%) | all six: under 40 playable cards in the pile (36, 36, 37, 38, 39, 39) |
| T1's fixture, seed 1 | 1 of 49 | not recorded |
| T1's 20 fresh piles | 2 of 20 | not recorded |
| The pilot, plain builder | 1 of 25 | under 40 playable cards |
| **All together** | **10 of 148, 6.8%** | |

No pile failed any other rule (Main size, monsters, low monsters, dead Rituals, cards from outside). "Playable" counts
the pile's copies (at most 3 a card) that are not Extra Deck or Ritual monsters and that `AutoDeck.Value` scores 10 or
more. It is a property of the packs, not of the builder: the accepted c2002 piles hold 40-56 playable cards, so this
era's packs sit close to the line. c2020's 12 piles hold 72-84 and none was rejected.

**What to change: the limit, not the gate.** A rejected pile is never offered to anyone; it costs the generator one
more attempt and nothing else, and the 48 piles that pass rate well (section 1). The 2% limit was a guess meant to
catch a broken generator or a box that barely builds. **Recommendation: keep the gate's four rules, and raise the
reject limit to 15%** (c2002's rate is about 7%; a single 48-pool run can show 11%). The other choice, lowering
"playable" to 36, would let through piles whose 40-card deck needs four cards the builder rates as filler: worse for
the player than a higher reject count. Nothing was changed in T2.

## 5. What nobody measured

- The six boxes between 2002 and 2020, and a 48-pool c2020 vault.
- Whether load changes play in the later eras (section 2 is c2002 only).
- The c2020 Extra Deck audit's counts were not rechecked by a second reader.
- Idle turns, the random-pilot check, missed lethal (T3); `--capsule-sim` (T5); anything about humans.
- Windows.

## 6. Files (uncommitted, under `build/`)

`build/capsule/c2002/`: `c2002.txt` (the trial vault, unrated), `vault.log`, `rate-seed1.csv`, `rate-seed1.log`.
`build/capsule-t2/gain/` and `build/capsule-t2/gain2020/`: `gain.txt` (both builders' decks), `rate-seed1.csv`,
`rate-seed1.log`, `gain.py`, `gain.out`; `gain2020/extra-audit.md`. `build/capsule-t2/threads/`: the three 1,128-duel
CSVs. `build/capsule-t2/ev/`: the independent test pass. Harness copies: `build/bin/capsule-t2-trial`, `-gain`.

## 7. T2b: the owner's two decisions, built (2026-12-05)

The owner answered sections 3 and 4 by form: **"Keep it, fix both rules (Recommended)"** (keep the sealed builder and
fix the Link and Xyz rules now, before any box is measured) and **"Raise the limit to 15% (Recommended)"**. Section 3's
recommendation above (leave `sealed-1` alone) was mine and was not taken.

**What changed.** `AutoDeck.BuildSealed` is `sealed-2`: a Link, Xyz or Synchro enters the Extra Deck only when its
material line can be met from the Main Deck, read from the card's text as T1 reads Fusions, and a card whose
requirement can't be proven stays out (build spec 3.1, "Fixed at T2b"). The generator's reject limit is 15%. The gate
is unchanged.

**The Extra Deck audit, before and after** (the same script, `build/capsule-t2/gain2020/audit.py`, on the same 12
c2020 pilot piles; outputs in `build/capsule-t2b/audit-before/` and `audit-after/`):

| Sealed Extra Decks, 12 piles | `sealed-1` | `sealed-2` |
|---|---|---|
| Cards kept | 124 | 112 |
| Kept and plainly summonable (3+ fitting cards, or generic) | 85 | 86 |
| Kept, doubtful (the Main holds just what the line needs) | 32 | 26 |
| **Kept, impossible** | **7** | **0** |
| Dropped against the plain build | 60 | 70 |
| **Dropped but summonable** (the audit's count) | **11** | **6** |

- Out: the 7 impossible Links, and 11 more Links with too few fitting monsters (one needing two monsters Special
  Summoned from the Extra Deck, in 5 piles; one needing two Cyberse where the Main has one; one needing two of three
  Types where it has one).
- In: 3 Rank 2 Xyz whose two materials the Main holds, and 3 Synchros in a pile with one Tuner whose Levels add up.
- The 6 still counted as "dropped but summonable" are all Rank 5 Xyz. Their Level 5 materials need a tribute, and the
  builder counts only no-tribute monsters as materials (T1's rule, kept on purpose): the audit's count does not model
  tributes.
- "Doubtful" is not wrong: those cards can be summoned, with exactly the materials the Main holds.
- Every Main Deck is the same under both versions, on the 12 c2020 piles and on the 48 c2002 trial pools. c2002's
  vault differs only in its `made:` line and now passes the generator (11.1% against 15%).

**No new rating run.** The gain study put the whole Extra Deck difference between the plain and sealed builds at zero
(section 3); `sealed-2` moves 5 Extra cards a pile at most and no Main card, so it will not move ratings. The trial
CSV for c2002 is still valid for its decks (the CSV's stamp hashes the pack and deck lines, which did not change), but
the trial vault says `sealed-1` in its `made:` line: T6 regenerates and rerates anyway.

**Checks.** `--capsule-test` 83 rows (was 70), `--capsule-rate --self-test` 46 (was 45). Each new rule's rows fail
under `--break link|xyz|synchro|gen-limit`, under the builder's eight one-line mutations, and under five of the
architect's own (the old Link, Xyz and Synchro rules put back, the later-text scan removed, the limit back at 2%).
One independent review (4 findings, fixed: the main one, extra summoning conditions written below the material line,
let 4 cards in). No separate test agent for this stage: the mutation proof is the builder's and the architect's.

**Not verified:** Unity compiling the changed engine file (C# 9 kept; no Unity run); the reader on real piles of the
six boxes between 2002 and 2020 (it was run over every card's line, and judged on c2020's piles only); the name
matching's losses (archetype members whose names don't hold the quoted words are not counted, so some summonable
cards stay out).
