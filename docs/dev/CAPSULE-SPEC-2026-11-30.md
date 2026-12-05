# Gus's Time Capsule: spec (2026-11-30)

**Summary.** A sealed mode in Gus's back room. You choose a labelled capsule from one era's box, pay a small entry,
open 12 packs and build a deck only from them, then play five rounds against shop regulars who hold real piles from the
same box. Every pile is rated in advance, nothing you pull is kept, and nothing in the mode pays DP.

Linear JAK-25. **Status: designed and decided (owner, 2026-11-30), not built.** Every number is a placeholder until measured. **(model)** marks an
Elo-model or economy-model number, not a played duel; **(guess)** marks a guess; INFERRED marks what nobody read in the
code. `Camp/` = `src/Ygo.Engine/Campaign/`, `Har/` = `src/Ygo.Harness/`.

**This spec wins over the four documents it was built from:** the [concept](CAPSULE-CONCEPT-2026-11-30.md), the
[Level pass](CAPSULE-LEVEL-2026-11-30.md) (it measured real pools and duels), the
[Economy pass](CAPSULE-ECONOMY-2026-11-30.md) and the [lines pass](CAPSULE-LINES-2026-11-30.md) (under revision, so
cited by section). The session lead's rulings on their disagreements and a Reality Checker's findings are written in.

| Concept said | This spec |
|---|---|
| 24 CPU decks + 32 par-rated pools a box, pack mix 6/4/2 | 48 pools a box, each a player pool and a CPU seat, one all-play-all fit; 4/4/4 (§3) |
| 8 eras by year range | The Level pass's eight boxes, c2002-c2020; each ships only if it passes measurement (§3, §6) |
| One capsule offered; declining shows it again | A shelf of 3 labelled capsules per box; only finishing five rounds retires one (§2) |
| Grade 0-4, also the pool's stars | Levels 0-4 (name pending: decision 3); stars describe the pile only (§2) |
| Pairing start −100, ±30 | Start −160, +20 after a win, −30 after a loss, clamp −220..+60, window ±60 (§3) |
| Auto-build = `AutoDeck.Build` | Auto-build = the new sealed builder, so par is what the button builds (§2) |
| Entry 1,000 + 250 × grade; one frame per box | 700 + 200 × level; frame 2,500, again for a 5-0 at a higher level (§4) |
| 40-48 hours of measuring | 2.5-3 hours a box, 20-24 for eight; pilot 3-3.5 hours with no repo change (§6) |
| Gus kept one box a year | Canon below (§1) |

## 1. What the player gets

**The premise (canon).** Gus opened his first booster box, the first set, in 2002, in one night. He regretted it, and
from then on he left a second box of each year's sets shut, the first year included. The kept boxes sit in shop bags
on the bottom shelf of the back room, under Hollis's binders, each taped and dated in Gus's hand. Box c2002 holds that
first set. Once the Format Library opens, Gus starts cutting the tape: pay for a seat, open twelve packs from one
year, build, and play five rounds at his back table. Win or lose, it all goes back in the box.

The scene, the box notes and the voice are in the lines pass, §1-§3, with the premise reworded to this canon.

**Why it's new:** it's the only mode where you **build** under scarcity (the Library limits by date but your
collection still solves it; the Road hands you finished decks). A 300k-DP champion's binder is worth nothing here,
difficulty is known before every duel, and it's no loot box (§2).

**What you keep:** your record and the Capsule Log (box × best record × level), your level, a pin on Gus's corkboard
for a 5-0 (your list in the card view), frames you buy, Gus's box notes and his arc across capsules (lines §7). No card,
DP, token or EXP ever comes out of a capsule.

## 2. The rules

### A capsule (guess: 60-80 minutes)

