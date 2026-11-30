# Mika's Regional Season: concept (Game Designer, 2026-11-30)

**Summary.** A season is a generated slice of history: 4 weekends and a Regional, each under the next list of a window.
You play decks you built, and **each deck registers once per season**: your best deck takes one event, never all five.
It pays no DP. Entries, deck building and Deck Profiles are the sinks; titles, the Hall and Mika's story are the pull.

Linear JAK-24. Sibling of [ENDGAME-CONCEPT-2026-11-25.md](ENDGAME-CONCEPT-2026-11-25.md) (the Borrowed Road). Built on
[ENDGAME-FACTS](ENDGAME-FACTS-2026-11-25.md) and [ENDGAME-RESEARCH](ENDGAME-RESEARCH-2026-11-25.md). Every number is a
placeholder until measured; (guess) marks guesses. INFERRED marks what I did not read directly. The code wins.

## 1. What changed from the one-line sketch, and why

The sketch ("tour generated weekend events with your own deck") failed for a stated reason: a champion owns the cards,
picks the best legal deck every time, and the mode becomes the Library and Locals again with new seeds. I keep Mika, the
weekends and "your own deck", and add three things that sketch lacked:
- **A season moves through history.** Each weekend uses the next list in a window, so the meta shifts under you, which
  no fixed cup does.
- **Once per season.** A deck you registered can't come back that season. Depth of collection and building skill
  matter, not one list.
- **A field drawn from a meta share.** CPUs play the window's real top decks at full strength, more of them at higher
  tiers. Difficulty comes only from which decks they play (CLAUDE.md owner rule).

## 2. The fantasy

**"Live through a real season of the game's history with decks you built, and win it with more than one."**

**One event (a weekend, about 70-100 minutes, guess):**
1. **Monday (menu, 2-5 min):** Mika's stream posts the weekend: format (a historic list and pool cutoff), any house
   rule, and her **tier list**: the expected field share of each deck (Tier 1 about 30% at Tier 0, guess). Pairings
   stay hidden.
2. **Building (your time):** build or tune a deck in the existing editor. Buy missing cards in the existing shop, used
   market or recipes.
3. **Registration (1 min):** pick a saved deck. It must be legal under the event's `FormatRules`
   (Library.cs:14: list, pool month, texts) with **0 Ban Passes**. It must also share less than 50% (guess) of its
   main deck with every deck you registered earlier this season. The screen shows the nearest rated deck and its stars
   (`DeckStrength`, DeckStrength.cs:13). The deck is then **locked for the event**, unlike Locals, where you may switch
   each round (Brackets.cs:14).
4. **Swiss, 4 rounds of Bo1 (about 40 min):** 16 seats. Each round shows the opponent's character, deck, stars and era.
   CPU-vs-CPU tables are settled by the existing seeded odds coin (`Brackets.Odds`/`Coin`, Brackets.cs:612,644).
   Standings and Mika's lines play between rounds.
5. **Top 4 (about 30 min):** a Bo1 semi, then a Bo3 final (as the Midnight Open: `FinalBestOf`, Brackets.cs:59).
6. **Results:** placement points post to the season standings. Next weekend's tier list drifts toward this weekend's
   CPU top 4 ("the field reads results").

**One season (about 6-8 hours over several sittings, guess):**
- **Week 0:** Mika reveals the calendar: the window (e.g. "the 2014-2016 season"), all five formats and house rules.
  Plan which deck goes where. **The key decision is whether to spend your best deck early to qualify or keep it for
  the Regional.**
- **Weeks 1-4:** the weekends.
- **Last Chance Qualifier:** one extra event if you are short of the invite. It costs an entry and uses a deck not yet
  registered.
- **The Regional:** 16 seats, the top 15 CPU regulars by points plus you. Its field skews to Tier 1. Mika sits in it
  as defending champion, playing the top deck of her own list.
- **Season recap:** placements, the decks you used, a Tier step, and the Deck Profile offer.

## 3. Why it isn't any other mode

