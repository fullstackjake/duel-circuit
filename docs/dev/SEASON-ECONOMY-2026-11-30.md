# Mika's Regional Season: economy (Economy Designer, 2026-11-30)
Revised (fix round)

The DP design for [SEASON-CONCEPT-2026-11-30.md](SEASON-CONCEPT-2026-11-30.md) sections 7, 10 and 11 (Economy), on the
revised Level pass [SEASON-LEVEL-2026-11-30.md](SEASON-LEVEL-2026-11-30.md) (design B recommended: no ban list binds
anyone; a weekend's format is its card pool by date). Shaped like [ENDGAME-ECONOMY-2026-11-25.md](ENDGAME-ECONOMY-2026-11-25.md).
- **Names:** "Tier 0-6" is the Season level here; on screen it is **Season Stage n = Tier n − 1**. The lines pass's words
  are used: **Deck Feature** (was Deck Profile) and **Wild Card** (was the last-chance qualifier).
- **Computed** numbers come from scripts in `build/design-endgame-2026-11-30/season-final/`
  (next to the Level pass's; copy before it is cleared):
  - `econ_plans.py` → `econ_plans_T0.out`: the decks B's plans register per window;
  - `econ_build.py` → `econ_build.out`: building cost against qa-night5 (read-only);
  - `econ_pace.py` → `econ_pace.out`: pacing from the Level pass's `<design>-T<tier>.txt`.
- Card rarities and first dates come from `data/ygoprodeck/`, not `printings.bin`. (guess) marks guesses, INFERRED what
  I did not read. No harness run. `Camp/` = `src/Ygo.Engine/Campaign/`. The code wins.

## Changes to the concept

1. **A champion owns little of a window.** qa-night5 (354,554 DP, level 42, 1,005 copies) holds 11-17% of the copies a
   window's five plan decks need. Building is the main sink: 16-89k bought cold per window, 182k for all nine
   (section 2).
2. **Entry 1,000 + 250 × Tier** (concept: 800 + 200 × Tier). **The Wild Card costs a weekend's entry** (concept:
   2,000 + 500 × Tier): don't tax the player who is behind. The Regional stays free with an invite.
3. **Deck Features cost 2,500** (an engraving's and a Capsule frame's price; concept 3,000), only for a deck that took 1st
   at an event. The Hall and Features keep a decklist snapshot, never a saved deck.
4. **Prize cards are keepsakes** `season:0`..`season:6`, so every path pays 0 DP. `Keepsakes.ValidId` (Keepsakes.cs:62)
   takes only `gus-album` and `road:0-10`, and a non-Road keepsake gets Gus's refusal lines (Keepsakes.cs:80, :83).
5. **The zero-pay list is longer** than "no PayDuel, no AddExp" (section 3).
6. **The climb is long:** about 21 seasons (~146 h) to Tier 6 under B for a perfect builder (section 8). Prices are
   set per hour to match the other modes, not per climb.
7. **Pool cutoff:** the Level pass's `DeckRules.FormatEnd` (DeckRules.cs:59), cards up to and including the next list's
   month (DeckRules.cs:90). With the list's own month, 34 of 74 history decks fail their own list (35 counting side
   decks); with `FormatEnd`, 73 pass. My first draft's "before the next list" and "39" were wrong.
8. **A comp seat for broke players** (section 6).

## 1. Prices

| Thing | DP | Pays back | Where |
|---|---|---|---|
| Locals entry | 1,000 | 900/650/400/150 + 2/1/0/0 packs | Brackets.cs:289-293 |
| Alley Brawl / Midnight Open / Invitational | 1,000 / 2,500 / 3,000 | DP and packs | AlleyEconomy.cs:73-92 |
| Road fare (decided) / bus | 600 + 200 × RR / 120,000 in 5 stages | nothing | ENDGAME-SPEC decision 4, §4 |
| Capsule entry / frame | 700 + 200 × level / 2,500 | nothing | CAPSULE-SPEC §4 |
| Era mat / engraving | 8,000 / 2,500 | nothing | Cosmetics.cs:15 |
| Card Token | 1,000 + 500 × bought | a card | Leveling.cs:146 |
| **Season weekend, Wild Card** | **1,000 + 250 × Tier** (1,000-2,500) | nothing | proposed |
| **Regional** | **free with an invite** | nothing | concept, kept |
| **Deck Feature** | **2,500** per (deck, window) | nothing | proposed |

