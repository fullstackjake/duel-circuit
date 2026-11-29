# Album next steps: economy (Economy Designer, 2026-11-29)

The DP side of the Album follow-ups (JAK-40 to JAK-42): premium covers, the front page and slab case (the Champion's
shelf merged in), the "From Gus's album" keepsake and the Road's 11 cards, and what milestones and spreads may pay. The
Game Designer writes the rules and content in `ALBUM-NEXT-DESIGN-2026-11-29.md` at the same time; this page owns prices,
sinks, ledger kinds and protections, and states what the rules must respect (section 9).

Design only: no code was changed. Read against the working tree of 2026-11-29 (the Album commit). Numbers come from the
harness (commands in section 1), the code, `campaign/circuits.txt` and the owner's save (copied to a scratch folder, read
only). **[PLACEHOLDER]** marks a guess.

## Recommendation in ten lines

1. **Five premium covers: 2,500 / 4,000 / 5,500 / 7,500 / 10,000 DP (29,500 in all).** On sale once `LibraryOpen`
   (post-game), bought in the Album's cover picker as Gus's stock. Sink `album.cover`. Never refunded, never sold back.
2. **Front page: 5 pockets, free, from the first open.** Any copy, Raw or slab.
3. **Slab case: page 1 free (6 slabs).** Pages 2, 3 and 4 cost 2,500 / 5,000 / 7,500 (15,000), post-game. Sink
   `album.case`. A page is furniture, not a fee per card.
4. **Nameplates: 1,000 DP each,** on any front-page or case slot. Typed text; a new text is a new plate. Sink
   `album.plate`.
5. **Album total: ~49,500 DP for a player who buys everything but a few plates.** That is 39% of the era mats and
   engravings (126,000) and a quarter of the Road's fares and bus. It fits after the mats, inside one New Game+ lap.
6. **A new copy flag `CardCopy.Keepsake`** (a string id, "" for none: `gus-album`, `road:0` to `road:10`). It is saved as
   an optional 15th field of the `copy` line.
7. **A keepsake never turns into DP and never leaves the collection.** The Sell desk, Sell spares and the van refuse it
   by the flag, before the Paid test. Orvel's Table and bond trades refuse it. Gus's slab can't be cracked or regraded.
   The arrival rule never counts or displaces it.
8. **Milestones and spreads pay covers, stamps, ink-only posters and lines.** The only copy the Album ever hands out is
   the gift card, as a keepsake. No loop exists: nothing they pay can be sold, staked or traded.
9. **Road cards should be keepsakes too.** That makes ENDGAME owner decision 6's proof ("selling all 11 returns less than
   the fares") exactly 0 back. Owner decision 3 below.
10. **New checks** in `--campaign-test` (LedgerCheck: 3 sinks, 11 keepsake checks) and `--arbitrage` (5 loops and 7 new
    exhaustive-search actions). Each fails without its feature (section 8).

## 1. Measured numbers

**Build:** `dotnet build src/Ygo.Harness -c Release --no-incremental -o build/bin/econ-album` (exit 0, 5.5 s).

### 1.1 Post-game income and spending (the Library run)

`dotnet build/bin/econ-album/Ygo.Harness.dll --postgame-sim --load <scratch copy of build/qa-night5/mods> --persona all --seed 1`
(1.2 s). The champion save is an old QA save (354,554 DP, level 42, 1,005 copies), so its *bank* is not realistic.
The *flows* (what the 12 cups and the Every Era final pay, and what each persona buys) are.

| Persona | Duels (cups + final, Locals) | Earned | Spent | Main sinks |
|---|---|---|---|---|
| frugal (loaners) | 83 + 0 | 80,850 | 63,180 | makeityours 63,180 (decks for the final) |
| minimal (owns the best deck) | 77 + 0 | 97,930 | 108,040 | makeityours 92,640, recipe.pack 15,400 |
| collector | 82 + 0 | 120,861 (refund.pack 23,861) | 458,035 | packs 217,300, **mats 88,000 (11 of 12)**, makeityours 80,500, **engrave 27,500 (11)**, grading 18,600 |
| gambler | 84 + 56 | 113,121 | 325,780 | packs 135,150, makeityours 90,080, grading 57,600, brackets 28,000 |