| Mode | You bring | Fixed | Generated | At stake |
|---|---|---|---|---|
| Format Library (library.txt) | Your deck (loaners half pay) | 12 cups, list, pool, 4 boss matches | Nothing | First-clear DP, tokens, stamp |
| Locals (Brackets.cs:385) | Any deck, switch each round | The cup's 7 CPUs and their decks | Bracket coin only | Entry 1,000 vs pay 900-150 + packs |
| Champion's Ladder (Ladder.cs) | Your deck, the Gauntlet's list | 10 rungs at skill 1.0 | Nothing | Climb pay, poster |
| Back Alley (BackAlley.cs) | Your deck, alley list | Tables, headliners | Nightly seats, splashes, binders | Card stakes |
| Borrowed Road (ENDGAME-SPEC) | Nothing: rentals | 6-stop shape, Kit | Route, walls, posters | Fare; Miles, rank cards |
| Time Capsule (planned) | Nothing: sealed packs | INFERRED: era sets | Pack pools | TBD |
| **Regional Season** | **Several decks of yours, one per event, none twice** | Mika, season shape | **Window, 5 formats, house rules, meta shares, 15 regulars' decks, Swiss** | **Entries; standings, titles, Hall** |

Only the Season makes you face a **moving sequence of formats**, with a **deck-lock and no-repeat rule across a
season**, against a **field drawn from a meta share** rather than a fixed or rated-window seat list. The Road is the
opposite pole: there your collection never matters. Here it is the whole test.

## 4. The champion problem

A finished save owns nearly everything and has a best deck. These rules keep the mode hard for that player without
touching any CPU:
1. **Rotating historic formats.** Five different lists from a window, with pool cutoffs, out of the 41 in
   `lflists/history.lflist.conf`. A modern best deck is illegal in most seasons. In-window, a deck that tops week 1
   may be hit by week 3's list (lists bind the player only).
2. **Once per season** (the 50% overlap rule above, compared with your own earlier registrations, so no classifier is
   needed). With five events the player needs five distinct competitive decks per window. The best one goes to one
   event. Swapping ten cards does not dodge it; that's a harness claim.
3. **A top-heavy meta field that rises with Tier.** CPUs play the window's rated decks at skill 1.0 (copied as
   `Ladder.Opponent`, Ladder.cs:354). Tier raises the Tier 1 share. Your 3rd-5th best decks meet the same field as
   your best.
4. **House rules** (from Tier 2): one player-facing constraint per weekend (Highlander, No Extra Deck, Commons-only
   using print rarities, Printed-by-cutoff copies via `CopyPrints`), so a champion has to build, not just load.
5. **Locked registration.** No mid-event switch; no Ban Passes (as the Every Era final, Library.cs:51).

**Why the best deck isn't always the answer:** it's legal in some formats only, and usable once. The harness must show
that the optimal plan puts the top deck at the Regional in 40-70% of seasons (guess). If the share is near 100%, the
choice is fake.

## 5. The generator

- **Pools (existing):** 90 rated decks (`campaign/deck-ratings.txt`) plus anchored ones (`peak-ratings.txt`,
  DeckRatings.cs:21); eras from each history `.ydk`'s `#era` and `history.json` (74 entries: `year`, `tier`); 41 lists;
  112 personalities (109 with a `decks:` line); alley-style generated handles for mirror seats (BackAlley.cs). Field
  decks come **only** from the rated pool, so each seat's Elo is known before the duel.
- **Window:** 3-5 consecutive lists (guess) where at least 8 rated decks are era-legal at the Regional's list and at
  least 5 at the first. The Level Designer authors these as about 6-8 named windows; early lists (2004-2009) may merge.
- **Era-legal for a CPU deck:** its era is not after the event's list date. CPUs ignore the list itself (owner rule),
  but a 2024 deck never sits at a 2014 weekend.