**One season of entries** (4 weekends; in brackets with a Wild Card; none at Tier 6). Concept in the second row.

| Tier (Stage) | 0 (1) | 1 (2) | 2 (3) | 3 (4) | 4 (5) | 5 (6) | 6 (7) |
|---|---|---|---|---|---|---|---|
| Proposed | 4,000 (5,000) | 5,000 (6,250) | 6,000 (7,500) | 7,000 (8,750) | 8,000 (10,000) | 9,000 (11,250) | 10,000 |
| Concept | 3,200 (5,200) | 4,000 (6,500) | 4,800 (7,800) | 5,600 (9,100) | 6,400 (10,400) | 7,200 (11,700) | 8,000 |

**Per hour** (a season ~7 h, guess): weekend entries run 570 → 1,430 DP an hour from Tier 0 to 6. The Capsule runs
600 → 1,300 and the Road 400 → 1,500 (CAPSULE-ECONOMY §2). 1,000 + 250 × Tier still fits, so it stays.

## 2. Deck building as the main sink (computed)

**Method:** five decks per window, the ones the Level pass's design B plans register most (Tier 0, 16 seasons a window,
60 sims; geargia, frog-ftk, stall-burn and gadgets are excluded by its pool). Need = per card, the most copies any one
deck uses (main + extra). Owned = qa-night5's `card` lines (an Oct 30 save: Gauntlet cleared, no Library). Under B the
player builds decks as built.

| W | Decks | Copies needed / owned / missing | Copy price only | Make it yours, game fee | Special orders | One-printing copies |
|---|---|---|---|---|---|---|
| W1 | teledad, blackwing, six-samurai, warriors, chaos-yata | 223 / 33 / 190 | 8,000 | 15,800 | 25,395 | 12 |
| W2 | six-samurai, wind-up, teledad, dragon-ruler, dino-rabbit | 226 / 39 / 187 | 11,450 | 24,100 | 42,720 | 4 |
| W3 | six-samurai, dragon-ruler, wind-up, shaddoll, hat | 241 / 36 / 205 | 13,740 | 34,690 | 55,920 | 7 |
| W4 | wind-up, shaddoll, kozmo, dragon-ruler, six-samurai | 244 / 35 / 209 | 15,650 | 38,250 | 64,170 | 3 |
| W5 | kozmo, abc, shaddoll, thunder-dragon, wind-up | 259 / 29 / 230 | 20,150 | 55,050 | 73,440 | 6 |
| W6 | thunder-dragon, eldlich, tearlaments, spright, danger-dark-world | 248 / 28 / 220 | 21,260 | 74,660 | 60,990 | 25 |
| W7 | eldlich, kashtira, thunder-dragon, tearlaments, spright | 240 / 27 / 213 | 24,050 | 83,450 | 71,640 | 23 |
| W8 | eldlich, kashtira, ryzeal, tearlaments, thunder-dragon | 251 / 28 / 223 | 25,430 | 82,030 | 77,805 | 22 |
| W9 | ryzeal, eldlich, tearlaments, kashtira, branded-despia | 261 / 30 / 231 | 32,840 | 89,440 | 130,455 | 30 |

- **Routes:**
  - *Copy price:* 40/80/150/250/400 by the commonest rarity (DeckAccess.cs:170).
  - *Make it yours:* the game's rule, `RecipeShop.PackPriceFor(quote.Recipe, Circuits)` (CampaignState.cs:905) →
    DeckAccess.cs:159-166. The fee is (pack price − 300) per 9 copies, by the band of the circuit or Tag Cup where the
    recipe is first met; it never reads "Library". A deck with no circuit recipe pays the base price, fee 0. All 20
    plan decks have a recipe: fees run 0 (warriors, Beginner) to 2,200 per 9 (Master and Gauntlet decks).
  - *Special orders:* 1.5 × basis of a rarer printing (GradeEconomy.cs:329).
  - *Packs* (Find in packs, PackFinder.cs:31): not priced.
