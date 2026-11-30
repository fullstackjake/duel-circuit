# Gus's Time Capsule: boxes, vault and pairing (Level Designer, 2026-11-30)

The Level pass for [CAPSULE-CONCEPT-2026-11-30.md](CAPSULE-CONCEPT-2026-11-30.md) (Linear JAK-25), by the Level
Designer agent (Opus), shaped like [ENDGAME-LEVEL-2026-11-25.md](ENDGAME-LEVEL-2026-11-25.md). `Camp/` =
`src/Ygo.Engine/Campaign/`, `Har/` = `src/Ygo.Harness/`. (guess) marks guesses; INFERRED marks what I didn't read.

**Method.** A throwaway app (scratchpad, not committed) linked `build/bin/design-capsule` and called the real
`PackCatalog` (over `unity/Assets/StreamingAssets/printings.bin`), `PackCatalog.Open` and `AutoDeck.Build`
(`Banlist.None`): 500 seeded pools per box and pack count, plus 252 skilled sealed duels in 4 boxes (`--rate-decks
--skilled`'s bot, no playbook). Pairing and repeat numbers are Elo-model simulations, not duels.

## Changes to the concept

1. **One merged vault per box: 48 pools, each both a player pool and a CPU seat,** rated in one round robin, instead
   of 24 CPU decks plus 32 par-rated pools: 7,200 duels a box, not 13,200; one Elo scale; a quarter of the repeats.
2. **Pack mix 4/4/4, not 6/4/2:** 6/4/2 raised deck overlap in every box tried (c2002 Jaccard 0.128 to 0.142).
3. **Rituals aren't halved.** `Value` returns `role * 0.5` for a Ritual monster and ignores its stats
   (Camp/AutoDeck.cs:45), so AutoDeck never plays one (0.0 a deck in all 13 boxes). The real fault is a **lone Ritual
   Spell**, valued 8 + role like any spell: 8.6% of 2015-16 pools.
4. **AutoDeck already forces 18 monsters** when the pool has them (`TargetMonsters`, AutoDeck.cs:18, 210); early-era
   builds run 34 monsters and 6 spells/traps. The gate is redefined (section 2).
5. **Timing:** `campaign/deck-ratings.txt`'s progress lines are mm:ss (`timer.Elapsed:mm\:ss`, Har/DeckRating.cs:114).
   The 90-deck run took 3 min 53 s, not 4 hours; that speed means the balanced bot, not `--skilled` (INFERRED).
   Measured here: a skilled sealed duel costs 6-15 s of CPU; 132 of them ran in 92 s on 10 cores.
6. **`--rate-decks` isn't a round robin:** random pairs each round and online Elo, K 32 then 16 (DeckRating.cs:51-114),
   so results depend on order. The vault needs a maximum-likelihood fit over all results.
7. **Pairing numbers change** (section 4). The concept's settings give an Auto-build pilot 2.88 wins and 5.2% 5-0.
   **Grade 1 is +50, not +30:** the Swiss steps undo most of a window shift.
8. **Capsule seats play neutral knobs, Gus included** (section 6).
9. **The "broken" tests:** BlunderAudit has no dead-turn detector (its findings: Har/BlunderAudit.cs:118-394), and the
   split-half rule needs a wider limit if the halves come from one run (section 5).
10. **The capsule editor's Auto-build must call the sealed builder,** or "par" isn't what the button builds.
11. **Data quirk:** the catalog lists both MRL *Magic Ruler* and SRL *Spell Ruler*, which are one real set under two
    regional names (from my own knowledge; the data doesn't say).

## 1. The boxes

`PackCatalog` (Camp/Packs.cs:101-130) lists 230 boosters from 2002 to 2026. I used core boosters only: no rarity sets
(`IsRaritySet`, Packs.cs:169: 7 slots of their base rarity), no Duelist Packs or Gold Series (30-55 cards), no reprint
compilations (Dark Beginning, Dark Revelation). A box is 3 sets released within 12 months, 4 packs each = 108 cards.
Pool = distinct cards in the 3 sets. Build % = pools passing the section 2 gate at 12 / 10 / 8 packs, 500 each.
Jaccard = mean overlap of two pools' Main Decks, copies counted, at 12 packs.

| Box | Months | Sets | Pool | The piles (Auto-build averages) | Build % | Jaccard |
|---|---|---|---|---|---|---|
| c2002 | 2002-03..09 | LOB, MRD, MRL | 401 | Vanilla beatdown: 34 monsters, 6 S/T; 7.5 Extra, none playable | 95/50/3 | 0.128 |
| c2004 | 2004-03..10 | IOC, AST, SOD | 284 | Effect beatdown: 30 monsters, 10 S/T | 100/100/52 | 0.159 |
| c2007 | 2007-05..11 | FOTB, TAEV, GLAS | 253 | 26 monsters, 14 S/T: real removal | 100/100/100 | 0.178 |
| c2008 | 2008-08..02 | TDGS, CSOC, CRMS | 300 | First Tuners: 3 Synchros, about 3 summonable | 100/100/100 | 0.169 |
| c2010 | 2010-11..04 | STBL, STOR, EXVC | 300 | Synchro beatdown: 4 Extra, 3.5 summonable | 100/100/98 | 0.173 |
| c2012 | 2012-08..01 | REDU, ABYR, CBLZ | 299 | Rank-4 Xyz: 7.5 Extra, 4 summonable | 100/100/100 | 0.167 |
| c2017 | 2017-10..04 | CIBR, EXFO, FLOD | 300 | Link piles: 28 monsters, 14.5 Extra, 12.6 summonable | 100/100/96 | 0.177 |
| c2020 | 2020-04..10 | ETCO, ROTD, PHRA | 302 | Archetype fragments: 29 monsters, 14 Extra, 9.5 ok | 100/100/99 | 0.175 |

**Spares:** c2003 PGD/MFC/DCR (99/90/68, 0.139); c2015 CORE/DOCS/BOSH (91/88/92: lone Ritual Spells, Pendulums); c2023
CYAC/DUNE/AGOV (100/98/75; 19 monsters a deck, 15 of Level 1-4); BP01 *Battle Pack: Epic Dawn* alone (100/100/100,
0.178), a set made for sealed play. c2005 TLM/CRV/EEN fails the overlap bar (0.219): 60-card sets with 35 commons.
"Summonable" is my crude check (a Tuner for a Synchro; 4+ Main monsters of the rank's level for an Xyz; a
Polymerization-type spell plus named materials for a Fusion), not the engine's.

**Expected to pass the bot bar:** c2002-c2007. Beatdown is what `SmartDuelist`'s card-role heuristics are made for, and
these decks have no turn-1 combo for a missing playbook to fail at (`AI/Playbooks/Playbooks.cs:8-14`). **Likely:**
c2008-c2012: Synchro and Xyz summons are procedures the core offers like any special summon. **At risk:** c2017 and
c2020 (Link climbs and half-engines, no playbook) and spare c2015 (Pendulum: the bot only knows a Pendulum activated
from hand is a Scale, `AI/SmartDuelist.Sense.cs:383`; INFERRED weak). **Early sample** (30-132 skilled duels a box):
0 errors, 0 draws; mean 13.7 turns (c2002), 12.3 (c2008), 11.5 (c2020), 13.1 (c2023); longest 67. Idle turns unmeasured.

## 2. Buildable pools

**The gate,** on the pool and its sealed Auto-build (section 7); all must hold:
1. The Main Deck is exactly 40 cards from the pool (`AutoDeck.Fill` stops when the pool runs out, AutoDeck.cs:228).
2. 16+ monsters in the Main, 13+ of them non-Ritual Main Deck monsters of Level 1-4.
3. 40+ playable non-Extra cards in the pool (copies capped at 3): `AutoDeck.Value` ≥ 10, a 1,000-ATK vanilla; Ritual
   monsters don't count.
4. No dead Ritual card in the Main: a Ritual Spell with no Ritual monster it can summon, or the reverse.

No Extra Deck rule: the sealed builder leaves out what it can't summon. Failures at 12 packs: rule 3 in c2002 (23 of
500: weak vanillas); rule 4 in c2003 (7) and c2015 (43); rules 1-2 once, in c2023. **Keep 12 packs.** 10 packs pass
98%+ except c2002 (50%), c2003 (90%) and c2015 (88%); 8 packs fail broadly; 12 leave 2.7 cards a slot to choose from.
Rejection is offline, so the player only opens a pool that passed; a generator rejecting over 2% flags the box.

## 3. The vault

**48 pools per box, merged.** Each pool is a player pool and, as its Auto-build, a CPU seat; you never meet your own
pool's deck. All 48 are rated together, so pars and seats share one scale. Each box has its own scale: an Elo from c2002
means nothing in c2020, and no code compares them.

**Repeat metric:** the share of a capsule's seats the player also met in their previous capsule of the same box, worst
case (20 capsules in a row in one box), seats picked "least recently met" inside the window (section 4). Target ≤ 6%.
Pools never repeat before the box's 48-pool lap is spent, so 0% within 20 capsules.

| Vault | Window ±40 | Window ±60 | Window ±80 |
|---|---|---|---|
| 24 CPU decks (concept) | 22% | | |
| 32 merged | 15% | 9.9% | 4.4% |
| 48 merged | 9.6% | **5.3%** (34 distinct decks met in 20 capsules) | 1.6% |
| 64 merged | 7.1% | 3.7% | 0.9% |

The smallest that meets the target without blurring the window is **48 at ±60**. A random pick inside the window gives
28.5% at 48. A player who spreads capsules over 8 boxes sees far fewer.

**File:** `campaign/capsule-vault/<box>.txt`, loaded like the Ladder's file (a static `Load` with a `Problems` list,
ENDGAME-FACTS section 5). Cards are base passcodes from the loaded card data (`CLAUDE.md`, "Card references"), never set
numbers, so a printings or set-table update can't change a stored pool.

