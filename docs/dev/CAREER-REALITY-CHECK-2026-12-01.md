# Career and Accomplishments: reality check (2026-12-01)

An independent check of [CAREER-CONCEPT-2026-11-30.md](CAREER-CONCEPT-2026-11-30.md) (the concept) and
[CAREER-ECONOMY-2026-11-30.md](CAREER-ECONOMY-2026-11-30.md) (the economy), against the code, before any code is
written. The code wins. Line numbers are from the working tree on 2026-12-01; another session had uncommitted changes
in `Profile.cs`, `CampaignState.cs` and `DuelController.cs`, so a line may have moved by a few. Nothing was built or
run for this check: every number below is read from the code or computed by hand, and says which.

The owner's decisions of 2026-12-01 are in force: repeat pay is the concept's "up to half of what the win paid"; old
saves are paid once on first load; a small first cut ships first; the concede loop is its own ticket; the Scorebook
opens from the level/wallet line and a Menu item; secrets show "Found N" only; titles are a plate cosmetic.

## Verdict: NEEDS WORK

The design is sound in shape and most of it is buildable. It is not ready for a spec yet. Three things must be fixed
in the design first, all small:

1. The owner's repeat rule has no fixed unit. Read one way it adds 75 DP a duel at most; read the other, up to 300.
2. Under the owner's rule, one existing farm (New Game+ on the Beginner Circuit) goes over the 300 DP a duel cap that
   `--arbitrage` enforces, and today's check would not see it.
3. The one hook the concept names (`CampaignState.AfterDuel`) does not see quit-mid-duel losses, the alley's settled
   losses or Road duels, and is not told that a duel was conceded. So the concept's own rules (section 3.11) can't be
   built on it.

With those three settled, and the should-fixes below written into the spec, it is ready.

## Ranked findings

### 1. Blocker: the repeat unit is undefined under the owner's rule

**Evidence.** Concept section 4: the repeat reward is "always `dp:small` or nothing", at most 3 a duel, never above
"a fixed share of what that win paid (guess: half)". The economy (2.1, 2.2) sets a first-time small to 100 DP and a
repeat to 25 DP, and derives slots from a sixth. The owner picked the concept's half. If a repeat is a `dp:small` of
100, a first win paying 600 or more gets 3 x 100 = 300 extra; a 150 DP rematch gets 75 (half of 150) or 0 if slots are
whole 100s. If a repeat is 25, every win paying 150 or more gets 75.

**Arithmetic (unit 100).** A champion lap has about 104 first wins at 188 to 797 DP (CHAMPIONS-CIRCUIT 3.1). Half of
that is 94 to 398, so 0 to 3 slots of 100, about 2 on average: about +20,000 DP a lap on top of 68,000-73,000 (+30%).

