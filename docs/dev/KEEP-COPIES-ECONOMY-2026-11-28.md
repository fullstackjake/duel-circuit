# Keep extra copies (JAK-38): economy (Economy Designer, 2026-11-28)

> Implemented (2026-11-29): see [KEEP-COPIES-SPEC-2026-11-28.md](KEEP-COPIES-SPEC-2026-11-28.md), "As built". The owner chose option c (keep every version), Sell spares now, and picks as a preference (2026-11-28).

The DP side of "keep extra copies, and choose which copy each deck slot plays", for the coming
`KEEP-COPIES-SPEC-2026-11-28.md`. Code facts: [KEEP-COPIES-FACTS-2026-11-28.md](KEEP-COPIES-FACTS-2026-11-28.md).
Design only: no code was changed. **(guess)** marks an assumption; everything else is read from code or a save, or
comes from a model.

**Sources of numbers:**
- the owner's real save, read only;
- `build/climb-e/arbitrage-2.txt` (the last full `--arbitrage` run);
- the shop-price and proof sims (SHOP-PRICES-2026-11-01, PROOF-2026-11-01, `build/scratch-econ/campaign-sim.log`);
- the bank model in ENDGAME-ECONOMY-2026-11-25;
- a scratch Monte Carlo of one booster set's pulls under each keep rule:
  `/private/tmp/claude-501/-Users-jeykjoseph-Games/4e3d2e53-7be3-4fae-aee3-c2bceb1ee7e6/scratchpad/keepsim.py`
  (not committed). The modelled set has 60 Commons, 20 Rares, 10 Supers, 8 Ultras and 5 Secrets: 7 Commons, 1 Rare
  slot and 1 foil slot a pack at 300 DP, the pack grade odds of `Grades`, and a sell price of min(V/4, Paid/2).

## Recommendation in five lines

1. **Option (c), "a playset of each version".** Nothing you own is ever sold or displaced. A new Raw copy sells on
   arrival only when you already hold 3 Raw copies identical to it: same rarity, printing, text and condition word.
2. **A version is** rarity + printing (set code; "not recorded" counts as its own) + canonical text + the Raw
   condition word (Mint covers Raw 9 and 10). Slabs and copies at the Grading Desk never count and never go, so the
   rule can never give a hidden 10 away.
3. **The pack, box and structure refunds stay** for those identical copies, capped at half the price as today. There
   is no replacement and no new ledger kind. A one-click **Sell spares** at the Sell desk pays the same `SellPrice`
   under `sell`. It sells what isn't a playset or the best of its version.
4. **Every sale, automatic or by hand, pays min(V/4, Paid/2).** Paid only ever holds DP really spent on that copy,
   so no loop can come out positive, and `--arbitrage` stays at 0.
5. **No migration.** Old saves (at most 3 a card) load as they are. Pins on deck slots are preferences, not locks, and
   cost or pay no DP.

## 1. What the 4th-copy auto-sale pays today

**How it pays** (Profile.cs:947-971, 989-1020; BoosterBox.cs:66-80; DeckAccess.cs:229-253):
- `Collection.Take` sells the lowest-valued Raw copy among the 4: either the new copy, or one you owned that it
  displaces.
- The sale pays `SellPrice` = min(V/4, Paid/2).
- Per pack, the total is capped at half the price: `refund.pack`, and for boxes `BoxRefundShare` 0.5. Recipe packs
  (`refund.recipe`) and structure decks (`refund.structure`) are capped the same way.
- Purchases pay a displaced copy's price with no cap: the used market (`refund.used`), special orders
  (`refund.order`), and the van and rail (`refund.alley`).
- Gifts, ante wins, Prize and Contraband pulls pay nothing. When they displace a paid copy, that copy's DP is simply
  lost (Ante.cs:489, CardUnlocks.cs:429).

**Measured:**