```
# Gus's Time Capsule vault, one box (docs/dev/CAPSULE-LEVEL-2026-11-30.md section 3). Written by the harness:
# `--capsule-vault <box> --write` makes the packs and decks, `--capsule-rate <box> --write` adds the elo lines.
# Never edit a pack or deck line by hand: the loader drops a pool whose deck isn't drawn from its packs, and an elo
# line belongs to the exact deck line it was measured with. Ids are base passcodes; rarities are `Rarity` names.
#   box: <id> | <label years> | <SET>:<packs>,...        (the label's words live in campaign/capsules.txt)
#   made: <yyyy-mm-dd> seed <n> builder sealed-<version>
#   rated: <yyyy-mm-dd> <duels> duels skilled seed <n> core <version> scripts <CardScripts commit>
#   pack <pool>.<n>: <SET> <id>@<rarity> ...                  one opened pack, 9 pulls in opening order
#   deck <pool>: <id>x<copies> ... | <id>x<copies> ...        its sealed Auto-build: Main | Extra
#   elo <pool>: <elo> se <se> halves <a>/<b> first <w%> second <w%> turns <avg> games <n>
box: c2002 | 2002 | LOB:4,MRD:4,MRL:4
```

Packs are stored as opened so the pack screen can replay them. The loader checks that every id exists and every deck is
drawn from its packs; a failure disables that pool and never repairs it. Pool copies are added with no set code, so they
play current text (`Collection.Stamp`, Camp/Profile.cs:459), as they were rated. `--capsule-check` warns when the core
or CardScripts commit differs from `rated:`.