**Change.** Write the rule exactly, with a unit of 25 (the economy's), so the owner's half sets the cap and nothing
else:

```
w      = the win's DP under circuit, tag, guest, cup, final or ladder (loaner half and first-win bonus in, prize out)
cap    = floor(w / 2 / 25) * 25                       // the owner's half, in 25s
repeat = min(75, cap, 25 x eligible repeats earned this duel)
```

Every win paying 150 or more then pays at most 75 extra; a loaner rematch (75) pays 25; Locals, alley, No Limits, the
Road, draws, losses and concessions pay 0 (w = 0). This is the tightest rule that keeps the owner's choice.

### 2. Blocker: the New Game+ early farm goes over the 300 DP a duel cap

**Evidence.** New Game+ can be chosen at any time from the Menu (`CampaignScreen.cs:650-655`, no gate) and clears
`MatchWins` (`Profile.cs:1148`). So every Beginner match is a first win again: `ChampionWinDp(0)` = 150 + round(150 x
0.25) = 188 (`Profile.cs:2065`), and its level-ups pay DP, because `payDp: !wonBefore` (`Profile.cs:2661`). The
Beginner Circuit has 3 matches (`campaign/circuits.txt`). `--arbitrage --only Champions` loop C1 runs this farm only at
the top level, with no level-up DP (`Arbitrage.Champions.cs:33-46`, `Exp = Top`).

**Arithmetic (a level-40 save).** A level costs 150 + 50 x 39 = 2,100 EXP and pays 100 + 25 x 41 = 1,125 DP
(`Leveling.cs:25`, `:51`): 0.54 DP an EXP. A lap is 3 first wins at 100 EXP each (`Leveling.cs:43-44`, circuit 0,
first win) plus the clear's 150: 450 EXP, about 241 DP. Lap: 3 x 188 + 241 = 805 DP, **268 a duel today** (under 300).
With the owner's repeat rule: +75 a duel, **343 a duel**. At 12 duels an hour that is about 4,100 DP an hour, against
about 3,200 today.

**Change.** Add a ceiling on any win paid at a repeatable rate (a rematch, `reward.Repeat`; a champion-rate first win,
`reward.Champion`; a Library, Ladder or guest repeat): `repeat <= 300 - (w + this duel's level-up DP)`, rounded down to
25. Here: 300 - 268 = 32, so one slot of 25 (293 a duel). Plain first wins of the first lap are once per save and keep
the full 75. Extend the `--arbitrage` career loops (economy section 5) with this farm at level 20, 40 and 60, not only
at the top level.

### 3. Blocker: the after-duel hook misses duels and is not told about concessions

**Evidence.**
- A duel quit mid-way is settled at the next load by `LiveDuels.Settle` (`LiveDuels.cs:8-12`), called from
  `CampaignState.LiveDuel.cs:49`. It runs `CardUnlocks.AfterDuel` itself; it never calls `CampaignState.AfterDuel`.
  The alley's own settle (`CampaignState.Alley.cs:233-253`) is the same. Career `duels` and `losses` would miss them.
- The Road's result (`DuelController.Road.cs:133-146`, `RecordRoad`) never calls `AfterDuel`. The concept counts Road
  duels (3.11).
- A concession reaches `Circuits.Record` as a plain loss (`winner` 1): `ConcedeDuel` (`DuelController.cs:6150-6157`)
  ends the duel, and the result paths (`DuelController.cs:6203-6280`) pass no reason. `AfterDuel(reward, band, tally,
  loaner, tag)` (`CampaignState.cs:336`) has no way to know. The concept's rule "a concession counts no plays" can't
  be applied.

**Change.** Make the Career's entry point an engine call, `Accomplishments.AfterDuel(profile, stats, context)`, beside
`CardUnlocks.AfterDuel`, and call it from `CampaignState.AfterDuel`, from `LiveDuels.Settle`, from the alley's settle
and from the Road's finish. `context` carries the end reason (`DuelRunner.Result.Reason`, so `ReasonConceded` and the
turn cap are known), `w` as defined in finding 1, `reward.Repeat`, `reward.Champion`, the level-up DP of the duel,
the mode, loaner and tag. A settled or conceded duel passes null stats. Keep the call **outside** `Circuits.Record`:
`--arbitrage` C2 asserts that a champion lap moves DP only through `circuit`, `tag` and their prizes
(`Arbitrage.Champions.cs:72-77`, `other == 0`), and would fail if accomplishment DP were paid inside `Record`.

### 4. Should fix: save lines break on names with spaces

**Evidence.** The concept's lines put free text before numbers: `careerdeck <name> <hash> <duels> <wins>` and
`careerbest <key> <value> <opponent> <deck> <mode> <date> <cycle>` (concept 7.4). Deck names have spaces ("Warrior's
Charge"). `Profile.Load` splits on spaces (`Profile.cs:1425-1426`).

**Change.** Free text goes last: `careerdeck <hash> <duels> <wins> <name>`, `careerbest <key> <value> <date> <cycle>
<mode> <opponent-id> <deck name>`. Opponents by character id, never display name. The new keys (`career`,
`careerbest`, `careercard`, `careerdeck`, `acc`, `careersince`, `careerbf`) clash with no existing key (checked against
every `case` in `Profile.Load`), and unknown keys are already ignored by older builds (`Profile.cs:1566-1569`). The
title goes in its own key (`title <id>`), **not** `plate`: `plate` is the binder engraving plates (`Profile.cs:1521`).
`Profile.New` writes `careerbf 1` and `careersince`, so a new save never looks like an old one.

### 5. Should fix: one fact, two numbers on the same results screen

**Evidence.** `DuelTally.LowestLp` counts LP costs (`DuelTally.cs:159-162`); the concept's `lowlp` is damage only. The
results screen's COMEBACK ribbon and LOWEST LP chip read the tally (`CampaignScenes.cs:940-962`), and the concept puts a
"BEST" tag on the matching chip (6.3). `DuelTally.MostDamageInATurn` and `MostSummonsInATurn` count every turn,
the opponent's too (`DuelTally.cs:105-108`, `:122`, `:151`); the concept says "within one of your turns" while naming
the tally as the source. `TrapsActivated` counts every trap activation; the Career's `traps` counts one per card (the
concept says so on purpose, 3.1 note).

**Change.** For facts the tally already has (biggest hit, most damage in a turn, most summons in a turn, turns, who
went first, finisher, damage taken), the Career reads the tally's number and its definition; fix the concept's text to
"in any one turn". Put a BEST tag only on a chip that shows the same number. Show `lowlp` (damage only) as its own
badge, not on the LOWEST LP chip. Keep `traps` as defined; the Career never shows `TrapsActivated`.

### 6. Should fix: several stats are marked exact and are not

