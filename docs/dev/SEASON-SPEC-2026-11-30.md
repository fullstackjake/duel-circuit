# Mika's Regional Season: spec (2026-11-30)

**Summary.** A season is a stretch of the game's history: four weekends and a Regional, each one using the card pool of
the next list in a run of years. You play decks you built, and each deck registers once per season, so your best deck
takes one event, never all five. Season duels pay nothing; entries, Deck Features and building decks are the cost.

Linear JAK-24. **Status: designed and decided (owner, 2026-11-30), not built.** Every number is a placeholder until measured. **(model)** marks an
Elo-model or economy-model number, not a played duel; **(guess)** marks a guess; INFERRED marks what nobody read in the
code. **Levels are numbered once, as on screen: Season Stage 1-7.** The Level and Economy passes say "Tier 0-6": Stage n
is their Tier n−1. "Tier 1/2/3" in this spec means only the three rows of Mika's deck list.

**This spec wins over the four documents it was built from:** the [concept](SEASON-CONCEPT-2026-11-30.md) (kept as
history), the [Level pass](SEASON-LEVEL-2026-11-30.md) (it computed windows, overlap and the gate from real data), the
[Economy pass](SEASON-ECONOMY-2026-11-30.md) (revised in the fix round; cited by section) and the [lines
pass](SEASON-LINES-2026-11-30.md) (cited by section). The session lead's rulings and a Reality Checker's findings are
written in.

| Concept said | This spec |
|---|---|
| Each weekend uses a historic ban list; lists bind the player | **Design B:** no list binds anyone; a weekend's format is its card pool by date (§3). A and C are decision 1 |
| Pool cutoff = the list's month | `DeckRules.FormatEnd`: up to and including the next list's month (34 of 74 history decks fail the old rule) |
| 6-8 windows, early lists merged | The Level pass's nine windows W1-W9 with a 24-month era floor; 2004-Sep 2008 lists unused (§3) |
| One season = window chosen by the seed | Week 0 offers two windows: one new, one played before, never the one just finished (§2) |
| Regional: top 15 regulars + you; Mika always seated | 16 seats: you, Mika, the top 14 of a roster of 24; your seat is always earned (§2) |
| Overlap under 50% of the main deck | Under 50% of the **smaller** main deck, **not counting 39 staples**; 35% from Stage 5 (§2) |
| House rules: Highlander, No Extra Deck, Commons, period copies | Only rules measured at ≤100 Elo launch; Highlander and No Extra Deck are out (200-550 Elo) (§2) |
| Entry 800 + 200 × level; LCQ 2,000 + 500 × level; Profile 3,000; "Tier", "LCQ", "Profile" | Entry 1,000 + 250 × (Stage−1); "Wild Card" at the weekend price; "Deck Feature" 2,500, first places only; "Season Stage" (§4) |
| A champion owns nearly everything | A real late save owns 11-17% of the copies a window needs: building is the main sink (§4) |

## 1. What the player gets

Mika, who until now was only the voice in a headset at the alley brackets, introduces herself after the Library opens
(lines §3, `season-invite`). She runs a weekly stream with a tier list, and she has noticed you keep winning with decks
she rated low. Her offer: **a season**. Four weekends and a Regional, each held in a format from one run of years. Every
deck you register is locked for its event and **can't come back that season**. **What you do.** Week 0 shows the
Schedule: the years, five formats, any house rule and Mika's list for each event. Between events you build in the
existing editor and buy missing cards through the existing shop routes. At each weekend you register a deck and play
four rounds, about 70-100 minutes (guess); a 3-1 or better usually makes the cut, a top four with a best-of-three final.
**The question every season:** spend your best deck early to earn your Regional seat, or keep it for the Regional?