| Where | 4th-copy DP | Share | Notes |
|---|---|---|---|
| Owner's save (45 duels, 8,600 EXP, 134 packs) | `refund.pack` **1,989** | **3.9%** of 50,589 earned; **7.1%** of 27,910 pack spend | 1,418 copies made (`copies` NextId 1,419), 1,126 kept: **~292 sold on arrival, ~6.8 DP each** |
| Bot sim, Beginner band (Nov 25 log) | 1,641 | 12% of 14,091 | The bot spends ~100% on packs |
| Shop-price sims, Advanced band, band prices | 1,100-2,200 | 5-9% | Flat-priced selection churn was 36% before the fix |
| `--arbitrage`, boosters into a finished set | 40.5% mean, **49.2% best** of the pack price back | | The cap is 50% |

**Whole campaign (guess):**
- About 325k DP gross reaches the Gauntlet's clear (ENDGAME-ECONOMY section 2).
- A player like the owner spends ~80% of it, about half on packs: ~130-150k on packs.
- At a 7-15% refund (it rises as sets fill), that is **~10-20k DP, about 3-6% of lifetime income**.
- Post-game it's smaller still. Champions spend 7-9% of a ~150k bank, and the big post-game faucets (the Library,
  guests, New Game+ at ~222k a lap) are duel pay.

**If the auto-sale went away entirely (option a):**
- The faucet loses ~4% of income in a save like the owner's, and up to ~12% for an early player who churns packs.
- **That DP isn't destroyed.** It stays in the copies, and the Sell desk pays the identical price for them by hand.
- So the real pacing change is friction. A player who never visits the Sell desk earns ~4-12% less early on. One who
  does earns the same, a little later.
- No band's gate depends on refunds. Early bands run on duel pay and prizes (74-88% in every sim).

**Under the recommendation (c), from the model:**

| Packs of one set | Today: refund / copies kept | (c): refund / copies kept | (c) keeps of today's refund | Copies vs today |
|---|---|---|---|---|
| 36 (owner-like depth) | 8.8% / 229 | 2.2% / 302 | **25%** | 1.3x |
| 48 | 12.6% / 258 | 3.9% / 380 | 31% | 1.5x |
| 100 | 24.3% / 299 | 11.8% / 593 | 49% | 2.0x |
| 200 | 33.9% / 309 | 22.2% / 757 | 65% | 2.4x |
| 1,000 | 43.1% / 309 | 39.2% / 1,013 | 91% | 3.3x |

- In a save like the owner's, (c) would have paid ~500 instead of 1,989 DP: **about 3% of income** (guess, by the
  36-pack row).
- **Sell spares** gets back ~70% of today's refund at that depth (the "playset + 1 of each version" rule modelled as
  c1: 6.1% against 8.8%).
- The cut is small, opt-out and early. It is also welcome on the sink side: the game is short of late wants, and each
  kept version is a reason to open, grade and buy (section 3).

## 2. The options

