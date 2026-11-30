# Mika's Regional Season: windows, fields and fairness (Level Designer, 2026-11-30)

The Level pass for [SEASON-CONCEPT-2026-11-30.md](SEASON-CONCEPT-2026-11-30.md) (Linear JAK-24), shaped like
[ENDGAME-LEVEL-2026-11-25.md](ENDGAME-LEVEL-2026-11-25.md). Revised after a Reality Checker rerun (fix round 1).
- **Names:** "Tier 0-6" here is the Season level. If the owner renames them, **Season Stage n = Tier n−1** (Stage 1 is
  Tier 0). The lines pass tags scenes by Stage.
- **Computed** marks numbers from Python over the repo's files: lists, both ratings files, the `.ydk` files,
  `campaign/history.json` and first TCG print dates from `data/ygoprodeck/`. Scripts and outputs are kept in
  `build/design-endgame-2026-11-30/season-final/`
  (README there; run `data.py` first). A scratchpad isn't permanent: copy it before it is cleared.
- Every p is **predicted** from Elo (`Brackets.Odds`, Brackets.cs:612), never played. Season runs: 16 seasons per
  window per Tier, 200 simulated events per (event, reference deck). (guess) marks guesses; INFERRED marks what I did not
  read. Harness: one build into `build/bin/design-season`, about 7 minutes of duels.

## Rulings written in (session lead, 2026-11-30)

- 16 seats: you, Mika and the top 14 regulars, from a season roster of 24. Mika's seat is copied at skill 1.0 (her
  profile says 0.95), as `Ladder.Opponent` does (Ladder.cs:354).
- A window with fewer lists than events repeats lists (1-2-2-3-R3). The concept's "no list twice" is dropped.
- House rules costing over 100 Elo are out of the launch set (§5).
- `campaign/history.json` holds real people's names and events. The game may read its `tier` for field bands (§4) but
  must never display its `tier`, `how` or `why` text.

## Changes to the concept

1. **Pool cutoff = `DeckRules.FormatEnd`** (DeckRules.cs:59): cards printed up to and including the next list's month
   (DeckRules.cs:90). With the list's own month, 34 of the 74 history decks fail their own list, all on the pool (35
   counting side decks, which the game checks, DeckRules.cs:79). With `FormatEnd`, 73 pass. The miss is
   k9-vanquish-soul: "Vanquish Soul, Start!" shows a first print of 2026-02-12, after its April 2025 list's end.
2. **"Era" needs a floor:** a CPU deck is dated at most 24 months before the event's list. Without it, 86 decks qualify
   by October 2026 and 2009 decks sit at 2026 weekends.
3. **Nine windows, not 6-8.** The 2004, 2005 and September 2008 lists fit none (1-3 era decks each).
4. **The field as written fails the gate.** CPUs play decks the next list hit while you can't. Three designs with
   numbers are in §7. **Design A (CPU decks trimmed to the list) breaks the owner rule** and needs the owner's exception.
5. **The title targets are out of reach as set.** With the recommended ladder, Tier 0 titles run 13-25% by design
   (concept: 25-35%), Tier 6 2-6%.
6. **Overlap rule:** 50%, measured against the smaller main deck, excluding the 39 staples found in 8 or more rated
   mains. Tier 4: 35% (§3).
7. **Drift on Elo alone copies the winners; it can't answer them.** Elo is transitive.
8. **The keep-or-spend choice is usually fake under ban lists.** When the best deck is legal at the Regional and a
   weekend, the best plan spends it at the Regional in 95-100% of seasons; and in five of nine windows it isn't legal at
   both. The concept wants 40-70% (§7).
9. **Loaners:** one reference loaner per weekend at Tiers 0-1 (never at the Regional, no Hall credit) is a player-side
   tool. It stays, as an owner decision.

## 1. The windows

**Method (computed, `windows_final.py`).** Field pool at list L: the 90 decks of `deck-ratings.txt` minus frog-ftk,
stall-burn, gadgets and geargia (ENDGAME-LEVEL §1), dated (§2) at or before L and within 24 months of it. Bar: every
list ≥5, the Regional ≥8. 70 runs of 3-5 lists pass. The best non-overlapping set covers 38 of 41 lists in nine
windows. "Player-legal" = within 4 copies of the list's limits and inside its `FormatEnd` pool.