- **Unpriced copies:** W1's chaos-yata has 13 copies whose ids aren't in cardinfo.json.
- **Real range for one window bought cold, the game's Make it yours: 15.8k (W1) to 89.4k (W9).** My first draft's
  29-40k "Library fee" row was a guess and is withdrawn.
- **Windows share decks under B.** An older deck stays registrable later, so 20 distinct decks cover all nine windows.
  Bought in window order, they cost **182k in all**. The new decks per window cost 15.8 / 18.1 / 15.3 / 8.8 / 22.4 /
  53.3 / 14.4 / 9.2 / 24.8k. At copy price only, the union is 71k against 173k summed. A repeat visit costs about 0, plus
  house-rule builds (guess ~3k).
- **Under A or C** lists bind the player, so decks need trimming. Fewer old decks stay legal in later windows, and
  windows share fewer decks. The total goes up (INFERRED; not computed).
- **Token trap:** cards with one printing push toward Card Tokens at 1,000 + 500 × bought (3,000 next for this save).
  W6-W9 would need 38-59 tokens, 0.5-1.0M DP. Registration's "missing" list must point to Make it yours and Find in
  packs first.
- **For entries:** building is big and front-loaded (W6 is the jump), so entries stay low at Tier 0 and rise with Tier,
  to carry the sink once the decks exist.

## 3. Zero pay, proven

A new `Season.RecordDuel` writes only `SeasonState`. It never reuses `Circuits.Record`, `Brackets.RecordYours` or
`LiveDuels.Settle`, which bundle the paths below.

| Path today | Where | Season rule |
|---|---|---|
| Win, loss, draw DP; first-win bonus; clear prizes | `PayDuel` Profile.cs:2237, from `Record` :2278 | skip |
| Placement pay and prize packs | Brackets.cs:291-293, `Finish` :863 | skip; never use `profile.Bracket` |
| EXP, level-up DP, level-up tokens | `Leveling.AddExp` Leveling.cs:58-72 | skip: no EXP |
| Clear, stamp and top tokens | Library.cs:285-300, Ladder.cs:429-435, Profile.cs:2215, :2303 | skip |
| Gifts, 15% drops, bond trades and gifts, bounties, owed gifts, set checks | `AddWin` Profile.cs:993 → `CardUnlocks.AfterDuel` CardUnlocks.cs:496 | never call |
| `Wins[id]`: tag partner bonds and sharpness, recipe unlocks | `AddWin`; TagPartners.cs:37, :80 | wins in `SeasonState` only |
| `Losses[id]` | Profile.cs:2316, Brackets.cs:777 | skip |
| `DuelsPlayed++`, `LossStreaks` | `NoteResult` Profile.cs:915-920 | skip; own duel counter |
| A live duel settled as a paid loss | `LiveDuels.Settle` LiveDuels.cs:66 | a season live line in `SeasonState`; settles as a season loss, 0 DP |
| `LibraryWins`, `LibraryBuilt`, `LibraryDecks` (stamps, engraving rights) | Library.cs:155-160, :270-271 | skip |
| Locals records, `BracketsEntered` | Brackets.cs:476-479 | skip |
| Story `{card}` grants | story scenes | none in Season scenes |

**The concept's AddExp claim is right:** with `payDp: false` each level still pays `Math.Max(1, tokens)`
(Leveling.cs:66). Its size:
- A win is 375 EXP at the Library's rate (`DuelExp` Leveling.cs:43; `ExpCircuit` = 21, Library.cs:73).
- qa-night5 is level 42 (EXP 49,275); the next level needs 2,200.
- So ~30 season duels give ~3-4 levels: ~4 tokens, ~12-15k at its token price. That's more than a season's entries.

**`DuelsPlayed`** turns the used market (GradeEconomy.cs:249), the grading turnaround (:110, :126) and Moth's rail
expiry (Ante.cs:536). That's not DP-positive, but it is a free lever. **The guarantee:** `Season*.cs` calls none of
these; the source guard scans for them (section 7); `--arbitrage` asserts every counter unchanged.