What the core sends decides it (`vendor/ygopro-core`, read only):
- `Msg.Damage` carries only the player and the amount (`operations.cpp:603-605`; parsed at `DuelEvents.cs:102-103`). No
  source card, no reason. So `dealt`, `bighit` [owner] and `turndmg` count every point the opponent lost to damage,
  their own self-damage included; battle vs effect is inferred from the attack window, as `DuelTally` does. **Near
  exact**, not exact.
- An effect that sets LP (`Duel.SetLP`) sends only `Msg.LpUpdate` (`libduel.cpp:40-52`), no damage. So `taken` misses
  "halve your LP" effects, and `lowlp` must be taken from the real LP (tracked from `LpUpdate`, as the tally does), not
  from damage alone. Near exact.
- A face-down Special Summon sends code 0 (`operations.cpp:3143-3148`, `:3625-3630`). `monsters` and `effectmon` must take
  the code from the `Move` just before it. Still exact for your own cards if done that way.
- `Msg.Chaining` gives the card, where it is now and where it was when the chain link was made (`processor.cpp:3727-
  3735`), but not whether this is the card's activation or a later effect. A Spell activated from the hand is already
  in the Spell/Trap Zone by then. `spells` and `traps` [owner] need the card's last known place and face (from `Move`,
  `Set`, `PosChange`). Near exact, as the concept says.

### 7. Should fix: back-fill inputs are approximate

**Evidence.** A Tag Cup win adds a win against both opponents (`Profile.cs:2509-2510`); a guest tag win too
(`Guests.cs:268-269`). A Tag Cup loss adds no loss (`Profile.cs:2527-2530`). Alley wins are in `Wins` directly
(`BackAlley.cs:1617`, `Brackets.cs:789`). So the sum of `Wins` over-counts by one per tag win, and the sum of `Losses`
under-counts tag losses. Many Hands under the economy's 10-card rule needs each deck's contents, which `libdeck` lines
don't hold and the deck may have changed since.

**Change.** Back-fill Victor from the sum of `Wins` and say in the Scorebook that it is "from Gus's memory" (the owner
decided to pay once; the error is a few tag wins). Well Met from the distinct keys of `Wins` is exact (alley regulars
share one id, `BackAlley.cs:746`, so they can't inflate it). Many Hands starts at 0. The payout is once: `careerbf 1`.

### 8. Should fix: which accomplishments pay a repeat

Under the owner's rule a farm win almost always fills its 3 slots (economy 2.2, measured: 2.26 eligible a win, 97% of
wins at least one). Exclusions don't lower the farm much; they keep the repeat about play, not luck or throwing.

**Change.** First time only (no repeat): Old School, Big Finish, Fireworks (one fires on every win), Full Hand, Long
Haul (as both documents say), and also Heavy Hitter (it fired on 15 of 15 measured wins of a champion deck over the
weakest opponent, economy 2.4: a flat bonus), Last Light, Turnabout and Steep Price (each pays a player to lose LP on
purpose in a rematch). Repeat stays on the other 17.

### 9. Should fix: two counters move faster than the economy thinks

- **On a Roll.** The economy's rule "a rematch neither extends nor breaks the streak" relies on `reward.Repeat`. New
  Game+ clears `MatchWins` (`Profile.cs:1148`), so after it the Beginner Circuit's wins are not rematches. Three wins,
  New Game+, three more: 40 in a row in a few hours. The tiers pay once (2,000 DP, a token, a title, a poster in all).
  Change: also exclude champion-rate wins (`reward.Champion`) from the streak, or accept it. I'd exclude.
- **Effect Engine** (`effectmon >= 8`) fires on 32 of 68 measured wins (economy 2.4). With a repeat it is close to a
  flat bonus. It is the owner's stat, so keep it; just know it.

### 10. Should fix: the Road and the data grammar

- The Road: add the hook (finding 3) with w = 0: first-times and career counts, no repeat. Or leave the Road out of the
  first cut and say so on the page. I'd add it: it is one call.
- `draws` (drawn duels) and `draws.cards` (cards drawn): the data grammar uses dotted prefixes (`day.`, `week.`,
  `career.`), so `draws.cards` reads as a prefix. Rename to `drawn` (cards) and keep `draws` (results).
- Rewards in data are numbers (`dp:100`, `tokens:1`), as the economy says (2.8); the concept's
  `dp:small|medium|large` and bare `tokens` (7.3) go.

### 11. Note: the farm outpaces normal post-game play per hour

Under the owner's rule the rematch farm (225 a win, 12 an hour) pays about **2,700 DP an hour**. A champion lap pays
about 68,000-73,000 over about 210 duels at 6 an hour: about **2,000 DP an hour**. Today the farm (1,800) is below it;
under the half it is above it. Nothing is DP-positive and no loop breaks the 300 cap once finding 2's ceiling is in.
The owner should still hear it: in the post-game, beating the weakest opponent fast becomes the best DP an hour.

### 12. Note: things that check out