**Why it's new.** Every other mode fixes your opponents (the Library, Locals, the Ladder) or makes your collection
irrelevant (the Road, the Capsule). Here your collection and your building are the test, against a generated field that
moves week to week (concept §3 compares every mode). **What you keep:** titles per years × Stage; the **Season Hall**
(each season's years, your five decklists as snapshots, your placements); **Deck Features** you buy; Mika's arc in seven
recaps (lines §2); optionally one keepsake card per Stage (decision 2). No DP, card, token or EXP comes out of a season
duel.

## 2. The rules

### A season

| Step | What happens |
|---|---|
| Week 0 | Choose 1 of 2 windows (below). The Schedule shows five formats, house rules and Mika's lists. At Stage 6+, name your Regional deck now: it's reserved and no weekend may use it |
| Weeks 1-4 | Four weekends. Each costs an entry (§4) |
| Wild Card | If you have no Regional seat after week 4: one more weekend-style event at the weekend price, with a deck not yet registered. A 3-1 or better earns the seat. None at Stage 7 |
| Recap | Placements post to the Hall. A Regional top 4 at Stage n opens Stage n+1 and plays Mika's recap (lines §2) |

- **Windows offered:** one not yet played and one played before, never the one just finished (it paces building: W6
  alone is 53k of new decks, Economy §2). The first season offers two new ones. Only windows whose seed passes the gate
  at the chosen Stage are offered (§3).
- **Season Points per weekend:** 1st 10, 2nd 7, 3rd-4th 5, a 3-1 outside the cut 3, a 2-2 1. **A Regional seat** needs
  12 points (15 from Stage 4), or a top-8 finish in the roster's standings (guess, not simulated).
- **A good season:** a seat by week 3 with the best deck still unused, and a Regional top 4. **A bad one:** no seat
  after the Wild Card; the Hall still records it and only entries are lost. **Opens** with the Library (`LibraryOpen`,
  at the Gauntlet's clear), as the Road and the Capsule do (decision 6). **Carries over, New Game+ included:** Stage,
  season counter, a season in progress, the Hall, Features, keepsakes and the regulars' career titles.

### A weekend

- **16 seats:** you, Mika and 14 regulars drawn by seed from the season's roster of 24 (who is in and out: lines §6).
  Every CPU seat, Mika's included, is a copy at skill 1.0 as `Ladder.Opponent` makes one (Ladder.cs:354; her profile's
  0.95 is overridden). **Regulars play a deck drawn from the weekend's field** (§3), not their own. Mika draws like
  everyone at Stages 1-3; from Stage 4 her deck may come from the low rows of her own list (decision 3).
- **Rounds:** four, best of one. Round 1 is a seeded shuffle; after that, pair by points, in a seeded order within each
  points group, the lowest floating down, no rematches. **No byes for the player** at 16 seats; if you drop, the
  lowest-ranked CPU without a bye gets one. **Draws replay** at the same table, as brackets do today. **Tiebreakers:**
  points, opponents' match-win % (floor 33%), their opponents' %, head-to-head, then the seeded coin; about five players
  finish 3-1 or better, so the cut often turns on them. **The cut:** top 4, semi-finals best of one, the final best of
  three (`FinalBestOf`, Brackets.cs:59). **No siding** between games (no siding UI exists, INFERRED).
- **CPU-against-CPU tables** are settled as Locals brackets settle them: `Brackets.Odds` (Elo, clamped 0.03-0.97,
  blended with matchups when present) and the seeded `Coin` (Brackets.cs:612, :644); best of three uses `SeriesOdds`.
  Mirrors are exactly 0.5.
- **Dropping:** between rounds; points so far count, the deck stays registered, no refund. **On screen:** "rounds",
  "standings", "the cut", "Season Points", "Schedule", "bill"; never "Swiss" (lines §9).

### Registering a deck

A saved deck of yours registers if all of these hold. The screen shows each failure with Mika's status line (lines §8).
1. **In the pool:** every card in main, extra and side was first printed by the weekend's pool end (§3). No ban list
   applies under Design B.
2. **Once per season:** it shares **under 50%** with every deck you registered earlier this season (the Regional
   included, decision 5). "Shares" counts main-deck copies in common as a share of the smaller main deck; extra and side
   don't count, nor do the **39 staples** found in 8 or more rated main decks (frozen per release). From **Stage 5** the
   limit is **35%**. Measured (Level §3): at 50%, 7 of 747 different decks are wrongly blocked and 5 of 29 rebuilds slip
   through, and a 40-card deck must change 21 cards; at 35%, 11 of 747, 1 of 29 and 27 cards.
3. **The house rule,** if the weekend has one (below).
4. **Your cards:** the copies are in your collection. A registered deck can't be edited or deleted while its event
   runs, and the sell desk already refuses a copy a saved deck needs (GradeEconomy.cs:186; Economy §6).
5. **A reference loaner** may register at weekends at Stages 1-2 only (decision 4). It's a rated deck from Make it yours
   (Profile.cs:645). It never plays the Regional, earns no Hall credit and no Feature, and counts for the overlap rule.

**After registering,** the deck is locked for that event. The Hall stores a decklist snapshot (card ids), never the
saved deck, so later edits and sales are free. The screen also shows **"reads as"**: the rated deck with the highest
overlap and its stars (DeckStrength.cs:13), but only at overlap ≥0.5. Below that it says "Mika hasn't seen this one"
(Level §8: mean error 72 Elo, up to 194). Mika warns before entry when your deck reads two or more stars under the
event's Tier 1.

### House rules (from Stage 3; one per weekend at most)

A rule runs at a weekend only if its measured penalty on that event's best reference deck is **≤100 Elo** (Level §5).
**Out:** "One of each" (Highlander, 208-477 Elo on every deck from 2014 on) and "No Extra Deck" (332-551). **Launch set,
each only if a confirming run shows ~0 (argued by the Level pass, not rated):** H5 Period copies (every registered copy
is a printing dated by the pool end; needs a copy-level check, INFERRED from `CopyPrints`), H6 Throwback pool (cards
first printed by the window's first pool end; `FormatRules.Pool` enforces it today), H7 Forty (Main Deck exactly 40) and
H10 Rogue Weekend (under 50% shared with every Tier 1 deck on Mika's list; reuses the overlap check). **Not shipped
until measured:** H3 Small Extra (at most 5), H4 Commons only, H8 One Type, H9 Short on staples (at most 6). No rule
ships on an argument alone.

### The Regional

- **16 seats:** you, if you earned a seat; Mika; and the 14 regulars with the most Season Points (ties by the seeded
  coin). **Rounds:** four, then the cut; semi-finals best of three from Stage 4, the final always best of three. **The
  format** is the pool of the window's last list; the field uses the Regional shares (below).
- **Mika's seat** is the host's, at every event of every season. She defends the first Regional, offstage champion of
  "last season". After your first title, **you** defend, but you still earn your seat like anyone (scenes: lines §3).

### Stages (cumulative; player-facing rules or CPU deck choice, never CPU skill; model numbers, Design B, Level §7)

| Stage | Weekend T1/T2/T3 share | Regional share | Seat at | Overlap | Added | Gate passes | Title rate (seat) |
|---|---|---|---|---|---|---|---|
| 1 | 10/30/60 | 20/40/40 | 12 | 50% | Base; loaner allowed | 144 | 25.4% (.89) |
| 2 | 30/40/30 | 40/40/20 | 12 | 50% | | 136 | 15.4% (.72) |
| 3 | 30/40/30 | 40/40/20 | 12 | 50% | House rules; no loaner | 141 | 15.7% |
| 4 | 40/40/20 | 50/35/15 | 15 | 50% | Bo3 Regional semis; Mika's deck (decision 3) | **94** | 8.2% (.46) |
| 5 | 40/40/20 | 50/35/15 | 15 | 35% | | 136 | 8.0% |
| 6 | 40/40/20 | 50/35/15 | 15 | 35% | Regional deck named at Week 0 | 136 | 7.5% |
| 7 | 50/35/15 | 50/35/15 | 15 | 35% | No Wild Card | 139 | 6.1% (.38) |

**Not simulated:** Stage 3's house rules, Stage 6's reserved deck (the model's plans are already optimal) and Stage 7's
missing Wild Card. **Known gap at Stage 4:** the dip to 94 of 144 comes from the 15-point seat; the Level pass suggests
a 0.30 floor or a 14-point seat, neither simulated yet (§6). **Stage 2 to 3 adds nothing measurable** in the model
(15.4% to 15.7%) because house rules aren't modelled; if the measured rules cost little, Stage 3 needs another step.

## 3. The generator

### Windows

The Level pass's nine (Level §1, computed). The field pool at list L: the 90 rated decks minus frog-ftk, stall-burn,
gadgets and geargia, dated at or before L and **no more than 24 months before it** (the rolling era floor). W1 Mar 2009
- Mar 2011 (3 lists), W2 Mar 2012 - Mar 2013 (3), W3 Jan - Oct 2014 (4), W4 Apr 2015 - Aug 2016 (5), W5 Mar 2017 - Sep
  2018 (5), W6 Oct 2019 - Oct 2022 (4), W7 Dec 2022 - Jan 2024 (4), W8 Apr 2024 - Sep 2025 (5), W9 Oct 2025 - Oct 2026
  (5). Events map to lists 1-2-3-4-R5 for five lists, 1-2-3-4-R4 for four, 1-2-2-3-R3 for three. The windows cover 38 of
  41 lists; 2004, 2005 and September 2008 fit none (1-3 era decks each). **Thin spots:** W3's first two lists, W5's
  2017-2018 lists and W9's first three each have under 5 decks a player could register. **Dating:** history decks take
  their `#banlist` list; root and structure decks take the list in force when their newest card was first printed (Level
  §2) and cap at Tier 2 on Mika's list. No Limits builds, alley decks and headliners stay out. On screen a window is its
  years ("2014-2016"), never "window".

### Formats under Design B

- **A weekend's format is its card pool:** cards first printed up to `DeckRules.FormatEnd` of that weekend's list
  (DeckRules.cs:59, inclusive of the next list's month). **No ban list binds anyone.** A long gap leaks: the July 2021
  pool takes cards up to October 2022.
- **Both sides play as built, with measured ratings.** The field is rated decks inside the pool and the era floor; your
  references (for the gate) are every rated deck dated at or before the event. **The era floor binds CPU decks only:**
  on your cards it would ban old staples, so you may bring older decks.
- **Why B** (Level §7): inside the owner rules; its gate passes at every Stage; no guessed ratings; and the
  keep-or-spend choice is real in 8 of 9 windows (not W5). The best deck goes to the Regional in 109 of 128 seasons at
  Stage 1 (85%) and 60 of 128 at Stage 7 (47%) **(model)**.
- **What B gives up:** a later list can no longer hit a deck you already used (the concept's "week 3's list may hit your
  deck" is gone). And in every design, A, B and C alike, the same deck is the best pick at two or more weekends in 144
  of 144 seasons: **only the once-per-season rule answers "why isn't my best deck right every week?"**
- **How much rotation the moving pool really gives:** a champion's modern deck is illegal until its cards are printed;
  each weekend admits new decks (W4's lists hold 6 / 8 / 10 / 11 / 9 era decks); the window's best deck often doesn't
  exist until a later list, which is what makes keep-or-spend real; the floor retires old CPU decks. But variety is
  modest: across 16 seasons of one window the optimal plans use only 5-8 distinct decks. The window mostly decides the
  plan.

**The alternatives (decision 1):**

| | B, pool by date (recommended) | A, tournament rules | C, narrower field |
|---|---|---|---|
| Who obeys a list | nobody | every entrant | the player only |
| Owner rule | inside | **breaks it** ("ban lists bind only the player"; 2026-10-29: CPUs play decks as built). Needs an exception | inside |
| Gate passes, Stage 1 / 4 / 7 | 144 / 94 / 139 | 143 / 117 / 144 | 130 / 40 / 139 |
| Title rate, Stage 1 / 7 | 25.4% / 6.1% | 21.6% / 6.1% | 17.0% / 3.5% |
| Keep-or-spend real in | 8 of 9 windows | 4 of 9 (and fake: 95-100% to the Regional) | 4 of 9 (fake) |
| Rests on | measured ratings | a guessed −25 Elo per cut copy; 17-32 minutes of rating trimmed builds would settle it | the same guess on the player side |

### The field and its shares

- **Bands per event,** by rank in that list's field pool: Tier 1 the top 25% (2-4 decks), plus a deck `history.json`
  reads as "Tier 0" when it ranks in the top two bands; Tier 2 the next 35%; Tier 3 the rest. `history.json` alone can't
  rank (50 of 74 say "Tier 1").
- **Seats split a band's share evenly** and are drawn with repeats, so mirrors happen. No deck takes more than 35% of
  the seats.
- **Real people:** `campaign/history.json` holds real players' names and events. The game may read its `tier` value; it
  **never displays** any of its text (`tier`, `how`, `why`, formats). Mika's blurbs are original (lines §4).
- **Drift:** each weekend adds 10% (guess) of share, split over the decks in last weekend's CPU top 4. Elo is
  transitive, so drift **copies the winners; it can't answer them**. Counters need `campaign/matchups.txt`, which
  `Matchups` already loads (DeckRatings.cs:58, CampaignState.cs:242), but no flag writes it (§6).

### The fairness gate

It runs once, on the frozen season, before Week 0. **Plan:** pick 5 distinct references under the overlap limit that
maximise P(seat) × P(Regional top 4). **Floors, all three applied (model)**, as each weekend's P(3-1 or better) /
P(seat) / P(Regional top 4 with a seat): Stage 1 0.25 / 0.50 / 0.35; Stages 2-3 0.20 / 0.40 / 0.30; Stage 4 0.15 / 0.35
/ 0.30; Stages 5-6 0.10 / 0.20 / 0.25; Stage 7 0.10 / 0.10 / 0.20. **A seed that fails is skipped:** retry with
attempt+1, up to 8 times; a window still failing isn't offered that season, and the event is logged. Week 0 must never
be left with no window; `--season-check` proves it.

### Seeds and saved state

- **Season seed:** `Hash.Mix(Hash.Mix(Collection.Salt, SeasonSalt, seasonNumber), stage, attempt)`, the pattern of
  `SeatSeed` (BackAlley.cs:983) and the Road. The season number counts up when a season starts.
- **Frozen at Week 0 and stored:** window, five formats, house rules, the season's name and bills (lines §5), the roster
  of 24, base shares, the gate's references. A reload never rerolls; buying cards or a Stage change mid-season changes
  nothing.
- **Per event** the event seed draws seats and decks (drift from stored results); **per round** `Hash.Mix(eventSeed,
  round, attempt)` pairs. Pairings and CPU results are stored after each round.
- **Save lines:** new optional `season*` lines in `profile.txt` (counter and Stage, the frozen season, registration
  snapshots, standings, the live duel, Hall, Features, career titles). Old saves load: unknown keys are ignored.

## 4. Cost, rewards and the zero-pay rules

**Entry** (`season.entry`): 1,000 + 250 × (Stage−1), so 1,000-2,500 per weekend. The **Wild Card** costs the weekend
price under the same kind; **the Regional** is free with a seat. The Economy revision checked it per hour against the
other modes: 570 → 1,430 DP an hour, beside the Road's 400 → 1,500 and the Capsule's 600 → 1,300 (Economy §1, a season
~7 h, guess).

**A season's entries** (Economy §1, four weekends; with the Wild Card in brackets): Stage 1 4,000 (5,000), 2 5,000
(6,250), 3 6,000 (7,500), 4 7,000 (8,750), 5 8,000 (10,000), 6 9,000 (11,250), 7 10,000.

- **Deck Feature** (`season.feature`): 2,500, only for a deck of yours that took
  **first** at an event (no loaner): Mika's caption and a snapshot in the Hall, shown in the existing card view, ink
  only (lines §7). One per (deck, years); never refunded; it survives selling the cards or deleting the deck.
- **Comp seat** (Economy §6): free at Stage 1 when `Dp` < 1,000, and once per running season at any Stage when `Dp` is
  under that entry (guess); blocked while an alley stake is held. It creates 0 DP. **New Game+ is refused while a season
  duel is live** (`NewGamePlus` clears only `profile.LiveDuel`, Profile.cs:1130).
- **Building decks is the main sink** (Economy §2, computed on qa-night5, read-only, a pre-Library save): it owns
  **11-17%** of the copies a window's five plan decks need. Bought cold through Make it yours at the game's fee, one
  window costs **15.8k (W1) to 89.4k (W9)**. Under B an older deck stays registrable later, so 20 decks cover all nine
  windows: **182k in all** in window order, W6 the jump (53.3k new); a repeat visit costs about 0. Single-printing cards
  push toward Card Tokens (W6-W9 would need 38-59, 0.5-1.0M DP), so registration's missing-card list points to Make it
  yours and Find in packs first.
- **Pacing (model, Economy §8):** a Regional top 4 opens the next Stage, so reaching Stage 7 takes about **21 seasons,
  ~146 hours** (7 h a season, guess) and **~197k in fees** for a perfect builder; humans take longer. With building, the
  Season totals **~380k**. A 150k bank runs dry near season 17 (Stage 5); a 400k bank ends the climb with ~237k.
- **The shared bank** (Economy §9): fees are matched per hour, so totals differ by hours. The Road (178-220k), the
  Capsule (62-87k) and the Season (~380k) in full come to ~620-690k: the 280k bank plus about **two New Game+ laps**. If
  that's too much, the lever is fewer Stages or a faster climb (the Stage 4 fix), not a lower price. Each mode keeps a
  free floor and none pays DP.
- **Rewards:** titles, the Hall and Mika's naming are strings and snapshots, with no ledger entry and no copy.
  Optionally, a **keepsake** card on the first Regional title at each Stage (decision 2): ids `season:0`-`season:6`, 7
  in all, worth 0 DP by every route (`SellPrice` is 0 for a keepsake, Profile.cs:428, and the desk refuses it). It needs
  `Keepsakes.ValidId` to accept `season:` (today only `gus-album` and `road:0-10`, Keepsakes.cs:62) and a Season case
  for Gus's refusal lines (Keepsakes.cs:80, :83). **The picking rule** (Economy §4): the card defined a Tier 1 deck in
  `history.json` (read only, never displayed); each Stage's card is dated within a different window; it is given Raw
  Near Mint at its first printing of Ultra Rare or rarer; it is in no other reward list (not the Road's 11, not Gus's,
  not a rival signature). Expect one per ~30-55k of entries, rarer than the Road's.
- **Ledger:** two sink kinds, `season.entry` and `season.feature`, both in LedgerCheck's `wantSinks`; **no source.**

**Zero pay.** Season duels record through their own `Season.RecordDuel`, which writes only the season state. It never
reuses `Circuits.Record`, `Brackets.RecordYours` or `LiveDuels.Settle`, and reaches none of these (code lines in Economy
§3): `Circuits.PayDuel` (Profile.cs:2237: DP for wins, losses, draws, prizes); `Leveling.AddExp` (tokens even with
`payDp: false`, Leveling.cs:66: ~4 a season, worth more than the entries); `Profile.NoteResult` (`DuelsPlayed`, which
turns the used market, grading and Moth's rail; loss streaks); `Profile.AddWin` → `CardUnlocks.AfterDuel` (win counts,
gifts, drops, bond trades, **bounties**, tallies); `Losses[]`, Library and Locals records, `BracketsEntered`,
`profile.Bracket`; story `{card}` grants (none in Season scenes). **Invariant:** the save text before and after a whole
season is byte-identical apart from `season*` lines, `dp`, `spent season.*`, `seen` lines, voice counts and at most one
`season:` keepsake.

## 5. Parts and sizes

No signatures here; those come in a build spec. Sizes are rough (guess), new or changed lines. **No Swiss, standings or
season code exists today** (grep over `src/` and `unity/Assets/Scripts`). The Swiss engine should be built once and
shared with the Capsule's rounds (Level §9).

| Part | What it adds | Size |
|---|---|---|
| Engine: data | Loader for `campaign/season.txt` (windows, dated decks, staples, house rules, roster, names, bills, blurbs) with `Problems` (the Ladder pattern) | ~300 |
| Engine: state | Season state, frozen season, registrations, standings, live duel, Hall, Features; `Profile.Save`/`Load` hooks; ledger kinds | ~400 |
| Engine: generator | Pool filter (rated, dated, floor, exclusions), bands and shares, drift, roster draw, the gate's planner and floors | ~500 |
| Engine: Swiss (shared) | Pairing, tiebreakers, drop and bye, cut, CPU tables by `Brackets.Odds`/`Coin`/`SeriesOdds` | ~350 |
| Engine: rules | Registration checks (pool, overlap, house rules, collection), "reads as", entries, comp seat, Feature, `RecordDuel`, keepsake | ~350 |
| Data | `campaign/season.txt` by hand; 1 data fix: mekk-knight-invoked's `#banlist 2026.10 TCG` isn't a list name (Level §2) | ~250 by hand |
| Harness: checks | `--season-check`, `--season-test`, `Arbitrage.Season.cs` (Economy §7 loops), LedgerCheck and SourceGuard rows, `--campaign-test` step | ~800 |
| Harness: studies | `--season-sim` (real duels, skill 1.0, reference decks); the matchup writer for `matchups.txt`; house-rule rating builds | ~450 |
| Unity | Schedule with two windows; Mika's list; registration with failures, "reads as" and missing cards; rounds and standings; the cut; Regional; Hall; Feature frame; results branch | ~1,800 |
| Lines | Invite, Week 0, Regional scenes; 7 recaps; regulars; status lines; blurbs; season names and bills (lines §2-§8); triggers in `Story.cs` and `CampaignTest.TriggerOk` | ~150 lines of text |

**The unlock** fires when the Library opens, trigger `seasoninvite` (lines §3). Recaps fire on a Regional top 4 and
queue until the next Season open (lines flag 4).

## 6. What to measure first, and how to verify

**Measure first, in order** (balanced-bot times are measured rates from Level §4; skilled times are guesses):
1. **Re-rate the pool at full strength** (`--rate-decks --skilled`, about 7.5 hours), then rerun the Level pass's
   `season_final.py` for B: every gate and title number above is balanced-bot.
2. **House-rule penalties:** H3, H4, H8, H9, and confirming runs for H5, H6, H7, H10; about 15 minutes balanced per four
   rules (Level §5), so about 30.
3. **The Stage 4 dip:** simulate a 0.30 seat floor and a 14-point seat; keep the smaller change that restores ~130/144.
4. **The matchup study** (35 minutes balanced, 747 pairs × 200 duels), so drift and Mika's list can answer winners.
5. **Mika's read:** a 300-duel anchored rating of a player's deck (`--rate-anchored`, as `PeakRating`), about 4 seconds
   balanced on this Mac; whether the app can run it is INFERRED.
6. **k9-vanquish-soul's print date** (it fails its own pool), and whether Level §5's 42-54 Elo misses are pool drift.

**How to verify:**
- `--season-test`, `--season-check`, `--campaign-test`, `--deckbuilding-test`, `--texts-check`: none may fail.
  **`--season-check`** (10,000 seasons per Stage, no duels): the same salt and season number give a byte-identical
  season; mid-event save, load and resume rerolls nothing; a save with no season lines loads; every CPU deck is rated,
  dated and inside its pool and floor; no rematches, and deterministic drops, byes and tiebreakers; gate pass rates per
  window and Stage match §2; Week 0 always offers at least one window; 8 of 9 windows have a real choice; mean pairwise
  Jaccard of field decks over 50 seasons ≤ 0.25 (guess); no `history.json` text reaches any displayed string.
- **The overlap rule:** distinct rated decks pass at least 99% (747 pairs); a 40-card deck with 21 cards changed passes
  at 50%, and with 20 changed it fails.
- **`--season-sim --stage N --seasons 300`** (it doesn't exist yet): a skill-1.0 bot registers reference decks by the
  gate's plan. Measured seat, top-4 and title rates within ±8 points of §2.
- **`--arbitrage`, 0 DP-positive:** Economy §7's eight loops (entry and drop at every round and Stage; full seasons with
  save and load after every step; build, play and sell against the same loop without a season; Features with the cards
  sold; all 7 keepsakes on every sale path; the comp seat at entry − 1, at entry and with an alley stake held; New Game+
  refused with a live season duel; a 1-3 action search). Season DP and tokens per duel are exactly 0.
- **LedgerCheck and SourceGuard:** the ledger invariant after every step; no `season.*` key in `DpEarned`; `Season*.cs`
  scanned for `.Earn(`, `PayDuel`, `AddExp`, `AddWin`, `AfterDuel`, `NoteResult`, `Tokens +=`, `Collection.Add` and
  `HoldStake`; `GiveKeepsake` only with a `season:` id; a probe proves each pattern is caught.
- **App checks:** Week 0 and the window choice; registration failures (pool, overlap, house rule); a weekend with a
  draw, a drop and the cut; a reload mid-round (no reroll, no second charge); the Wild Card; a Regional with both defend
  scenes; a Feature; an old champion save (the mode opens with the Library, nothing else changes).
- **A human playtest at Stages 1-2,** timing a whole season, before Stages are tuned.

## 7. Known guesses

| Guess | Load-bearing for | Settled by |
|---|---|---|
| All ratings are balanced-bot, not full strength | Every gate pass, share and title rate | The skilled re-rate (~7.5 h), then rerunning the model |
| The player's own deck is unrated; "reads as" works only at 0.6+ overlap (mean error 65 Elo) | Whether a home-built deck meets the gate's plan | Mika's read (§6.5): minutes per real deck; the human playtest |
| Title and seat rates (model, optimal plans, Elo odds) | Stages, keepsake pace, the sink | `--season-sim` (doesn't exist yet), then the playtest |
| The Stage 4 dip (94 of 144) | Stage 4's seat rule | §6.3 |
| House-rule penalties ("~0" argued for H5-H7, H10; unmeasured for H3, H4, H8, H9) | Stage 3's step; which rules ship | §6.2 |
| Under B the era floor can't bind the player's cards | Whether old decks crowd out the window's own | The playtest; a player-side floor would need its own measure |
| Drift +10%; seat at top 8 of standings; 70-100 min a weekend, 6-8 h a season (untimed) | Field feel, seat rate, pacing | `--season-sim`; the playtest |
| Building cost (one pre-Library save; `.ydk` lists, not the exact recipes sold) and the ~146 h climb | The main sink, the bank's life | A post-Library save; `--season-sim`; the playtest |

## 8. Owner decisions (decided by the owner, 2026-11-30)

**Decided (owner, 2026-11-30): the recommended option, the first one given, in all 9 decisions below.** So the Season
is built as Design B (no ban list binds anyone), and the rule that CPUs play their decks as built stands unchanged.

1. **The format design.** **B: no list binds anyone; a weekend is its pool by date** (recommended: inside the rules,
   measured ratings, real choice in 8 of 9 windows) / A: tournament rules for every entrant (needs an exception to the
   as-built CPU rule; −25 Elo per cut copy is a guess) / C: lists bind only you, a narrower field (40 of 144 at Stage 4;
   the choice is fake).
2. **Prize cards.** **One keepsake per Stage's first Regional title,** 7, ids `season:0-6`, worth 0 DP, picked by the §4
   rule (needs the `Keepsakes.ValidId` change) / titles and the Hall only.
3. **Mika's decks from Stage 4.** **The low rows of her own list** (a deck choice at full skill; it serves her arc,
   lines §2) / she plays the field like everyone.
4. **A reference loaner at weekends, Stages 1-2.** **Allow it** (a player-side tool for weak builders; no Regional, no
   Hall credit) / own builds only.
5. **Once per season covers the Regional.** **Yes** / the Regional is open to any deck.
6. **Opening.** **With the Library** / later (e.g. after the Every Era final).
7. **Season length.** **Four weekends and the Regional** / fewer.
8. **Name of the levels.** **"Season Stage" 1-7** / another name.
9. **The Season's size.** **Seven Stages as designed** (about 146 hours and ~380k DP with building for a perfect
   builder; the last two Stages are about 67 of those hours; the three end-game modes together need the bank plus
   about two New Game+ laps, §4) / five Stages at launch (about 79 hours), the top two added later / a faster climb
   (a lower qualifying mark, to be simulated).

**Scripts and outputs** behind the computed and model numbers are kept, uncommitted, in
`build/design-endgame-2026-11-30/` (`season-final/` and `rc/` for this mode). The earlier documents name a scratch
folder that a restart clears; use this copy.
