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

**Not measured yet: the runs were still going when this pass stopped (2026-12-24, 01:23).** Six full runs are going
in the background from a frozen copy of the build (`build/bin/snap-final`). Their logs are in `build/hunt/`:

| Log | Run | Where it was |
|---|---|---|
| `base-seed1.log` | old build (before JAK-157), seed 1 | circuit 16 of 22, at a wall |
| `off-seed1.log` | new build, hunter off, seed 1 | circuit 8 |
| `on-seed1.log` | `YGO_SIM_HUNT=3`, seed 1 | circuit 9 |
| `order-seed1.log` | `YGO_SIM_HUNT=3 YGO_SIM_HUNT_GOAL=order`, seed 1 | circuit 8 |
| `off-seed2.log` / `on-seed2.log` | hunter off / on, seed 2 | circuits 13 / 9 |

Each run should take about 2-3 hours with all six going at once. To finish this section, compare these lines between the
off and on runs of each seed:
- `Summary:`: duels, walls and DP left, which is the bank at the Gauntlet clear;
- `Rarity hunt:`: the fund left unspent, and what each favourite reached with its DP and hours;
- the per-band `rarity hunt (<band>)` lines.

Then check that no log prints `LEDGER MISMATCH`.

Seen so far in `on-seed1.log` (classic starter, 25% share):
- Old Gus's rival gift at duel 9 met Blue-Eyes' first goal for 0 DP.
- MST was ordered at duel 50 and Dragon's Rebirth at duel 75.
- The fund grows slowly early on: about 3,000-3,800 DP a band in Beginner and Novice.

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
  line so far (237 lines), timings aside.
- `LEDGER MISMATCH`: none in any log so far. The runs haven't reached the end of the campaign, where it is checked, so
  this is **not yet verified**.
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