- **Bounties and `DuelTally`**: untouched by the design; the new observer sits beside the tally on
  `DuelRunner.MessageReceived` (`DuelController.cs:2195`). Bounty count is 18 (`campaign/bounties.txt`).
- **Replays and free play**: the tally is nulled for replays (`DuelController.cs:2475`) and every result path checks
  `_watching == null` (`DuelController.cs:6203-6266`, `DuelController.Guests.cs:249`, `.Ladder.cs:147`, `.Alley.cs:424`,
  `.Road.cs:133`, `.Brackets.cs:492`). Free play has no result path.
- **CPU-vs-CPU**: a watched bracket final makes a tally (`DuelController.cs:1817`) but never calls `AfterDuel`
  (`DuelController.Brackets.cs:497-525`). The concept's warning is moot; keep a test for it.
- **Determinism**: the observer only reads messages. `TurnPlanner`'s scratch duels use their own runners
  (`TurnPlanner.cs:426`), so they never reach it.
- **Tag "who made the play"**: every prompt goes to the active member (`TagSeat.Respond`), and `TagSeat` follows
  `Msg.TagSwap` (`TagSeat.cs`). Crediting plays to whoever is active credits the one who chose them. Exact.
- **Repeat-win rule** (`RepeatWinDp` 150, `Profile.cs:1924`) and **Champion's Circuit prizes once per save**
  (`PrizeDue`, `Profile.cs:2059`): unchanged. First-time accomplishments once per save match them.
- **Loaners**: the loaner flag reaches `AfterDuel` on every path; the Ladder takes no loaners
  (`DuelController.Ladder.cs:67`).
- **Content**: posters frame a card through the existing poster (`Posters.cs:9-14`), which the "Card references" rule
  allows. New posters and titles add no art files. Titles and Album pages are original text.
- **The wallet line** is a fitted text block (`CampaignScreen.cs:210-250`), not a button yet: it needs a hit area and a
  tooltip. Small UI work.

## 1. Is each stat derivable? (task 1)

Grades: **E** exact, **N** near exact (a known rare miss), **A** approximate, **X** not derivable. Message ids from
`Constants.cs:134-183`; parsing in `DuelEvents.cs:53-115`; tally in `DuelTally.cs`.

### The owner-named stats

| Stat | Source | Grade | Note |
|---|---|---|---|
| Kinds of cards played (monsters / spells / traps, and their kinds) | `Msg.Summoning` 60, `SpSummoning` 62, `FlipSummoning` 64 (`Constants.cs:159-161`), `Msg.Set` 54 (`:158`), `Msg.Chaining` 70 (`:162`) + card data type bits | N | spells/traps "as a card" need the last known place (finding 6). If "kinds" means different cards, the per-card table gives "distinct cards played" for free (owner decision 5) |
| Traps played, Spells played | `Msg.Chaining` + last `Move`/`Set`/`PosChange` | N | not `DuelTally.TrapsActivated` (`DuelTally.cs:127`), which counts every activation |
| Biggest damage ever dealt | `Msg.Damage` 91 (`Constants.cs:169`; `operations.cpp:603-605`), best kept with context; `DuelTally.BiggestHit` (`DuelTally.cs:150`) | N | the message has no source: the opponent's self-damage counts |
| Effect Monsters played in one game | summon/set messages + `CardType.Effect`; face-down Special Summons need the `Move` code (`operations.cpp:3143-3148`) | E | a negated summon still counts as played (the message comes first) |

### A sample of 24 others

| Stat | Source | Grade |
|---|---|---|
| `summons`, `specialsum` | `Summoning`, `SpSummoning` (one message a card: `operations.cpp:3625`) | E |
| `fusion` `synchro` `xyz` `link` from the Extra Deck | `SpSummoning` + the `Move` before it (from Extra) + type bits | E |
| `tribute` | `Move` reason bits (`DuelEvents.cs:49`, `:63`) + `Summoning` | N |
| `ritual` | `Move` ritual-material reason + `SpSummoning` of a Ritual Monster | N |
| `pendulum` | no summon-type in the message | A |
| `turnsummons` | `DuelTally.MostSummonsInATurn` (`DuelTally.cs:122`): any turn | E (as the tally defines it) |
| `turndmg` | `DuelTally.MostDamageInATurn` (`DuelTally.cs:151`): any turn | N |
| `battledmg` / `burndmg` | `Damage` inside or outside the attack window (`DuelTally.cs:133-139`) | N |
| `taken` | `Damage` to you; `SetLP` losses missed (`libduel.cpp:40-52`) | N |
| `paid` | `Msg.PayLpCost` 100 (`Constants.cs:172`) | E |
| `gained` | `Msg.Recover` 92 | E |
| `lowlp`, `gap`, `endlp` | `Msg.LpUpdate` 94 (`DuelTally.cs:82-89`) + damage/cost tracking | N (`endlp` E) |
| `turns`, `first`, `second` | `NewTurn` (`DuelTally.cs:105-107`) | E |
| `links`, `chainlen` | `Chaining` link number (`DuelEvents.cs:82`) | E |
| `negates` | `ChainNegated`/`ChainDisabled` 75/76 + the resolving link (`ChainSolving` 72) | N |
| `draws.cards` (rename `drawn`) | `Msg.Draw` 90 | E |
| `extradraws` | `Draw` outside the Draw Phase (`NewPhase` 41) | E |
| `direct`, `attacks` | `Msg.Attack` 110, target location 0 (`DuelEvents.cs:93-97`) | E (declared, not landed) |
| `battlekills` | `Move` from their Monster Zone with the battle + destroy reasons | N |
| `destroyed` (any cause) | `Move` destroy reason; no "who" in the message | A |
| finisher kind / card | `DuelTally.Finisher`, `FinisherCode` (`DuelTally.cs:152-156`) | N |
| `wins` `losses` `draws` `conceded` | `Msg.Win` 5 (`DuelRunner` synthesises it for a concession, `DuelRunner.cs:125`, `:135`) + `Result.Reason` | E, once the reason is passed (finding 3) |
| `minutes` | the app's clock | A |
| per-opponent W/L, `beaten` | `Profile.Wins` / `Losses` (`Profile.cs:901-905`) | E going forward; back-fill A (finding 7) |