| Step | What happens | Saved |
|---|---|---|
| Choose | Pick a box, then one of its shelf's 3 labelled capsules | Shelf state |
| Pay | Entry `capsule.entry`, or a free seat (§4). Pool, par and the box's met-history are saved now | Yes |
| Open | 12 packs replayed on a display-only pack screen: no value, no sell price, no "new to your Album" mark | Each pack |
| Build | The capsule editor: the pile only, Auto-build, no time limit | Every change |
| Rounds 1-5 | A seat card before each (regular, stars for your chance against an Auto-build deck); rebuild from the pile between rounds | Each duel |
| End | Record, Log, Gus's closing line; on a 5-0, the pin. The cards go back | Yes |

**Conceding a duel** is a loss, and the next round follows. **A draw** replays the round against the same seat with a
fresh shuffle. **Closing the app mid-duel** settles that round as a loss at the next load (its own `caplive` line, never
`Profile.LiveDuel`, so `LiveDuels.Settle` can't pay a loss: Economy pass §8). **Leaving the capsule** (forfeit) ends
the sitting with no refund. The capsule goes back on the shelf **unchanged**: same pile, same label. No result is
logged and no level progress made; seats already met join the box's met-history, so a re-paid sitting re-seats.

### The shelf

- Each open box shows **3 capsules** (decided here; 2 gives too little choice when one label looks weak). A label shows
  the box's year, sets and 4/4/4 mix, the pile's stars (1-5, within this box only), the entry and Gus's note. It says
  the seats are set around this pile's own strength: **stars describe the pile, not your odds**; a one-star pile meets
  one-star company.
- **Only finishing all five rounds retires a capsule.** Its slot refills from the box's lap (a seeded permutation of the
  48 pools per lap number, skipping pools on the shelf; a new lap starts when one is spent). A forfeited capsule stays
  on the shelf as it was. **Paying never changes what the shelf shows.** No limit per box or per night (the lines pass's
  refusal lines, §6 R8, are unused).
- **Repeats** (model, Level pass §3): no pool repeats within a lap. Seats come from the box's met-history, not the
  shelf, so choosing doesn't change seat repeats: about 5% of seats met again in your previous capsule of that box. A
  pile left untaken stays on the shelf and never blocks play.

### The rules that make it not a loot box

1. You pay for a seat and five duels, never for packs.
2. Before paying you see the box, sets, mix, stars, entry, that five rounds are always played, that everything goes
   back, and that the capsule pays no DP, cards or tokens.
3. The only random thing, which pile you get, is fixed and labelled before you pay. You choose from a shelf for free.
4. Paying never shows a different pile. A forfeit puts the same capsule back, and only finished capsules are replaced.
5. Nothing pulled leaves the table, is valued, or is celebrated as loot. The reveal is display only.
6. What you keep depends on how you build and play: the record, the level, the pin, the Log.
7. No stakes, no DP payout, no reward that depends on what you pulled. Frames and the cover are fixed items at fixed
   prices.

This resolves the Economy pass's contradiction: its §3 forbids a pool reroll, while its §6 calls forfeit-and-repay
fishing "harmless". Here forfeiting returns the same capsule, so fishing is impossible.

### Building

- **Main 40-60** (`DeckRules.MainMin`, DeckRules.cs:19). Copies are what you pulled, at most 3. Extra Deck up to 15 from
  the pile. No Side Deck; best of one.
- **Ban list: none** (decision 6). Every pile comes from the same box, and lists bind only the player anyway.
- **The capsule editor** is the deck editor with `OwnedCards` set to a standalone `Collection` holding the pile (the
  loaner pattern, DeckAccess.cs:80); no `Released` filter, list, Ban Passes, recipes, loaners or wishlist writes.
- **Auto-build calls the sealed builder** (§3), so it builds exactly the par deck: a player who dislikes building plays
  at the measured difficulty. Level 4 hides it.
- **Capsule decks are save lines,** never `.ydk` files. A file in the deck library would count in `neededByDecks` and
  could become a loaner recipe (Economy pass §5).

### Five rounds and the levels

