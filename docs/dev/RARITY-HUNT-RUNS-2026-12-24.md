# Rarity hunt runs (JAK-157, 2026-12-24)

Measures the rarity sink of [ECONOMY-TARGETS-2026-12-23.md](ECONOMY-TARGETS-2026-12-23.md) §5 with the game's own
code. `Har/` = `src/Ygo.Harness/`, `Camp/` = `src/Ygo.Engine/Campaign/`. Hours are DP divided by the bands' rates:
2,000 / 5,000 / 10,000 DP an hour (§1). All numbers below are measured unless marked "computed".

## 1. What was built

`--campaign-sim` gets an optional rarity hunter (`Har/RarityHunt.cs`, wired into `Har/CampaignSim.cs`). It is off by
default: with no `YGO_SIM_HUNT*` variable the hunter is null, the shop's reserve is 0, and the sim shops exactly as
before (checked in §6).

| Variable | Meaning |
|---|---|
| `YGO_SIM_HUNT=<n>` | n favourite cards, picked from the starting main deck: the cards whose top orderable printing ranks highest in §5's table (Starlight, Ghost, QCSR, other premium, Secret), then by the engine's price, then by copies in the deck |
| `YGO_SIM_HUNT_CARDS=code,code` | name the favourites instead |
| `YGO_SIM_HUNT_SHARE` (0.25) | the share of the DP earned by playing (refunds and sales left out) that goes into the hunt fund. The shop leaves the fund alone |
| `YGO_SIM_HUNT_GOAL` (`gem10`) | the last goal chased: `order`, `slab9` or `gem10`. Once nothing is left to chase, the fund goes back to the shop |
| `YGO_SIM_HUNT_STUDY=<trials>` | no duels: prices every goal on fresh post-game profiles, then exits |

The hunter goes breadth first: it gets every favourite one copy first, then a slab 9 of each, then a Gem Mint 10.
- **Own one:** a special order (`UsedMarket.Order`). A gift, pull or used copy at the top rarity also counts.
- **Slab 9:** the Grading Desk, standard (`GradingDesk.Submit`; express only when a deck needs the copy). It grades only
  copies known to reach 9: ordered copies (always true 8) and Mint-word copies (true 9 or 10).
- **Gem Mint 10:** packs of the booster with the best price over odds (`PackOdds.ForCard`), until a pull at the top
  rarity reads Mint. Then that copy is graded until it slabs a 10.
- **Used market:** checked every duel (`UsedMarket.Listings`, the app's pool: every Recipe Book deck's cards). The hunter
  buys a listing when it meets an open goal more cheaply than its own route.

It acts only on what a player sees: a Raw copy's word and a slab's grade. Every DP moves inside the engine's own calls,
through `Profile.Spend` and `Profile.Earn`. The hunter keeps its own tally per card and goal, net of refunds. The study
checks every price against §5's figures, which the harness writes down separately from the engine. A price more than
10% off prints `OFF SPEC` (50% off for the slab 9 mean, which varies a lot).

Run:
```bash
YGO_SIM_HUNT=3 dotnet build/bin/<copy>/Ygo.Harness.dll --campaign-sim --seed 1          # in the campaign
YGO_SIM_HUNT=3 YGO_SIM_HUNT_STUDY=200 dotnet build/bin/<copy>/Ygo.Harness.dll --campaign-sim --seed 1   # the price study, about 4 min
```

## 2. The DP and hours per goal (study, 200 trials, post-game shop)

The classic starter's favourites are Blue-Eyes White Dragon, Mystical Space Typhoon and Dragon's Rebirth, all at
Starlight. Two reference cards match §5's examples: Effect Veiler (an ETCO Starlight) and Gadget Trio (a LEDE QCSR).

