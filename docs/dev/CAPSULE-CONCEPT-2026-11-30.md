# Gus's Time Capsule: concept (Game Designer, 2026-11-30)

**Summary.** Pay Gus an entry, open 12 sealed packs from one era's box, build a 40-card deck from only what's inside and
play five rounds at his back table. The opponents' decks come from a finite, pre-rated **vault**, so difficulty is known
before every duel. Nothing you pull leaves the table, nothing pays DP, and the label shows the box's grade before you
pay.

Linear JAK-25. Sibling of the Borrowed Road ([ENDGAME-CONCEPT-2026-11-25.md](ENDGAME-CONCEPT-2026-11-25.md),
[ENDGAME-SPEC-2026-11-25.md](ENDGAME-SPEC-2026-11-25.md)). Background: [ENDGAME-FACTS](ENDGAME-FACTS-2026-11-25.md),
[ENDGAME-RESEARCH](ENDGAME-RESEARCH-2026-11-25.md). Every number is a placeholder until measured; (guess) marks guesses;
INFERRED marks what I did not read directly. `Camp/` = `src/Ygo.Engine/Campaign/`. The code wins over this page.

## 1. The fantasy

**"Crack a box from another year and win with what you built from it."** The Road is about flying decks other people
built; the Capsule is about building. Your 300k DP and your binder are worth nothing at this table.

**Framing.** Gus kept one sealed box from each year the shop has been open, on a shelf in the back room. After the
Gauntlet he starts a sealed night: the regulars each get the same box, open it at the table and build. House rule: what
comes out of the box goes back in the box.

### One capsule, minute by minute (guess: 60-80 minutes)

| Minutes | What happens | Saved |
|---|---|---|
| 0-2 | Pick an open box. Gus's label shows the era, the sets and pack mix, and the pool's grade (section 5). Pay the entry | Yes |
| 2-5 | Open 12 packs on the existing pack screen, one by one or all at once | After each pack |
| 5-20 | Build in the deck editor, limited to the pool; Auto-build gives the par deck | Every change |
| 20-75 | Five rounds. Before each: the seat's character, the box, stars for your predicted chance | After each duel |
| 75-80 | Record, Capsule Log, Gus's line; the cards go back in the box | Yes |

Between rounds you may rebuild from the pool, as sealed players side between games. A reload never rerolls anything.

## 2. Why it isn't anything that exists

| Mode | You bring | Fixed | Generated | At stake |
|---|---|---|---|---|
| Shop packs (`Camp/Packs.cs`, `BoosterBox.cs`) | DP | Odds, prices | Pulls (random) | DP for cards you keep |
| Library cups (`Camp/Library.cs`) | Your collection, one era's pool cutoff | 4 bosses per cup | Nothing | Nothing; pays DP |
| Locals (`Camp/Brackets.cs`) | Your deck | Format | Fields from the save's salt | 1,000 entry; pays DP and packs |
| Back Alley (`Camp/BackAlley.cs`) | Your deck and a stake | Tables | Seats, splashes, binders | DP stake and a card |
| Borrowed Road (spec) | Nothing: rentals | Rated deck pool | Route, forks, walls, Kit's deck | Fare; pays Miles and rank cards |
| **Time Capsule** | **Nothing: a sealed pool** | **Boxes and their pre-rated vaults** | **Which pool and which vault seats** | **Entry only; pays no DP or cards** |

Only the Capsule asks you to **build** under scarcity. The Library limits the pool by date, but your collection still
solves it; the Road hands you finished decks.

## 3. The pool

- **A box** is one era's 2-3 booster sets in a fixed pack mix (guess: 6/4/2), defined in `campaign/capsules.txt`.
  Packs open exactly as shop packs do (`PackCatalog.Open(set, rng)`, Packs.cs:242: 9 cards, 7 commons, a rare and a
  foil slot), so a pool looks like a real shop box.
- **A capsule** is 12 packs (guess) = 108 cards from one box. 12 is half of `ShopPrices.BoxPacks` (24,
  ShopPrices.cs:83).
- **Eras (guess, 8 boxes):** 2002-03, 2004-05, 2006-07, 2008-09, 2010-11, 2012-14, 2015-18, 2019-23. Which ship is
  decided by measurement (section 4). The oldest box is open at the start; finishing any capsule opens the next box in
  date order.
- **Pools are pre-generated, not rolled live.** Each box has a vault of 32 player pools (guess), generated offline by a
  harness tool and stored as card ids with rarities in `campaign/capsule-vault/<box>.txt` (the "Card references" rule in
  `CLAUDE.md` allows card ids and sets from the loaded data). Storing them means a printings or set-table update can't
  silently change a pool that was already rated.