| W | Lists | n | Era decks per list | Player-legal (≤4 cut) | Elo, first list | Elo, Regional |
|---|---|---|---|---|---|---|
| W1 | Mar 2009 - Mar 2011 | 3 | 7 / 8 / 8 | 6 / 5 / 5 | 1252-1465 | 1234-1491 |
| W2 | Mar 2012 - Mar 2013 | 3 | 6 / 6 / 9 | 4 / 3 / 6 | 1234-1491 | 1180-1526 |
| W3 | Jan 2014 - Oct 2014 | 4 | 6 / 5 / 7 / 8 | 1 / 2 / 4 / 6 | 1180-1526 | 1180-1592 |
| W4 | Apr 2015 - Aug 2016 | 5 | 6 / 8 / 10 / 11 / 9 | 5 / 7 / 5 / 5 / 3 | 1225-1592 | 1202-1613 |
| W5 | Mar 2017 - Sep 2018 | 5 | 8 / 8 / 7 / 6 / 11 | 4 / 5 / 2 / 3 / 8 | 1202-1613 | 1237-1693 |
| W6 | Oct 2019 - Oct 2022 | 4 | 12 / 11 / 7 / 8 | 8 / 7 / 5 / 8 | 1237-1693 | 1206-1947 |
| W7 | Dec 2022 - Jan 2024 | 4 | 9 / 11 / 12 / 12 | 9 / 9 / 9 / 9 | 1206-1947 | 1179-1947 |
| W8 | Apr 2024 - Sep 2025 | 5 | 13 / 16 / 11 / 12 / 10 | 8 / 11 / 9 / 6 / 6 | 1179-1947 | 1392-1867 |
| W9 | Oct 2025 - Oct 2026 | 5 | 7 / 7 / 6 / 12 / 21 | 3 / 4 / 4 / 10 / 17 | 1392-1867 | 1198-1896 |

- **Event to list:** 5 lists 1-2-3-4-R5; 4 lists 1-2-3-4-R4; 3 lists 1-2-2-3-R3. **Floor:** 18 months passes 24 runs
  (16 lists covered); 36 months passes 99 (38 lists, 8 windows) but seats older decks.
- **Thin spots:** W3's first two lists, W5's 2017-2018 lists and W9's first three have under 5 player-legal decks. New
  rated decks for 2012-2014 and 2025-2026 would help most (guess). 2004-2008 stay for posters and Remix seasons.

## 2. Dating the undated decks

- **History decks:** their `#banlist` list. **Root and structure:** the list in force when the deck's newest card was
  first printed, never before the first list of its `#era` year. Computed: warriors and fury-from-the-deep Sep 2008;
  spellcasters-command and dinosaurs-rage Mar 2009; stall-burn Mar 2010; lost-sanctuary Mar 2011; classic Mar 2013;
  synchron-extreme Jul 2015; dragunity-legion Nov 2015; machine-re-volt May 2018; zombies Sep 2018; mekk-knight Oct
  2019; synchron, gadgets and modern Sep 2023.
- **The newest card beats `#era`:** it is what the CPU plays. machine-re-volt says 2008 but holds a 2018 card.
- mekk-knight-invoked's `#banlist 2026.10 TCG` is not a list name. Date it October 2026 and rename the line.
- Root and structure decks cap at Tier 2 on Mika's list.
- **No Limits builds stay out:** all 11 break their own list by design, and they are that mode's identity. **Alley
  decks stay out** (contraband). **Headliners stay out** until rated: none is in either ratings file.

## 3. The once-per-season rule

**Rule:** a deck may register only if it shares under 50% with every deck you registered earlier this season. Shared =
main-deck copies in common, as a share of the smaller main deck, not counting staples. Extra and Side don't count.
Tier 4 lowers the limit to 35%. **Staples:** the 39 cards found in 8 or more rated main decks, frozen per release.

**Tested (computed, `overlap_final.py`).** "Different": every pair of decks sharing a field pool (747 pairs).
"Same": 29 pairs of real rebuilds of one archetype. These are the No Limits builds with their source decks, the
`-2011` root variants, the headliner `#recipe` pairs, tearlaments/ishizu-tearlaments, spright/runick-spright,
snake-eye/fire-king-snake-eye and the three 2026 Chaos/Ritual decks. eldlich/gravekeepers-contraband,
power-patron/orvels-house and elfnote/power-patron are not counted as the same archetype.

