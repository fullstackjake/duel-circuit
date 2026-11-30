# Gus's Time Capsule: economy (Economy Designer, 2026-11-30)

The DP design for [CAPSULE-CONCEPT-2026-11-30.md](CAPSULE-CONCEPT-2026-11-30.md) (Linear JAK-25), answering its
section 12
"Economy" questions. Read beside [ENDGAME-ECONOMY-2026-11-25.md](ENDGAME-ECONOMY-2026-11-25.md) (the Road's). `Camp/` =
`src/Ygo.Engine/Campaign/`. **(guess)** marks assumptions; INFERRED marks what I did not read. Scratch model:
`capsule_pace.py` in the session scratchpad (not committed; 4,000 runs per row). No harness run was needed. The Road is
not built yet (no `road.*` kind in the code), so its numbers come from its spec.

## Changes to the concept

1. **Entry 700 + 200 × grade (700-1,500), not 1,000 + 250 × grade.** Same DP per hour as the Road's and the Season's top
   fares (section 9). The concept's top would be the dearest hour in the game (1.7k/h).
2. **Frames: flat 2,500, one per box, re-framing a better run costs 2,500 again** (as engravings do, Cosmetics.cs:15,
   62-70). Not tiered by box age. Frames are a small sink (6-11k, not 20k): most players 5-0 two to five boxes.
3. **If the owner picks a keepsake, it is a fixed card per box, never one from your pool.** A pick from your pool is
   random
   value leaving the table: the gambling flavour comes back. Better still: a corkboard pin that is not a card (section
   5).
4. **The free seat stays, defined exactly** (section 2). It must not call `Spend` at all.
5. **A live capsule duel lives in capsule state, never in `Profile.LiveDuel`.** `LiveDuels.Settle` pays a loss's DP and
   EXP for every kind it knows (LiveDuels.cs:66-133).
6. **Capsule decks are never saved as `.ydk` files in the deck library** (section 5), and vault decks live outside
   `decks/`.
7. **No refund kind, ever.** The pool and each round's vault candidates are stored in the save at payment, so a
   capsule can
   always finish, even after a data change.
8. **Pacing figures replaced:** 60 capsules cost 65-92k (cautious to pusher), not 80-120k.
9. Line drift: `Spend`/`Earn` are now Profile.cs:1077/1086 (the fact sheet says 854/863). The concept's other citations
   I checked hold: Leveling.cs:66, Profile.cs:1212, Packs.cs:242, Cosmetics.cs:15.

## 1. Entry price

**Beside every existing price** (per visit or item; pay in brackets):

| What | DP | Where |
|---|---|---|
| Booster / box (24 packs at ×0.8) | 150-600 / 2,880-11,520 | ShopPrices.cs:28, 83-95 |
| Locals entry (pay 900/650/400/150 + packs) | 1,000 | Brackets.cs:289-291 |
| Alley Brawl / Midnight Open / Invitational | 1,000 / 2,500 / 3,000 | AlleyEconomy.cs:73, 76, 91 |
| Alley stakes / No Limits stake | 300-3,000 / 2,500 | ENDGAME-FACTS §1; AlleyEconomy.cs:81 |
| Era mat / engraving / Album covers | 8,000 / 2,500 / 2,500-10,000 | Cosmetics.cs:15; campaign/covers.txt:84-112 |
| Road fare / bus (spec, not built) | 600 + 200 × RR / 120,000 | ENDGAME-SPEC §4, decision 4 |
| Season entry / LCQ / Deck Profile (concept, guesses) | 800 + 200 × Tier / 2,000 + 500 × Tier / 3,000 | SEASON-CONCEPT §7 |
| **Capsule entry (recommended)** | **700 + 200 × grade** | this page |
| **Frame / re-frame** | **2,500** | this page |

Income for scale: rematch 150, Library first win 600 + 200, loss 50, draw 100 (Library.cs:46; Profile.cs:1893).

**DP per hour** (guess: capsule 70 min, Road run 90-120 min, Season weekend 70-100 min): Capsule 600 → 1,300; Road
400 → 1,500; Season 570 → 1,400. The concept's 1,000 + 250 × grade runs 860 → 1,700. Per duel, a capsule costs 140-300,
about Locals' net (−349 to −416 an entry for up to 3 duels).

**Pacing** (model: 4-1 or better opens the next grade with p = 0.35/0.30/0.25/0.20 at grades 0-3; 5-0 with p = 0.12 down
to 0.06; boxes played in turn; all guesses). A *pusher* plays the top open grade; a *cautious* player stays at grade ≤
1.
DP earned elsewhere during capsule hours is **0**: the mode pays nothing. "Refill" is the time to earn it back.

| Capsules | Hours | Pusher spent (grade) | Cautious spent | Pusher share of 150k / 280k | Refill |
|---|---|---|---|---|---|
| 10 | 12 | 12.1k (2.8) | 11.0k | 8% / 4% | 17 h of rematches, or 5% of a NG+ lap |
| 20 | 23 | 27.4k (3.8) | 22.3k | 18% / 10% | 12% of a NG+ lap |
| 40 | 47 | 59.9k (4.0) | 44.0k | 40% / 21% | 27% of a lap |
| 60 | 70 | 92.3k (4.0) | 64.9k | 62% / 33% | 42% of a lap |

Frames are included (2.3-11.4k). 280k = the 150k median bank plus the post-game's one-time ~130k (ENDGAME-ECONOMY §2).
A NG+ lap re-pays ~222k (ENDGAME-FACTS §1). The concept's formula costs 15.8k / 35.8k / 78.2k / 120.6k for a pusher.

**Target:** the Capsule drains about **20% of a median 280k (55k) over 40-50 capsules (~50 hours)**; the Road about 50%,
the Season about 20% (section 9). A pusher at 60 capsules overshoots to 33%: that's the player who chose this mode, and
NG+ refills them.

## 2. Is the free seat needed?

**Who is broke here:** the mode opens with `LibraryOpen` (owner decision 2 for the Road). A player who spent everything
before the Gauntlet's clear (the campaign sim spends 105%, ENDGAME-ECONOMY §2), or lost alley/No Limits stakes, or just
bought a mat or a bus stage. Each is under an hour from 700 DP: one Library first win (800) or five rematches (750).

**Verdict: keep it, as cheap insurance and for symmetry with Kit's spare seat.** Exact rule:
- Grade 0 only; `Dp < 700` when the label is accepted; no capsule active; no alley stake held (`AnteLive == null`).
- No `Spend` call (Spend with 0 writes nothing, Profile.cs:1077-1083, but a missing call is clearer). The capsule state
  marks the seat `free`; the counter advances as for a paid seat, so declining or retrying can't reroll.
- It counts fully: record, Log, grade, corkboard list, box unlocks.

**Not exploitable:** the seat creates 0 DP, 0 tokens, 0 EXP and 0 cards. DP can't be hidden: the only off-books DP is a
held stake (`HoldStake`, Profile.cs:1099), refused above. Spending down to ride free costs real DP at real sinks. The
one thing of value it could reach is a keepsake (if chosen), once per box, 8 at most per save: bounded, not farmable.

## 3. Frames and other cosmetics

**Frames: flat 2,500**, the engraving's price, because a frame is the same act (your list on the wall). Tiering by box
age rewards nothing the player did: old boxes aren't harder (pairing is relative to par). Instead:
- one frame per box; it needs a 5-0 in that box;
- **re-framing with a 5-0 at a higher grade costs 2,500 again** (engraving precedent, Cosmetics.cs:62-70); the trim
  (wood, brass, silver, gold, black) shows the run's grade, free;
- shown in the existing card view, ink only (no art); never sold back, nothing returns DP.

**Anything else (short):** one premium Album cover, "Gus's Back Room", 5,000 (guess), opening at Grade 4, added as a row
in `campaign/covers.txt` under the existing `album.cover` sink (Profile.cs:884; covers sell back for exactly 0,
Arbitrage
loop A1). Nothing more: card backs and poster frames are the Road's Miles catalogue, mats are the Library's.

**Never for sale:** a pool reroll, a peek at the next pool or its contents, extra packs, a kept pull, a retry of a
round.

## 4. Zero pay, proven

Every path by which a duel pays or records today, and the capsule's rule. Capsule duels get their own
`Capsule.RecordDuel`; they never reuse `Circuits.Record`, `Library.Record`, `Ladder.Record`, `BackAlley.Record`,
`Brackets.RecordYours` or `LiveDuels.Settle`, which bundle these paths.

| Path | Where | Capsule |
|---|---|---|
| Win/loss/draw DP; prizes | `Circuits.PayDuel` Profile.cs:2237; callers Profile.cs:2318, Guests.cs:267, Library.cs:182/309, Ladder.cs:445/480 | Skip |
| Clear tokens (direct `Tokens +=`) | Profile.cs:2302-2303; alley first clear BackAlley.cs:1657-1658 | Skip |
| EXP, level-up DP and tokens | `Leveling.AddExp` Leveling.cs:58-72: **verified**, `!payDp` still gives `Math.Max(1, tokens)` (:66) and `Tokens +=` (:68) | **No EXP at all** |
| Wins count, gifts, drops, bond trades, bounties (with `DuelTally`) | `Profile.AddWin` :993 → `CardUnlocks.AfterDuel` CardUnlocks.cs:496-508; Unity `CampaignState.AfterDuel` CampaignState.cs:308 | Never call either |
| `Losses[]`, alley `Wins[]` | Profile.cs:2316; BackAlley.cs:1617 | Skip |
| `DuelsPlayed++`, loss streaks | `NoteResult` Profile.cs:915-920. DuelsPlayed drives grading turnaround (GradeEconomy.cs:110,126), the used market (:249), rail expiry (Ante.cs:517,536) and drop seeds (CardUnlocks.cs:594) | Skip: ticking it would speed grading and roll the market for free |
| Match records (MatchWins, LibraryWins, LibraryDecks for engravings, Ladder, AlleyTables) | Profile.cs:2293; Library.cs; Ladder.cs; BackAlley.cs | Capsule Log only |
| A duel left mid-way settled as a paid loss | `Profile.LiveDuel` :1059 → LiveDuels.cs:66-133 | Own live line (section 8) |
| Story events, posters | `Story.Events` per result | Capsule scenes only; no `{card}` grants |
| Replays | manual save, DuelController.cs:2562 | Allowed: a replay holds decks, never cards |
| Quests, streak rewards | none exist (no quest system in `Camp/` or `unity/Assets/Scripts`) | n/a |
| Album stamps | measure the collection, not duels (AlbumStamps.cs:165-185) | Unreachable while the pool stays out |

**How the code guarantees it:**
- Unity: the capsule result branch sits in its own file (`DuelController.Capsule.cs`, INFERRED name) and returns before
  the circuit/cup branches (DuelController.cs:6145-6190); it sets none of `_campaignMatch`, `_campaignCup`,
  `_ladderDuel`
  and the like, and offers no free "Rematch" button (a rematch would be a retry).
- `SourceGuard` (LedgerCheck.cs:723) gains a forbidden-call scan of `Camp/Capsule*.cs` and the capsule Unity files:
  `.Earn(`, `PayDuel`, `AddExp`, `AddWin`, `AfterDuel`, `NoteResult`, `CheckSets`, `OpenPack`, `AddPulled`, `Tokens`
  and `Exp` writes, `Profile.Collection` writes, `LiveDuel =`, `HoldStake`; `.Spend(` only at the two capsule kinds. A
  probe file proves each form is caught (the existing probe pattern, LedgerCheck.cs:771-776).
- The behavioural invariant in section 7, item 4.

## 5. Cards never leave the table

| Leak | Rule that closes it |
|---|---|
| Real collection | The pool is `new Collection()` filled from the vault (the loaner pattern, DeckAccess.cs:80-95), with its own copy ids. Never `Profile.OpenPack` (Profile.cs:1212), `Collection.AddPulled`/`Take`/`Insert`, nor `Profile.Collection.NextId` (it moves the Album's "new" marker) |
| Sell desk, spares, 4th-copy refunds | Read only `Profile.Collection` (GradeEconomy.cs:172-183; Profile.cs `Spares`): unreachable |
| Album counts, sets, stamps, posters | Album and `CheckSets` (CardUnlocks.cs:833-850) read `Profile.Collection`; never call `CheckSets` with the pool |
| Wishlist | The capsule editor mode never writes `Profile.Wishlist`/`WishlistFor` (INFERRED: the editor's Recipe writes them) |
| Deck lists on disk | Capsule decks are lines in the save's capsule state, not `.ydk` files. A `.ydk` in the library would count in `neededByDecks` (blocking stakes and sells, Ante.cs:385) and could become a recipe a "#loaner" note borrows three of each card from (CampaignState.cs:939-945, DeckAccess.cs:80). Exporting the list as text is fine |
| A later duel | A capsule deck loads only in a capsule duel. Ordinary decks are checked against your collection (`CampaignState.Problems`, CampaignState.cs:766-771) |
| Vault decks as recipes or loaners | The vault stays in `campaign/capsule-vault/`, outside `decks/` (Arbitrage.cs and `DeckRating` scan `decks/**`) |
| Story grants | No capsule scene uses a `{card}` grant |

**If the owner picks "one keepsake on a box's first 5-0":**
- **Make it a fixed card per box** (a plain Normal Monster no deck needs, like Gus's Gaia, Keepsakes.cs:23-27), given at
  Raw or a fixed slab. Picking from your pool means random value leaving the table.
- **Add the id to `Keepsakes.ValidId`** (`capsule:<box>`, Keepsakes.cs:62-68). **This is a real trap:** without it,
  `GiveKeepsake` returns null (CardUnlocks.cs:445). Worse, a hand-written flag is dropped at load (Profile.cs:1543,
  1675)
  and the copy becomes an ordinary card. It would then be stakeable (Ante.cs:385), tradeable (CardUnlocks.cs:761) and
  gradeable (GradeEconomy.cs:92).
- **Proof it can't become DP or an edge, by path:**
  - **Sell desk:** refused (GradeEconomy.cs:183). Paid is 0 (CardUnlocks.cs:447), so the sell value is 0 (Album.cs:237).
  - **Spares:** excluded (Profile.cs, `Spares`).
  - **Orvel's stake:** excluded and refused (Ante.cs:385, 397).
  - **Bond trade:** refused (CardUnlocks.cs:761, 777).
  - **Grading:** refused, and collecting doesn't re-roll it (GradeEconomy.cs:92, 138, 158).
  - **Album covers via stamps:** the slab stamps skip keepsakes (AlbumStamps.cs:171-172).
  - **Two gaps to close:**
    - `Collection.Owns` counts it, so it could complete a shop set. That pays a framed card (CardUnlocks.cs:840-848)
      and bumps the Cards stamp. Rule: `CheckSets` and the Cards measure skip `capsule:` copies.
    - It counts toward `Owned`, so a later pull of the same card hits the 4th-copy refund one copy early (Profile.cs
      `Take`). That refund is capped at half the pack's price (Profile.cs:1227), so it is not DP-positive. Accept it.
  - Needs new refusal lines: `Keepsakes.SellRefusal`/`DeskRefusal` know only Gus and the Road.
- **Playable?** Yes, in any deck, the alley's included (playing isn't staking): `Collection.Count` counts it. A fixed
  weak
  card per box is no edge.
- **Recommended instead:** a **corkboard pin**: the card id shown on Gus's wall in the card view, not a `CardCopy`. It
  has
  every proof for free.

## 6. Why it isn't gambling

The rule set (put it on the label screen and in the spec):
1. **Before paying you see:** the box, its sets and pack mix, this pool's grade, the entry, that five rounds are always
   played, that the cards go back, and that the capsule pays no DP, cards or tokens.
2. **What is random:** only which pool you get, and it is fixed before you pay. Declining shows the same capsule.
   Paying never rerolls, and nothing lets you see or buy the next pool early.
3. **What you keep:** your record, the Log, your grade, the list on the corkboard. No card, DP, token or pack.
4. **No stakes. No DP payout. No reward that depends on what you pulled.** Frames and the cover are fixed items at fixed
   prices, gated by results.
5. **The reveal is display only:** no value, sell price or "new to your Album" mark on capsule pulls.

**What in the concept weakens this:** a keepsake picked from your pool (option 1b as worded); reusing the shop's pack
screen
unchanged (it shows value and "new" marks, INFERRED); and "keep one normal copy" (1c, already rejected). Forfeit and
re-pay to fish for a better pool is harmless: each pool's grade is shown before paying, and its seats follow its par.

## 7. Arbitrage and ledger

**Ledger kinds** (Profile.cs:833-893): sinks `CapsuleEntry = "capsule.entry"`, `CapsuleFrame = "capsule.frame"`. **No
source kind.** Add both to `wantSinks` (LedgerCheck.cs:291-296); the reflection listing (:304-310) fails until they are.

**`Arbitrage.Capsule.cs`** (`--arbitrage --only Capsule`, the Album's pattern, Arbitrage.Album.cs):
- **C1 entry:** each grade 0-4, then all 32 win/loss sequences plus a draw-replay, then liquidate (sell spares).
- **C2 forfeit:** after paying at the label, after the reveal, at the build, at each round.
- **C3 quit mid-duel and reload,** at each round.
- **C4 save and load:** after paying, each pack, the build and each duel. No second charge; same pool and seat ids.
- **C5 free seat:**
  - at `Dp` = 699 and 700;
  - refused at grade 1, while an alley stake is held, and while a capsule is active;
  - spend down to 699, then ride free.
- **C6 frames:** each box framed, then re-framed; no refund path.
- **C7 other modes:** New Game+ mid-capsule; an alley hold during a capsule is refused.
- **C8 keepsake (if chosen):** the A2/A4 paths with `capsule:<box>`. Each also with Paid raised by hand. Plus a
  `CheckSets`
  delta of 0.
- **C9 search:** an exhaustive 1-3 action search over {pay(g), reveal, build, win, lose, draw, forfeit, quit+reload,
  free
  seat, frame, re-frame, NG+, save/load, alley hold/settle, sell spares}.

**Invariants a test asserts** (in C1-C9, LedgerCheck and `--capsule-check`):
1. `Ledger.Net == Dp − 1000` (plus held stakes) after every step.
2. No `capsule.*` key in `DpEarned`, before or after save and load. `AcrossSaves` gains both kinds.
3. Per capsule: ΔDp == −entry (0 for a free seat) − frames bought. DP per capsule duel == 0 over 500 random capsules at
   every grade.
4. **The save text, minus capsule lines, `dp` and `spent capsule.*` lines, is byte-identical before and after a whole
   capsule.** This one line covers the collection, tokens, EXP, wins, losses, DuelsPlayed, streaks, wishlist, stamps
   and unlocks.
5. The counter rises by exactly 1 per seat (paid or free), and an entry is charged at most once per counter value.
6. No pool copy id appears in the collection's copy lines.

## 8. Refunds and quitting

No case refunds the entry; no case moves DP except the entry and frames.

| Case | Entry | Pool and capsule |
|---|---|---|
| Forfeit a round | Kept | Counts as a loss; next round follows |
| Leave the capsule | Kept | Remaining rounds are losses; the record is logged; the cards go back |
| App closed mid-duel | Kept | A `caplive` line settles that round as a loss at load (else quitting is a free retry); the capsule resumes |
| Reload between duels | Charged once | Pool, deck, round, record and the next seat all saved; nothing rerolls |
| Crash between paying and saving | Not charged | `Save` writes a temp file then moves it (Profile.cs:1388-1395): the save holds both or neither |
| New Game+ mid-capsule | Kept | Capsule state is untouched (NewGamePlus clears only LiveDuel, MatchWins, LossStreaks: Profile.cs:1128-1139). Block NG+ while a capsule duel is live |
| Data change (box or vault deck gone) | Kept | Pool and seat candidates were saved at payment, so it finishes as stored |
| Old save / older build | n/a | No capsule lines: defaults. An older build drops capsule lines but keeps `spent capsule.*` (generic load, Profile.cs:1449-1450), so the ledger balances |

## 9. Three modes, one bank

Same DP per hour at each mode's top level (1.3-1.5k/h). Each mode has one capped, one-time cosmetic sink. Target over a
median 280k (150k bank + 130k one-time post-game pay), ~150-170 hours of these modes:

| Mode | Entry | DP/h start → top | Hours (guess) | Entries | One-time sinks | Target share |
|---|---|---|---|---|---|---|
| Borrowed Road | 600 + 200 × RR | 400 → 1,500 | 75-100 | 58-100k | bus 120k | ~50% (140k); bus stage 5 is the NG+ goal |
| Time Capsule | 700 + 200 × grade | 600 → 1,300 | 45-60 | 40-60k | frames 6-11k, cover 5k | ~20% (55k) |
| Regional Season | 800 + 200 × Tier | 570 → 1,400 | 40-60 | 30-50k (guess) | Deck Profiles ~20k | ~20% (55k), plus building at old sinks |
| Existing sinks | packs, mats, covers, shelf | | | | | ~10% |

Everything past ~280k is paid by New Game+ (~222k a lap). Nothing in the three modes is ever a source. If telemetry
(QA saves) shows banks untouched after 30 hours of these modes, raise the top steps, not the bases.

## For the owner to decide (recommendation first)

1. **Entry:** 700 + 200 × grade (recommended) / the concept's 1,000 + 250 × grade / flat 1,000.
2. **Frames:** flat 2,500 with paid re-framing for a higher grade (recommended) / once per box only / tiered by box age.
3. **Kept card:** none, a corkboard pin instead (recommended) / a fixed keepsake per box (ValidId, CheckSets rules
   above) /
   a keepsake picked from your pool (no: random value leaves the table).
4. **Free seat:** keep, grade 0 when `Dp < 700` (recommended) / drop it.
5. **The Album cover "Gus's Back Room" at 5,000, Grade 4** (recommended) / no extra cosmetic.

## Not verified

- Every win probability and session length is a guess; `--capsule-sim` must replace them.
- The 150k median bank comes from one save (ENDGAME-ECONOMY §2); the Season's numbers are its concept's guesses.
- Unity file names for the capsule branch and the editor's wishlist writes are INFERRED.