- **Seeding:** the capsule counter (saved) picks the next pool from that box's shuffled lap,
  `Hash.Mix(salt, CapsuleSalt, box)` for the lap order, as `BackAlley.SeatSeed` mixes `Collection.Salt`
  (BackAlley.cs:982).
  No pool repeats until the box's lap is spent. Declining at the label shows the same capsule again (the Road's rule).
- **Guaranteed buildable:** the generator rejects a pool unless `AutoDeck.Build` makes 40 Main cards with at least 16
  monsters (guess) inside `AutoDeck`'s own caps (5 tribute monsters, 2 of level 7+; AutoDeck.cs:18). Rejection is
  offline,
  so the player never sees a bad pool.
- **Afterwards:** the cards go back. The pool is a standalone `Collection` (the loaner path already builds one,
  DeckAccess.cs:80) and never touches `Profile.Collection`: no copies, no Album arrivals, nothing for the sell desk, no
  4th-copy refunds (`Profile.OpenPack`, Profile.cs:1212, must not be the call used).

## 4. The opponents (problem 1: measurability and CPU quality)

The facts: playbooks are optional. `SmartDuelist` plays any deck from card roles (`CardTraits`) and takes a playbook
only if `Playbooks.ForDeck` finds one (`AI/Playbooks/Playbooks.cs`). That file's own note says a deck without a playbook
fails mainly at building a turn-1 combo board. Sealed piles from older eras rarely have one (INFERRED). Rating new decks
against a fixed pool already exists: `--rate-anchored` (`src/Ygo.Harness/PeakRating.cs`, about ±20 Elo at 300 duels, ±14
at 600, with a calibration self-check).

| Option | Verdict |
|---|---|
| a. CPUs build from their own pools with `AutoDeck`, rated at play time | **No** at play time: a rating needs about 300 duels per deck. **Yes** offline, as part of d |
| b. Hand-built, pre-rated "sealed-style" lists per era | Second fallback: authored work per box, and less honest than real piles |
| c. CPUs play rated constructed decks of the era; only the player is sealed | Last fallback only. Unfair by construction (a meta list against a pile), breaks "everyone opened the same box", and needs the weakest decks to be fair |
| **d. A finite vault per box, generated and measured offline** | **Recommended** |

**The vault, per box:**
1. Generate 24 CPU pools (guess) from the box with the same seeded packs, and build each with `AutoDeck.Build` (no ban
   list). These are the CPU seats' decks: real sealed piles from the same box as yours.
2. Rate the 24 decks in a round robin among themselves at skill 1.0 (`--skilled`), so each box has its own Elo scale.
   `DeckRating.Run` today rates every `decks/**/*.ydk` (DeckRating.cs:30-37); it needs a folder argument (small change).
3. Rate each of the 32 player pools' **par deck** (its `AutoDeck` build) anchored to the box's CPU decks, by
   `PeakRating`'s method, 300 duels each.
4. Store decks, pools and ratings in the vault file. The game reads ratings and never measures anything itself.

**Seats** are chosen like the Road's forks: by Elo window relative to your par. Your pool's strength is measured, so
the field is set around it, and a weak pool meets weaker piles. CPUs always play at skill 1.0, copied as
`Ladder.Opponent` does. Choosing which vault deck a CPU plays is "difficulty from which deck", which the owner rule
allows.

**What must be measured, per box:** 24 × 300 / 2 = 3,600 round-robin duels plus 32 × 300 = 9,600 par duels, about
 13,200.
The 90-deck `--rate-decks` run of 13,500 duels took about 4 hours (progress lines in `campaign/deck-ratings.txt`, read
as
hh:mm: INFERRED). Sealed duels may run longer, so call it **5-6 hours per box (guess), 40-48 hours for 8 boxes**,
unattended, one box per background run from a harness copy (CLAUDE.md). Start with a **pilot**: the oldest box, 12 CPU
decks, rated twice on different seeds (2-3 hours).

**"The bots can't pilot piles" means (defined before testing, all guesses):** errors or timeouts over 1% of duels;
average turns over 22, or draws over 3%; the box's Elo spread under 150, so seats can't be told apart; split-half
ratings differing by more than 60 for over 10% of decks; or a `BlunderAudit` sample showing dead turns (passing with a
playable summon) in over 5% of turns.

**Fallback, in order:** (1) a box that fails isn't shipped; the older beatdown eras are the likeliest to pass. (2) If
none passes, the Level Designer cleans vault decks by hand (option b) and they're rated the same way. (3) If those
fail too, use option c with the weakest era decks that measure p ≥ 0.40 for a par pool; if none do, cut the mode.