- **The one-time Library pool is 81-98k DP** (frugal to minimal; 121k for the collector, of which 24k is pack refunds).
  That is ~970-1,270 DP a duel.
- **The collector bought 11 era mats and 11 engravings** (115,500 DP). It finished the run at 17,380 DP from a 354k start,
  so mats already use most of a realistic champion's money (1.4).

### 1.2 Repeatable income after the first pass

`dotnet build/bin/econ-album/Ygo.Harness.dll --arbitrage --seed 1` (64 s, exit 0, "No buy -> sell loop is DP-positive";
it reads `build/qa-night5/mods` read-only as its champion save):

- A cleared cup's rematch pays **150 DP a duel**. At level 42 there is 0 level DP. The ladder's rematches also pay 150;
  Ilse's sitting pays 125 and a loss 50.
- The Every Era final's repeats pay **209-239 DP a duel** (first wins and the 10,000 prize included).
- A Locals title costs **-100 DP** a run; out in the quarter-finals, -850.
- So after the one-time pool, the only big repeatable faucet is New Game+: **~222k a lap** (ENDGAME-ECONOMY §2, not
  re-measured).

### 1.3 Today's loops that touch "not for sale" copies (same run)

- "Orvel's Table: win his slab, stake it, lose it, buy it back, grade, sell": **10.0% back** (net -8,100 on 9,000).
  This is the path that turns a Paid 0 copy into a sellable one today. It is not DP-positive, but a keepsake must never
  take it (section 5).
- "tokens (DP) -> Card Trader -> Sell desk": 0% back. Trader copies are Paid 0.
- The exhaustive search over 1-3 of 14 actions (2,954 sequences): 0 DP-positive, best 49.8%. Alley search, 1-4 of 17
  (88,740 sequences): 0. No Limits, 1-4 of 12 (22,620 sequences): 0.

### 1.4 The bank, the pace and the existing cosmetic sinks

- **Gross to the Gauntlet's clear: ~325k** (ENDGAME-ECONOMY §2). Re-checked from `campaign/circuits.txt` with
  `Circuits.WinDp` (python over the file): 22 circuits, 83 matches, first wins **121,340**, prizes **127,200**. Tag cups,
  guests and levels make up the rest.
- **Champion's bank:** 150k median, 60-300k range (ENDGAME-ECONOMY; **[PLACEHOLDER]**: one real save behind it).
- **Owner's real save** (Nov 28, 45 duels): 6,029 DP. Earned 50,589 (1,124 a duel, early first wins); spent 45,560
  (90%: packs 27,910, recipe.outright 11,670, grading 3,400, tokens 2,500, used 80). 1,126 copies, 6 slabs.
- **Pace:** ~6 duels an hour (**[PLACEHOLDER]**, ENDGAME's guess). That gives ~6-7.5k DP an hour during the Library run
  and ~900 DP an hour from rematches.
- **Cosmetic sinks today** (Cosmetics.cs): 12 era mats at 8,000 (96,000) and 12 engravings at 2,500 (30,000), so
  **126,000** in all. Both open with the Library cup and are never sold back. Coming later: the Road, at **178-220k** of
  fares plus the bus (ENDGAME-ECONOMY §3).

**What that means for prices.** A champion pays for the Library's decks out of the one-time pool (63-108k spent against
81-98k earned). The mats and engravings then take the bank. Anything the Album sells comes after those, from rematches
(150 a duel) or a New Game+ lap. So Album prices must read as "a few evenings", not "a second Library".

## 2. Premium covers

**Currency: DP, the cover sink.**
- **Purpose:** a status purchase for champions: "which album do I carry". It changes the album's look and nothing else.
- **Type:** pure sink (cosmetic, post-game).
- **Sources:** none. Covers come only from DP (premium) or from milestones (earned). The two lists never overlap, so a
  milestone never gives away a cover that is for sale.
