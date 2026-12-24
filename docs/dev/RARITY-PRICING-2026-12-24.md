# Rarity pricing: a chase in hours, not weeks (Economy Designer, 2026-12-24)

Design only, no code. Answers the owner's note of 2026-12-24 on the price study
([RARITY-HUNT-RUNS-2026-12-24.md](RARITY-HUNT-RUNS-2026-12-24.md), JAK-157 worktree). Read with
[ECONOMY-TARGETS-2026-12-23.md](ECONOMY-TARGETS-2026-12-23.md): bands 2-5k DP/h average, 2-10k end game; rarity
hunting is a sink. `Camp/` = `src/Ygo.Engine/Campaign/`, `Har/` = `src/Ygo.Harness/`. Hours are always given at
**2,000 / 5,000 / 10,000 DP an hour**, and they assume all the DP earned goes into the chase.

> "millions of dp sounds a bit extreme ... What if you pull a million dp and sell it? ... the dp stuff needs to be
> challenging but not impossible or weeks worth of playing." (owner, 2026-12-24)

Where the numbers come from:
- **Measured:** the study's harness runs (JAK-157).
- **Code:** read from the engine, with file:line.
- **Modelled:** a scratch Monte Carlo of the engine's own rules: foil grade odds, the desk's 10/75/15 roll, the floor
  after a crack, fees and pack prices. It ran 20,000 trials a line and is not part of the repository. Section 3.0
  checks it against the study.

## 1. The sell question

### 1.1 What a pulled Starlight or a graded 10 sells for today

Every sale goes through one rule: **a quarter of the copy's value, and never more than half of what was paid for that
copy** (`Camp/Profile.cs:428`, `SellPrice => Math.Min(Value(copy) / 4, copy.Paid / 2)`). It covers:
- the Sell desk (`Camp/GradeEconomy.cs:191-198`);
- Sell spares (`:206-216`);
- Moth's Sell tab (`Camp/MothsVan.cs:290`);
- a 4th identical copy sold on arrival (`Camp/Profile.cs:643, 648`).

The parts of that rule:
- **Value:** basis × grade multiplier (`Camp/GradeEconomy.cs:42-43`). A Starlight's basis is 2,500 (`:27`).
- **Grade multipliers:** a Raw Mint word is ×1.3 (`:20`), a slab 9 ×2 and a slab 10 ×6 (`:17`).
- **The most any Starlight copy can be worth:** 15,000, a slab 10. So the most it can ever sell for is **3,750**.
- **Paid:** what this one copy cost, and nothing else:
  - a pull's share of its pack, split by basis (`Camp/Profile.cs:1318, 1324`; `Camp/GradeEconomy.cs:51-65`);
  - an order's price (`:349`);
  - a listing's price (`:318`);
  - plus every grading fee paid on the copy (`:107`).
- **Gifts, ante wins and reward copies have Paid 0** and sell for 0 (`Camp/CardUnlocks.cs:428, 447`;
  `Camp/Ante.cs:371`; refusal at `Camp/GradeEconomy.cs:185`).

| Copy | Paid | Value | Sells for |
|---|---|---|---|
| Starlight pulled from a 450 ETCO pack (share computed: 7 commons at 40, a rare at 80, the Starlight at 2,500) | about 390 | 2,500 Raw, 3,250 if it reads Mint | **about 195** (half of Paid binds) |
| Starlight ordered, Raw Near Mint | 3,750 | 2,500 | **625** |
| Ordered Starlight, slab 9 (about 10 tries at 2,500) | about 29,000 | 5,000 | **1,250** |
| Pulled Starlight graded to 10 in one try | about 390 + 2,500 | 15,000 | **about 1,445** |
| Pulled Starlight graded 10 after 3 or more tries | 7,500 or more | 15,000 | **3,750**, the ceiling |
| Old Gus's gift Starlight, Raw | 0 | 2,500 | **0** |

### 1.2 Can a lucky pull be sold for far more than it cost?