| Goal | Card | DP (mean; median, p90) | Hours at 2k / 5k / 10k | §5 |
|---|---|---|---|---|
| Order Raw Near Mint | any Starlight | 3,750 (exact) | 1.9 / 0.8 / 0.4 | 3,750: **matches** |
| Order | Gadget Trio QCSR | 1,350 | 0.7 / 0.3 / 0.1 | 1,350: matches |
| Three ordered copies | any Starlight | 11,250 | 5.6 / 2.3 / 1.1 | 11,250: matches |
| Slab 9 from an order (order included) | Blue-Eyes / MST / Rebirth / Veiler | 29,725 / 29,600 / 27,975 / 24,612; median about 21,000, p90 49,000-66,000 | about 14 / 6 / 3 | about 29,000: **matches**, wide spread |
| Slab 9, express instead | Starlight | about 52,000-56,000, no wait | about 27 / 11 / 5.5 | not in §5 |
| Gem Mint 10 by pulling, ETCO odds | Effect Veiler (1 in 320 at 450) | 385,335 before refunds; **272,360 net** (median 205,854, p90 622,396) | 193 / 77 / 39 before refunds; 136 / 54 / 27 net | 310,000-380,000: **matches** before refunds |
| Gem Mint 10 by pulling, LEDE QCSR | Gadget Trio (1 in 550 at 600) | 886,761 before refunds; 666,442 net | 443 / 177 / 89; net 333 / 133 / 67 | 670,000-830,000: matches before refunds, slightly above |
| Gem Mint 10 by pulling | Blue-Eyes (BLMM, 1 in 1,600 at 600) | 2,310,721 before refunds; 1,900,574 net | 1,155 / 462 / 231; net 950 / 380 / 190 | §5's method at these odds: 2,422,500 |
| Gem Mint 10 by pulling | MST, Dragon's Rebirth (RA05, 1 in 5,582 at 1,500) | about 21,000,000 before refunds; about 15,500,000 net | about 10,500 / 4,200 / 2,100; net about 7,700 / 3,100 / 1,550 | §5's method at these odds: 20,956,875 |
| Gem Mint 10 in boxes (computed: packs at 20% off; only on the featured shelf) | Veiler / Blue-Eyes | about 199,000 / 1,442,000 net | 100 / 40 / 20 and 721 / 288 / 144 | not in §5 |
| Gem Mint 10 from an order | any | never: an ordered copy is true 8, best slab 9 in 200 regrades | never | §5 agrees |

Findings:
- **§5's three prices hold** for the cards it names. An order is exactly 1.5× basis, a slab 9 costs about 29,000, and an
  ETCO-era Gem Mint 10 costs 310,000-380,000 before refunds.
- **Refunds take 25-30% off the pulled Gem Mint 10.** Opening hundreds of packs of one set makes many 4th copies, and
  each pays back at most half the pack. Net, the ETCO Starlight 10 is about 270,000. §5 does not count this.
- **Which set the Starlight is in decides everything.** The classic starter's Starlights sit in BLMM (1 in 1,600) and
  RA05 (1 in 5,582 at 1,500 a pack). Their Gem Mint 10s cost 2 to 21 million DP. That is 230 to 2,100 hours even at
  the 10k ceiling. §5's "tens to hundreds of hours" holds only for 1-in-300 sets.
- **The slab 9 has a long tail.** Each try is a 10% roll, so p90 is 18-25 tries, about 60,000 DP and 70 duels of desk
  wait. The mean also hides about 30 duels (5 hours) of turnaround. Express removes the wait for about twice the DP.

## 3. The unknowns of §5

**Used-market odds** (`UsedMarket.Listings` over 10,000 refreshes, plus the real `Listings` on a one-card pool scaled by
1/1,397, the in-era pool):

| Card at Starlight | Random slots: any / Raw Mint / slab 10 | A wish slot (only while you own fewer than you want) |
|---|---|---|
| Blue-Eyes | 1 in 12,929 / 245,088 / 798,286 refreshes (10,774 / 204,240 / 665,238 h at 6 duels an hour) | shown 1 in 213 refreshes (177 h); Raw Mint 1 in 10,000 |
| MST | 1 in 12,557 / 234,790 / 735,263 | 1 in 200 (167 h); Raw Mint 1 in 10,000 |
| Dragon's Rebirth | 1 in 6,239 / 116,904 / 417,015 | 1 in 54 (45 h); Raw Mint 1 in 1,429 (1,190 h) |
| Effect Veiler | 1 in 9,348 / 163,392 / 570,204 | 1 in 112 (94 h); Raw Mint 1 in 10,000 |
| Gadget Trio (QCSR) | never: no Recipe Book deck plays it, so it isn't in the market's pool | never |

- In 10,000 real refreshes the random slots never showed a slab 10 of any favourite. In practice **the used market is
  not a way to hunt a top printing.**
- A random slot picks 1 card in 1,397, and then a Starlight gets 0.5-0.9% of that card's slots. Rarities are weighted
  by 1 over their price.