- **Sinks:** five covers, one-time each.
- **Faucet/drain target:** the whole cover line ≈ 13% of a New Game+ lap (29,500 of ~222k).
- **Cap:** each cover is owned once. Wearing or changing a cover is free.
- **Conversion:** none. No refund, no resale, no trade-in.
- **Exploit surface:** none. There is no Earn path; see the SourceGuard check in section 8.

| # | Cover (names [PLACEHOLDER], the Game Designer's) | Price | Rematch duels to afford | Library duels |
|---|---|---|---|---|
| 1 | Vinyl trade folio | 2,500 | 17 | ~2.5 |
| 2 | Padded leatherette | 4,000 | 27 | ~4 |
| 3 | Stitched leather, brass corners | 5,500 | 37 | ~5 |
| 4 | Zip-around tournament folio | 7,500 | 50 | ~7 |
| 5 | Walnut and gilt, Gus's own pattern | 10,000 | 67 | ~9 |
| | **All five** | **29,500** | 197 | ~27 |

Rules:
- **When:** on sale once `profile.LibraryOpen` is set (it survives New Game+), like the mats and the Road. Before that,
  the picker shows them with no price and one line ("Gus keeps his good covers for champions" [PLACEHOLDER]).
- **Where:** in the Album's cover picker, where the player sees the cover on the album, sold as Gus's stock (the Album is
  his gift). Owner decision 1 asks whether the shop counter should also sell them.
- **The price ladder:** the cheapest is about one evening of rematches. The dearest is a little more than an era mat
  (8,000) and stays at the owner's cap (10,000). No discounts, no timers, no rotating stock.
- **Ledger:** `Profile.Spend(Ledger.AlbumCover, price)`, with `AlbumCover = "album.cover"`. Nothing ever calls
  `Earn(Ledger.AlbumCover, ...)`.
- **API shape** (the spec fixes the signatures; copy `Cosmetics.BuyMat`): `CoverBlocked(profile, id)` returns a reason
  or null: "you own it", "after the Library opens", or "it costs N DP and you have M". `BuyCover` spends, adds the id to
  the owned set and wears it. `WearCover` is free and refuses a cover you don't own.

## 3. Front page and slab case (the Champion's shelf, merged)

ENDGAME-ECONOMY §5 proposed 4 free shelf slots, then 6 more at 2,500-15,000 (52.5k), and nameplates at 1,000. That was
when the shelf was the only B4 sink. Now it shares the Album with covers. A per-slot price also reads like a fee for
showing your own cards. So the revision is:

| Part | Free | Paid (post-game, `LibraryOpen`) | Sink |
|---|---|---|---|
| Front page | 5 pockets (a hero and 4 more), any copy, from the first open | none | |
| Slab case | page 1: 6 slabs (3x2) | page 2: 2,500 · page 3: 5,000 · page 4: 7,500 (15,000; 24 slabs in all) | `album.case` |
| Nameplates | none | 1,000 each, under any front-page or case slot | `album.plate` |

- **Page 1 holds 6 slabs, free,** because the owner's save already has 6 slabs at 45 duels. A first slab case that's
  already full would read as a paywall.
- **The paid pages are capacity.** They stay bought whatever happens to the slabs in them.
- **A shown copy stays in the collection.** If it's sold, staked and lost, or traded, its slot empties: no refund, no
  DP. If a slab is cracked at the desk, it leaves the case (the case holds only slabs). The front page keeps it as Raw.
  None of this moves DP.
- **Nameplates:** the player types up to 28 characters [PLACEHOLDER]. Changing the text is a new plate (1,000 again,
  like re-engraving). Removing a plate is free and refunds nothing. A plate belongs to its slot, not to the copy.
- **Shown copies elsewhere:** Sell spares skips them (like pinned copies). A single sale and Orvel's stake ask once
  ("It's on your front page. Stake it anyway?") (owner decision 5). These are ordinary copies; only keepsakes are
  refused (section 5).
- The `Ledger.Shelf` name from ENDGAME-ECONOMY is replaced by `album.case` and `album.plate`.

## 4. Total sink beside covers, mats and the Road