**No, not even on the luckiest draw.**
- A copy's value comes from its rarity and grade, not from what the chase cost. A Gem Mint 10 that took 15 million DP
  to pull is worth 15,000 and sells for at most 3,750.
- The half-of-Paid cap means a copy returns at most half of what was spent on that copy itself. The packs that missed
  don't count toward Paid at all.
- **The best possible draw:** a Gem Mint 10 Starlight in the very first pack, graded once.
  - Spent: 450 + 2,500 = 2,950.
  - Back: about 1,445.
  - Net: **-1,500**.
- So hunting is DP-negative on average, and it is negative on every single draw.

**Is a lucky draw acceptable? Yes, and it should stay.** Luck only makes the chase cheaper. It never pays DP back.
That is the shiny moment: finding it early. The rule to keep is "no draw ever returns more than it cost", not "every
player pays the same".

### 1.3 What the arbitrage checks already guard

`--arbitrage` (`Har/Arbitrage.cs`) fails a loop when the best try returns more than it spent (`:158-169`). Some rows
fail at 50% back. These rows reach rarities and grading:

| Row | Where |
|---|---|
| 300 packs of one set, then 4th-copy refunds, then sell everything (at most 50%) | `:199` |
| 20 boosters, grade every Raw Mint to 10s, sell (at most 50%) | `:234-235` |
| Boosters, grade to 10s, sell | `:239-241` |
| Booster box, grade, sell; box with the Top (Starlight) guarantee, sell | `:258-263` |
| Recipe bought outright, grade, sell | `:271-273` |
| Used market, grade, sell; a 4th copy of another version (at most 50%) | `:287-300`, `:334` |
| Special orders, then sell, and then grade and sell | `:339-341` |
| Moth's shelf and used tab, crack, regrade, sell | `:698-710` |
| Orvel's slab, staked, lost, bought back, graded, sold | `:743` |
| Alley Contraband pulls graded and sold | `:868` |

What they guard, and what they don't:
- **The checks are a net. The rule at `Profile.cs:428` is the guarantee.** The checks try fixed seeds, so they cover
  whatever luck those seeds draw. The cap covers every draw.
- **Gap 1: the checks give up early.** `GradeAll` cracks and resubmits at most 3 times (`:151`), so no row today
  grades a copy until it reaches a 10. Any shape below that lets an ordered copy reach 10 needs a row that grades up to
  the guaranteed try.
- **Gap 2: a new way to pay out.** A bounty, a collector who buys slabs, or a value that grows with the chase would have
  to go through `SellPrice`. Then the half-of-Paid cap keeps it safe.

## 2. Targets: hours for each step of the chase

The model is a shiny hunt:
- The odds of each try stay long and visible.
- Each try is cheap and quick, and the player can repeat it.
- A dedicated player finishes one chase in hours, or in a few sessions.
- Bad luck stretches a chase, but a ceiling stops it.

**The anchor is 5,000 DP an hour.** That is the top of the average band and the middle of the end-game band. Gem Mint
chases are post-game play. Hours at 2k and 10k are shown beside it.

| Step | Example | Today (measured) | Target mean | Target p90 |
|---|---|---|---|---|
| Base Starlight (own one) | any Starlight, ordered | 3,750: 1.9 / 0.75 / 0.4 h | **1 hour or less at 5k** (5,000 DP or less) | the same (exact price) |
| Graded 9 | ordered Starlight to slab 9 | about 29,000 (p90 49-66k): 14 / 6 / 3 h | **3 hours or less** (15,000 DP or less) | 5 hours or less (25,000) |
| Gem Mint 10, a common favourite | Effect Veiler (ETCO, 1 in 320) | 272,360 net: 136 / 54 / 27 h | **about 6 hours** (30,000) | 10 hours or less (50,000) |
| Gem Mint 10, the middle | Blue-Eyes (BLMM, 1 in 1,600) | 1,900,574 net: 950 / 380 / 190 h | **about 10 hours** (50,000) | 18 hours or less (90,000) |
| Gem Mint 10, the rarest classic | MST, Dragon's Rebirth (RA05, 1 in 5,582 at 1,500) | about 15,500,000 net: 7,700 / 3,100 / 1,550 h | **15 hours or less** (75,000) | 25 hours or less (125,000) |