- **Per season, frozen at the start** and stored, as the Road does: window; five formats (lists in order, pool cutoff =
  the list's month); house rules; theme name; 15 **regulars**, drawn from personalities whose own deck fits the window,
  or as generated handles; the base meta share (Tier bands by Elo among era-legal decks, weighted by `history.json`
  tier).
- **Per event:** each regular draws a deck from that weekend's share (seeded). The drift adds +X% (guess 10) share to
  the decks that made last weekend's CPU top 4. Swiss pairings and CPU results are deterministic from the event seed
  and your results so far, stored after each round.
- **Seeds:** `Hash.Mix(Hash.Mix(Collection.Salt, SeasonSalt, seasonNumber), tier, attempt)`. This is the
  `SeatSeed` pattern (BackAlley.cs:983) and the Road's (ENDGAME-SPEC §3). The season number counts up at start. A
  reload never rerolls.
- **Measuring your side:** your deck is unrated, so the gate uses **reference decks**: the top K era-legal rated decks
  of the window, pairwise under the overlap limit.
  - Gate: a best assignment of 5 reference decks to 5 events gives each event a predicted Swiss 3-1 chance of at
    least 0.25, and an invite chance of at least 0.5 at Tier 0 (guess).
  - If not, retry with attempt+1 (8 tries). The fallback is an authored safe season, which the harness proves is never
    reached.
  - House rules: each rule's penalty is measured once by rating reference builds under it (`--rate-anchored`).
- **Matchups:** `Matchups` (DeckRatings.cs:58) blends head-to-head data into `Brackets.Odds`, but
  `campaign/matchups.txt` does not exist yet. Elo alone works; a matchup study improves the drift and the tier list.
- **Anti-oatmeal:** no window twice in a row; no list twice in a season; one authored poster per weekend with its own
  hook (Rogue Weekend, Mirror Match Madness, Throwback Saturday); a regular never plays one deck three weekends running.

## 6. Structure and progression

- **Points per weekend** (guess): 1st 10, 2nd 7, 3rd-4th 5, a 3-1 out of the cut 3, 2-2 1. **Invite:** 12 points, or
  top 15 of the standings.
- **A good season:** invite by week 3, the best deck saved, a Regional top 4.
- **A bad season:** no invite after the LCQ. It still logs the decks you registered (Hall) and moves the counter.
  Nothing is lost except entries.
- **Opens:** with the Library (`LibraryOpen`, the Gauntlet's clear, Library.cs:204), the same as the Road. Mika's
  invite ("Hope you brought your side deck") is a story scene.
- **Season Tier** (cumulative; a Regional top 4 at Tier n opens n+1; any opened tier stays selectable):

| Tier | Rule added (player-facing or deck choice only) | Target Regional title rate (guess) |
|---|---|---|
| 0 | Base: Tier 1 share 30%; overlap limit 50% | 25-35% |
| 1 | Tier 1 share 40% | 20-28% |
| 2 | One house rule each weekend | 15-22% |
| 3 | Invite at 15 points; Regional semis Bo3 | 11-16% |
| 4 | Overlap limit 35%; drift doubles | 7-12% |
| 5 | Name your Regional deck at week 0 (it is reserved and can't be used on a weekend) | 5-9% |
| 6 | No LCQ; Tier 1 share 50%; Mika and the top 3 regulars play the window's top decks | 3-6% |

- **Carries over (and survives New Game+):** Tier; the season counter; any season in progress; the **Season Hall**
  (each season's window, your five decks and placements); Deck Profiles; regulars' career titles.
- **Returning players:** the Hall shows windows you've never won and highlights them in the next calendar. Tier 6
  plus every window won opens **Remix seasons** (five lists from anywhere, Time-Travel style).

## 7. Rewards and the sink

- **Season duels pay nothing:** no DP, cards, tokens, packs or EXP. Like the Road, no `PayDuel`, and no `AddExp`
  (`Leveling.AddExp` pays tokens even with `payDp: false`, ENDGAME-SPEC §4).
- **Sinks** (new `Ledger` sink kinds in Profile.cs near :869):
  - `season.entry`: 800 + 200 × Tier per weekend (guess). The Regional is free with an invite.
  - `season.lcq`: 2,000 + 500 × Tier (guess).
  - `season.profile`: **Deck Profiles**, Mika's stream feature on a deck that won an event, 3,000 (guess) each. It's a
    framed decklist in the Season Hall, shown in the existing card view, ink-only (no card art), one per (deck, window).
  - **Building:** the real sink. Old formats and house rules send a champion to the existing `packs`, `used`,
    `recipe.*` and `makeityours` sinks. Measure it; don't assume it.
- **Why a 300k champion wants it:** it's the one mode that tests their collection and their building. It has prestige
  they can't buy: titles per window × Tier, a Hall of their own decks, and Mika's tier list naming them (story).
- **Prize card (owner's call, §9):** one curated card on the first Regional title at each Tier (7 in all), like the
  Road's decision 6. `--arbitrage` must prove selling all 7 returns less than the entries needed.
- **No gambling flavour:** no packs as prizes, no stakes, no random rewards. Entries buy a seat with a fixed, announced
  reward.

## 8. What the harness must prove (before tuning)

- **`--season-check`** (no duels, 10,000 seasons per Tier): the same salt and season number give a byte-identical
  season; a mid-event save, load and resume rerolls nothing; a save with no season lines loads.
- **Every CPU field deck** is rated and era-legal for its event.
- **The gate** always finds a feasible 5-deck assignment; the fallback is never used.
- **Swiss is correct:** no rematches, a deterministic bye, deterministic tiebreakers, a correct top 4.
- **Anti-oatmeal:** mean pairwise Jaccard of field decks over 50 seasons ≤ 0.25 (guess); every window used within 20.
- **The overlap rule:** two distinct rated decks of one window pass it at least 90% of the time (staples don't
  false-block); a deck edited by 10 or fewer cards always fails it.
- **The champion claim:** the optimal plan puts the top reference deck at the Regional in 40-70% of seasons. Holding
  it costs 10-25 points of invite chance (guess).
- **`--season-sim --tier N --seasons 300`:** a skill-1.0 bot registers reference decks by the best plan. The measured
  invite, top-4 and title rates must fall within ±8 points of predicted.
- **`--arbitrage`/LedgerCheck:** a season loop; no `season.*` Earn kind; the prize cards sell for less than the
  entries.
- **`--campaign-test`:** a season step, story hooks, every CPU seat at skill 1.0.

## 9. Risks, and what I'd cut first

- **Biggest risk: your side can't be measured.** CPU seats are rated, but a home-built deck isn't. The gate assumes the
  player can build near the reference decks. A weak builder hits a wall the predictions don't show. Mitigations: the
  "reads as" stars at registration, recipes on sale (Make it yours), and a drop after a 0-2 start (no refund).
- **Thin era pools:** many lists have under 5 rated era-legal decks, so fields are mirror-heavy and some windows fail
  the gate. A new rating pass may be needed for old decks.
- **Ratings drift:** decks were rated with the balanced bot (ENDGAME-SPEC decision 9). Full strength may move them;
  `--season-sim` must catch it.
- **Length:** 6-8 hours a season. If it's too long, cut to 3 weekends.
- **New machinery:** Swiss and standings (no Swiss code exists: grep finds none), a season state, registration checks.
- **Cut first, in order:** house rules (keep format rotation), the printed-by-cutoff rule, the LCQ, drift, Deck
  Profiles (keep entries), the Bo3 final. Never cut once-per-season or locked registration: they are the mode.

## 10. For the owner to decide (recommendation first)

1. **Once-per-season includes the Regional** (recommended) / the Regional allows any deck.
2. **Opens with the Library** (recommended) / after the Every Era final.
3. **Prize: one curated card per first Regional title per Tier** (recommended, like the Road) / cosmetic only.
4. **Season length: 4 weekends + Regional** (recommended) / 3 + Regional.
5. **Siding:** **none at first** (recommended; INFERRED: no between-game siding UI exists) / Bo3 siding later.

## 11. Open questions for the specialists

**Level** (generation, formats, fields, fairness):
- Which 6-8 windows pass "8 era-legal rated decks at the Regional list, 5 at the first"? List them, with counts.
- How should root, structure and No Limits decks be dated so they can join fields? Should alley and headliner decks
  stay out?
- Which overlap limit (50/35%), with which staples excluded (hand traps, era generics), meets the 90% / 10-card claims?
- Map the Tier 1/2/3 bands from Elo and `history.json` tier, and give the share per Tier.
- Write the 8-10 house rules. Rate reference builds under each with `--rate-anchored`; which ones cost more than 80 Elo?
- Gate thresholds, and Swiss details: pairing, bye, tiebreakers. What are CPU-vs-CPU odds in mirrors?
- Is a matchup study (`campaign/matchups.txt`) worth its hours for the drift and tier list?

**Economy** (prices, pay, sinks, arbitrage):
- Entry, LCQ and Profile prices against the Road's fares and bus (178-220k planned): one champion bank, two (three)
  modes. What share should each take?
- How much DP does building five decks per window cost a champion's save (use qa-night5's collection, read-only)? Is
  that the main sink?
- Do season duels pay nothing on every path, EXP and level-up tokens included?
- The 7 prize cards, and the sell-desk proof.
- Is a refund on drop or a broke-player free entry needed?

**Narrative** (Mika's arc, scenes, lines):
- Mika's arc in 7 Tier recaps. She ranks everything; you keep winning with decks her list rated low. Where does her
  certainty crack? (Kit's arc is building a deck of one's own; Mika's must not repeat it.)
- The invite scene, the Week 0 calendar reveal and the Regional's defending-champion lines.
- Tier-list blurbs per deck, written original, no copied card text.
- Named windows and weekend posters, about 8 + 12.
- Which campaign characters become regulars? Vera, Ilse cameos?
- Deck Profile captions: how does Mika name a player's deck?
- Reuse Mika's chat voice from `campaign/alley-voice.txt` and `story.txt`.