| Sink | Full price | Likely spend [PLACEHOLDER] | Opens |
|---|---|---|---|
| Era mats (12) | 96,000 | 88,000 (the collector bought 11) | each cup's clear |
| Engravings (12, re-engrave pays again) | 30,000+ | 27,500 | each cup's clear |
| **Album covers (5)** | **29,500** | 29,500 | `LibraryOpen` |
| **Slab case pages (3)** | **15,000** | 15,000 | `LibraryOpen` |
| **Nameplates** | 1,000 each, up to 29 slots | ~5,000 (5 plates) | `LibraryOpen` |
| **Album, likely total** | | **~49,500** | |
| The Road (fares + bus) | 178-220k | | `LibraryOpen` (not built) |

**Does it crowd the mats out?** Start from the minimal persona's flows: +97,930 earned and -108,040 on decks over the
Library run.

| Champion's bank | After the Library run | After all mats + engravings | Album (49.5k) |
|---|---|---|---|
| 60k | ~50k | can't buy them all (6 mats) | waits for rematches or New Game+ |
| 150k (median) | ~140k | ~14k | from rematches (~240 duels) or New Game+ |
| 300k | ~290k | ~164k | at once, ~114k left for the Road |

- The Album sells nothing a player needs, so a short player simply buys it later.
- Its whole line is **39% of the mats and engravings** and **~22% of one New Game+ lap**. It sits below the 50-70k that
  ENDGAME-ECONOMY §5 gave the shelf.
- The cheapest cover (2,500) plus page 2 (2,500) costs less than one mat. A champion can get "something new for the
  album" in the first post-game evening.

## 5. Keepsakes: the gift card, and the Road's 11 later

### 5.1 The flag and how it saves

- `CardCopy.Keepsake` (string, "" = an ordinary copy) and `IsKeepsake => Keepsake.Length > 0`.
- **Ids:** `gus-album`, and later `road:<rank>` (`road:0` to `road:10`). One token, no spaces.
- **Why the Road needs it:** the id is how the Road page finds the copy a rank paid. Today nothing records it (facts D11).
- **Save** (Profile.cs `CopyFields` :1560, `case "copy"` :1437, `ReadCopy`): an optional 15th field after `Printed`.
  When `Keepsake` is set, the printing triple is written too: `<text> <set|-> <printed|-> <keepsake>`. For a copy with
  no printing that is `0 - - gus-album`.
  - **Load:** `Keepsake = parts.Length > 14 ? Undash(parts[14]) : ""`. `ReadCopy` (the `rail` and `anteyours` lines)
    does the same, for symmetry.
  - **Old saves:** a copy line with 14 fields or fewer loads with no keepsake, byte-identical on re-save.
- **Why not a new `CopySource`:** Source sets the grade odds, and code matches on `Reward`. An old build reads an
  unknown Source as `Old` and gives the copy a new Paid. The flag keeps Source `Reward` and Paid 0, so even a downgraded
  build still refuses to sell it ("A gift").
- **Clones carry it:** `DeckAccess.Borrowed` (DeckAccess.cs:88) copies every field by hand and must copy `Keepsake`. No
  DP path runs there, but a loaner view must still show the copy as a keepsake.