## 5. Not a loot box (problem 2: gambling flavour)

- **You pay for the event, not the packs.** The entry (`capsule.entry`) buys a seat and five duels.
- **The label shows before you pay:** era, sets and pack mix, and the pool's grade (one to five stars from its par
  rating within the box). The contents stay sealed: opening them is the fantasy, and they have no value to win or lose.
- **Nothing you pull leaves the table.** Pulls can't be kept, sold, staked or graded, and never become DP.
- **Rewards are fixed by your record, not your pulls:** a Log entry, a pinned list, a story note. None is random.
- **No stakes and no DP payouts,** so there's nothing to win back, next to an Alley that has both.

**Why it isn't a loot box:** a loot box sells a random item of outside value. Here the random part, the pool, is a
 puzzle
that can't leave the table, and what you can take away depends on how you build and play.

## 6. Deck building

- **Main 40-60, no exception to `DeckRules`** (MainMin 40, DeckRules.cs:19). 108 cards leave real choices.
- **Copies:** what you pulled, at most 3 (`Collection.DeckCopies`, Profile.cs:313).
- **Extra Deck:** from the pool only, up to 15. No Side Deck (best of one).
- **Ban list: none.** "If it's in the box, it's legal." CPUs open the same boxes, so it's symmetric, and lists bind only
  the player anyway (owner rule).
- **Time: unlimited,** saved as you go.
- **Editor needs a capsule mode:** `OwnedCards` set to the pool (DeckEditor.cs:183 already takes any `Collection`),
  `Released` null, no list, no Ban Passes, no recipe or loaner lists, sorted by set. **Auto-build** is the existing
  `AutoDeck.Build` call (DeckEditor.cs:2449) and produces exactly the par deck, so a player who hates building gets the
  measured difficulty.
- **Missing:** that mode; a pack screen that replays stored pulls with no charge and no collection add; a seat card with
  stars.

## 7. Structure and progression

- **Five rounds, always played** (a Swiss night, guess). Draws replay the round with a fresh shuffle; forfeiting is
  allowed, with no refund.
- **Pairing (Elo windows relative to your par, guess):** round 1 at −100; +30 after a win, −30 after a loss, clamped to
  −160..+120. No vault deck twice in a capsule. Target at Grade 0 for an Auto-build pilot: a mean of about 3 wins,
  5-0 in 8-15% (guess).
- **A great run** is 5-0 at a high grade with a deck you built yourself.
- **Capsule Grade** (cumulative, global; 4-1 or better at grade n opens n+1; never touches a CPU's skill):

  | Grade | Rule added |
  |---|---|
  | 0 | Base |
  | 1 | Windows +30 |
  | 2 | Every CPU calls the toss (full strength, as in Road decision 5) |
  | 3 | Round 5 is Gus with the box's strongest vault deck that leaves p ≥ 0.30 |
  | 4 | Windows +60 in all; no Auto-build (build by hand) |

- **Carries across:** grade; the **Capsule Log** (box × best record × grade); Gus's corkboard (your 5-0 list per box,
  shown in the card view); bought frames; Gus's box notes; the counter. Nothing from any pool.
- **Fresh on the 20th capsule:** 8 boxes × 32 pools, no repeats within a box's lap; 24 vault decks per box seated by
  window; eras change the card pool and the summon mechanics; one Gus note per box; grades.
- **Opens** with the Library (`LibraryOpen`), the Road's gate (owner decision 2 there).

## 8. Rewards and the sink

- **Pays:** no DP, no EXP, no tokens, no cards. Capsule duels never call `PayDuel` or `AddExp`; even with
  `payDp: false`, `Leveling.AddExp` grants at least 1 token per level (Leveling.cs:66).
- **Entry** (`capsule.entry`): 1,000 + 250 × grade (1,000-2,000, guess). Free at Grade 0 when `Dp` is under 1,000,
  since it can't make DP.
- **Frames** (`capsule.frame`, once per box): 2,500 DP frames your 5-0 list on Gus's wall, priced like an engraving
  (`Cosmetics.EngravePrice`, Cosmetics.cs:15).
- **Over ~60 capsules (65-80 h, guess):** entries 60-100k plus frames 20k, so **80-120k**. That is under the Road's
  178-220k on purpose: both drain one bank (median ~150k), so the Economy Designer must budget them together.
- **Why a champion wants it:** the collection doesn't help; there are eras they never played; Gus's notes; the Log grid;
  grades. **Ledger:** two new sink kinds and no source kind. Nothing is DP-positive.