### The special cases

| Case | What happens in the code | Career effect |
|---|---|---|
| Tag duel | `TagSeat.Active` flips on `Msg.TagSwap` 161; prompts go to the active member | your plays: E. Damage, LP and turns are the team's (shared LP) |
| Chains | link numbers and the resolving link are in the messages | E |
| Damage: battle vs effect | attack window only | N |
| Self-damage, LP costs | costs have their own message (E); the opponent's self-damage looks like yours (N) | |
| Replays | tally nulled, `_watching` set, no result path | nothing counted |
| CPU-vs-CPU | no result path calls `AfterDuel` | nothing counted |
| Free play | no profile result path | nothing counted |
| Quit halfway | `LiveDuels.Settle` at load, as a loss; the tally lived in memory | only the loss, **if** the hook is added there (finding 3) |
| A resumed live duel | **there is no resume.** A save with a live duel settles it as a loss (`LiveDuels.cs:8-12`) | as quit halfway |
| New Game+ | `MatchWins` and `LossStreaks` cleared, `Cycle++` (`Profile.cs:1146-1151`); `Wins`, `Losses` kept | Career keeps all; post-NG+ wins are not rematches (finding 9) |

## 2. Owner rules and existing features (task 2)

| Rule or feature | Verdict |
|---|---|
| CPUs at full strength | not touched: the design only reads the duel |
| DP through `Spend`/`Earn` with a kind | yes: `accomplish.duel`, `.repeat`, `.career`, `.backfill` (economy 3); add them to `LedgerCheck` |
| Nothing DP-positive (`--arbitrage`) | no buy/sell loop is added. The 300-a-duel cap breaks on the New Game+ early farm unless finding 2's ceiling is added |
| Old saves load | yes with finding 4's line order; new keys are ignored by older builds |
| Card pictures, original characters, all-ages | nothing new needs art; Gus is an existing character |
| Card references rule | posters and the favourite card use the existing views: allowed |
| Bounties and `DuelTally` | kept as they are (finding 12); share their numbers (finding 5) |
| Results screen | one DP row, badges, BEST tags; fix the LOWEST LP mismatch (finding 5) |
| Locker and posters | +24 posters and +24 titles from tier 3/4 (economy 2.8); titles get their own save key (finding 4) |
| Repeat-win rule | unchanged; repeat pay rides on it |
| Loaners | handled; loaner rematch pays 25 repeat under the owner's rule |
| Champion's Circuit (prizes once per save) | consistent; keep payouts outside `Circuits.Record` (finding 3) |
| Determinism of duels and replays | unaffected (finding 12) |

## 3. The farming proof, redone under the owner's rule (task 3)

**Rule assumed:** finding 1 (unit 25, at most 3, at most half of w in 25s), finding 2 (ceiling of 300 on
repeatable-rate wins, level-up DP included), finding 8's exclusions. Duels an hour: 6 normal, 12 for a fast farm (the
economy's estimates, not measured). "Today" is without the feature.

**The economy's arithmetic checks out** for its own rule: 150/6 = 25 = 1 slot (175 a rematch); 75/6 < 25 (loaner 0);
350/6 = 58 = 2 slots; Trapsmith fast-loss 3,000 traps / 4 a loss = 750 losses x 3 min = 37.5 h for 2,000 DP = 53 DP an
hour; Many Hands' bought-deck loop net negative; the concede loop 110 x 60 = 6,600 an hour.