## 4. Prizes

- **Recommended: yes, as keepsakes.** `CardUnlocks.GiveKeepsake(p, code, rarity, slab, "season:<tier>")` on the first
  Regional title at each Tier: 7 in all, once per save (Seen key, CardUnlocks.cs:445, :458).
- **No path to DP.** `SellPrice` is 0 for a keepsake (Profile.cs:428), and the desk refuses it first (GradeEconomy.cs:183).
  Van, Sell spares, Orvel, bond trades, grading and cracking refuse it (ALBUM-NEXT-ECONOMY 5.2 rows 1-15). One extra
  playable copy saves at most 400 DP or 3 tokens.
- **The rule for picking (no picks here):**
  1. The card defined a Tier 1 deck in `campaign/history.json` (read only, never displayed: Level pass rulings).
  2. Each Tier's card is dated within a different window.
  3. It's given Raw Near Mint at its first TCG printing of Ultra Rare or rarer: "the card that won that era".
  4. It's in no other reward list: not among the Road's 11, not Gus's (Keepsakes.cs:30), not a rival signature.
- **Against the Road's 11:** the Road gives one per ~16-20k of fares and bus. Season titles run 25.4% at Tier 0 down to
  6.1% at Tier 6, so expect one card per ~30-55k of entries: rarer than the Road's. Raw first printings next to the
  Road's rare printings keep the two Album pages from reading as one chase.

## 5. Titles, the Hall, Deck Features

| Item | Earned or bought | Price | Why it can't become DP |
|---|---|---|---|
| Titles (window × Tier Regional, weekend wins) | earned | 0 | strings in `SeasonState`; no ledger, no copy |
| Season Hall (window, your five lists, placements) | earned | 0 | a decklist snapshot (card ids), not `CardCopy`s |
| Mika's tier list naming you | earned | 0 | story text |
| Deck Feature | bought | 2,500 (`season.feature`) | a snapshot plus caption; no refund; stays if the cards are sold or the deck deleted |

## 6. Refunds and broke players

| Case | Money |
|---|---|
| Drop from an event | No refund (as Locals, Brackets.cs:470). Points so far count; the deck stays registered |
| Quit mid-season | Entries stay spent; the season can be resumed. Abandoning logs it in the Hall as unfinished |
| Crash or quit mid-duel | Pay at registration and save at once. On load a live season duel settles as a loss, 0 DP, no refund |
| New Game+ mid-season | Season, entries and Tier carry over. `NewGamePlus` clears only `profile.LiveDuel` (Profile.cs:1130), not a live line in `SeasonState`, so **block New Game+ while a season duel is live** (as the Capsule does) |
| A registered deck edited or deleted | Refused while its event runs. Its cards then stay protected: the desk refuses a copy a saved deck needs (GradeEconomy.cs:186) |
| Can't afford an entry | **Mika's comp seat:** free at Tier 0 when `Dp` < 1,000; also once per running season at any Tier when `Dp` < that entry (guess) |

**The free seat isn't exploitable for DP.** Season duels pay nothing, so it creates 0 DP. Spending down costs real DP,
and bought cards sell back at most `min(V/4, Paid/2)` (Profile.cs:428). It is blocked while `profile.AnteLive != null`
(`HoldStake`, Profile.cs:1099, the only way to hold DP off the books). A keepsake won on a comp seat is still worth 0.

## 7. Arbitrage and ledger

- **Ledger:** sinks `SeasonEntry = "season.entry"` (weekends, Wild Card) and `SeasonFeature = "season.feature"` in `Ledger`
  (Profile.cs:862-884). **No source kind.**
  - LedgerCheck: add both to `wantSinks` (LedgerCheck.cs:291) and `AcrossSaves` (:408). `KeepsakeChecks` (:522) gains
    the season ids.
  - `SourceGuard` (:723) scans `Season*.cs` for `.Earn(`, `PayDuel`, `AddExp`, `AddWin`, `AfterDuel`, `NoteResult`,
    `Tokens +=`, `Collection.Add`/`NewCopy`, `HoldStake`. `GiveKeepsake` is allowed only with a `season:` id, in one
    method. A probe file must prove the scan catches each form.