## 4. Pairing

The player's **par** is their pool's elo. Round centre = par + offset, clamped to [vault min + 60, vault max − 60].
Candidates: vault decks within centre ±60, not the player's pool, not met this capsule, widening by 20 until there are
3. The one met least recently in this box sits (saved per box); ties go by `Hash.Mix(salt, counter, round)`, as
`BackAlley.SeatSeed` (Camp/BackAlley.cs:982). **Start −160; +20 after a win, −30 after a loss; clamped
−220..+60.** Round 1 is gentle (p 0.72), then the night climbs. A replayed draw keeps the seat.

Predicted from Elo, 8,000 capsules a row; 48 decks, rating SD 100 (guess), rating error ±25 (guess):

| Grade | Rule added (player side only) | Auto-build: mean / 5-0 / 4+ | Builder +100 Elo: mean / 5-0 |
|---|---|---|---|
| 0 | Base | 3.15 / 9.6% / 40% | 3.73 / 23% |
| 1 | Offsets and clamps +50 | 2.99 / 6.3% / 33% | 3.56 / 17% |
| 2 | Every CPU calls the toss using both decks' splits (Road rule) | 2.79 / 4.5% / 26% | 3.35 / 11% |
| 3 | Round 5 is Gus | 2.50 / 2.7% / 17% | 3.13 / 8% |
| 4 | Offsets +100 in all; no Auto-build | 2.39 / 1.7% / 14% | 2.99 / 7% |

"4+" is the chance of the 4-1 that opens the next grade. Grade 2 borrows the Road's toss cost, 4.5 points a duel from
constructed decks (guess for piles); each box's measured splits replace it.

**Gus at Grade 3:** round 5, whatever the record, is Gus with the highest-rated vault deck not met this capsule that
leaves p ≥ 0.30 against the player's par; if none does, the weakest unmet deck. His deck is kept out of rounds 1-4.