- The wish slot is 100 times better, but a player can only wish for a card they own fewer of than they want (at most
  3). A deck player who owns 3 copies can never wish for the Starlight.
- A wish slot is never a slab. `WishSlots` (4) is below `RawSlots` (17), so a wished card always comes Raw.

**Cracking and regrading:**
- `GradingDesk.Crack` costs 0 DP (measured).
- Cracking drops the copy's value from 5,000 (slab 9) to 2,500 (Raw Near Mint) until it comes back.
- Each regrade costs the full fee again: 2,500 for a Starlight standard, 5,000 express, and 3 duels away.
- A cracked slab can never come back lower (the floor). An ordered copy tops out at 9.
- Slab values from `Pricing.V`: slab 9 is 2× basis (5,000), slab 10 is 6× (15,000). Both as §5 says.

**Gifts.** A rival gift is the card's rarest printing when you already own 3 copies (`CardUnlocks.RivalGift`). Old Gus's
gift gave the seed-1 hunter a Starlight Blue-Eyes at duel 9 for 0 DP.

## 4. How the hunt changes the campaign and the bank at the Gauntlet clear

Six full runs of the whole campaign, from a frozen copy of the build (`build/bin/snap-final`). Logs are in `build/hunt/`.
Every run cleared **22 of 22 circuits with no walls**. Seeds 1 and 2; "hunt" is `YGO_SIM_HUNT=3` (the classic starter's
three Starlights, 25% share, goal `gem10`); "order" is the same with `YGO_SIM_HUNT_GOAL=order`.

| Run | Duels | Packs | Cards owned | DP left at the Gauntlet clear | Hunt fund still unspent |
|---|---|---|---|---|---|
| `base-seed1` (build before JAK-157) | 398 | 460 | 3,971 | 245 | n/a |
| `off-seed1` (new build, hunter off) | 398 | 460 | 3,971 | 245 | n/a |
| `on-seed1` (hunt) | 386 | 338 | 2,998 | 2,503 | 2,396 |
| `order-seed1` (hunt, goal order) | 404 | 411 | 3,532 | 150 | 0 |
| `off-seed2` (hunter off) | 381 | 437 | 3,747 | 329 | n/a |
| `on-seed2` (hunt) | 379 | 335 | 3,053 | 1,260 | 943 |

### What the hunter costs the deck

- **Fewer packs and cards.** Seed 1: 338 packs against 460 (-27%) and 2,998 cards against 3,971 (-24%). Seed 2: 335
  against 437 (-23%) and 3,053 against 3,747 (-19%). Collection size at the Gauntlet clear: 1,855 different cards
  against 2,336 (seed 1); 1,921 against 2,348 (seed 2).
- **The campaign does not stall.** Duels barely move: 386 against 398 (seed 1), 379 against 381 (seed 2). No run hit
  a wall. The Gauntlet alone took 29 and 19 duels in the two hunt runs against 18 and 10 with the hunter off, the one
  place the thinner decks show, and the hunt runs still finished in fewer duels overall.
- **The hunt spends 56,250 DP net per run** (11,250 on orders and 45,000 on grading in both seeds), about a quarter of
  the 230,000-237,000 earned. DP into the fund over the campaign: 58,646 (seed 1), 57,193 (seed 2). It is DP the shop
  would otherwise put into packs.
- **Whole-campaign spend by sink, seed 1 hunt run:** packs 110,200, selection packs 57,000, grading 45,000, orders
  11,250, recipes 12,270. The seed 2 off run puts 144,950 and 77,750 into packs and selection packs and nothing into
  grading or orders.

### Where the Gauntlet bank lands

| Run | DP into the Gauntlet | DP at the clear | In the hunt fund | Left for the shop |
|---|---|---|---|---|
| off, seed 1 | 396 | 245 | n/a | 245 |
| hunt, seed 1 | 1,452 | 2,503 | 2,396 | 107 |
| order, seed 1 | 396 | 150 | 0 | 150 |
| off, seed 2 | 579 | 329 | n/a | 329 |
| hunt, seed 2 | 2,106 | 1,260 | 943 | 317 |

The hunt runs end with a higher bank, but almost all of it is the hunt's own fund (2,396 of 2,503; 943 of 1,260). The
shop's own bank is no better than the off runs' (107 and 317 against 245 and 329). The hunter does not leave DP stuck
anywhere the shop could have used: the fund is reserved for goals that were then too expensive.