**The proposed cap.** The rarest chase must have:
- an expected cost of **75,000 DP or less**: 15 h at 5k, 7.5 h at 10k, 37 h at 2k;
- a p90 of **125,000 DP or less**;
- a **hard worst case**, so nobody is stuck.

Why this cap:
- **"A few sessions, not weeks."** 15 hours is three or four evenings of dedicated end-game play. That is about as
  long as a long shiny hunt takes, which runs from a few hours to a couple of dozen.
- **It is still a real sink.** One deck's three classics in Gem Mint (Blue-Eyes, MST, Rebirth) would cost about
  45,000 + 64,000 + 64,000 = 173,000. That is about 35 hours at 5k and 78% of a New Game+ lap's re-pay (222,000).
  Each chase takes a few sessions, and a full set of Gem Mints takes a season.
- **The order and the slab 9 stay campaign-sized.** The study's hunt fund (about 57,000 over a campaign at a 25%
  share) buys three orders and three slab 9s with room to spare. Gem Mints are what's left to chase after the
  campaign.
- **The 2k floor is the weak spot.** At 2k the rarest chase is about 32 hours, which could be two weeks of evenings.
  Decision 1 covers the cheaper choice if the owner wants the floor player inside "a few sessions" too.

The hours assume all the DP goes to the hunt. The study's hunter put in 25%, which takes four times as long. That is
the player's choice, not a price.

## 3. Shapes that reach the target

### 3.0 The model against the study

The same model, run on today's rules, before refunds:

| Goal | Model mean / p90 | Study (measured) |
|---|---|---|
| Slab 9 from an order | 28,436 / 58,750 | 24,612-29,725; p90 49,000-66,000 |
| Gem Mint 10, Veiler (1 in 320 at 450) | 392,380 | 385,335 |
| Gem Mint 10, Gadget Trio (1 in 550 at 600) | 850,659 | 886,761 |
| Gem Mint 10, Blue-Eyes (1 in 1,600 at 600) | 2,448,473 | 2,310,721 |
| Gem Mint 10, MST (1 in 5,582 at 1,500; 300 trials) | 18,492,353 | about 21,000,000 |

It matches within about 6%, and within noise on the 300-trial line.

**Where the price blows up today.** Three factors multiply together:
- the pull odds of that one card at its top rarity: 1 in 320 to 1 in 5,582 packs, at 450-1,500 a pack;
- only 40% of foil pulls read Mint (`Camp/Profile.cs:149`), so ×2.5;
- about 8.7 tries at 2,500 to turn a Mint-word copy into a 10, which is about 21,700 even after a perfect pull.

A route through packs can't reach the target with odds that still feel rare. Shape B shows this. So the chase has to
be a cheap try the player can repeat, not a pack.

### Shape A: the Loupe's long shot (recommended)

The Grading Desk becomes the hunt. Cracking a slab and sending it back is already the reset: cracking is free, and the
grade can never come back lower than the slab it came from. Shape A makes that loop reach a 10 and puts a ceiling on
bad luck.

1. **The Starlight grading fee goes from 2,500 to 1,000.** Express becomes 2,000. In `GradingDesk.Fee`
   (`Camp/GradeEconomy.cs:79`), the top step (basis 2,000 or more) becomes 1,000. Only Starlight has a basis that
   high, so no other fee moves. 1,000 is about what one duel earns at either pace of the 5k-10k range.
2. **Any copy that has slabbed a 9 can come back a 10.** Ordered copies included. On each regrade of a copy whose
   floor is 9, a separate gem roll gives a 10 at the printing's tier odds. A copy whose true grade is 9 or 10 keeps its
   better odds of 10% or 85%. That keeps a pulled Mint copy as a lucky shortcut.