| # | Loop | Today, a duel | Owner's rule, a duel | DP an hour (6-12/h) | Closed by |
|---|---|---|---|---|---|
| 1 | Circuit, Tag Cup or guest rematch vs the weakest opponent | 150 | 225 max (about 200 with finding 8) | 1,350-2,700 (today 900-1,800) | the 75 cap; under 300 |
| 2 | Library cup, Every Era final, Ladder repeat win | 150 | 225 | about 1,350 at 6/h | as 1 |
| 3 | Loaner or lent-deck rematch | 75 | 100 (half of 75 = 37: one slot) | 600-1,200 | as 1 |
| 4 | Tag rematch with a strong partner | 150 | 175 (only Closing Act can repeat, and only with your hit) | 1,050-2,100 | tag rule |
| 5 | New Game+ early farm, below level 99 | about 268 | 343 without the ceiling; **293 with it** | about 3,500 with it (4,100 without) | finding 2 |
| 6 | Same at level 99 | 188 | 263 | about 3,150 | 75 cap |
| 7 | Champion-lap first wins (once per match per cycle) | 188-797 | +75 each | about 7,800 of repeat pay a lap (104 wins; the sixth paid about 5,600) | by design |
| 8 | Locals (entry 1,000) | −349 to −416 an entry (economy; not rechecked) | unchanged: placement pay is w = 0. Without that rule, +75 a title: still negative | negative | w = win kinds only |
| 9 | Back Alley stakes, Alley Brawl, Midnight Open, No Limits | stakes and placement | 0 repeat (w = 0) | — | w = win kinds only |
| 10 | Borrowed Road | Miles | 0 repeat; first-times once | — | w = 0 |
| 11 | Concede loop | about 115 late (finding 13) | +0 from this feature | 6,900 today | concession counts nothing; its own ticket |
| 12 | Quit the app mid-duel, reload | same as 11 (settled as a loss) | +0 | as 11 | settle passes null stats |
| 13 | Concede at the last moment after accomplishments "fired" | — | 0: accomplishments are judged only at the result, and a concession is a loss | — | win-only |
| 14 | Fast losses for career counters | 50 + level DP | +about 53 DP an hour on the best single line | — | tiers pay once |
| 15 | Draws | 100 | 0 new (all need a win) | — | win-only |
| 16 | Buy/sell or trade to move a counter | — | no line reads DP spent, packs, sales, cards or tokens owned | 0 | economy K8 static check |
| 17 | Deck rename or copy | — | Many Hands: 10-card rule. Per-deck table: a rename starts a new line, no pay. Whisperer is a secret (later) | 0 | 10-card rule |
| 18 | Replaying a saved replay | — | no tally, no result path | 0 | existing guard |
| 19 | New Game+ to re-earn first-times | — | once per save (`acc` lines survive NG+) | 0 | rule 3 |
| 20 | "Start over", then restore the dated backup | — | `StartOver` copies the save to `profile-<date>.txt` (`CampaignState.cs:638-650`). Restoring a pre-feature backup pays its back-fill once, but throws away the run that was paid. No DP crosses saves | 0 net | `careerbf 1` |
| 21 | Load the same old save twice | — | back-fill once | 0 | `careerbf 1` |
| 22 | On a Roll via New Game+ | — | 40 in a row in a few hours; 2,000 DP once | bounded | finding 9 |
| 23 | Tokens from tiers to the Card Trader to the sell desk | — | traded cards are added at paid 0 (`Leveling.cs:135`) | 0 | existing |

**DP-positive in the `--arbitrage` sense:** none. No loop buys and sells.
**Over the 300-a-duel cap:** loop 5, until finding 2's ceiling is in.
**Outpaces normal play:** loop 1 at a fast pace beats a champion lap per hour (finding 11). Loop 5 already did today.

**Budget, recomputed for the owner's rule** (economy 1.2 scaled: repeat-rate wins go from 1 slot to a mean of 2.16):
first lap about 19,500 (was 19,000); champion lap about 10,600 (was 8,500); long post-game to 1,000 duels about 31,000,
18% (was 16,000, 9%); deep tail about 67,000 (was 44,000). The fixed lifetime pool (51,850 DP, 27 tokens) is unchanged.
Estimates, not simulated.

## 4. Play-warping (task 4)

- **Picking on the weakest opponent:** Spotless, Quick Draw, Second Wind, Heavy Hitter and Open Road fire most there.
  The repeat makes the rematch farm +50% instead of +17%. This is the one reward that matters next to a win: 75 on a
  150 rematch.
- **Taking damage on purpose:** Last Light, Turnabout. Paying LP for nothing: Steep Price. First-time only (finding 8).
- **Stalling:** Long Haul (20 turns) pays a title only, once. Effect Engine, Trapper, Spellbook are thresholds: 25 at
  most for padding a duel. Small.