## 9. What the harness must prove before anyone tunes numbers

- **`--capsule-vault <box>`** (offline generator): the same config gives a byte-identical vault; every pool passes the
  buildable gate; generation never fails.
- **`--capsule-rate <box>`**: the round robin and par ratings at `--skilled`, with the section 4 "broken" checks and
  split-half reliability. The pilot box goes first, and nothing else is built until it passes.
- **`--capsule-sim --grade N --runs 500`:** Auto-build pilots play full capsules; the measured mean record is within
  ±0.3 wins of the Elo prediction (guess).
- **`--capsule-check`** (no duels, 10,000 capsules): laps don't repeat; same salt gives the same capsule; mid-capsule
  save, load and resume work; a save without capsule lines loads; `Profile.Collection` is byte-identical before and
  after
  a capsule.
- **`--arbitrage` and LedgerCheck:** a capsule loop with no Earn kind; `--campaign-test`: a capsule step and the seat at
  skill 1.0.

## 10. Risks, and what to cut first

1. **Bots can't pilot piles in some eras** (biggest). Gate per box (section 4); ship only boxes that pass.
2. **`AutoDeck` builds oddly for sealed:** rituals are halved (AutoDeck.cs:44), and `FillExtra` adds Extra monsters
   without checking the Main can summon them. The CPU decks are rated as built, but they may look silly. Add a sealed
   option to `AutoDeck`, not a change to the player's builder, then re-rate.
3. **The human-versus-par gap is unknown:** ratings assume the Auto-build deck. Playtest with builders and non-builders.
4. **Vendor bumps** (CardScripts, core) can shift ratings; rerun the box studies when they move.
5. **Oatmeal:** early boxes are similar vanilla beatdown. The Level Designer measures deck overlap within a box.
6. **The name "sealed"** already means an un-arrived shop set in the Album (Album.cs:47-56). Say "capsule" on screen.

**Cut first:** grades 3-4, then frames, then Swiss pairing (use fixed rising windows), then boxes past the first four.

## 11. For the owner to decide (recommendation first)

1. **Pulled cards:** all go back / keep one as a keepsake on a box's first 5-0 (`Keepsakes.cs`: can't be sold, staked,
   traded or graded) / keep one normal copy (no: random value plus the sell desk brings the gambling flavour back).
2. **Before paying:** label and grade / the full card list / nothing.
3. **Ban list:** none / the era's list.
4. **Unlock:** with the Library / after the first Library cup.
5. **Launch boxes:** the first four that pass measurement / wait for all eight.
6. **Rounds:** five, always played / until five wins or two losses.

## 12. Open questions for the specialists

**Level (pools, opponents, fairness measurement)**
- From `PackCatalog`'s booster list, which 2-3 sets and pack mix make each of the 8 boxes (sets released within 12
  months)?
- Do 12 packs pass the buildable gate in 98%+ of pools per box? What do 10 and 8 give?
- Set the pairing start, step, clamps and grade windows so Grade 0 gives about 3 wins for an Auto-build pilot.
- Confirm or replace the section 4 "broken" thresholds, then run the pilot box.
- Does `Ladder.Opponent`'s copy keep a personality's style knobs? If so, must vault rating use the same seats?
- Are 24 CPU decks and 32 pools per box enough for 20 capsules with no visible repeat? Give the overlap metric.
- Specify `AutoDeck`'s sealed option (unsummonable Extra cards, rituals) and measure its Elo gain.

**Economy (prices, pay, kept cards, arbitrage)**
- Entry 1,000 + 250 × grade beside the Road's fares: what share of a 150k median bank should both modes drain?
- Frames at 2,500: right, or tiered by box age?
- Is the free Grade 0 seat needed?
- If keepsakes are chosen: prove no path turns one into DP. Are keepsakes playable in Alley decks?
- Confirm capsule play reaches no `PayDuel`, `AddExp`, bounty or `NoteResult` path.

**Narrative (Gus's framing, scenes, lines)**
- Why Gus kept one box a year, and since when: does it fit the shop's history in `CHARACTERS.md` and `story.txt`?
- Eight box notes, one per era: what Gus remembers of that year at the shop (original, no real people).
- Who sits at the table: existing regulars (no new portraits, recommended) or new faces?
- Gus's Grade 3 seat: lines that fit "Back in my day we didn't attack. We waited."
- The unlock scene, the "it goes back in the box" line, and the 5-0 line at the corkboard (it holds Ilse's card,
  `STORY-BIBLE.md`).