### Circuit by circuit DP (bank at the end of each circuit)

The log's `DP a -> b` per circuit is the bank at the start and end of the circuit. Bank at the end, circuits 1 to 22:

| Run | Bank at the end of circuits 1-22 |
|---|---|
| off, seed 1 (= base) | 44, 44, 22, 70, 184, 183, 33, 79, 74, 211, 23, 111, 36, 621, 542, 3,794, 259, 1,155, 28, 577, 396, 245 |
| hunt, seed 1 | 525, 1,295, 2,089, 3,206, 797, 1,959, 3,279, 703, 91, 2,145, 1,429, 730, 305, 97, 617, 3,341, 451, 3,357, 2,925, 1,516, 1,452, 2,503 |
| order, seed 1 | 525, 1,295, 2,089, 3,206, 797, 1,959, 3,279, 703, 103, 20, 172, 139, 64, 476, 304, 5,320, 425, 907, 222, 193, 396, 150 |
| off, seed 2 | 48, 57, 126, 105, 3, 78, 113, 115, 33, 98, 105, 117, 142, 675, 621, 5,683, 795, 734, 128, 22, 579, 329 |
| hunt, seed 2 | 625, 1,235, 1,987, 2,792, 170, 1,652, 2,977, 1,045, 2,545, 2,064, 1,239, 889, 589, 646, 569, 3,484, 2,092, 724, 724, 1,692, 2,106, 1,260 |

The hunt banks sit in the hundreds to thousands all campaign because they include the fund, a reserve that only goals
can spend; the shop sees less. The off runs stay under 250 until circuit 14. The order run follows the hunt run for
eight circuits, then runs low like the off runs once its fund is gone.

### The fund in the two hunt runs

| Band | Seed 1: into fund / spent net / fund left | Seed 2: into fund / spent net / fund left |
|---|---|---|
| Beginner | 3,015 / 0 / 3,015 | 2,677 / 0 / 2,677 |
| Novice | 3,834 / 3,750 / 3,099 | 4,029 / 3,750 / 2,956 |
| Intermediate | 5,095 / 6,250 / 1,944 | 5,092 / 6,250 / 1,798 |
| Advanced | 5,702 / 7,500 / 146 | 5,863 / 7,500 / 161 |
| Expert | 16,131 / 16,250 / 27 | 14,967 / 13,750 / 1,378 |
| Master | 18,497 / 17,500 / 1,024 | 17,902 / 17,500 / 1,780 |
| Gauntlet | 6,372 / 5,000 / 2,396 | 6,663 / 7,500 / 943 |

### What the favourites reached

| Run | Blue-Eyes | Mystical Space Typhoon | Dragon's Rebirth |
|---|---|---|---|
| hunt, seed 1 | own one at duel 9 (Old Gus's gift, 0 DP); slab 9 at duel 334 for 21,250 DP; goal Gem Mint 10 | ordered at duel 50 (3,750); slab 9 at duel 156 for 13,750; goal Gem Mint 10 | ordered at duel 75 (3,750); slab 9 spent 21,250 DP and **not reached** |
| hunt, seed 2 | own one at duel 12 (gift, 0 DP); slab 9 spent 31,250 and **not reached** | ordered at duel 36; slab 9 spent 21,250 and **not reached** | ordered at duel 77; slab 9 not tried |
| order, seed 1 | own one at duel 9 (gift) | ordered at duel 50 | ordered at duel 75 |

- **No run got a Gem Mint 10.** Seed 1 reached the Gem Mint 10 goal for two cards (Blue-Eyes after the duel 334 slab,
  MST after its duel 156 slab) and bought no packs toward it ("0 packs" on every favourite). §2's odds put these
  at 2 to 21 million DP, so a 25% share never gets there.
- **Slab 9s are real.** Two in seed 1, none in seed 2: grading is a 10% roll per try and seed 2 spent 52,500 DP on
  18 gradings without a hit.
- **The order run used its whole fund:** it ends with fund 0 of the 150 DP banked. It put 8,076 DP into the fund
  (3,015 / 3,834 / 1,227 in Beginner, Novice and Intermediate, then nothing) and spent 7,500 on two orders. Its goal
  was met by duel 75, so the fund went back to the shop from the Advanced band on. It ended with 411 packs and 3,532
  cards, between the off and hunt runs.

### The market

The used market never showed a favourite at its top rarity: **0 times in 78 refreshes (seed 1 hunt), 0 in 76 (seed 2
hunt), 0 in 16 (order run)**, 170 refreshes in all. That matches §3's odds (a Starlight in 1 refresh in 6,000 to
13,000 on random slots). Nothing was bought from the market and all three favourites show "0 used".