| Staples excluded | Limit | Different decks wrongly blocked | Rebuilds that slip through |
|---|---|---|---|
| none | 50% | 6 / 747 (0.8%) | 8 / 29 |
| 39 (≥8 mains) | 50% | 7 / 747 (0.9%) | 5 / 29 |
| none | 35% | 19 / 747 (2.5%) | 2 / 29 |
| 39 (≥8 mains) | 35% | 11 / 747 (1.5%) | 1 / 29 |

- **The concept's claims hold:** distinct decks pass 99%+ (bar 90%). **Edits:** by arithmetic, not by rebuilt decks, a
  40-card deck with 10 cards swapped shares 30 of 40 cards and fails. At 50% you must change 21 cards; at 35%, 27.
- **Excluding staples** costs one wrong block at 50% and catches three more rebuilds; at 35% it wins on both counts.
- **What still slips through runs different engines:** spright/runick-spright and mitsurugi/nl-mitsurugi (a Ryzeal
  build). The real blocks are shared engines: light-and-darkness/mitsurugi 0.77, branded-despia/chaos-ritual 0.66.

## 4. The field

- **Bands per event, by rank in that list's field pool:**
  - Tier 1: the top 25% of history decks (2-4), plus a deck read as "Tier 0" in `history.json` if it ranks in the top
    two bands. The text itself is never shown.
  - Tier 2: the next 35% (2-5).
  - Tier 3: the rest.
- **Why not `history.json` alone:** 50 of its 74 tiers say "Tier 1", so it can't rank the decks.
- **Seats:** they split a band's share evenly and are drawn with repeats, so mirrors happen. No deck holds more than 35%
  of the seats.

**The recommended ladder (what §7 simulates end to end):**

| Tier | Weekend T1/T2/T3 | Regional T1/T2/T3 | Invite | Overlap | Regional semis |
|---|---|---|---|---|---|
| 0 | 10 / 30 / 60 | 20 / 40 / 40 | 12 pts | 50% | Bo1 |
| 1-2 | 30 / 40 / 30 | 40 / 40 / 20 | 12 | 50% | Bo1 |
| 3 | 40 / 40 / 20 | 50 / 35 / 15 | 15 | 50% | Bo3 |
| 4-5 | 40 / 40 / 20 | 50 / 35 / 15 | 15 | 35% | Bo3 |
| 6 | 50 / 35 / 15 | 50 / 35 / 15 | 15 | 35% | Bo3 |

Not simulated: Tier 2's house rules, Tier 5's reserved Regional deck, Tier 6's no-LCQ. The plans are optimal, so the
reservation changes nothing for them.

**Sample 15-CPU fields** (computed, `samples_final.py`: as built, ladder shares, seed 42; Mika counted at Regionals):
- **W4 weekend 1, April 2015, Tier 0:** qliphort ×5 (T3, 1225), shaddoll ×3 (T1, 1592), hat ×3, burning-abyss ×2,
  satellarknight, nekroz. Mean Elo 1386.
- **W6 Regional, October 2022, Tier 0:** tearlaments ×5 (T1, 1947), bystial-dragon-link ×3, tri-brigade ×2, drytron,
  exosister, spright, floowandereeze, runick-spright. Mean 1676.
- **Same event at Tier 6:** tearlaments ×8, spright ×2, drytron ×2, exosister, tri-brigade, bystial-dragon-link.
  Mean 1786.

**Drift:** +10% split over last weekend's CPU top 4, which the Elo coins make mostly Tier 1. It concentrates the field;
it never produces counters. Call it "the field copies the winners". **Answers need `campaign/matchups.txt`.**
`Matchups` (DeckRatings.cs:58) already loads it in the game (unity/Assets/Scripts/CampaignState.cs:242) and in two
harness studies. No flag writes it.

**Matchup study cost (measured):** about 80 balanced duels/s and 0.5 skilled duels/s on 10 cores. 747 pairs × 200 duels
(±3.5 points) = 150,000 duels: **35 minutes balanced**, about 3.5 days skilled.

## 5. House rules