- **Deck warping:** Full Spectrum (three Extra Deck kinds), Plain and Proud (Normal Monsters). First-time and tiers only.
- **Size check:** first-times are 100-250 against first wins of 350-2,675; T4 is 1,500 after 1,000+ duels. None of them
  changes a sensible player's choice in one duel. Only the repeat does, and only on farms.

## 5. Where the two documents disagree (task 5)

The economy's summary lists eight changes and its section 7 ten rows. Rulings:

| # | Point | Concept | Economy | Ruling |
|---|---|---|---|---|
| 1 | Repeat share | half | a sixth | **half (owner, 2026-12-01)**, unit 25, cap 75, ceiling (findings 1-2) |
| 2 | Finisher repeats | `dp:small` | first time only | economy |
| 3 | What counts as "the win paid" | any duel DP | win kinds only | economy (Locals title, alley stakes) |
| 4 | On a Roll and rematches | every win | rematches don't move it | economy, plus champion-rate wins (finding 9) |
| 5 | Many Hands "new deck" | name or hash | 10+ cards differ | economy; no back-fill (finding 7) |
| 6 | Well Met T4 | every profile (113) | 80 | economy: 113 profiles exist, `circuits.txt` seats 74 |
| 7 | Ten career thresholds | guesses | retuned to measured rates | economy |
| 8 | Chain Gang | 5 | 4 | economy (longest of 125 measured chains: 3) |
| 9 | Ledger kinds | `.duel .career .day .week .secret` | `.duel .repeat .career .backfill .day .week`, no `.secret` | economy |
| 10 | Fast losses | accepted | accepted, about 54 DP an hour | agree |

Not listed by either:

| # | Point | Concept | Economy | Ruling |
|---|---|---|---|---|
| 11 | Repeat size | "dp:small" (= a first-time small?) | 25 | 25 (finding 1) |
| 12 | Reward grammar | `dp:small/medium/large`, bare `tokens` (7.3) | `dp:<n>`, `tokens:<n>` (2.8) | economy |
| 13 | Old-save payout | decision 4: pay once | decision 3: pay once, `accomplish.backfill` | same; owner decided |
| 14 | `turndmg`, `turnsummons` | "one of your turns" | measured from CPU duels | the tally's "any one turn" (finding 5) |
| 15 | `lowlp` | damage only | not used | keep, but not on the LOWEST LP chip (finding 5) |
| 16 | Exactness | `bighit`, `dealt`, `taken` exact | — | near exact (finding 6) |
| 17 | `draws` vs `draws.cards` | both keys | — | rename to `drawn` (finding 10) |
| 18 | Eligibility of Road | counted (3.11) | first-time only | both right, but the Road has no hook (finding 3) |
| 19 | Badges | "up to three ... then +n" and "a fourth badge" for BESTs (6.3) | — | three badges, BEST without a chip counts as one of them |
| 20 | Title ids | secret `title:trapper` | `title:trapsmith` etc. | rename the secret's title (`title:no-spells`) so no title shares an accomplishment's id |
| 21 | Concession and quit | 3.11 says the duel and loss count | K4 checks only concessions | both, through finding 3's hook |

Counts check out in both: 106 stats (13+14+12+25+5+5+14+15+3), 77 accomplishments, 97 tiers, 3,850 first-time DP,
48,000 career DP, 27 tokens.

## 6. The first cut (task 6)

One feature, testable with hand-built stats (as `DuelTally` is) plus seeded CPU duels.

**Ships:**
- **Engine:** `DuelStats` (observer beside the tally), `CareerStats` (saved), `Accomplishments.AfterDuel` with finding 3's
  context, the repeat rule of findings 1, 2 and 8, ledger kinds `accomplish.duel`, `.repeat`, `.career`, `.backfill`,
  the back-fill (Victor, Well Met), `campaign/accomplishments.txt` with its check.
- **Stats.** Owner-named: kinds of cards played (monsters, Effect, Normal, spells by kind, traps by kind, play style,
  distinct cards), traps played, spells played, biggest hit (with most damage in a turn and in a duel), Effect
  Monsters in one duel. Core: summons, Special Summons, Extra Deck summons by kind, tribute, ritual, most summons in a
  turn, Extra Deck kinds in a duel, damage dealt, battle and effect damage, damage taken, LP paid, lowest LP, biggest
  deficit, results (wins, losses, draws, concessions), first/second, turns, fastest, longest, chain links, longest
  chain, cards drawn, extra draws, direct attacks, attacks, battle kills, finisher kind, flawless, comeback, streak;
  per-opponent record, beaten, nemesis, most-played; per-deck record, own decks that won, loaner duels; the save
  read-outs (collection, economy, modes); the tag section. The 14 bests.
- **Accomplishments:** all 26 in a duel (Chain Gang at 4) and all 24 career lines (economy tiers).
- **Screens:** the Scorebook (Career and Accomplishments tabs), opened from the level/wallet line and a Menu item; the
  results row, badges, BEST tags; unlock cards; the `scorebook` and `accomplish` scenes; titles on the plate.