- **Five rounds,** always played (decision 7). A great run is a 5-0 at a high level with a deck you built yourself.
  **Levels** are cumulative and global: a 4-1 or better at level n opens n+1, any opened level stays selectable, and no
  level touches a CPU's skill.

All rates are **Elo-model numbers for a random pick inside the window**, not duels, until `--capsule-sim` exists. They
assume a rating SD of 100 and a rating error of ±25 per box (both guesses; Level pass §4).

| Level | Rule added (player side) | Auto-build: mean wins / 5-0 / 4-1+ (model) | Builder +100 Elo: mean / 5-0 (model) |
|---|---|---|---|
| 0 | Base | 3.15 / 9.6% / 40% | 3.73 / 23% |
| 1 | Offsets and clamps +50 | 2.99 / 6.3% / 33% | 3.56 / 17% |
| 2 | Every CPU calls the toss, using both decks' first/second splits | 2.79 / 4.5% / 26% | 3.35 / 11% |
| 3 | Round 5 is Gus | 2.50 / 2.7% / 17% | 3.13 / 8% |
| 4 | Offsets +100 in all; no Auto-build | 2.39 / 1.7% / 14% | 2.99 / 7% |

Level 2's toss is full strength (Road owner decision 5); its cost is the Road's 4.5 points a duel (guess) until each
box's splits are measured. Gus sits round 5 at levels 3 and 4, the table the model numbers were computed for.

## 3. The vault and the generator

**Boxes.** Three core boosters released within 12 months, 4 packs each: 12 packs, 108 cards. The sets are in the Level
pass §1:

| Box | Sets | Character (Auto-build averages) | Bot outlook |
|---|---|---|---|
| c2002 | LOB, MRD, MRL | Vanilla beatdown: 34 monsters, 6 spells/traps | Expected to pass |
| c2004 | IOC, AST, SOD | Effect beatdown | Expected |
| c2007 | FOTB, TAEV, GLAS | Real removal | Expected |
| c2008 | TDGS, CSOC, CRMS | First Tuners | Likely |
| c2010 | STBL, STOR, EXVC | Synchro beatdown | Likely |
| c2012 | REDU, ABYR, CBLZ | Rank-4 Xyz | Likely |
| c2017 | CIBR, EXFO, FLOD | Link piles | At risk |
| c2020 | ETCO, ROTD, PHRA | Archetype fragments | At risk |

Spares: c2003, c2015, c2023, and BP01 alone (a set made for sealed play). A box ships only if it passes measurement
(§6); **launch with whichever pass, at least four.** On screen, "every box on the shelf" means the ones that shipped.
MRL and SRL are one real set under two regional names (Level pass, change 11); the box uses MRL only.

**Pools.** 48 per box, generated offline by `--capsule-vault` from real `PackCatalog.Open` packs (Packs.cs:242). **The
buildable gate** (Level pass §2) rejects a pool offline unless its sealed build has exactly 40 Main cards, 16+ monsters
(13+ of them Level 1-4 non-Ritual), the pool has 40+ playable non-Extra cards (Value ≥ 10), and no Ritual card is dead.
A generator that rejects over 15% of a box's pools flags the box (2% until 2026-12-05: build spec, owner decision 6).

**The sealed builder** (Level pass §7), an option on `AutoDeck.Build` used only by the generator and the capsule editor:
the Extra Deck holds only what the Main can summon (a Fusion needs its spell and named materials; since `sealed-2`, 2026-12-05, a Link, Xyz or
Synchro enters only when its material line can be met from the Main, and what can't be proven stays out: build spec
3.1, "Fixed at T2b"; first written as a Synchro 2+ Tuners, an Xyz 5+ no-tribute Level-R monsters, a Link 16+ Main monsters); Fusion spells count only with a legal
target; Rituals only in summonable pairs; no tribute monster below 12 no-tribute monsters; a 24-monster soft ceiling is
tested, not shipped. It ships if its measured gain isn't negative and dead cards fall.