| | What happens to a 4th copy | Collector | Early DP | Save size | Verdict |
|---|---|---|---|---|---|
| **(a)** No cap; selling only by hand | Kept, always | Best | −4 to −12% income unless sold by hand | Every pull: unbounded (section 4) | Too much bulk: 50 identical Commons per card |
| **(b)** Cap 10-12, auto-sale above | Kept up to the cap, then the worst goes (today's displacement) | Hunting stops at 12; a 12th Common can still push out a rarity | ~−3 to −8% | ≤ 12 per card | An arbitrary number with today's displacement rule kept: the worst of both |
| **(c)** No cap; a 4th identical Raw copy sells | Kept unless it's the 4th identical one | Every rarity, printing, text and condition, and a matched playset of each | −1 to −3% (more for pack-heavy early play), recoverable | Bounded by versions, ~1.3-3.3x today | **Recommended** |
| **(d)** Toggle Keep / Sell extras | Either rule | Player's call | Player's call | (a)'s risk when on | DP-neutral, but double the test surface. Later, if asked |

**Why (c):**
- It gives the owner everything in the ticket: every rarity, condition, printing and errata text, and the power to
  build a deck of 3 matching copies of any version.
- It never sells something the player can't replace with an identical copy.
- It keeps "3" as the one number players already know: 3 per deck, and 3 identical spares before the shop pays you
  instead.
- It is DP-safe by construction. The auto-sold copy is always the new one, since the four copies have equal value and
  ties go to the older id. So no paid copy is ever displaced, and a pack's refund can only come from its own pulls.
- The extras are bounded per card by its versions, not by how many packs were opened.

**The rule, exactly** (replaces `Outgoing` and `KeepLoneText`):
- **Version key:** (base code, rarity, `Set` with "" as "not recorded", `Canonical(Text)`, `Grades.Word(min(Grade, 9))`).
- **Selling on arrival:** a Raw copy sells on arrival when you already own ≥ 3 Raw copies with its key that aren't at
  the desk. Anything else is kept.
- **Slabs** are never sold on arrival and never counted toward a key's three.
- **`WouldKeep(copy)`** is false only for such a copy.
- **`Added.Replaced`** is always null.
- **Hidden grades:** the key uses the word, never the true grade, so a Raw 9 and a Raw 10 are the same version. Which
  one goes depends on id, so nothing leaks (the post-game plan's "nothing gives a hidden 10 away").
- **Supersedes** CARD-VERSIONS-SPEC 4.3 D4 ("the cap is unchanged") and the lone-text knob. Every text is now its own
  version, so a lone text can never go.

**Constants:** split `MaxCopies` into `DeckCopies = 3` (decks, AutoDeck, loaners, Ban Passes, the editor: unchanged)
and `IdenticalCopies = 3` (the arrival rule). These checks move to `Count(code) >= DeckCopies`, with no behaviour
change: the Card Trader, recipes, Make it yours, set gifts, drops, bounties and trade offers. They are
deck-completion services, and their copies are free (Paid 0) or bought at full price.

## 3. Refund replacement, loops and the sell-price rule

**Replace the pack refund? No.**
- Under (c) it still exists, for identical copies, with today's cap. Under (a) or (d) it would simply not trigger.
- A "keep bonus" or any other compensation would be a new faucet with nothing behind it.
- The value is in the copies, and the Sell desk pays for them.
- What players need is a cheap way to cash in: **Sell spares** (owner decision 3).
  - It keeps, per card, the best 3 copies of each text (the playsets decks can draw), the best copy of every other
    version, every slab, and every copy a saved deck needs or pins.
  - It sells the rest through `SellDesk.Sell`, one copy at a time, under `sell`, and shows the total before
    confirming.
  - Gifts (Paid 0) are skipped. They can never sell.

**Can keeping extras be DP-positive? Checked path by path:**

| Loop | Why it can't be positive |
|---|---|
| Keep, then sell by hand above the auto-sale | Both pay min(V/4, Paid/2). A pack's Paid shares add up to its price exactly (`Pricing.Shares` gives the rounding to the best pull), so hand-selling a whole pack pays ≤ price/2. That's the same bound as the cap, which becomes a belt on braces |
| Sell price vs paid | Every sale ≤ Paid/2 < Paid. Paid is set only from DP spent: a pack or box share, a structure or recipe share, the listing price, the order price, fees and the rail price. Gifts, ante, Prize and Contraband copies stay at 0 |
| Grading kept Raw Mints for 10s (crack, resubmit) | The fee is added to Paid, so the sale is ≤ (share + fees)/2. Example: a Common Gem Mint slab is worth 240 and sells for 60 against a 100 fee. Today's best loop returns 43-44%. More copies mean more submissions, which makes this a sink |
| Used market or van: buy, then sell | Paid = the price, so the return is ≤ 50%; measured 24-50% |
| Special orders | 16.7% at best |
| Alley stakes | Won copies are Paid 0 and alley duels pay 0 DP. Extras give more stakeable cards (Orvel's ≥ 1,000 still applies), but a lost stake is a sink, and a rail buy-back adds its price to Paid. (c) also ends today's silent loss of a paid copy that an ante win displaced |
| Buy the same structure or recipe twice | Shop copies are Raw 8, one printing, so the 2nd deck's copies are identical: today's capped refund, unchanged |
| Toggle (d) on and off | Switching never sells anything retroactively. Only new arrivals follow the setting, and both paths pay the same price |

**The sell-price rule that keeps `--arbitrage` at 0:**
- Every DP paid for a copy, whether sold on arrival, at the Sell desk, through Sell spares or at Moth's Sell tab, is
  **min(V/4, Paid/2)**.
- Paid only rises by DP the player actually spent on that copy, and never falls.
- Auto-sales stay capped per purchase at half its price.
- A copy with Paid 0 never pays.
- Purchases that would sell on arrival are refused, not refunded (owner decision 6): the used market, orders, the van
  and the rail.

## 4. Save size and performance

**Today:**
- A copy line is ~61.5 bytes.
- The owner's 1,126 copies are 69 KB of a 76 KB save, at 134 packs by duel 45.
- The QA champion (qa-night5) held 1,005 copies after 105 packs.

**How many packs a long save opens (guess):**
- A full campaign: ~750-1,200 packs, at the owner's ~3 packs a duel over ~250-400 duels.
- A collector's post-game: +500-2,000.
- A champion's box spree: ~26 boxes from a 150k bank, about 620 packs or 5.6k pulls in an evening.
- Total: **~2,000-3,000 packs, ~18-27k pulls.**

| Rule | Copies in a long save | Save |
|---|---|---|
| Today | ~3-9k (3 per distinct card owned, guess) | 0.2-0.6 MB |
| (c) | ~1.5-3.3x today (model), **~6-20k** | **0.4-1.2 MB** |
| (a) or (d) Keep | every pull plus gifts, **~20-30k**; ~50k for a box-heavy champion | 1.2-3 MB |

**Is a cap needed?**
- **None for (c).** Versions bound it: a card saturates at about 3 copies × 3 common condition words per rarity and
  printing. The model levels off at ~10 a card even after 1,000 packs.
- If (a) or (d) is built, add a guard: identical Raw copies beyond 30 a version still sell on arrival (guess at the
  number, owner decision 4). The reason is load time, not DP. `Insert` re-sorts a card's list on every copy, which is
  O(k² log k) per card at load. That's harmless at ~10-30, but ~1 s for a Common held 1,000 times (guess).

**Notes for the build:**
- `Load` should insert all copies and sort each list once.
- Unity reads `Collection.All` in ~113 places (the desk badge, the van, the shop). At 10-20k copies, any of those
  called per frame must be cached.
- The binder (JAK-39) needs paging.
- The save is still rewritten whole, with a .bak copy, at every save. At ~1 MB that's milliseconds.

## 5. Ledger, LedgerCheck and arbitrage

**Ledger:**
- **No new kind, and none changed.** `refund.pack`, `refund.recipe` and `refund.structure` stay live, for identical
  copies.
- `refund.used`, `refund.order` and `refund.alley` become unreachable in play, because those purchases are refused.
  Keep them as constants: saves hold `earned` lines under them.
- Sell spares writes `sell`.
- Nothing new is DP-positive.

**LedgerCheck changes:**
- Move `refund.alley` from `wantSources` to `notInMix`, next to the other unreachable refunds.
- Phase B's "a 4th copy at the van pays refund.alley" (LedgerCheck.cs:141-150) becomes two checks:
  - a non-identical Raw listing is kept, Owned 4, 0 DP;
  - an identical 4th is refused ("You have 3 of this exact copy").
- New checks, each followed by `Balanced()`:
  1. A 4th identical pull sells on arrival: `refund.pack` = min(Σ SellPrice, price/2), the new copy goes, and every
     owned copy keeps its id and Paid.
  2. A 4th copy differing only in rarity, printing, text or condition word is kept, and the refund is 0.
  3. Slabs and desk copies neither count toward nor leave a version's three.
  4. Sell spares pays Σ `SellPrice` under `sell`, ≤ ½ Σ Paid of what it sold. It skips gifts, desk copies and
     deck-needed or pinned copies.
  5. An old save with 3 copies a card loads with every copy, id and Paid unchanged, and the ledger balances.
- The existing trader, recipe and Make-it-yours stop at 3 (LedgerCheck.cs:319-332) and the structure-refund check
  (336-345) stay. Structure copies are identical, so `refunds[1] > 0` still holds.

**Arbitrage changes:**
- Loop 1's `Fill` gives unstamped gift copies, so under (c) stamped pulls no longer count as identical and the loop
  stops exercising refunds. Replace it with **"300 packs of one set, then sell everything"**, which reaches the
  identical rule naturally. Also keep the `FillPaid(ownPacks: true)` variant.
- Add a knob for side-by-side runs, as `YGO_KEEPLONE` does today: `Collection.Keep` = Three (old) / Versions / All.
- New loops:
  - boosters (Versions), then Sell spares, then sell all;
  - boosters (All), then sell all;
  - boosters, then grade every Raw Mint (to 10s), then sell;
  - every non-identical used and van listing over 20 periods, graded, then sold;
  - ante wins kept as extras, staked at Orvel, lost, bought back, then sold.
- Add "sell spares" to the exhaustive search's actions.
- **The pass bar:** 0 DP-positive, with every new loop ≤ 50% back. The model expects 40-49%, like today's best.
- Also update CampaignTest.cs:587-609 and CopiesTest.Versions (their 4th-copy upgrade and lone-text expectations).
  Update PackEv's 4th-copy EV and the ShopProbe and AlleyProbe fills too.

## 6. Choosing a copy per deck slot

**Economy effect: none.**
- No copy wears from play, no payout depends on which copy plays, and replays store looks.
- Keep it that way. Wear from play would be a sink that punishes playing, so reject it.

**The rules (all DP-neutral):**
- A pin is a preference. `Assign` takes pinned ids first, but only where the copy fits the slot's text pass (spec
  4.3); then today's best-first passes.
- **The default stays best-first.** No pin is ever set automatically.
- **Guards stay count-based:** `Count(code) - 1 < NeededByDecks`. That covers the Grading Desk's standard lock, the
  Sell desk, Orvel's stake and the trade guards.
  - A pinned copy can be sold, graded (standard or express) or staked when the count allows it.
  - While it's away, or once it's gone, its slot falls back best-first, and the editor says "pinned copy away" or
    "pinned copy sold".
  - Sell spares never sells a pinned copy (it's in a deck by choice).
- **Slabs in decks are allowed, and welcome.** A Gem Mint slab on the board is the late-game "want" the reviews ask
  for (B4's Champion's shelf). The desk's lock keeps a standard submission from leaving a deck short, as today.
- Tag duels assign the same collection twice (facts, trap 9). Pins apply to your seat only.

## 7. Old saves

- **No migration for (c).** Copy lines are unchanged, every old save has at most 3 copies a card, and nothing is
  sold or reordered at load.
- Copies with no recorded printing (`Set` "", `CopySource.Old`, pre-stamp saves) form their own "printing not
  recorded" version. A stamped pull of the same card is therefore kept, never sold against them. Old saves will keep
  a few more 4th copies, which is a small refund cut.
- Retire `KeepLoneText`. The version rule covers it; keep the field only for a harness side-by-side.
- Pins: new optional deck notes (a `Deck.NoteKeys` entry). Absent means best-first.
- If (d) is ever built: one optional `keep all` save line. Absent means (c), and an older save reads as (c).

## Owner decisions

1. Keep every version and sell only a 4th identical Raw copy on arrival (option c)? **Default: yes.**
2. A version is rarity + printing + text + condition word (Raw 9 and 10 both Mint); slabs and desk copies never sell
   on arrival? **Default: yes.**
3. Build a one-click **Sell spares** (it keeps a playset of each text and the best of each version) at the Sell desk
   in this ticket? **Default: yes.**
4. Add a "Keep identical copies too" setting (option d, then capped at 30 identical)? **Default: no, not in this build.**
5. Keep today's pack, box, recipe and structure refunds (capped at half the price) for identical copies, with no
   replacement? **Default: yes.**
6. The used market, orders, the van and the rail refuse a 4th identical copy rather than refund it? **Default: yes.**
7. The Card Trader, recipes and Make it yours still stop at 3 copies of a card? **Default: yes.**
8. A "printing not recorded" copy is its own version (not a wildcard)? **Default: yes.**
9. A pinned copy can still be sold, graded or staked, and its slot falls back best-first? **Default: yes.**
10. No save migration; `KeepLoneText` retired? **Default: yes.**
