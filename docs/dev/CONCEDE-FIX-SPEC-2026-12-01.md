# Concede fix (JAK-56): conceding or quitting pays nothing

Date: 2026-12-01. Ticket: JAK-56, "conceding or quitting a duel pays DP (the concede loop)". Source:
`docs/dev/CAREER-REALITY-CHECK-2026-12-01.md` section 7 and the loss-farming line in `docs/dev/TODO.md`. Lands before the
Scorebook (`docs/dev/CAREER-SPEC-2026-12-01.md` 7.4).

## The rule

A loss you **concede** (the duel ends with `DuelRunner.ReasonConceded` and you lost), or a duel you **left mid-way** and
that is settled as a loss at the next load (`LiveDuels.Settle`), counts as a loss exactly as today (the opponent's
loss count, the run of losses for Stuck?, duels played, a ladder sitting reset) but pays **0 DP and 0 EXP** (so no
level-up and no level-up DP or tokens). A loss played to the end pays exactly as before: 50 DP, 20 + 5 x circuit EXP,
and the level-ups that EXP reaches. A draw, a turn-cap ending and a Yata-lock are never concessions. A CPU's concession
is your win and pays as one. The engine's rule is one function: `Circuits.Forfeits(winner, conceded) => conceded &&
winner == 1`.

## What a concession paid, per mode (level 40, a match not yet won; `--arbitrage` section 18, 200 duels each)

| Mode | Before (a concession = a played loss) | After | Changed? |
|---|---|---|---|
| Circuit match, last circuit (Tier 0 Gauntlet) | +112 DP a duel (50 + level-up DP), +125 EXP | 0 DP, 0 EXP | yes |
| Circuit match already won (any cycle) | +50 DP a duel forever, EXP (level-ups in tokens) | 0 | yes |
| New Game+ (every match reopened) | +116 DP a duel | 0 | yes |
| Tag Cup match (Master Tag Cup) | +105 DP a duel | 0 | yes |
| Guest, one on one and tag | +56 DP a duel at circuit 0 (the guest's EXP follows your current circuit) | 0 | yes |
| Library cup match (last cup) | +112 DP a duel | 0 | yes |
| "Every Era" round | +112 DP a duel | 0 | yes |
| Champion's Ladder seat | +50 DP a duel, EXP (level-ups in tokens) | 0 | yes |
| Quit mid-duel, each mode above (`LiveDuels.Settle`) | as a played loss | 0 | yes |
| Locals game | the placement (150 DP at most, 0 in a round of 16) against the 1,000 DP entry, EXP | unchanged | no: the entry fee makes it a loss of DP (`--arbitrage` section 11) |
| Back Alley table | 0 DP (`AlleyEconomy.DuelDp` 0), EXP; your stake is lost | unchanged | no: the stake is the cost |
| Alley bracket | placement against its entry, EXP | unchanged | no: as Locals |
| Borrowed Road | nothing (a strike) | unchanged | no: pays nothing already |

The check's claims, verified in the code and by measurement: the flat 50 DP was paid in a match already won and never
stopped (true); New Game+ reopened every match (true); `LiveDuels.Settle` settled a quit as a played loss (true, every
kind); "about 115 DP a concession at the last circuit" measured 112 at level 40.

## Files

- `src/Ygo.Engine/Campaign/Profile.cs`: `DuelReward.Conceded` (never saved); `Circuits.Forfeits`, `Circuits.ConcededSummary`;
  `Circuits.Record(..., bool loaner = false, bool conceded = false)`, `Circuits.RecordTag(..., bool loaner = false, bool
  conceded = false)`.
- `src/Ygo.Engine/Campaign/Library.cs`: `Record(..., Deck? played = null, bool conceded = false)`, `RecordFinal(profile,
  round, winner, deck, bool conceded = false)`.
- `src/Ygo.Engine/Campaign/Guests.cs`: `GuestList.Record(..., bool loaner = false, bool conceded = false)`.
- `src/Ygo.Engine/Campaign/Ladder.cs`: `Record(..., int winner, bool conceded = false)`; `SettleLoss` passes `conceded:
  true`; `PlainLoss` (a settle with no ladder) pays nothing.
- `src/Ygo.Engine/Campaign/LiveDuels.cs`: `Settle` records every kind but Locals with `conceded: true`.
- `unity/Assets/Scripts/DuelController.cs`: `Conceded` (`_runner.Result.Reason == DuelRunner.ReasonConceded`) passed to the
  tag, round, cup and circuit results; `LossLabel` ("Conceded (no DP or EXP)" on the results' DP row).
  `DuelController.Guests.cs`, `DuelController.Ladder.cs`, `CampaignState.Ladder.cs` (`RecordLadder(seat, winner, bool
  conceded = false)`): the same.
- Tests: `src/Ygo.Harness/ConcedeTest.cs` (new, in `--campaign-test`), `LiveDuelTest.cs` and `LadderTest.cs` (their quit rows
  now expect 0), `Arbitrage.Concede.cs` (new, section 18, also `--arbitrage --only Concede`), `Arbitrage.cs` (the call).
  App checks: `DuelController.LiveDuel.cs` (`-campaigncheck`), `DuelController.LadderCheck.cs` (`-laddercheck`).
- Docs: `docs/CAMPAIGN.md` (one sentence), `docs/dev/TODO.md`.

For the Scorebook: `DuelReward.Conceded` is the flag a result carries, and `DuelController.Conceded` reads the same end
reason the Scorebook's `DuelContext.EndOf(runnerReason)` will map to `DuelEnd.Conceded`; a settled quit is the
Scorebook's `DuelEnd.Left` and reaches `Record` with `conceded: true`. Nothing of the Scorebook is built.

## How verified

- `--campaign-test` "Conceding pays nothing (JAK-56)": per mode a played loss pays the exact old numbers (50 + the
  level-up's 300 DP, EXP 20 + 5 x circuit) and a concession 0, with the same record; a rematch; New Game+; the CPU's
  concession and a draw are not forfeits. The live-duel rows: a quit settles line for line as a real concession.
- `--arbitrage` section 18: 200 concessions and 200 quit-settled duels per mode move DP, EXP and tokens by 0; every older
  loop unchanged; `Arbitrage.Champions.cs` untouched.
- App checks (build in `build/qa-concede-fix`): `-campaigncheck` 453 ok, 0 FAIL; `-laddercheck` 42 ok; `-finalcheck` 46 ok;
  `-tagcheck` 11 ok.
- `-campaigncheck`: a circuit match surrendered through the board (your Deck, then Concede) pays 0 DP and 0 EXP and its
  results row reads "Conceded (no DP or EXP)"; the quit row now expects 0. `-laddercheck`: its rung-2 concession expects 0.

## Owner decisions

1. **A concession in a match not yet won** pays nothing too (built) / keep today's pay there (the loop stays for
   unbeaten matches).
2. **Things that fire on a loss or a played duel.** Found: bonds, drops, bounties and gifts fire only on wins
   (`CardUnlocks.AfterDuel` reads `WinsAdded`); story scenes on a loss are level-ups (none now) and Gus's first-loss scene
   (`Story.LossEvents`, no reward); owed gifts and set checks pay whatever was already owed on any result (not earned by the
   duel). Duels played still counts a concession (the ticket keeps it), and the Grading Desk's turnaround, the used market's
   period and Moth's rail run on that count: concessions can hurry a grading the way a paid speed card does, and run a
   railed card out. Built: unchanged (records stay as today). Alternative: a concession doesn't advance those counters.
3. **A crash is a quit.** A duel lost to a crash is indistinguishable from quitting the app mid-duel: it settles as a
   concession and pays nothing. No way to tell them apart exists in the save.
4. **Locals and the alley** keep their loss pay on a concession (built: the entry fee and the stake already cost more
   than it pays) / pay 0 EXP there too. Found: an alley seat with nothing staked (an empty binder, Penny's Common) pays a
   conceded loss's EXP for free (0 DP; level-ups in tokens only).
5. **The concede dialog's words** stay "It ends now and counts as a loss." (built; the results say it paid nothing) / add
   "It pays no DP or EXP." (it would be wrong at Locals and the alley).

## As built

As above. `PlainLoss`'s `library` parameter is now unused (kept so callers don't change). The results screens' loss row
reads "Conceded (no DP or EXP)" with 0 for a concession (circuit, tag, cup, round, guest, ladder).

## Not verified

- A guest, Tag Cup or Library cup concession through the real UI (engine tests only; the shared `Conceded` path is
  asserted in the app at a circuit match and a ladder seat; `-finalcheck`'s conceded Every Era round shows the
  "Conceded (no DP or EXP)" +0 row on its results shot, not asserted by a row). `-tagcheck` passes but plays no concession.
- A real crash (only the quit path is simulated, by reloading the save).
- Audio (checks run muted).