- **`Arbitrage.Season.cs` (`SeasonLoops`, beside `AlbumLoops`, Arbitrage.cs:405):**
  1. Enter, then drop at each round, at each Tier: DP moves by exactly −entry.
  2. A full season with every outcome (all wins, all losses, Wild Card, Regional), saving and loading after each step:
     no double charge, no reroll.
  3. **Build and sell:** a template save buys a window's five decks by Make it yours, plays a season and sells every
     spare. The DP back must equal the same loop without the season, and stay ≤ 50% of what was paid (`SellPrice`).
     The Hall never blocks a sale.
  4. Buy every Deck Feature, then sell the cards and delete the decks: 0 back.
  5. All 7 keepsakes as the worst case (a Starlight Gem Mint slab, as Arbitrage.Album.cs A4), tried on every path: 0
     back. A second title at the same Tier grants nothing.
  6. The comp seat at `Dp` = entry − 1 and = entry, and with an alley stake held.
  7. New Game+ refused with a live season duel; a live duel settled at load.
  8. An exhaustive 1-3 action search over {enter(t), win, lose, drop, Wild Card, Regional, feature, comp seat, NG+,
     save/load, settle, alley hold/settle, sell}.
- **Invariants after every step:** `Ledger.Net == Dp − 1000` (+ held), and `DpEarned` is unchanged by any season
  action. These are unchanged too:
  - Tokens, TokensBought, Exp;
  - Wins, Losses, MatchWins, LossStreaks;
  - LibraryWins, LibraryDecks;
  - DuelsPlayed, AlleyDuels, BracketsEntered;
  - Collection and Unlocks, except one `season:<t>` keepsake and its Seen key.
- **Farming bound:** season DP and Tokens per duel are exactly 0 over 500 random seasons per Tier.

## 8. Pacing (computed from the Level pass's rates)

**The climb.** A Regional top 4 at Tier n opens n+1 (concept §6; the Level pass keeps it). So p(level up) = P(invite) ×
P(Regional top 4 | invited), from its `B-T<n>.txt`. Season fees = 4 entries + a Wild Card when the invite is missed +
0.6 Features (guess). The Level pass's rates are for the best plan on reference decks, so they are a floor on time:
humans who build worse take longer.

| Tier | Invite | Top 4 if invited | p up | Seasons | Hours (7 a season) | Fees in that Tier |
|---|---|---|---|---|---|---|
| 0 | 0.89 | 0.64 | 0.57 | 1.8 | 12 | 9.8k |
| 1 | 0.72 | 0.55 | 0.40 | 2.5 | 18 | 17.3k |
| 2 | 0.72 | 0.55 | 0.40 | 2.5 | 18 | 20.0k |
| 3 | 0.46 | 0.48 | 0.22 | 4.5 | 32 | 42.8k |
| 4 | 0.45 | 0.47 | 0.21 | 4.7 | 33 | 50.1k |
| 5 | 0.45 | 0.46 | 0.21 | 4.8 | 34 | 56.7k |
| **To Tier 6, B** | | | | **20.9** | **146** | **197k** |

- **A:** 20.3 seasons, 142 h, 190k. **C:** 28.4 seasons, 199 h, 276k. A Tier 6 season costs 11.5k.
- **Seasons to a first title** (1 / title rate, B): 3.9 at Tier 0, 6.4-6.5 at Tiers 1-2, 12-13 at Tiers 3-5, 16 at
  Tier 6.

**Banks (B)**, model: the climb above in whole seasons (2, 3, 3, 5, 5, 5, then Tier 6); building as section 2 with a
new window every other season, in window order; ~2 h elsewhere a season earning ~10k (guess).