**The grant.** `CardUnlocks.GiveKeepsake(profile, code, rarity, slab, id)` is a new public method; `Give` is private,
Raw-only and Paid 0. It makes:
- Source `Reward`, Paid 0, `Keepsake = id`;
- `Grade = Slab = Floor = slab` for a slab, or a Raw Near Mint copy for a Road card;
- the printing stamped as the design says (Gus's card: its rarest printing).

It grants **once per save**: refused if `Seen` holds `keepsake:<id>`, and that key is set at the grant. `Seen` survives
New Game+ and old builds, so a downgrade then upgrade can't grant a second copy. It writes no ledger line and returns
the copy. The arrival rule always keeps a keepsake (5.2, row 9).

### 5.2 Every path that could turn a copy into DP or move it out, and the keepsake rule

From a grep of every `Collection.Remove`, `Take`, `Paid +=` and `Earn(` in Campaign/ and the Unity scripts. "Today"
means what a Paid 0 gift (Source Reward) gets now.

| # | Path (code) | Today | Keepsake rule (exact) |
|---|---|---|---|
| 1 | Sell desk, `SellDesk.Blocked` (GradeEconomy.cs:156) | refused only while `Paid <= 0` ("A gift: not for sale.") | **Refuse, tested first** (before at-desk and Paid): "A keepsake: it stays in the Album." [PLACEHOLDER words]. `Sell` then returns 0 |
| 2 | Sell spares, `Collection.Spares` (Profile.cs:653) via `SellDesk.SellSpares` | skipped (slab, or Paid 0) | **Skip by the flag** as well as by Paid. Shown copies are skipped too (section 3) |
| 3 | Moth's van Sell tab (VanScreen.cs:636, :654, :811, through `SellDesk.Blocked`) | refused | refused through row 1. The van's refusal line names keepsakes |
| 4 | Grading Desk, `Submit` (GradeEconomy.cs:99-103: `Paid += fee`) | **allowed**: after grading, a gift sells for `min(V/4, fee/2)` | **A slab keepsake is refused** ("Gus's slab stays sealed." [PLACEHOLDER]). A Raw keepsake (a Road card) may be graded: the fee is a pure sink. Paid rises, but row 1 tests the flag first (owner decision 4) |
| 5 | Crack, `GradingDesk.Crack` (:131), free | allowed: loses the slab, raises Floor | **Refused for a keepsake** (it would lose Gus's label) |
| 6 | Orvel's Table stake: `Ante.Stakeable` (Ante.cs:378), `Ante.Blocked` (:383), `Ante.Hold` (:420) | **allowed** for any spare copy worth 1,000+ (no Paid, Source or slab test) | **Refuse.** `Stakeable` leaves it out; `Blocked(yours: keepsake)` says "Orvel won't take a keepsake."; `Hold` returns null and nothing moves. Refuse, not warn: a lost stake goes on the rail for 5 duels and then is gone for good |
| 7 | Moth's rail buy-back, `Ante.BuyBack` (:551: `Paid += price`) | reachable after a lost stake (1.3: 10% back, and then sellable) | unreachable through row 6. No change to `BuyBack` |
| 8 | Bond trade: `CardUnlocks.TradeGives` (:708), `Trade` (:720) | allowed when the copy is worth enough tokens | **Refuse.** `TradeGives` leaves it out; `Trade` refuses it with "that copy is a keepsake" |
| 9 | Arrival rule: `Collection.Identical` (:567), `WouldKeep` (:603), `Take` (:616), `Outgoing` (:588, harness `KeepRule.Three` only) | a slab is always kept; a Raw gift counts toward the three identical copies | **Keepsakes never count toward the three identical Raw copies, are always kept, and are never displaced** (under `Three` too) |
| 10 | Used market, special orders, van buys, rail claims (`WouldKeep`) | count the gift toward the three | the same as row 9: a keepsake never makes a purchase refuse ("You have 3 of this exact copy.") |
| 11 | Card Trader, recipes, Make it yours (3-copy stops: `Owned >= DeckCopies`) | the gift counts as owned | **Counts as owned.** It's a real card you can put in a deck. Nothing here pays DP; Make it yours costs a little less |
| 12 | Other stakes: Street and Den tables, No Limits, brackets | DP stakes only (`AlleyEconomy.NoLimitsStake`: "No card of yours") | nothing to do |
| 13 | Decks staked | **not found**: no table, bracket or ladder stakes a deck (grep of Ante, BackAlley, Brackets, Ladder) | nothing to do |
| 14 | New Game+ (`Profile.NewGamePlus` :1105) | the collection is kept | kept. The grant's `Seen` key stops a second copy |
| 15 | In-game checks that remove copies (`DuelController.ThemeCheck.cs:48` rails the most valuable copy) | could rail a gift in a check run | the checks skip keepsakes (a QA hazard, not a player path) |
| 16 | Album Appraisal, "would sell for" (`Album.cs:237`: `min(V/4, Paid/2)`) | 0 (Paid 0) | **0 by the flag** (Paid can rise through row 4). "Estimated worth" still shows its value, tagged "keepsake" |

**Worst case without the flag** (hand math from `Pricing.V` and `GradingDesk.Fee`). Say Gus's card is a Starlight Rare
in a Gem Mint slab: basis 2,500 × 6.0 = **V 15,000**.
- Today it could be cracked and sent in standard (fee 2,500, Paid 2,500). It would come back a 10 (Floor 10) and sell
  for min(3,750, 1,250) = **1,250**.
- Or it could be staked at Orvel's and lost. Claiming it off the rail costs 22,500, after which it sells for 3,750.
- Neither is DP-positive, but both break "can't be sold". The first loses Gus's label.

### 5.3 Rules for the Road's 11 (when JAK-26 is specced)

- Grant each rank's card with `GiveKeepsake(..., "road:<rank>")` on the first clear. They are Raw (Near Mint), Paid 0.
- A rank pays once per save, through `Seen` `keepsake:road:<rank>`. Clearing the rank again after New Game+ pays
  nothing.
- The Road page matches each pocket to the copy with that keepsake id.
- ENDGAME's proof ("selling all 11 returns less than the fares") then holds at **exactly 0 back**. An arbitrage loop
  asserts it (section 8, A4).

## 6. Milestones and spreads: no loop

- **What they may pay:** covers (from the earned list), spine stamps, gold set edges, ink-only posters (`Card = 0`),
  case pages if the designer wants one as a reward (it saves DP, never pays it), and lines.
- **What they never pay:** never DP, never Card Tokens, never EXP. Never a card copy, except the one gift card, which is a
  keepsake.
- **The loop check** (buy packs, finish a spread or milestone, then sell):
  - nothing a spread or milestone pays is a `CardCopy`, apart from the keepsake;
  - the keepsake can't be sold, staked or traded (5.2);
  - covers, posters and stamps have no sell path.
  - So packs plus the Album pay back exactly what packs alone pay back: 49.8% at best, today's number.
- **Can a spread or milestone hand out a card copy?** Only the gift card, at the last milestone, as `gus-album`.
  - The existing set reward (`CheckSets` giving the set's framed card, Paid 0, Source Reward) is not an Album reward. It
    stays as it is: an ordinary gift that the Sell desk already refuses.
  - It *can* be staked at Orvel's today. That is the existing 10%-back path in 1.3, so it is not new and not
    DP-positive.
  - Making framed cards keepsakes is not proposed.
- **Rewards are kept for good:** a milestone counts once (a `Seen` key) and its reward stays if the player later sells the
  cards that earned it. No takebacks; since nothing pays DP, there is nothing to farm by buying, claiming and selling.
- **Premium and earned covers stay separate lists,** so the sink can't be skipped by a milestone, and a milestone never
  pays "DP off a cover".

## 7. Ledger kinds and save lines

**Sinks:**
- `Ledger.AlbumCover = "album.cover"`, `Ledger.AlbumCase = "album.case"`, `Ledger.AlbumPlate = "album.plate"`.
- Three kinds rather than one `album`, so a save shows what players actually buy (the same pattern as `alley.*`).
- There are no sources. No `album.*` key ever appears in `DpEarned`.

**Save lines, economy-owned** (written only when not default, so old saves stay byte-identical):
- `albumcover <id>`: one line per owned premium cover (like `matown`);
- `albumwear <id>`: the worn cover (absent = Gus's cloth);
- `albumcase <n>`: paid case pages, 0-3;
- `albumplate <slot> <text>`: one line per plate. The text is the rest of the line, like `seen`.

The front-page and case slot contents (copy ids) are the designer's and the spec's. They must prune ids that no longer
exist at load (facts A1).

**Downgrades:**
- An older build drops these lines (unknown keys are not kept, facts A1) but keeps the generic `spent album.*` lines.
  The ledger still balances; the covers and pages are lost on that build's next save.
- An older build drops the copy line's 15th field. The keepsake then becomes a plain Paid 0 gift: still unsellable, but
  stakeable. That is acceptable for a downgrade, and the `Seen` key stops a second copy if the player later upgrades
  again.

## 8. Checks (each one fails without its feature)

### 8.1 LedgerCheck (`--campaign-test`)

**Sinks** (in the scripted mix, after the Library part, with `LibraryOpen` set):
1. Buy cover 1 (2,500), case page 2 (2,500) and one plate (1,000). `Balanced()` after each. `DpSpent["album.cover"] ==
   2,500`, `["album.case"] == 2,500`, `["album.plate"] == 1,000`. Add the three to `wantSinks`. Fails without them:
   "missing: ..." or "unlisted: ..." from the reflection check at LedgerCheck.cs:283-288.
2. Buying the same cover again, or case page 2 again, returns false with DP and the ledger unchanged.
3. On a save without `LibraryOpen`, `BuyCover` and `BuyCasePage` return false with DP unchanged.
4. Wearing, unwearing and switching covers, and removing a plate, leave DP and the ledger unchanged. A new plate text
   spends 1,000 again.
5. No key starting with `album` is ever in `DpEarned`: after the mix, and after a save and load.
6. `AcrossSaves` gains a cover, a case page and a plate, each followed by a save and a load. The `albumcover`,
   `albumwear`, `albumcase` and `albumplate` lines round-trip. An old save without them loads as Gus's cloth cover, 1
   free page and no plates, and still balances.

**Keepsakes** (a profile granted `gus-album` as a Starlight Rare slab 10, the worst case, and a Raw `road:3` copy):
7. The grant writes no ledger line and gives Paid 0, Source Reward and the flag. A second `GiveKeepsake("gus-album")`
   returns null (the `Seen` key). It still returns null after `NewGamePlus()`.
8. Sell desk: `Blocked` returns the keepsake line. `Sell` returns 0; DP and `sell` are unchanged.
   - Then **set its Paid to 5,000 by hand** (standing in for a fee or a buy-back): it is still refused. This step fails
     if the check is only `Paid <= 0`.
   - `SellSpares` over a list that holds it sells nothing of it.
9. Grading Desk: `Submit` (standard and express) on the slab keepsake returns 0, with DP, Paid, Slab and Floor unchanged.
   `Crack` leaves `Slab == 10`. `Submit` on the Raw `road:3` spends the fee to `grading` and still can't be sold.
10. Orvel's: `Stakeable` leaves it out even when it is the most valuable spare. `Blocked(yours: keepsake)` returns the
    keepsake line. `Hold` returns null; the copy is still in the collection, and `AnteLive` is null.
11. Bond trade: `TradeGives` leaves it out, and `Trade(give: keepsake)` returns null with the copy still owned.
12. Arrival: with three identical Raw copies of `road:3`'s version owned, `Identical` counts 3, not 4. Under
    `KeepRule.Three` with 3 copies, a 4th pull never displaces the keepsake.
13. Save: a keepsake copy line round-trips (`0 - - gus-album` when it has no printing). A 14-field line loads with
    `Keepsake == ""`. `DeckAccess.Borrowed` keeps the flag.

### 8.2 `--arbitrage`

- **A1. "album covers, case pages and plates -> liquidate":** buy all 5 covers, 3 pages and 29 plates, then sell
  everything. **Back exactly 0** on 73,500 spent. Verdict with cap 0; FAIL on any DP back.
- **A2. "keepsake: every path to DP".** From `Fresh()` with `gus-album` (Starlight slab 10) granted, try each of these,
  then liquidate:
  - sell; Sell spares;
  - grade (standard and express); crack and grade;
  - stake at Orvel's and lose, claim back off the rail, sell;
  - stake and win;
  - bond trade, then sell what came.

  Pass: **0 DP back from the keepsake** (net of the same run without it) and the keepsake still owned, in every try.
  Today's code fails it: crack and grade gets 1,250 back; the stake and rail claim gets 3,750 back, and the card leaves.
- **A3. The exhaustive search** (Arbitrage.cs:311) gains: "grant keepsake", "sell keepsake", "grade keepsake", "crack
  keepsake", "stake keepsake" (an Orvel Hold), "buy cover" and "buy case page". 1-3 action sequences, 0 DP-positive,
  and `Ledger.Net == Dp - 1000` after every step. This adds ~3,000 sequences to today's 2,954, about 1 s.
- **A4. The Road (when built):** grant all 11 `road:*` keepsakes, liquidate, 0 back. That is ENDGAME decision 6's
  proof.
- **A5. Spreads and milestones:** load `campaign/spreads.txt`, open 300 packs of a set the spreads use, evaluate every
  spread and milestone, liquidate.
  - DP back equals the same run with the Album's rewards off: a **delta of exactly 0**.
  - The collection's copy count changes by 0 (or by 1, a `gus-album` copy, when the last milestone fires).
  - Fails if any spread or milestone ever hands out a copy or DP.

### 8.3 SourceGuard (text scan in `--campaign-test`, as in ENDGAME-ECONOMY §6)

- No `.Earn(` in the Album's engine files (`Album*.cs` and the cover/case/plate class).
- Every `.Spend(` there uses an `album.*` kind.
- `Keepsake =` is assigned only in `GiveKeepsake` and the save readers.
- A probe file shows the scan catches each form.

### 8.4 App checks (the Unity side)

`-albumcheck` gains:
- buy a cover, a page and a plate: DP falls by exactly the price, through the ledger;
- the header DP and the ledger agree;
- wearing a cover changes no DP;
- the gift card's Sell desk and van refusal lines;
- Orvel's picker never lists the keepsake;
- the Appraisal's "would sell for" leaves it out.

## 9. Requirements for the Game Designer's rules

1. Covers are either earned (milestones) or premium (DP): two separate lists. No milestone pays a premium cover.
2. Milestones and spreads pay no DP, tokens, EXP or copies. The one exception is the gift card, granted with
   `GiveKeepsake("gus-album")`.
3. The gift card is a slab, with its grade fixed by design. The label text comes from the keepsake id; no slab-label
   data is needed beyond that.
4. The gift's milestone must be reachable without luck: every set it asks for must be buyable or tradeable. Its DP
   cost doesn't matter to the economy, since the card pays 0 back.
5. Each milestone fires once (`Seen`) and is never taken back.
6. Front-page and case slots hold copy ids: prune missing ids at load; a cracked slab leaves the case.
7. Before `LibraryOpen`, covers and paid pages show without prices. After it, they show their prices.

## Not verified

- **The bank:** the 150k median is ENDGAME's guess from one save. The night5 save's 354k predates the rematch cut.
- **The pace** (6 duels an hour) is a guess, so all the "hours" figures are too.
- **Likely spend** on plates (5) and on the mats (11 of 12) comes from one persona run.
- **New Game+ at ~222k a lap** was not re-measured.
- **The Game Designer's doc** didn't exist when this was written. If it adds Album rewards, section 6's rule covers them;
  any copy it adds must be a keepsake.

## Owner decisions

1. **Where premium covers are sold.**
   - **(a) In the Album's cover picker, as Gus's stock (recommended).** You see the cover on the album before you buy.
   - (b) At Gus's counter in the shop, as a Covers row.
   - (c) Both, one purchase path behind two doors.
2. **Slab case pricing.**
   - **(a) Page 1 free (6 slabs); pages 2-4 at 2,500 / 5,000 / 7,500; nameplates 1,000 (recommended).**
   - (b) ENDGAME-ECONOMY §5 as written: 4 free slots, 6 paid slots at 2,500-15,000 (52.5k), nameplates 1,000.
   - (c) The whole case free; covers are the Album's only sink.
3. **Make the Road's 11 cards keepsakes too.**
   - **(a) Yes: same flag, never sold, staked or traded; decision 6's proof becomes "0 back" (recommended).**
   - (b) Leave them sellable as decision 6 says. They would need Paid > 0 to sell at all, and that needs its own proof.
   - (c) Decide when the Road is specced.
4. **Keepsakes at the Grading Desk.**
   - **(a) Gus's slab can't be cracked or regraded; a Raw keepsake (a Road card) may be graded, as a pure sink
     (recommended).**
   - (b) No keepsake ever goes to the desk.
5. **Ordinary copies on show (front page or slab case) at a sale or at Orvel's Table.**
   - **(a) Ask once, and Sell spares skips them (recommended).**
   - (b) Refuse until they are taken off show.
   - (c) No special treatment.