## 5. The measurement plan

| Concept's test | Verdict |
|---|---|
| Errors or timeouts > 1% | Keep; count prompt-cap timeouts (`runner.Run(6000)`, DeckRating.cs:80) apart; each ≤ 1% |
| Mean turns > 22, draws > 3% | Keep 22, add ≤ 5% of duels at 40+ turns; draws ≤ 2%. c2002's sample: 12% at 22+ |
| Elo spread < 150 | Soft: rating SD ≥ 50 or windows can't place seats. A flat box is judged by `--capsule-sim` |
| Split-half > 60 for > 10% | Fine for two full runs. Odd/even halves of one run (SE about 28 each): > 85 for > 10%, r ≥ 0.7 |
| BlunderAudit dead turns > 5% | Missing. New "idle Main Phase" finding: a no-tribute monster in hand, a free zone, nothing played |
| New: random pilot | Each skilled pile beats `RandomDuelist` with the same deck in ≥ 90% of 40 duels (guess), 46 of 48 |
| New: missed lethal | The existing finding (BlunderAudit.cs:118) in ≤ 1% of duels |

**A box passes** when every hard row passes, the generator rejects ≤ 2% of pools, mean Jaccard ≤ 0.20 and
`--capsule-sim` gives an Auto-build pilot a Grade 0 mean of 2.8-3.3.

**Pilot, no repo change.** A scratch generator writes 24 c2002 decks as `.ydk` into `<scratch>/pilot-root/decks/`,
links `vendor` to the repo's and copies the harness into `<scratch>/pilot-root/bin`. The harness takes the first folder
up from its dll that holds `vendor/` as root (Har/Program.cs:743-749), so `--rate-decks` rates only those decks
(DeckRating.cs:34-40). INFERRED: nothing before Program.cs:356 needs `campaign/`.

```
dotnet <scratch>/pilot-root/bin/Ygo.Harness.dll --rate-decks --skilled --rounds 300 --seed 1   # 3,600 duels
dotnet <scratch>/pilot-root/bin/Ygo.Harness.dll --rate-decks --skilled --rounds 300 --seed 2   # split-half
```

Then 12 c2020 decks, one seed (1,800 duels), the riskiest era. Measured: about 5,000 duels an hour with all 10 cores
busy; `--rate-decks` waits for each round's slowest duel, so call it 3,000-4,000: **3-3.5 hours unattended** (guess).

**Harness additions (small):**
- `--capsule-vault <box> [--pools 48] [--write]`: the generator; the same config gives the same bytes.
- `--capsule-rate <box> [--rounds 300] [--write]`: all pairs in batches that fill the cores, a maximum-likelihood fit
  (generalise `PeakRating.Estimate`, PeakRating.cs:205), elo lines with odd/even halves and first/second splits.
- `--rate-anchored ... --pool <folder> --ratings <file>`: today the pool is `decks/` and `deck-ratings.txt`
  (PeakRating.cs:61-67). Sections 7 and 8 need it.
- `--audit --decks <folder>` with neutral skilled seats (today: the characters, BlunderAudit.cs:439), plus the idle
  Main Phase finding.
- `--capsule-sim --grade N --runs 500 [--gap E]`: Elo only; a duel-backed `--runs 50` checks it within ±0.3 wins.

**Full run per box:** 7,200 rating duels (2-2.5 h), 500 audit duels, 1,920 quick random-pilot duels: **2.5-3 hours a
box, 20-24 hours for 8** (guess), one box per background run from a harness copy (`CLAUDE.md`).

**Fallback ladder:** (1) drop the box, rate a near-era spare (c2003, c2015, c2023, BP01); (2) failing only on idle turns
or long duels: rebuild with a stricter curve and re-rate; (3) the Level Designer hand-cleans deck lines, pools
unchanged (option b), then re-rate; (4) option c; (5) cut the mode.

## 6. Personality knobs

**Yes, the copy keeps them.** `Ladder.Opponent` is `Character.Copy()` (a `MemberwiseClone`) with only `Skill` set
(Camp/Ladder.cs:354-359). Rating uses `new Personality { Skill = 1.0 }`, all knobs 0.5 (DeckRating.cs:74,
PeakRating.cs:235). The knobs matter: Gus's profile is aggression 0.15, caution 0.95, spending 0.15
(`personalities/old-gus.profile`), and Spending moves the board-wipe and Extra Deck thresholds
(AI/SmartDuelist.cs:233-235). **Decision: capsule seats are neutral.** `Capsule.Opponent(character)` copies the
character for name, portrait and lines, then sets Skill 1.0 and all four knobs to 0.5: Gus's house rule, "everyone plays
the same at my table". Rating each deck under its character would tie decks to characters and multiply the cost.