| Seasons | Hours | Tier | Fees | Building | Spent in mode | Earned elsewhere | 150k bank left | 400k bank left |
|---|---|---|---|---|---|---|---|---|
| 1 | 7 | 0 | 5,600 | 15,800 | 21,400 | 10,000 | 139,000 | 389,000 |
| 5 | 35 | 1 | 31,800 | 49,200 | 81,000 | 50,000 | 119,000 | 369,000 |
| 10 | 70 | 3 | 74,400 | 80,400 | 154,800 | 100,000 | 95,000 | 345,000 |
| 15 | 105 | 4 | 124,000 | 157,300 | 281,200 | 150,000 | 19,000 | 269,000 |
| 21 | 147 | 5 | 191,000 | 182,000 | 373,000 | 210,000 | dry ~season 17 | 237,000 |
| 30 | 210 | 6 | 294,900 | 182,000 | 477,000 | 300,000 | - | 223,000 |

**What this means.**
- The climb is long: ~150 hours to Tier 6 for a perfect builder, ~200 under C. That's longer than the Road's ~75-100
  hours and the Capsule's ~70.
- A 150k player runs dry near season 17 (~120 h), at Tier 4, and then needs a New Game+ lap. A 400k player finishes
  the climb with ~237k left.
- **Prices:** keep per-hour parity rather than cutting the entry. The Season's total is large because it is long, not
  because it is dear. If the owner wants the Season to cost no more than ~20-30% of a 280k bank, the lever is fewer
  Tiers or a faster climb (the Level pass's Tier 3 invite fix), not a lower price.

## 9. Three modes, one bank

One-time DP: ~280k (150k median bank + ~130k post-game pool, ENDGAME-SPEC §4). The refill is New Game+ at ~222k a lap
(~22 h at ~10k/h, ENDGAME-ECONOMY §2). Fees are matched per hour; totals differ by hours.

| Mode | DP an hour (start → top) | Hours (guess) | Fees | One-off sinks | Total |
|---|---|---|---|---|---|
| Borrowed Road | 400 → 1,500 | 75-100 | 58-100k | bus 120k | 178-220k (decided) |
| Time Capsule | 600 → 1,300 | ~70 for 60 capsules | 54-83k | frames 4-8k, cover 5k | 62-87k (CAPSULE-SPEC §4) |
| Regional Season (B) | 570 → 1,430 | ~146 to Tier 6 | ~197k | building 182k (nine windows), Features | ~380k |
| **All three in full** | | **~290-320** | | | **~620-690k** |

- **The honest answer:** all three in full need about 340-410k more than the 280k bank, so **about two New Game+ laps**
  (~45 h of circuits).
- By totals, the Season is ~55-60% of it, the Road ~30% and the Capsule ~12%. Neither my first 40/40/20 nor the
  Capsule pass's 50/20/20 holds once the Season's climb and building are counted.
- **Proposal:** target shares by hour, not by bank: every mode costs ~0.6-1.5k an hour at its fees, and its big one-off
  (bus, building, frames) is an optional goal funded by New Game+.
- No mode starves another: each has a free floor (Kit's spare seat, the Capsule's free seat, Mika's comp seat), and none
  pays DP.

## Not verified

- qa-night5 is a pre-Library save: a champion who played the Library and the alley owns more and pays less.
- The decks priced are the `.ydk` lists, not the exact recipe lists Make it yours sells. Recipe bands are read from
  `circuits.txt` the way `RecipeBook.All` orders them (RecipeBook.cs:63-81), not run.
- 13 unpriced copies in W1. A and C building costs are not computed. Pack routes are unpriced.
- Hours, side income, Features per season and window order are guesses. The climb uses Elo predictions, not played duels.
- No harness run.

## For the owner to decide (recommendation first)

1. **Entries 1,000 + 250 × Tier; the Wild Card at the same price; the Regional free with an invite** / the concept's
   800 + 200 × Tier and Wild Card 2,000 + 500 × Tier.
2. **Prize cards as keepsakes `season:0-6`, picked by the rule in section 4** / cosmetic only.
3. **Price per hour like the other modes, and accept ~2 New Game+ laps for all three modes** / cap the Season's share
   with fewer Tiers or a faster climb.
4. **Two windows offered at Week 0, one already played** (paces building; W6 alone is 53k new) / forced rotation.
5. **Comp seat at Tier 0 when broke, plus one per running season** / Tier 0 only.
6. **Deck Features 2,500** / 3,000.