3. **The tier odds come from the printing's DP per pull**, not from the size of its set. This replaces the multiplier
   that blows up. DP per pull is the pack price × 1 / the card's per-pack odds at that rarity, in the cheapest pack the
   shop sells that holds it (`PackOdds.ForCard`). It is fixed across eras, so a card never changes tier.

   | Tier | DP per pull | Examples (computed from the study's odds) | Gem roll | Sure by try |
   |---|---|---|---|---|
   | A | under 250,000 | Effect Veiler, ETCO (144,000) | 1 in 20 | 30 |
   | B | 250,000 to 2,000,000 | Gadget Trio QCSR, LEDE (330,000); Blue-Eyes, BLMM (960,000) | 1 in 40 | 65 |
   | C | over 2,000,000, or in no pack | MST and Dragon's Rebirth, RA05 (8,400,000) | 1 in 65 | 100 |

4. **Odile's notebook, a pity counter.**
   - It counts the gem tries for each card at each rarity, shared by all of its copies.
   - The try marked "sure by" is a 10.
   - The slab 9 gets the same treatment: 1 in 10 a try, sure by try 20.
   - About 20-23% of players reach the sure try. Most players still see the 10 land by luck.
   - The counter starts at 0, so old saves load. It is a new save line, so it needs `--renumber-test`.
   - A slab 9 already in a save has floor 9 and can start gem rolls at once.
5. **A regrade (a cracked slab sent back) comes back in 1 duel.** A first submission still takes 3 (`Turnaround`,
   `:76`). Without this, time becomes the wall instead of DP. The rarest chase would take about 180 duels, which is
   30 hours at 6 duels an hour, even with the DP in hand. With it, the duels and the DP take about as long as each
   other at 5k.

Each try's result stays fixed by the copy's seed and its submission count (`:117`), so reloading never rerolls. Every
DP goes through `Profile.Spend(Ledger.Grading)`.

**Numbers (modelled, 20,000 trials).** Each line is the cost from nothing, with the order included. The gem lines
include the slab 9 step.

| Step | DP mean / median / p90 / worst | Hours mean at 2k / 5k / 10k | Hours p90 at 2k / 5k / 10k | Duels mean / p90 | Sells for |
|---|---|---|---|---|---|
| Own one (order) | 3,750 exact | 1.9 / 0.75 / 0.4 | the same | 0 | 625 |
| Slab 9 | 12,454 / 10,750 / 23,750 / **23,750** | 6.2 / 2.5 / 1.2 | 11.9 / 4.8 / 2.4 | 11 / 22 | 1,250 |
| Gem Mint 10, tier A (Veiler) | 28,186 / 27,750 / 44,750 / **53,750** | 14.1 / 5.6 / 2.8 | 22.4 / 8.9 / 4.5 | 26 / 43 | 3,750 |
| Gem Mint 10, tier B (Blue-Eyes) | 45,027 / 40,750 / 77,750 / **88,750** | 22.5 / 9.0 / 4.5 | 38.9 / 15.6 / 7.8 | 43 / 76 | 3,750 |
| Gem Mint 10, tier C (MST, Rebirth) | 63,732 / 57,750 / 112,750 / **123,750** | 31.9 / 12.7 / 6.4 | 56.4 / 22.6 / 11.3 | 62 / 111 | 3,750 |

Variants:
- **No notebook** (same odds): the tier C mean is 77,716 and the p90 is 159,750, with no worst case. That breaks the
  cap.
- **Every try express** (2,000): tier C costs a mean of 124,101 for no waiting. Express is the impatient player's
  price, not the hunt's.
- **Turnaround kept at 3:** the same DP, but tier A takes 74 duels, B 123 and C 180.

Sell values (section 1's rule; none of these can be DP-positive):

| Case | Spent | Sells for | Net |
|---|---|---|---|
| Luckiest Gem Mint from an order (one try to 9, one gem try) | 5,750 | 2,875 (half of Paid binds) | -2,875 |
| Typical tier C | about 63,700 | 3,750 (the value cap binds) | about -60,000 |
| Luckiest slab 9 | 4,750 | 1,250 | -3,500 |
| A pulled Mint copy that gems first try | 1,450 | about 695 | about -755 |
| A gift copy graded to 10 | fees only | half the fees at most | negative |

Why A:
- **It changes the least.** The fee, one roll, a counter and the turnaround.
- **It keeps what the owner likes.** The shop still shows the pull odds. A pulled Mint copy is still the jackpot.
- **The hunt is tied to playing.** One try a duel.
- **The DP goes into a sink that already exists** (Ledger.Grading).
- **Every step has a worst case,** printed on the desk.

### Shape B: pity in packs (not recommended)

Pulls stay the only way to a Gem Mint 10. Each card gets a pack counter: after N packs that hold it without the card at
its top rarity, the next one gives it. The grading fee is 1,000 here too, and the Mint word stays at 40%. Numbers are
before refunds. There are few refunds this far from a finished set.

| Chase | N needed | DP mean / median / p90 | Hours mean at 5k | Hours p90 at 5k | Worst |
|---|---|---|---|---|---|
| Veiler (shown "1 in 320") | 20 | 30,271 / 25,850 / 55,900 | 6.1 | 11.2 | none (the Mint word is a 40% roll) |
| Blue-Eyes (shown "1 in 1,600") | 28 | 50,199 / 39,600 / 93,000 | 10.0 | 18.6 | none |
| MST (shown "1 in 5,582") | 17 | 72,351 / 56,000 / 136,500 | 14.5 | 27.3 | none |
| MST with a believable N of 40 | 40 | 158,910 / 124,000 / 308,000 | 31.8 | 61.6 | none |

- **Sell:** the pity copy's Paid is its pack share, about 390-1,000, plus fees. It sells for at most 3,750. Not
  DP-positive.
- **Why not:** to meet the target, the pity has to come every 17-28 packs while the shop says 1 in 5,582. The shown
  odds become a lie. That is a dark pattern, and it kills the rarity feel the owner likes.
- **It misses the cap anyway.** The Mint word is still a 40% roll after the guaranteed pull, so the p90 stays near
  twice the mean and there is no worst case. MST's p90 of 27 hours misses the cap.
- **Its one advantage:** the packs also fill the collection.
- **The same arithmetic rules out per-set price tiers alone.** A pack chase stays inside the cap only if the card
  comes about 1 in 15 to 1 in 50 packs, which is not rare.

### Shape C: a hunt slot at the used market (the alternative)

The market gets one hunt slot for a card the player names, at a rarity they pick. Each look shows that printing in a
slab:
- a 10 at the tier's odds;
- otherwise a 9, 1 in 4 looks;
- otherwise lower.

The first look each refresh (every 5 duels) is free. Another look costs 750 under a new ledger kind. The slab is
bought at its value, exactly like any listing (`Camp/GradeEconomy.cs:284`). The same notebook counts the looks and has
the same "sure by" tries.

| Step | DP mean / median / p90 / worst | Hours mean at 2k / 5k / 10k | Hours p90 at 5k | Sells for |
|---|---|---|---|---|
| Slab 9 (1 in 4, sure by 8, bought at 5,000) | 6,965 / 6,500 / 10,250 / 10,250 | 3.5 / 1.4 / 0.7 | 2.0 | 1,250 |
| Gem Mint 10, tier A (bought at 15,000) | 26,020 / 24,750 / 36,750 / 36,750 | 13.0 / 5.2 / 2.6 | 7.3 | 3,750 |
| Gem Mint 10, tier B | 38,353 / 35,250 / 63,000 / 63,000 | 19.2 / 7.7 / 3.8 | 12.6 | 3,750 |
| Gem Mint 10, tier C | 52,598 / 48,000 / 89,250 / 89,250 | 26.3 / 10.5 / 5.3 | 17.9 | 3,750 |

- **Sell:** a bought slab has Paid equal to its price, so it sells for a quarter of it: 3,750 for 15,000. Look fees are
  never on the copy, and a look can't be sold. Every listing that a look could show sells for less than its price.
  Not DP-positive.
- **Why it's second:**
  - It has the purest reset feel: instant, cheap, with long odds on screen. It also answers the study's market problem
    (owner decision 2).
  - But "pay 750 to roll again" is a slot machine, cut off from playing duels. The game is all-ages, which argues
    against it.
  - It is a new feature: a slot, a ledger kind, a screen and arbitrage rows. Shape A changes an existing desk.
  - Its slab 9 at about 7,000 undercuts the desk.

## 4. Owner decisions (recommendation first)

**Decided (owner, 2026-12-24): Shape A and every recommendation below, as written.**

1. **The target.** **The rarest chase's expected cost is 75,000 DP or less, about 15 hours at 5k. Its p90 is 125,000
   or less, and it has a hard worst case (recommended).**
   - Or anchor at the 2k floor: scale the fee and the worst cases by 0.4, so the rarest chase is about 25,000 and 13
     hours at 2k.
   - Or keep today's prices: a prestige sink of millions.
2. **The shape.** **A, the Loupe's long shot (recommended)** / C, a hunt slot at the market / B, pity in packs (not
   recommended: the shown odds would be false).
3. **The notebook (pity).** **A visible counter with a sure try, reached by about 1 player in 5 (recommended)** / no
   pity (tier C p90 160,000, no worst case) / a softer pity that raises the odds a little after each miss.
4. **Regrade turnaround.** **1 duel for a cracked slab sent back, 3 for a first submission (recommended)** / keep 3
   (the rarest chase takes about 180 duels).
5. **Tiers.** **Three tiers by the printing's DP per pull, fixed across eras (recommended)** / a hand-written table per
   set / one tier for every Starlight (then MST costs the same as Veiler).
6. **Sell rule and values.** **Keep `min(value / 4, Paid / 2)` and today's values: a Starlight 10 is worth 15,000 and
   sells for 3,750 (recommended).** Never let a copy's value follow what its chase cost.
7. **The study's open decisions** (RARITY-HUNT-RUNS §7):
   - **Decision 1: pulls stay a lottery, shown at their real odds, and the desk is the hunt (recommended).** No better
     Starlight odds and no Top box guarantee.
   - **Decision 2: leave the used market as it is under shape A (recommended).**

**For whoever builds A:**
- The spec goes in `docs/dev/RARITY-HUNT-SPEC-<date>.md`.
- Files:
  - `Camp/GradeEconomy.cs`: `Fee`, `Grade`, the turnaround and the tier lookup.
  - The notebook's save line in `Camp/Profile.cs`, with `--renumber-test`.
  - A new `--arbitrage` row: orders and pulls graded up to the sure try, then sold.
  - `Har/RarityHunt.cs`'s expected prices: "Gem Mint 10 from an order: never" becomes the tier table above.
- Rerun `YGO_SIM_HUNT_STUDY=200` and two `--campaign-sim` hunt seeds to measure what this file only models.

## 5. Not measured

- **Shapes A to C are modelled, not run.** They aren't built. The model reproduces the study's measured prices within
  about 6%, but the harness hasn't confirmed any shape.
- **Not every card's tier is known.** Only the study's four reference cards were placed: Veiler A; Gadget Trio and
  Blue-Eyes B; MST and Rebirth C. Placing every top printing needs a harness export of DP per pull.
- **Refunds in shapes B and C are not modelled.** Shape A buys no packs, so it has none.
- **How players will behave:** how many favourites a player hunts, what share of their DP they put in, and whether 1
  duel a regrade feels right. Nobody has played it.
- **Whether players accept an ordered copy reaching a 10, or want the 10 to come from a pull.** Shape A keeps the pull
  as the lucky shortcut, but this is a question of taste.
- **The hours rest on the bands' rates.** Human DP an hour in the post-game is still an estimate (ECONOMY-TARGETS §7).