**Rating.** All 48 sealed builds of a box play every other one at skill 1.0 (`--skilled`'s bot, no playbook) with
neutral knobs, and a **maximum-likelihood fit** (generalising `PeakRating.Estimate`, PeakRating.cs:205) rates them:
7,200 duels at 300 a deck. `--rate-decks` is not this: random pairs and online Elo (DeckRating.cs:51-114). Each box has
its own scale; no code compares boxes. A pool's elo is its **par**.

**The vault file,** `campaign/capsule-vault/<box>.txt` (format: Level pass §3), is written only by the harness: each
pool's 12 opened packs as base passcodes with rarities, its sealed deck, its elo with standard error, odd/even halves,
first/second splits and turns, and `made:`/`rated:` stamps with the core and CardScripts commits. The loader disables a
pool whose deck isn't drawn from its packs. `campaign/capsules.txt` holds label words and which boxes ship. **A shipped
box is never deleted from data, only re-rated;** `--capsule-check` fails if one is missing.

**Pairing** (Level pass §4; every number model or guess):
- **Centre:** par + offset, clamped to [vault min + 60, vault max − 60].
- **Offset:** start −160; +20 after a win, −30 after a loss; clamped to −220..+60; plus the level's shift.
- **Candidates:** vault decks within centre ±60, excluding your own pool, this capsule's met seats and Gus's reserved
  deck. Widen by 20 until there are 3.
- **Pick:** the candidate met least recently in this box sits. Ties go by `Hash.Mix(salt, counter, round)`, as
  `BackAlley.SeatSeed` (BackAlley.cs:982).
- **Gus's deck** (levels 3-4), fixed at payment: the highest-rated vault deck that leaves p ≥ 0.30 against your par,
  else the weakest. It is kept out of rounds 1-4. He sits round 5 whatever your record.

Share the rated-pool picker, toss call and ratings reader with the Road (Level pass §9). The two modes never read each
other's ratings.

**Seats.** Five different characters a capsule, drawn without repeat by `Hash.Mix(salt, counter, round)` from the cast
(lines pass §4): Brask, Ines, Tink, Vera, Kit, Odile, Hollis, Ryo (`rookie-ryo`). Any regular can sit any vault deck; no
line claims a deck. Gus sits round 5 at levels 3-4 (lines pass §5); below level 3 round 5 is a fifth regular. Characters
supply name, portrait and lines only: `Capsule.Opponent` copies the character and sets Skill 1.0; the play-style knobs
are open (decision 1).

**Saved state** (new optional save lines; an old save loads with defaults). Per box: the shelf (3 pool indices), lap
number and position, met-history (deck to last capsule counter met). The active capsule: box, vault `rated:` stamp, pool
index, the pool's 108 ids and par, free-seat flag, Gus's reserved deck, the box's met-history snapshot taken at payment,
seats met so far, round, record, and the deck as save lines. Global: counter, level opened, Log, pins, frames,
`caplive`.

**Seats aren't stored ahead.** Each round's seat is recomputed from saved state by seed: par, record, the met snapshot,
seats met so far, round, counter. Pairing depends on results, so candidates can't be stored at payment, contrary to the
Economy pass §8. A reload gives the same seat. The pool's ids are in the save, so a capsule can always finish after a
data update. Seats come from the current vault; a re-rate between rounds may change the next seat, which is not a
reroll.

## 4. Cost, rewards and the zero-pay rules

- **Entry** (`capsule.entry`): 700 + 200 × level, so 700-1,500.
- **Free seat:** level 0 only, when `Dp < 700` as the label is accepted, no capsule is active and no alley stake is held
  (`AnteLive == null`). No `Spend` call; the counter advances as for a paid seat; it counts fully and creates nothing,
  so it can't be farmed (Economy pass §2). Decision 4.
- **Frame** (`capsule.frame`): 2,500 (an engraving's price, Cosmetics.cs:15) hangs a 5-0 list on Gus's wall, ink only,
  in the card view. One per box; a 5-0 there at a higher level can be re-framed for 2,500 again; the trim shows the
  level, free. Never sold back.
- **Optional cover** "Gus's Back Room": 5,000, opening at level 4, a row in `campaign/covers.txt` under the existing
  `album.cover` sink (decision 8).
- **Never for sale:** a reroll, a peek at another pile, extra packs, a kept pull, a retried round.
- **Sink over 60 capsules (~70 hours, guess), model** (scratch simulation, Level pass 5-0 and 4-1 rates, boxes in turn,
  every 5-0 framed):

| Player | Entries | Frames | Total |
|---|---|---|---|
| Pusher (plays the top open level) | ~83k | ~4k | **~87k** |
| Cautious (level ≤ 1) | ~54k | ~8k | **~62k** |

  The cautious player frames more because 5-0s are likelier at low levels. That is about 22-31% of a 280k champion,
  beside the Road's ~50% (Economy pass §9).
- **Ledger:** two sink kinds, `capsule.entry` and `capsule.frame`, both added to LedgerCheck's `wantSinks`. **No source
  kind exists.**

**Zero pay.** Capsule duels record through their own `Capsule.RecordDuel`. They reach none of these:

| Path | Where |
|---|---|
| `Circuits.PayDuel` | Profile.cs:2237. Callers to stay clear of: tag cup Profile.cs:2225, circuit :2319, Guests.cs:267, Library.cs:182/309, Ladder.cs:445/480 |
| `Leveling.AddExp` | Gives tokens even with `payDp: false` (Leveling.cs:66) |
| `Profile.NoteResult` | `DuelsPlayed` and loss streaks |
| `Profile.AddWin` → `CardUnlocks.AfterDuel` | Wins counts, gifts, drops, bond trades, bounties, `DuelTally` |
| Unity `CampaignState.AfterDuel` | |
| Other paths | `Losses[]`, match and table win counts, direct `Tokens +=`, `LiveDuels.Settle`, story `{card}` grants |
| Pool cards in the collection | `Profile.OpenPack`, `AddPulled`, `CheckSets` with the pool, `Profile.Collection.NextId` |

**Invariant:** the save text before and after a whole capsule is byte-identical apart from capsule lines, `dp`, `spent
capsule.*`, `seen` lines and saved voice counts.

## 5. Parts and sizes

No signatures here; those come in a build spec. Sizes are rough (guess), new or changed lines.

| Part | What it adds | Size |
|---|---|---|
| Engine: data | Loaders for `capsules.txt` and the vault with `Problems` (the Ladder pattern) | ~300 |
| Engine: state | Capsule state, shelf, lap, met-history, `caplive`; `Profile.Save`/`Load` hooks; ledger kinds | ~350 |
| Engine: rules | Pairing, Gus's deck, seat draw, toss call, `Capsule.Opponent`, `RecordDuel`, free seat, frames, Log | ~400 |
| Engine: shared picker | The rated-pool picker and toss call, also used by the Road | ~120 |
| Engine: sealed builder | `AutoDeck` sealed option (§3) | ~200 |
| Data | `campaign/capsules.txt` (hand), 8 vault files (generated, ~60 KB each, guess), `covers.txt` row | ~100 by hand |
| Harness: generate and rate | `--capsule-vault`, `--capsule-rate` (all-pairs batches, maximum-likelihood fit, halves) | ~450 |
| Harness: study tools | `--rate-anchored --pool --ratings`; `--audit --decks` with neutral seats; idle Main Phase finding; random-pilot check | ~350 |
| Harness: checks | `--capsule-sim`, `--capsule-check`, `--capsule-test`, `Arbitrage.Capsule.cs`, SourceGuard scan, `--campaign-test` step | ~700 |
| Unity | Shelf and label; display-only pack replay; capsule editor mode; seat card; round flow and result branch; Log; corkboard pin and frame | ~1,500 |
| Lines | Unlock scene, box notes, seat and status lines (lines pass §2-§7); trigger `capsule` in `Story.cs` and `CampaignTest.TriggerOk` | ~90 lines of text |

**The unlock** fires when the Format Library opens (`LibraryOpen`), trigger `capsule`, `after: library-opens`. It does
not wait for the Road's `road-invite` scene, which doesn't exist yet.

**New code that measuring needs:** BlunderAudit has no idle-turn finding today; its findings are at BlunderAudit.cs:118-
394. The dead-turn gate needs the new "idle Main Phase" finding: a no-tribute monster in hand, a free zone, nothing
played.

## 6. What to measure first, and how to verify

**The pilot, with no repo change (3-3.5 hours unattended, guess):** a scratch generator writes 24 c2002 sealed decks
as `.ydk` into a scratch root that links `vendor/`; `--rate-decks --skilled --rounds 300` runs twice (seeds 1 and 2,
3,600 duels each); then 12 c2020 decks, the riskiest era, on one seed (1,800 duels).

Recipe: Level pass §5. (The concept's 40-48 hours read the progress lines' mm:ss as hh:mm.) **The pilot settles**
errors, timeouts, turns, long duels, draws, rating spread, two-run reliability on c2002 and c2020, and duels per hour.
**It can't settle** dead turns (no detector yet), the maximum-likelihood fit (it uses online Elo), the sealed builder's
gain or anything about humans.

**A box passes** when all hold (Level pass §5; thresholds are guesses until the pilot): errors and prompt-cap timeouts
each ≤ 1%; mean turns ≤ 22, ≤ 5% of duels at 40+ turns, draws ≤ 2%; rating SD ≥ 50; odd/even halves differ by > 85 for ≤
10% of decks, r ≥ 0.7; idle Main Phase turns ≤ 5%; each pile beats `RandomDuelist` with the same deck in ≥ 90% of 40
duels, for 46 of 48 piles; missed lethal ≤ 1%; the generator rejects ≤ 15% of pools (was 2%; build spec, owner decision 6); mean Jaccard ≤ 0.20; and
`--capsule-sim` gives an Auto-build pilot a level 0 mean of 2.8-3.3 wins.

**Full run:** 2.5-3 hours a box, 20-24 hours for eight (guess), one box per background run from a harness copy
(`CLAUDE.md`).

**Fallback ladder** (Level pass §5): (1) drop the box and rate a near-era spare; (2) failing only on idle turns or long
duels, rebuild with a stricter curve and re-rate; (3) hand-clean the deck lines, pools unchanged, and re-rate; (4) CPUs
play the weakest era decks that measure p ≥ 0.40 for a par pile; (5) cut the mode.

**How to verify:**
- `--capsule-test`, `--capsule-check`, `--campaign-test`, `--deckbuilding-test`, `--texts-check`: none may fail.
- `--capsule-check` (10,000 capsules, no duels): the same salt gives the same shelf, pool and seats; laps never repeat a
  pool; mid-capsule save, load and resume work; a save without capsule lines loads; every shipped box's vault loads; a
  warning when core or CardScripts differ from `rated:`.
- **`--arbitrage`, 0 DP-positive:** the Economy pass §7 loops C1-C9 (entry at every level and result sequence, forfeit
  at every step, quit and reload, save and load, the free seat at 699 and 700 DP, frames and re-frames, New Game+
  mid-capsule, an alley hold, a 1-3 action search). Forfeit loops also assert the shelf is unchanged.
- **LedgerCheck:** the ledger invariant holds after every step and across saves. No `capsule.*` key in `DpEarned`.
- **SourceGuard:** scans `Camp/Capsule*.cs` and the capsule Unity files for `.Earn(`, `PayDuel`, `AddExp`, `AddWin`,
  `AfterDuel`, `NoteResult`, `CheckSets`, `OpenPack`, `AddPulled`, `Tokens`/`Exp` writes, `Profile.Collection` writes,
  `LiveDuel =` and `HoldStake`. `.Spend(` is allowed only at the two capsule kinds. A probe proves each pattern is
  caught.
- **The §4 invariant** over whole capsules at every level.
- **App checks:** the shelf, choosing and paying; the pack replay shows no value or "new" marks; Auto-build; five rounds
  with a draw and a conceded duel; a reload mid-capsule (no reroll, no second charge); a forfeit (the same capsule back
  on the shelf); the free seat; a 5-0 pin and a frame; an old champion save (the capsule opens with the Library, nothing
  else changes).
- **A human playtest at levels 0-2** before levels are tuned.

## 7. Known guesses

| Guess | Load-bearing for | Settled by |
|---|---|---|
| Win, 4-1 and 5-0 rates per level (model: rating SD 100, error ±25, random pick in window) | Levels, frame spend, sink | Measured vault, then `--capsule-sim` (Elo, then duel-backed `--runs 50` within ±0.3 wins) |
| Human versus Auto-build gap (model: +100 Elo gives 3.73 wins at level 0) | Whether building outweighs the pile | Best-of-K builder proxy (Level pass §8), then the human playtest. Gap over 150 Elo raises every level's offsets by half |
| Bots on Link and archetype piles (c2017, c2020) | Which boxes ship | **The pilot** (c2020), then each box's full run |
| Idle-turn rate | The dead-turn gate | The new audit finding; not the pilot |
| Neutral knobs versus character knobs | Whether seats match their ratings | Decision 1's study, if chosen |
| Level 2 toss cost (Road's 4.5 points) | Level 2's step | Each box's measured splits |
| Duels per hour (3,000-4,000) | 2.5-3 h a box | **The pilot** |
| 60-80 minutes a capsule, ~70 h for 60 | Sink per hour, pacing | Human playtest |
| Sealed builder's gain | Whether it ships | 24 pilot pools both ways, anchored, 300 duels each (~2 h) |

## 8. Owner decisions (decided by the owner, 2026-11-30)

**Decided (owner, 2026-11-30): the recommended option, the first one given, in all 8 decisions below.**

1. **CPU play-style knobs.** The vault is rated with neutral knobs (0.5), while `Ladder.Opponent` would carry each
   character's own (Ladder.cs:354-359). Gus's own are aggression 0.15, caution 0.95, spending 0.15.
   **Recommended:** neutral knobs for every capsule seat, Gus included, so ratings mean what they say; Skill stays 1.0.
   Nobody has measured whether neutral knobs play stronger or weaker than a character's own; a study (12 c2002 decks,
   anchored, 300 duels each under neutral, Gus's and two other regulars' knobs) is ~10,800 duels, about 3 hours
   (guess). **Alternative:** rate each vault deck with its seat's knobs: ties decks to characters, multiplies the hours.
2. **Is anything kept?** **Recommended:** nothing; a 5-0 earns a pin on Gus's corkboard showing the card id, not a
   copy. **Alternative:** one fixed card per box (never one from your pile) as a keepsake on that box's first 5-0; it
   needs a `capsule:<box>` id in `Keepsakes.ValidId`, and `CheckSets` and the Cards stamp must skip it (Economy §5).
3. **Name of the levels.** "Grade" is Odile's slab grade. **Recommended:** "Tape 0-4" for the level and "stars" for
   the pile (lines pass §8) / another name.
4. **Free seat.** **Keep** it, at level 0 when DP is under 700 (§4) / drop it.
5. **The label shows** **stars** / the full card list.
6. **Ban list:** **none** / the era's list.
7. **Rounds:** **five, always played** / stop at two losses.
8. **The "Gus's Back Room" Album cover** at 5,000, level 4: **add it** / no extra cosmetic.

**Scripts and outputs** behind the measured and model numbers are kept, uncommitted, in
`build/design-endgame-2026-11-30/` (`capsule/` for this mode). The earlier documents name a scratch folder that a
restart clears; use this copy.