- **Hooks, dormant:** a null `IGameCalendar` (`Running == false`); the `day`/`week` scopes and `days:` parsed and
  checked but never offered; `hidden:` parsed and checked; the "Found N" row present but shown only when N > 0; story
  triggers `accomplish:<id>`.

**Waits:** the 10 daily and 5 weekly challenges and the weekly cap (calendar); the 12 secrets, their hints, Album
clipping pages and secret scenes (secrets feature); `pendulum`, `tokens` summoned, flip and normal summon splits,
`moneffects` beyond Full Hand's need, `gyeffects`, `sets`, `negates`, `destroyed`, `minutes`, per-opponent biggest hit,
`deckrun`, `endlp`, `lasthit` (only secrets read the last three).

**Tests that must fail without the feature:** a `--career-test` with hand-built `DuelStats` for every in-duel
accomplishment and every tier edge; seeded CPU duels with the counts checked against a scripted log; the economy's
K1-K11 loops in `--arbitrage`, plus loop 5 at levels 20, 40, 60; an old-save fixture loaded twice; a concession, a
quit-settled loss and a watched bracket final counting nothing but the result.

## 7. The existing concede loop (task 7)

**It is real today.** `ConcedeDuel` (`DuelController.cs:6150-6157`) is open from turn 1 to any human duel
(`DuelController.cs:147`). The result goes to `Circuits.Record` as a loss: `LossDp` 50 (`Profile.cs:1921`, `:2652`),
EXP 20 + 5 x circuit (`Leveling.cs:43-44`), and level-ups paid in DP while the match is not won this cycle
(`Profile.cs:2661`). Library cups, the Every Era final and guests do the same (`Library.cs:185`, `:312`;
`Guests.cs:283`). At the last circuit (index 21): 125 EXP x about 0.53 DP an EXP + 50 = **about 115 DP a concession**;
at about one a minute, about 6,900 DP an hour. Level DP stops at level 99, but the flat 50 is paid on every concession,
even in a match already won: 3,000 DP an hour forever. New Game+ re-opens every match. Quitting the app mid-duel does
the same through `LiveDuels.Settle`.

**The fix, for its own ticket.** Give `Circuits.Record`, `Circuits.RecordTag`, `Library.Record`, `Library.RecordFinal`
and `GuestList.Record` a `conceded` flag, set from `DuelRunner.Result.Reason == ReasonConceded` and by
`LiveDuels.Settle` for a duel left mid-way. A conceded or quit duel still counts as a loss (losses, the run of losses
for the Stuck? advice, duels played), but pays no DP and no EXP. The Ladder already pays no level DP on a loss, and
Locals keep their placement pay (the entry fee bounds it). A natural loss keeps its 50 and its EXP (the owner's ruling
of 2026-11-21 on loss-farming stands). Add an `--arbitrage` loop: 200 concessions and 200 quit-settled losses on an
unwon match of each kind at level 40, asserting DP and EXP unchanged.

## 8. Not checked

- Nothing was built or run: no harness, no `--arbitrage`, no app. Every number is from the code or by hand.
- The order of `Msg.TagSwap` and the turn's `Draw` (whose draw it is in a tag duel): inferred from `TagSeat`'s comment.
- Whether the core flips a set card face up before or after `Msg.Chaining`: not traced; the "last known face" rule
  covers both.
- The economy's measured rates and Locals' −349 to −416: not rerun.
- Duels an hour (6, and 12 for a farm) and a concession's minute: estimates from the economy, not timed.
- Human play: people chase and stall more than CPU pilots; the repeat cap bounds that to 75 a duel.

## Decisions only the owner can make

1. **Repeat unit:** 25 a repeat, at most 75 a duel (recommended: the rematch becomes 225) / a first-time small (100)
   a repeat, up to 300 a duel on big first wins (+about 20,000 a champion lap).
2. **The 300 ceiling on repeatable-rate wins** (finding 2): add it, level-up DP counted (recommended: the New Game+
   early farm stays at 293) / raise the cap the harness enforces.
3. **The farm outpacing a champion lap** (2,700 vs about 2,000 DP an hour): accept it (recommended: it is your rule and
   nothing is DP-positive) / rematch wins fill one slot only (175).
4. **Repeat exclusions** (finding 8): finishers, Full Hand, Long Haul, Heavy Hitter, Last Light, Turnabout, Steep Price
   first time only (recommended) / only the economy's four.
5. **"Kinds of cards played":** by type and kind, plus distinct cards (recommended) / by type only.
6. **The Road in the first cut:** counted, first-times only (recommended) / left out, said on the page.
7. **The concede ticket:** quit-mid-duel treated as a concession, 0 DP and 0 EXP (recommended) / only real concessions.