## 7. AutoDeck for sealed

A `sealed` option on `AutoDeck.Build`, used by the generator and the capsule editor's Auto-build only.
1. **Extra Deck:** a Fusion needs a Fusion-summoning spell in the Main (or its own summon text) and every named
   material; a Synchro needs 2+ Tuners; an Xyz of rank R needs 5+ no-tribute Main monsters of Level R; a Link-N needs
   16+ Main monsters. Anything else stays out; an empty Extra Deck is fine.
2. **Fusion spells** count only with a legal target, then score as a Search card (+9).
3. **Rituals in pairs:** a Ritual monster enters only with a Ritual Spell that can summon it, the pair valued at the
   monster's stats − 12 + roles. A Ritual Spell never enters alone.
4. **Tribute curve:** no tribute monster while the Main has fewer than 12 no-tribute monsters; keep the 5 / 2 caps.
5. **Test, don't ship yet:** a soft ceiling of 24 monsters when the pool holds 16+ spells/traps with a role.

**Gain:** build the pilot's 24 pools both ways; rate the sealed builds anchored to the plain builds' ratings
(`--rate-anchored --pool`), 300 duels each. Gain = mean paired difference ± 2 SE; also count dead Extra and Ritual
cards. Ship if the gain isn't negative and dead cards fall; then every vault deck is built and rated with it.

## 8. The human-versus-par gap

**No hidden adjustment.** Grade 0 is set for the Auto-build pilot; the extra wins are what building earns (+100 Elo:
3.73 wins, 23% 5-0). The grades take them back, and Grade 4 forbids Auto-build. Seat stars say they assume the
Auto-build deck. A rubber band that raised windows for good builders would punish building.

**Measuring it without a human:** a best-of-K builder. For each of the pilot's 24 pools, 12 builds:
`AutoDeck.Build(around: c)` (an existing parameter) for the pool's 8 highest-Value cards, and the sealed build at
monster targets 14 / 16 / 20 / 22 (a new parameter). Rate each anchored to the vault for 100 duels, then re-rate the
best fresh at 300 to remove the luck of picking it. Gap = mean (best − par). It covers building only: a good human may
build better still, and plays differently. If the gap tops 150 Elo, building outweighs the pool: raise every grade's
offsets by half the gap.

## 9. Overlap with the Borrowed Road's generator

Share one small engine helper, the rated-pool picker: a centre and half-width, widening until n candidates, an
exclusion set, least-recently-met order and a `Hash.Mix` tie-break. Share the toss call that weighs both decks' splits,
and the ratings reader (`DeckRatings.Parse`, Camp/DeckRatings.cs:28). The Road's generator exists only as a prototype
(`tools/road-prototype/`), so the helper is new code both call. **What must differ:** the Road draws from one
constructed pool on one scale, with absolute centres by rank, forks, walls, era and style spans, and Kit. The Capsule
draws from 8 separate box scales that must never mix, centres on the player's own par and moves within a capsule by
results. Neither mode reads the other's ratings.

## For the owner to decide (recommendation first)

1. **Vault:** 48 merged pools a box / the concept's 24 CPU decks + 32 pools (22% repeats, 13,200 duels a box).
2. **Launch boxes:** the section 1 eight that pass / the first four that pass / plus BP01 as a ninth.
3. **Seats:** neutral knobs for everyone / each character's knobs (needs rating per character).
4. **Packs:** 12 a capsule / 10 (c2002 then fails half its pools).
5. **Pack mix:** 4/4/4 / 6/4/2.

## What the build must measure first

1. The pilot (section 5): do skilled bots pilot c2002 and c2020 piles within the hard rows? 3-3.5 h, no repo change.
2. Each box's real rating SD and rating error: every pairing number above assumes 100 and ±25.
3. The idle Main Phase rate and the random-pilot check, once the audit takes a deck folder.
4. The sealed builder's gain (section 7) and the best-of-K gap (section 8) on the pilot's pools, about 2 h each.
5. Each box's first/second splits, to replace the Road's toss cost at Grade 2.
6. `--capsule-sim` on the measured vault: a Grade 0 Auto-build mean of 2.8-3.3 before anything ships.