**Measured penalty:** `house_rating.out`: `--rate-anchored --rounds 300 --seed 11`, balanced, rerun and identical.
The builds are naive (one copy of each card topped up with the era's commonest cards; the Extra Deck emptied). The
calibration missed by 42 and 54 on two of five pool decks, so read ±60.

| Deck (Elo) | Highlander | No Extra Deck |
|---|---|---|
| goat-control (1401) | +29 | −57 |
| shaddoll (1592) | −208 | −332 |
| thunder-dragon (1693) | −477 | −354 |
| tearlaments (1947) | −430 | −551 |

**Dropped (over 100 Elo):**
- **Highlander:** 208-477 on every deck from 2014 on.
- **No Extra Deck:** 332-551 on the same decks.
- Both only pass on Goat-era control, and no window covers that era.

**The launch candidates** (each runs at a weekend only if its measured penalty on the event's best reference is ≤100):

| # | Rule (exact wording) | Fits | Penalty | Enforced today? |
|---|---|---|---|---|
| H3 | "Small Extra: at most 5 cards in your Extra Deck." | W3-W9 | to measure | No (trivial check) |
| H4 | "Commons only: every card needs a Common printing dated by the pool end." | W1-W4 | to measure | No; data exists (ContrabandPacks.cs:32) |
| H5 | "Period copies: every copy you register is a printing dated by the pool end." | all | ~0 (collection) | No; INFERRED from `CopyPrints` |
| H6 | "Throwback pool: cards first printed by the window's first pool end." | W4-W9 | ~0 (era choice) | **Yes** (`FormatRules.Pool`) |
| H7 | "Forty: your Main Deck is exactly 40 cards." | all | ~0 | No (trivial) |
| H8 | "One Type: every Main Deck monster shares one Type." | all | to measure | No (the Type is in card data) |
| H9 | "Short on staples: at most 6 cards from Mika's staple list." | W5-W9 | to measure | No (list check) |
| H10 | "Rogue Weekend: your deck may not share 50% with any Tier 1 deck on Mika's list." | all | ~0 (choice) | No; reuses §3 |

**Rating plan for H3, H4, H8 and H9:** 4 rules × 9 windows × the top 3 references = 108 builds, made by script (INFERRED:
`AutoDeck.FromRecipe` takes a card filter, CampaignState.cs:912). At 600 duels each that is about 15 minutes balanced.

## 6. Swiss

No Swiss code exists (grep over `src/` and `unity/Assets/Scripts`). The Time Capsule plans one too
(CAPSULE-CONCEPT-2026-11-30.md:211).
- **Rounds:** 16 seats, 4 rounds, Bo1. A coin-flip player goes 3-1 or better 5 times in 16, and 4-0 once in 16.
- **Pairing:** round 1 is a seeded shuffle. After that, by points; within a points group in a seeded order; the lowest
  floats down; no rematches. Seed `Hash.Mix(eventSeed, round, attempt)`, stored after each round.
- **Byes:** none at 16 seats. If you drop, the lowest-ranked CPU without a bye gets one: a win, left out of opponents'
  records.
- **Draws** replay, as brackets do today. **Drop:** between rounds; you keep nothing; no refund.
- **Tiebreakers:** points, opponents' match-win % (floor 33%), their opponents' %, head-to-head, then the seeded coin.
  About five players finish 3-1 or better, so the cut often turns on tiebreakers.
- **Top 4:** semis Bo1 (Bo3 at the Regional from Tier 3); the final is Bo3 (`FinalBestOf`, Brackets.cs:59).
- **CPU-vs-CPU:** `Brackets.Odds` (Elo, clamped 0.03-0.97, blended with matchups when present) and `Coin`; Bo3 uses
  `SeriesOdds`. **Mirrors are exactly 0.5:** equal Elo, and `Matchups.Add` ignores mirrors (DeckRatings.cs:72).
- **Points:** 1st 10, 2nd 7, 3rd-4th 5, a 3-1 outside the cut 3, a 2-2 1.
- **Invite:** 12 points (15 from Tier 3), or the top 8 of the roster's standings (guess; not simulated). The LCQ is one
  Swiss, and 3-1 or better invites.

## 7. The designs and the fairness gate

**The gate**, run on the frozen season before Week 0:
1. **Reference decks for an event:** the rated decks the player could register there (each design says which).
2. **Plan:** pick 5 distinct references under the overlap limit, maximising P(invite) × P(Regional top 4).
3. **Floors,** all three applied:

   | Tier | Each weekend P(≥3-1) | P(invite) | P(Regional top 4, if invited) |
   |---|---|---|---|
   | 0 | 0.25 | 0.50 | 0.35 |
   | 1-2 | 0.20 | 0.40 | 0.30 |
   | 3 | 0.15 | 0.35 | 0.30 |
   | 4-5 | 0.10 | 0.20 | 0.25 |
   | 6 | 0.10 | 0.10 | 0.20 |

4. **A failing seed** retries with attempt+1 (8 tries), then moves to the next window and logs it.

**"Real choice"** (the concept's keep-or-spend): the best reference is legal at the Regional and at least one weekend.
This is fixed per window (all 16 seasons or none), so it belongs in **window selection, not the per-seed gate**.

**Designs** (`season_final.py`; the player's references always come from the rated pool):
- **Concept:** the field is era decks as built, at full Elo. Lists bind the player only: a deck within 4 copies of the
  list counts at −25 Elo per cut copy (guess).
- **A, tournament rules (needs an owner exception):** every entrant obeys the list. Each CPU deck is a trimmed,
  separately built and rated list. The runs use −25 per cut copy (a guess) on both sides. They also **drop** every
  deck needing 5 or more cuts from the field. **A breaks CLAUDE.md** ("Ban lists bind only the player") and the
  2026-10-29 decision that CPUs play their decks as built.
- **C, a narrower field (inside the rules):** the same drop as A, but CPU decks are played as built at full Elo.
  Choosing which decks sit in the field is deck choice. The player side is as in the concept.
- **B, no list binds anyone (inside the rules):** a weekend's format is its card pool by date, `FormatEnd` with the
  floor. The field is as built. Your references are every rated deck dated at or before the event, as built. The floor
  can't bind your cards (it would ban old staples), so you may bring older decks.

**Gate passes out of 144 seasons, all three floors (computed):**

| Tier | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|---|
| Concept | 95 | 60 | 59 | 14 | 51 | 51 | 76 |
| A | 143 | 142 | 143 | 117 | 144 | 143 | 144 |
| C | 130 | 120 | 117 | 40 | 127 | 122 | 139 |
| B | 144 | 136 | 141 | 94 | 136 | 136 | 139 |

**Title rate** (P(invite) × P(title at the Regional), mean over 144 seasons; invite in brackets):

| Tier | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|---|
| Concept | 13.0% (.73) | 6.7% (.48) | 6.6% | 2.6% (.21) | 2.5% | 2.2% | 1.7% (.15) |
| A | 21.6% (.85) | 14.0% (.72) | 14.1% | 7.7% (.47) | 7.7% | 7.3% | 6.1% (.38) |
| C | 17.0% (.77) | 9.9% (.61) | 10.0% | 4.7% (.35) | 4.6% | 4.5% | 3.5% (.28) |
| B | 25.4% (.89) | 15.4% (.72) | 15.7% | 8.2% (.46) | 8.0% | 7.5% | 6.1% (.38) |

- **What A's gain is made of, at Tier 0:**
  - The drop (concept to C, a deck choice) takes the gate from 95 to 130 and titles from 13.0% to 17.0%.
  - The trim (C to A) adds 130 to 143 and 17.0% to 21.6%.
  - Rating the trimmed builds would settle the −25 guess: 136 builds need 4 cuts or fewer, about 17 minutes balanced;
    all 255, about 32.
- **The Tier 3 dip in every design** is the 15-point invite. Lower its floor to 0.30, or the invite to 14 (guess).
- **Seasons where the same deck is the best pick at 2 or more weekends:** 144 of 144 in every design and Tier.
  Rotating lists never stop one deck being best at several weekends. **Only the once-per-season rule does.**
- **Variety:** across 16 seasons of one window, the optimal plans use only 5-8 distinct decks, in every design. The
  window mostly decides the plan.
- **Is the best deck decided for the player?** Under lists (concept, A, C) there is a real choice in 4 of 9 windows
  (W1, W2, W3, W6). There, the plan spends the best deck at the Regional in 95-100% of seasons: a fake choice by the
  concept's 40-70% test. Under B there is a choice in 8 of 9 windows (not W5). The best deck goes to the Regional in
  109 of 128 seasons at Tier 0 (85%) and 60 of 128 at Tier 6 (47%).
- **Does B answer "why isn't my best deck the answer every week?"** Yes, but only through once-per-season, as every
  design does. B loses the concept's "week 3's list may hit your deck". It keeps the pool advancing each weekend, the
  floor retiring old CPU decks, and drift. Its gate needs no guessed ratings: both sides are as-built rated decks.

**Comparison (the owner decides):**

| | Concept | A | C | B |
|---|---|---|---|---|
| Owner rule | inside | **breaks it** (needs an exception) | inside | inside |
| Gate passes, T0 / T3 / T6 | 95 / 14 / 76 | 143 / 117 / 144 | 130 / 40 / 139 | 144 / 94 / 139 |
| Titles, T0 / T6 | 13.0% / 1.7% | 21.6% / 6.1% | 17.0% / 3.5% | 25.4% / 6.1% |
| Windows with a real choice | 4 | 4 | 4 | 8 |
| Ban lists in play | player only | everyone | player only | none |
| Measure before building | player trims | 136-255 trimmed builds, both sides | player trims | the floor and leak rules |

**Recommendation: B.** It stays inside the owner rules and passes the gate at every Tier. Its ratings are all
measured, as built. It is the only design where keeping or spending the best deck is a real choice. C is the fallback if
the owner wants lists to bind the player: it is inside the rules but passes the Tier 3 gate only 40 times in 144 and
leaves the choice fake. Historic lists can return under B as a player-side house rule at Tier 2+ (one weekend under its
list; penalty measured like §5). That is not simulated.

## 8. The unmeasured player

- **"Reads as" (registration screen):** the rated deck with the highest overlap (§3's measure, no staple exclusion).
  Over 103 rated decks against the 90 pool decks, itself excluded:
  - at overlap ≥0.6, 18 decks, mean Elo error 65 (max 116);
  - at ≥0.5, 22 decks, error 72 (max 194);
  - half the decks share under 0.3 with anything.

  Show stars (150-Elo bands, DeckStrength.cs:13) only at ≥0.5. Below that: "Mika hasn't seen this one".
- **Mika's read (measure first):** a 300-duel anchored rating of your deck, as `PeakRating` does. That is about 4
  seconds of balanced duels on this Mac (INFERRED that the app can run it).
- **Against a wall, player tools only:**
  - Week 0 shows each event's tier list and its reference decks with stars.
  - "Make it yours" (Profile.cs:645) sells the reference recipes.
  - Scouting the regulars (Scouting.cs).
  - The loaner (change 9) and the drop.
  - Mika warns before entry when your deck reads 2+ stars under the event's Tier 1.

## 9. Shared generator

**Share:**
- the seed scheme (`Hash.Mix(salt, modeSalt, run)`);
- the frozen-run state and save lines;
- the pool filter (rated, dated, era floor, exclusions);
- Elo odds and the toss model;
- the gate's simulator: predict p, check the floors, retry with attempt+1;
- one Swiss engine (pairing, tiebreakers, cut) for the Season and the Capsule.

**Keep apart:**
- **Pool and Elo scale:** each mode has its own. The Capsule's box decks are rated among themselves
  (CAPSULE-CONCEPT:92), so their Elo can't mix with `deck-ratings.txt`.
- **The reference side:** the Road knows the rental's Elo, the Capsule your par, the Season uses references plus
  "reads as".
- **List rules:** Time-Travel on the Road; per design here.
- **Windows:** Elo bands on the Road and in the Capsule; dated eras here.

## For the owner to decide (recommendation first)

1. **Design B: no ban list binds anyone, formats are pools by date** (recommended) / C: lists bind you, the field is
   limited to near-legal decks / A: tournament rules for everyone, which needs an exception to the CPU rule.
2. **Nine windows; the 2004-2008 lists only for posters** (recommended) / force an early window under a lower bar.
3. **Overlap: 50% (35% at Tier 4) of the smaller main deck, without the 39 staples** (recommended) / no staple list.
4. **Title targets set to the predicted ladder** (recommended: about 25% at Tier 0 down to 6% at Tier 6 under B) /
   soften the fields further.
5. **Run the balanced matchup study (35 minutes)** (recommended) / drift on Elo only.
6. **The pool is `FormatEnd` as written** (recommended) / a stricter Season-only end. A long gap leaks: the July 2021
   pool admits cards up to October 2022.
7. **A reference loaner at weekends, Tiers 0-1** (recommended) / none.

## What the build must measure first

1. Re-rate the pool with `--skilled` (ENDGAME-LEVEL §1 caveat), then rerun `season_final.py` for the chosen design.
2. Under C or A, rate the trimmed builds that replace −25 per cut: 136 (≤4 cuts) about 17 minutes balanced, all 255
   about 32.
3. The penalties for H3, H4, H8 and H9 (§5), about 15 minutes balanced.
4. `--season-check`: determinism, no rematches, deterministic byes and tiebreakers, gate pass rates per window and
   Tier, and the real-choice windows.
5. `--season-sim` with real duels at skill 1.0 on reference decks: invites and titles within ±8 points of §7.
6. The k9-vanquish-soul print date, and whether the calibration misses (42-54) are pool drift.