### Ledger

`grep -c "LEDGER MISMATCH" build/hunt/*.log` gives 0 for every log, including all six runs. The Gauntlet ledger lines
read 100.6% (base), 100.6% (off, seed 1), 95.9% (hunt, seed 1), 101.0% (order), 101.1% (off, seed 2) and 103.2%
(hunt, seed 2) of the earnings spent, 90.7%-99.4% of the DP on hand.

### What this means

- **Hunting a rarity slows deck growth by about a fifth to a quarter but does not stall the campaign.** All six runs
  clear every circuit, with no walls and about the same number of duels.
- **The DP the hunter takes comes straight out of packs.** An order (3,750 each) is cheap, a slab 9 costs about
  14,000-31,000 in these runs, and a Gem Mint 10 is out of reach.
- **The market almost never offers top rarities**, so it is not a route to a favourite (owner decision 2).
- **Hunter off changes nothing:** `off-seed1` equals `base-seed1` on every line (diff of the two logs: only the load
  time differs).

## 5. A broken price shows

Two mutants, built in a scratch copy of the source (`build/hunt/mut-a`, `mut-b`; the worktree's engine untouched), run
through the study with Effect Veiler, 5 trials:

| Mutant | What the study printed |
|---|---|
| A: `Pricing.Unit` Starlight 2,500 → 250 | `basis 250 DP (section 5: 2,500 -- OFF SPEC)`; `order Raw Near Mint: 375 DP ... section 5: 3,750 -- OFF SPEC`; `slab 9 ... DP mean 815 ... section 5: about 29,000 -- OFF SPEC` |
| B: `UsedMarket.OrderPrice` × 1.5 → × 1.0 | `order Raw Near Mint: 2,500 DP ... section 5: 3,750 -- OFF SPEC`; `slab 9 ... DP mean 13,500 ... -- OFF SPEC` |
| none (the real prices, both 200-trial studies) | 0 `OFF SPEC` lines |

Mutant A first exposed a gap. The hunter picked the "top" rarity by the engine's price, so a broken Starlight price
quietly moved the target to QCSR and nothing was flagged. The top rarity is now ranked by §5's own table first, and
the mutant is flagged. Under the real prices both rankings pick the same rarity, so the campaign runs (started before
this change) are unaffected. The slab values are checked against 2× and 6× the engine's own basis, so mutant A's
500 / 1,500 aren't flagged there; its basis line is.

## 6. Verification

- `--campaign-test`: "All campaign checks passed" (`build/hunt/campaign-test.log`, from `snap-final`).
- `--arbitrage`: "No buy -> sell loop is DP-positive", with no failed row (`build/hunt/arbitrage.log`, from `snap-final`).
- **Hunter off = before.** `off-seed1.log` (new build) matches `base-seed1.log` (the build before JAK-157) on every
  line (721 lines), timings aside (`diff` shows only the card-load time).
- `LEDGER MISMATCH`: none in any of the six full-run logs (`grep -c` gives 0 for each). All six reached the Gauntlet
  clear, where it is checked. Verified.
- Mutants: §5. Studies: `build/hunt/final-study-favourites.log`, `final-study-reference.log` (final build).
- Review: an independent Code Reviewer (Opus) found 9 issues; all were fixed. The most serious were:
  - grading copies that can never slab 9;
  - the Gem Mint 10 line compared against §5 at the wrong odds;
  - the market odds copied from the engine's rules instead of measured;
  - the loaner deck counted as a saved deck;
  - refunds counted as income.

## 7. Owner decisions (recommendation first)

1. **Starlight Gem Mint 10s in RA05 and BLMM cost 2 to 21 million DP.** **Accept it as the extreme prestige sink and
   tell players the odds (recommended)** / give the rarity sets better Starlight odds / let boxes guarantee a Starlight
   (`ShopPrices.BoxGuarantee = Top`). Not decided.
2. **The used market can't find a top printing** (a slab 10 Starlight shows about once in 400,000-800,000 refreshes).
   **Leave it: orders and pulls are the hunt (recommended)** / let a wish slot be a slab, or let a player wish for a card
   they already own 3 of. Not decided.
