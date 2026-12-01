# Career and Accomplishments: concept (Game Designer, 2026-11-30)

**Summary.** The **Career** is the save's permanent record: what you play, how hard you hit, who you beat, with what.
**Accomplishments** are everything you can earn from it, in four scopes: **in a duel**, **in a day**, **in a week**,
**over a career**. Some are **secrets**: unlisted until found. This build ships the Career and the duel and career
scopes. Day and week are defined here as data and interfaces, and switch on when the in-game calendar ships. Secrets
are declared in the same file and get their hints later.

Design only. No DP numbers: reward types are small / medium / large, and the Economy Designer sets them next.
Thresholds marked (guess) are content guesses to check against real duels. INFERRED marks what I did not read
directly. The code wins.

Read for this: `CLAUDE.md`; `src/Ygo.Engine/Campaign/Profile.cs`, `DuelTally.cs`, `CardUnlocks.cs` (bounties),
`AlbumStamps.cs`, `Posters.cs`, `Cosmetics.cs`; `src/Ygo.Engine/Presentation/DuelEvents.cs`, `TagSeat.cs`,
`Constants.cs` (`Msg`), `DuelRunner.cs` (end reasons); `unity/Assets/Scripts/CampaignState.cs` (`AfterDuel`),
`CampaignScenes.cs` (`FactsOf`, the count-up), `DuelController.cs` (where the tally is made and fed),
`CampaignScreen.cs` (the bar, the Locker); `campaign/bounties.txt`, `story.txt`, `spreads.txt`;
`docs/dev/REWARDS-SPEC-2026-11-30.md`, `THE-CLIMB-SPEC-2026-11-20.md` section 3 (rematch pay), `TODO.md` (loss-farming).

## 1. What exists already (the code wins)

- **`DuelTally`** already listens to the core's messages beside the board, for Gus's bounties. It records: who went
  first, turns, winner, lowest LP, damage taken, biggest hit, most damage in one of your turns, most summons in one
  turn, trap activations, and the finisher (card and kind). It is made for every duel except show duels, nulled for
  replays, and handed to `CampaignState.AfterDuel` by every campaign mode (circuit, Tag Cup, guest, Library cup and
  final rounds, Locals, alley, ladder). The results screen's four fact chips read it (`CampaignScenes.FactsOf`).
- **`CampaignState.AfterDuel(reward, band, tally, loaner, tag)`** is the one after-duel hook that already sees the
  reward, the tally, the loaner flag and the tag flag. The Career hangs off it.
- **The save already counts** (all back-fill sources, section 3.10): wins per character (`Wins`), losses per character
  (`Losses`), match wins (`MatchWins`), loss streaks, campaign duels played (`DuelsPlayed`), packs opened, the
  collection, EXP and level, Card Tokens and tokens spent, the DP ledger by source and sink (`DpEarned`, `DpSpent`),
  sets completed (`SetsDone`), bounties claimed (`Unlocks` "bounty:"), Locals entries, titles and best placement,
  brackets entered, Library wins, alley duels, ante wins and losses, ladder state, Road state, Album stamps (dated),
  New Game+ cycles (`Cycle`), and the save's start date (`Started`).
- **Gus's bounty board** (`campaign/bounties.txt`): 18 goals, three per band, once per save, a one-on-one circuit win
  in that band, paid in a card from your Recipe. It stays exactly as it is (section 4.6).
- **Album stamps** are already "milestones with a date, recorded once, never re-tested": the model for career tiers.
- **Posters** already have a `HiddenUntil` Seen key so the Locker doesn't spoil them: the model for secrets.
- **Story scenes** fire on triggers once per save (`story.txt`): secrets and first tiers can raise a new trigger.
- **Rematch pay** (THE-CLIMB 3): a win in a match already won pays `RepeatWinDp` (150), not the first-win rate.
- **Loss-farming** (TODO.md): conceding in a match not yet won still pays level-up DP. Left open by the owner. This
  design must not make it worse.
- **Not counted anywhere today:** spells, monsters by kind, Effect Monsters, chains, draws, direct attacks, per-deck
  record, any best-ever. These start at zero.

## 2. The player's experience

**First contact.** The Career runs silently from the first duel. The player learns it exists on the results screen of
their first campaign win that earns an in-duel accomplishment (almost every early win earns Spotless, Heavy Hitter or
Swarm). A small ribbon in the results tray reads "Accomplished: Heavy Hitter". The next campaign screen plays a short
Gus scene, `scorebook` (new trigger `accomplish`: the first accomplishment of the save): Gus has been jotting your
duels in a battered scorebook "since you walked in", and hands you a look. If no win has earned one by the third
counted duel, the scene plays then anyway (trigger `scorebook`, once).

**After every duel.** Nothing new is added to a duel with no accomplishment. With one:
- one extra DP row in the count-up, "Accomplishments +n", only if any paid DP;
- up to three small badges in the fact-chip strip's tray, then "+2 more";
- a first-ever accomplishment, a career tier crossed or a secret found gets an unlock card after the results, in the
  existing card queue (new `UnlockKind.Accomplishment`), with its action "Scorebook".
A new personal best (biggest hit, fastest win...) puts a small "BEST" tag on the matching fact chip. No extra screen.

**Where the pages live (adding, never replacing).** One new screen, **Gus's Scorebook**, with two tabs: **Career**
(all the numbers) and **Accomplishments** (the list). It opens from:
1. the wallet line on the campaign bar ("Level 43 · NG+1", already the player's identity; it becomes clickable, with a
   tooltip "Your scorebook");
2. a "Scorebook" item in the Menu;
3. an unlock card's "Scorebook" action, opening on that accomplishment.
The campaign bar is full (8 buttons), so no ninth button by default (owner decision 3). The Bounties board stays its own
screen; the Accomplishments tab links to it (section 4.6). Titles, a new cosmetic, get a third Locker tab beside
Posters and Mats (owner decision 6).

**Where it doesn't count.** Free play (no profile), replays, show duels and combo clips, lessons, CPU-vs-CPU duels
(watched bracket tables, coin-settled tables, the harness). The Scorebook says so in one footer line.

## 3. The stat catalogue

**Legend.** Scope: **P** per duel (kept only for the duel), **C** career total, **B** best ever (kept with its
context: value, opponent, your deck, mode, real date). Exactness from the engine's messages: **E** exact, **N** near
exact (a known rare miss), **A** approximate, **X** not derivable. **[owner]** marks a stat the owner named. Back-fill:
**BF** filled from the existing save on first load, **0** starts at zero ("counted since <date>").

Keys are the names the data file uses (section 7). A per-duel key is the duel's value; `career.` / `day.` / `week.`
prefixes read the totals.

### 3.1 Cards played by kind

| Key | Stat | Exact definition | Source | Scope | Ex | BF |
|---|---|---|---|---|---|---|
| `played` | Cards played [owner] | monsters played + spells activated + traps activated | derived | P C B | N | 0 |
| `monsters` | Monsters played | a monster of yours arrives in your Monster Zone by a summon or a face-down set, from hand, Deck, Extra Deck, Graveyard or banished. Not a move between zones, not taking control, not an Xyz material | `Msg.Summoning`/`SpSummoning`/`FlipSummoning` (a flip of a card already set doesn't count again), `Msg.Set` for monsters, `Move` into `MZone` | P C B | E | 0 |
| `effectmon` | Effect Monsters played [owner] | `monsters` whose card has the Effect type bit | as above + card data | P C **B** (most in one duel) | E | 0 |
| `normalmon` | Normal Monsters played | `monsters` with the Normal type bit | as above | P C | E | 0 |
| `spells` | Spells played [owner] | a Spell card of yours activated **as a card**: its `Chaining` comes while the card was in your hand or face-down in your Spell/Trap Zone just before. A face-up card's later effects are not new plays | `Msg.Chaining` + the card's last known place (`Move`, `Set`) | P C B | N | 0 |
| `traps` | Traps played [owner] | as `spells`, for Trap cards | as above | P C B | N | 0 |
| `spellkind.<k>` | Spells by kind | `spells` split by type bit: normal, quick, continuous, equip, field, ritual | card data | C | E | 0 |
| `trapkind.<k>` | Traps by kind | normal, continuous, counter | card data | C | E | 0 |
| `moneffects` | Monster effects used | `Chaining` of a monster card of yours | `Msg.Chaining` | P C | E | 0 |
| `gyeffects` | Graveyard effects used | `Chaining` of your card while it is in your Graveyard | `Msg.Chaining` location | P C | E | 0 |
| `sets` | Cards set | your face-down sets (monster or Spell/Trap) | `Msg.Set` | P C | E | 0 |
| `cardplays[code]` | Plays per card | `monsters` + `spells` + `traps`, per card code | derived | C | N | 0 |
| `style` | Play style | shares of `played`: monsters, spells, traps ("you play 31% traps") | derived | C | N | 0 |

Note: `DuelTally.TrapsActivated` counts every trap activation, a continuous trap's later effects included. The bounties
keep that rule unchanged. `traps` is stricter on purpose (one play per card), so the two numbers can differ. The
Career only ever shows `traps`.

### 3.2 Summons by kind

| Key | Stat | Exact definition | Source | Scope | Ex | BF |
|---|---|---|---|---|---|---|
| `summons` | Summons | your Normal, Tribute, Special and Flip Summons (sets are not summons) | summon messages | P C | E | 0 |
| `normalsum` | Normal Summons | `Msg.Summoning` by you (Tribute ones included) | message | C | E | 0 |
| `tribute` | Tribute Summons | a Normal Summon or Set right after your monsters left the field with the summon-and-release reason | `Move` reason flags + `Summoning` | C | N | 0 |
| `specialsum` | Special Summons | `Msg.SpSummoning` by you | message | C | E | 0 |
| `flipsum` | Flip Summons | `Msg.FlipSummoning` by you | message | C | E | 0 |
| `fusion` `synchro` `xyz` `link` | Extra Deck summons by kind | a Special Summon of a card of that type **from your Extra Deck** (a revived one doesn't count) | `SpSummoning` from location + card data | P C | E | 0 |
| `ritual` | Ritual Summons | a Ritual Monster Special Summoned while cards left with the ritual-material reason in the same chain | `Move` reason + `SpSummoning` | C | N | 0 |
| `pendulum` | Pendulum Summons | several Pendulum-type cards Special Summoned from hand or face-up Extra Deck in one burst with no chain link resolving | messages | C | **A** | 0 |
| `tokens` | Tokens summoned | Special Summons of Token cards | card data | C | E | 0 |
| `turnsummons` | Most summons in one turn | your summons within one of your turns | `DuelTally.MostSummonsInATurn` | P B | E | 0 |
| `extrakinds` | Extra Deck kinds in one duel | how many of Fusion, Synchro, Xyz, Link you summoned from the Extra Deck in one duel | derived | P B | E | 0 |

### 3.3 Damage and LP

| Key | Stat | Exact definition | Source | Scope | Ex | BF |
|---|---|---|---|---|---|---|
| `dealt` | Damage dealt | all damage your opponent took | `Msg.Damage` | P C B | E | 0 |
| `battledmg` | Battle damage dealt | damage taken during an attack (between `Attack` and its end) | `Damage` + attack window (as `DuelTally`) | P C | N | 0 |
| `burndmg` | Effect damage dealt | the rest of `dealt` | as above | P C | N | 0 |
| `bighit` | Biggest hit [owner: "biggest amount of damage you've ever dealt"] | your biggest single `Damage` to the opponent | `DuelTally.BiggestHit` | P B | E | 0 |
| `turndmg` | Most damage in one turn | within one of your turns | `DuelTally.MostDamageInATurn` | P B | E | 0 |
| `taken` | Damage taken | damage you took; LP paid as a cost is not damage | `DuelTally.DamageTaken` | P C | E | 0 |
| `lowlp` | Lowest LP (damage) | your lowest LP counting **damage only** (costs excluded, unlike `DuelTally.LowestLp`) | `Damage`, `Recover` | P B (lowest you won from) | E | 0 |
| `paid` | LP paid as cost | `Msg.PayLpCost` by you | message | P C | E | 0 |
| `gained` | LP gained | `Msg.Recover` by you | message | C | E | 0 |
| `gap` | Biggest deficit overturned | the most your LP trailed theirs at any point, in a duel you won | `LpUpdate` | P B | E | 0 |
| `endlp` | LP left at the end | your LP when the duel ended | `LpUpdate` | P | E | 0 |
| `lasthit` | Final hit | the finishing damage amount and the opponent's LP just before it ("exact change" is the two being equal; the core floors LP at 0, so an overkill shows as a bigger amount) | `Damage` + `LpUpdate` | P | E | 0 |

### 3.4 Duel shape

| Key | Stat | Exact definition | Source | Scope | Ex | BF |
|---|---|---|---|---|---|---|
| `duels` | Duels counted | duels that reached a result and count (section 3.11) | `AfterDuel` | C | E | BF partly (`DuelsPlayed` + Library, alley, Locals, ladder counts) |
| `wins` `losses` `draws` | Results | from the `Win` message (2 = draw) | `Msg.Win` | C | E | BF (sum of `Wins`, `Losses`) |
| `conceded` | Concessions | duels you conceded (counted apart, section 3.11) | `DuelRunner.ReasonConceded` | C | E | 0 |
| `first` `second` | Went first / second, and wins each way | who took turn 1 | `DuelTally.FirstPlayer` | P C | E | 0 |
| `turns` | Turns | turns begun, both players' | `NewTurn` | P C | E | 0 |
| `fastest` | Fastest win | fewest turns in a win | `turns` | B | E | 0 |
| `longest` | Longest duel | most turns in any counted duel | `turns` | B | E | 0 |
| `links` | Chain links you added | your `Chaining` events | message | P C | E | 0 |
| `chainlen` | Longest chain | highest chain link number seen in the duel (either side) | `Chaining` link | P B | E | 0 |
| `negates` | Negations | a `ChainNegated`/`ChainDisabled` while the resolving link is your card | `Negate` + chain tracking | P C | N | 0 |
| `draws.cards` | Cards drawn | `Msg.Draw` for you | message | P C | E | 0 |
| `extradraws` | Extra draws | your draws outside your Draw Phase | `Draw` + `Phase` | P C B (most in one turn) | E | 0 |
| `direct` | Direct attacks | your attacks with no target | `Attack`, `To.Location == 0` | P C | E | 0 |
| `attacks` | Attacks declared | your `Attack` events | message | P C | E | 0 |
| `battlekills` | Monsters destroyed in battle | opponent monsters leaving the field with the battle reason | `Move` reason flags | P C | N | 0 |
| `destroyed` | Opponent cards destroyed | opponent cards leaving the field with the destroy reason, any cause | `Move` reason flags | P C | **A** (the message has no "who destroyed it", so their own destroys count too) | 0 |
| `finisher.<kind>` | Finishes by kind | normal / extra / battle / effect | `DuelTally.Finisher` | C | N | 0 |
| `finisher[code]` | Finishes per card | which card took their last LP | `DuelTally.FinisherCode` | C | N | 0 |
| `flawless` | Flawless wins | wins with `taken == 0` | derived | C | E | 0 |
| `comeback` | Comeback wins | wins with `lowlp <= 1000` (guess) | derived | C | E | 0 |
| `streak` | Win streak | current and best run of counted wins (a draw keeps it, a loss or concession ends it) | results in order | C B | E | 0 |
| `minutes` | Time in duels | wall-clock minutes from the first turn to the result, pauses over 2 minutes dropped | the app's clock, not the engine | C | **A** | 0 |

### 3.5 Records and bests (the "BEST" tags)

Each best keeps value, opponent, deck, mode and date: biggest hit [owner], most damage in one turn, most damage in one
duel, most summons in one turn, **most Effect Monsters in one duel [owner]**, most traps in one duel, most spells in one
duel, longest chain, most extra draws in one turn, fastest win, longest duel, lowest LP you won from, biggest deficit
overturned, best win streak. (14 bests, built from the keys above; not counted again in the totals.)

### 3.6 Opponents

| Key | Stat | Definition | Source | Ex | BF |
|---|---|---|---|---|---|
| `vs[id].wins` / `.losses` | Record per character | as `Profile.Wins` / `Losses` today | `AddWin`, `NoteResult` | E | BF |
| `beaten` | Different duelists beaten | characters with at least one win | `Wins` | E | BF |
| `nemesis` | Nemesis | the character with the most losses against you minus wins (ties: the most recent) | derived | E | BF |
| `regular` | Most-played opponent | most duels | derived | E | BF partly (wins + losses) |
| `vs[id].bighit` | Biggest hit per opponent | for the per-opponent card on the page | `bighit` | E | 0 |

### 3.7 Decks

| Key | Stat | Definition | Source | Ex | BF |
|---|---|---|---|---|---|
| `deck[name].duels` / `.wins` | Record per deck | keyed by the deck's name at the time; a rename starts a new line (shown with "formerly" when the contents hash matches) | `_pickDeck`, `Deck.Name` | E | 0 |
| `favdeck` | Most-used deck | most duels | derived | E | 0 |
| `owndeckswon` | Own decks that won | distinct decks of yours (no loaner, no rental) with a counted win | derived | E | BF partly (`LibraryDecks`) |
| `loaner` | Loaner duels and wins | duels with a loaner or lent deck | the `loaner` flag | E | 0 |
| `deckrun` | Same-deck win run | wins in a row with an unchanged deck (contents hash) | results + hash | E | 0 |

### 3.8 Collection and economy (read live from the save, no new counter)

Packs opened, cards owned and distinct, sets completed, slabs and Gem Mint slabs, Album stamps and finished spreads,
bounties claimed, Card Tokens earned and spent, DP earned by source and spent by sink (the ledger), biggest single
DP source. All **BF** (they are the save). One new counter: `tokensearned` (today only `Tokens` and `TokensSpent` are
kept, so earned = held + spent, exact for every save).

### 3.9 Modes (read live, all BF)

Circuits cleared and matches won, Tag Cup wins, guests beaten, Library cups cleared, Locals entries, titles and best
placement, alley duels and ante wins/losses, ladder highest rung, Road rank and runs, New Game+ cycles, level.

### 3.10 Tag duels

The core sends tag plays as the team's (player 0). `TagSeat` follows `Msg.TagSwap` to know which member is active.
Rule: **your plays** (3.1, 3.2, chain links, draws, sets) count while **you** are the active member, exactly. Damage,
LP, finishers and turns are the **team's**: they go to a "Tag duels" section (team damage, tag wins per partner) and
never to the bests in 3.5. Exact.

Total: **106 stats** in the catalogue (3.1: 13, 3.2: 14, 3.3: 12, 3.4: 25, 3.6: 5, 3.7: 5, 3.8: 14 read-outs, 3.9: 15
read-outs, 3.10: 3), plus the 14 bests built from them. Sections 3.1-3.4 are new duel counters (7 of them already in `DuelTally`); 3.6-3.9 mostly read the save.

### 3.11 What counts (edge rules)

| Case | Career stats | Accomplishments |
|---|---|---|
| Campaign one-on-one (circuit, guest, Library cup, Every Era, Locals, ladder, alley, Champion's Circuit) | all | yes |
| Tag duel | your own plays; team numbers in the Tag section | only ones marked `tag` |
| Loaner or lent deck | all, marked loaner per deck | yes; repeat DP follows the win's own (already halved) pay; `owndeckswon` excludes them |
| Borrowed Road (rentals) | all, mode Road | first-time only, never repeat DP (the Road pays Miles, not duel DP) |
| Draw | plays count; neither win nor loss | none (they all need a win) |
| Concession | **only** `duels`, `losses`, `conceded`; no plays, no bests | none |
| Duel quit halfway (app closed; `LiveDuel` settles it as a loss on load) | only the loss: the tally lived in memory | none |
| Turn cap, Yata-lock end | all (a natural end) | yes if won |
| Free play, replays, show duels, combo clips, lessons | nothing | none |
| CPU-vs-CPU (watched bracket tables, coin tables, harness) | nothing. Note: a watched bracket duel gets a tally today (`_showDuel == null`); the build must skip it explicitly | none |
| New Game+ | the Career keeps everything (it is all-time); `cycle` is recorded on bests | once-per-save stays done; tiers never reset |
| Old saves | BF stats filled on first load; the rest start at zero with "counted since <date>" | back-filled tiers recorded (owner decision 4) |

Replays as a back-fill source were considered and rejected: only the last 30 duels are kept, free play and campaign are
mixed, and re-simulating them costs a load. Not worth it.

## 4. The accomplishment catalogue

**Reward types.** `dp:small|medium|large`; `tokens` (Card Tokens, count set by the Economy Designer); `poster:<id>`;
`title:<id>` (a short line on your plate, new); `album:<id>` (a clipping page in the Album, new); `scene:<id>` (a story
scene). Every DP reward goes through `Profile.Earn` with a ledger kind: `accomplish.duel`, `accomplish.career`,
`accomplish.day`, `accomplish.week`, `accomplish.secret`. Nothing here buys or sells, so it adds no loop to
`--arbitrage`; it is a source, sized by the Economy Designer.

**In-duel pay model (section 5 explains why).** Each in-duel accomplishment pays its **first** reward once per save.
After that it pays its **repeat** reward (always `dp:small` or nothing), under three caps: at most **3** repeat rewards
in one duel; the repeat DP of a duel never exceeds a fixed share of what that win paid (guess: half); and a win that
pays no duel DP pays no repeat DP. All in-duel ones need a **win**, counted (3.11), one-on-one unless marked `tag`.

### 4.1 In a duel (26, all listed)

| # | Id | Name | Condition (keys from section 3) | First | Repeat |
|---|---|---|---|---|---|
| 1 | heavy-hitter | Heavy Hitter | `bighit >= 3000` | dp:small | dp:small |
| 2 | knockout | Knockout Blow | `bighit >= 8000` (owner's example) | dp:medium | dp:small |
| 3 | one-turn | One-Turn Wonder | `turndmg >= 8000` | dp:medium | dp:small |
| 4 | spotless | Spotless | `taken == 0` | dp:small | dp:small |
| 5 | last-light | Last Light | `lowlp <= 500` (damage only) | dp:medium | dp:small |
| 6 | turnabout | Turnabout | `gap >= 5000` | dp:medium | dp:small |
| 7 | swarm | Swarm | `turnsummons >= 5` | dp:small | dp:small |
| 8 | grand-parade | Grand Parade | `turnsummons >= 10` | dp:medium | dp:small |
| 9 | effect-engine | Effect Engine | `effectmon >= 8` (owner's stat) | dp:small | dp:small |
| 10 | trapper | Trapper | `traps >= 4` | dp:small | dp:small |
| 11 | spellbook | Open Spellbook | `spells >= 6` | dp:small | dp:small |
| 12 | full-hand | Full Hand | `spells >= 1`, `traps >= 1`, `moneffects >= 1`, `normalmon + effectmon >= 1` in one duel, each kind played | dp:small | none |
| 13 | chain-gang | Chain Gang | `chainlen >= 5` | dp:small | dp:small |
| 14 | quick-draw | Quick Draw | won by `turns <= 4` | dp:medium | dp:small |
| 15 | second-wind | Second Wind | `second`, won by `turns <= 6` | dp:medium | dp:small |
| 16 | late-surge | Late Surge | `second`, `turndmg >= 8000` | dp:medium | dp:small |
| 17 | old-school | Old School | `finisher.normal` | dp:small | dp:small |
| 18 | big-finish | Big Finish | `finisher.extra` | dp:small | dp:small |
| 19 | fireworks | Fireworks | `finisher.effect` | dp:small | dp:small |
| 20 | full-spectrum | Full Spectrum | `extrakinds >= 3` | dp:medium | dp:small |
| 21 | clean-sweep | Clean Sweep | `battlekills >= 3` in one of your turns | dp:small | dp:small |
| 22 | open-road | Open Road | `direct >= 4` | dp:small | dp:small |
| 23 | deep-pockets | Deep Pockets | `extradraws >= 4` in one of your turns | dp:small | dp:small |
| 24 | steep-price | Steep Price | `paid >= 4000` | dp:small | dp:small |
| 25 | long-haul | Long Haul | won with `turns >= 20` | title:marathoner | none |
| 26 | tag-closer | Closing Act (`tag`) | in a tag duel you won, the finishing hit came while **you** were active | dp:small | dp:small |

### 4.2 Over a career (24 lines, tiers paid once each)

Tier rewards follow one pattern unless noted: tier 1 `dp:small`, tier 2 `dp:medium`, tier 3 `tokens` + `title`, tier 4
`dp:large` + `poster`. The last tier's poster and title are the line's trophy. All counts are `career.` keys.

| # | Id | Name | Counts | Tiers (guess) |
|---|---|---|---|---|
| 1 | trapsmith | Trapsmith | `traps` (owner's example) | 100 / 500 / 2,000 / 5,000 |
| 2 | spellwright | Spellwright | `spells` | 100 / 500 / 2,000 / 6,000 |
| 3 | summoner | Summoner | `monsters` | 100 / 500 / 2,500 / 8,000 |
| 4 | effect-collector | Engine Room | `effectmon` (owner's stat) | 100 / 500 / 2,000 / 6,000 |
| 5 | plain-and-proud | Plain and Proud | `normalmon` | 25 / 100 / 400 / 1,000 |
| 6 | fuser | Melting Pot | `fusion` | 10 / 50 / 200 / 750 |
| 7 | tuner | In Tune | `synchro` | 10 / 50 / 200 / 750 |
| 8 | stacker | Stacked | `xyz` | 10 / 50 / 200 / 750 |
| 9 | linker | Linked Up | `link` | 10 / 50 / 200 / 750 |
| 10 | rite | By the Rite | `ritual` | 5 / 25 / 100 / 300 |
| 11 | offering | Heavy Offering | `tribute` | 10 / 50 / 200 / 600 |
| 12 | damage-dealer | Damage Dealer | `dealt` | 50,000 / 250,000 / 1,000,000 / 5,000,000 |
| 13 | slow-burn | Slow Burn | `burndmg` | 10,000 / 50,000 / 250,000 / 1,000,000 |
| 14 | straight-shot | Straight Shot | `direct` | 25 / 100 / 500 / 2,000 |
| 15 | wrecker | Wrecking Crew | `battlekills` | 50 / 250 / 1,000 / 4,000 |
| 16 | victor | Victor | `wins` | 10 / 50 / 250 / 1,000 / 2,500 (5 tiers, the fifth `title`) |
| 17 | well-met | Well Met | `beaten` | 10 / 25 / 50 / every duelist in `personalities/` |
| 18 | spotless-run | Not a Scratch | `flawless` | 1 / 10 / 50 / 200 |
| 19 | never-out | Never Out | `comeback` | 1 / 10 / 50 / 150 |
| 20 | from-behind | From Behind | wins with `second` | 10 / 50 / 200 / 750 |
| 21 | chain-maker | Chain Maker | `links` | 100 / 500 / 2,500 / 10,000 |
| 22 | bookworm | Bookworm | `draws.cards` | 500 / 2,500 / 10,000 / 30,000 |
| 23 | many-hands | Many Hands | `owndeckswon` | 3 / 10 / 25 / 50 |
| 24 | streaker | On a Roll | best `streak` | 5 / 10 / 20 / 40 |

No career line counts packs opened, DP spent or cards bought: those would reward spending, which the economy already
prices. Collection milestones stay the Album's stamps.

### 4.3 In a day (10 samples, for the calendar; off until it ships)

Each is offered on the in-game days listed (`days:`), at most one daily challenge per day (owner decision 8 sets
one or three), once that day, and needs no win unless it says so. Reward `dp:small` unless noted.

| # | Id | Name | Days | Condition (`day.` keys) |
|---|---|---|---|---|
| 1 | opening-bell | Opening Bell | mon | win your first counted duel of the day |
| 2 | trap-day | Trap Day | tue | `day.traps >= 6` |
| 3 | fresh-pick | Fresh Pick | wed | win with a deck you haven't won with this week |
| 4 | extra-shift | Extra Shift | thu | `day.fusion + day.synchro + day.xyz + day.link >= 5` |
| 5 | friday-lights | Friday Lights | fri | `day.wins >= 3` (dp:medium) |
| 6 | weekend-table | Weekend Table | sat | win a Locals, alley or ladder duel |
| 7 | old-score | Old Score | sun | beat a duelist who beat you last time you met |
| 8 | heavy-day | Heavy Day | any | `day.dealt >= 20000` |
| 9 | quiet-day | Quiet Day | any | a win with `taken == 0` |
| 10 | effect-day | Busy Board | any | `day.effectmon >= 10` |

### 4.4 In a week (5 samples)

Once that in-game week. Reward `dp:medium` unless noted.

| # | Id | Name | Condition (`week.` keys) |
|---|---|---|---|
| 1 | five-days | Five Good Days | a counted win on 5 different days of the week (owner's example) |
| 2 | round-robin | Round Robin | beat 7 different duelists this week |
| 3 | three-decks | Three Decks Deep | wins with 3 different decks of your own |
| 4 | variety | Variety Show | earn 5 different in-duel accomplishments this week |
| 5 | big-week | Big Week | a Locals title, a Library cup cleared, or a ladder rung climbed this week (`dp:large`) |

### 4.5 Secrets (12, hidden until found)

Each pays once per save. Before it is found, nothing names it; its faint hint lives somewhere already in the game. Hint
lines are drafts for the Narrative Designer.

| # | Id | Name | Condition | Reward | Hint | Where the hint lives |
|---|---|---|---|---|---|---|
| 1 | exact-change | Exact Change | won; `lasthit` equalled their LP before it, and that hit was 1,000 or less | poster | "I've always liked a customer with exact change." | Gus's shop voice (`shop.txt`), a rare line |
| 2 | lucky-sevens | Lucky Sevens | won with `endlp == 777` | title:lucky | Chalk on the alley wall: "7 7 7" | alley events (`alley-events.txt`) |
| 3 | thousand-cuts | Thousand Cuts | won; `bighit <= 500` and `dealt >= 8000` | album:cuts | "A great many small things outweigh one large one." | Professor Hollis's pre-duel line (`personalities/`) |
| 4 | fortress-patience | Fortress Patience | won against Old Gus with `attacks == 0` | scene:gus-patience | "Never saw anyone beat me without swinging once." | Old Gus's after-loss line |
| 5 | plain-truth | Plain Truth | won; `monsters >= 3`, every one a Normal Monster, no Extra Deck summon | poster | A margin note: "No tricks. Just the cards." | the Album's Normal Monster spread note (`spreads.txt`) |
| 6 | no-spells | Not a Spell Cast | won; `spells == 0`, `traps >= 3` | title:trapper | "Spells are for people who can't wait." | Trapmaster Hattie's dialogue |
| 7 | mirror | Mirror Match | won; your main deck and theirs share 20 or more cards by code | scene:mirror | "Ever fought your own reflection?" | the Scouting screen's footer, shown once you've scouted 10 decks |
| 8 | full-circle | Full Circle | won against a rival with their own signature card as the finisher | album:circle | "Funny thing, giving away your best card." | the bond-5 gift card's text |
| 9 | overkill | Overkill | `bighit >= 20000` | tokens | The Career page's biggest-hit row, once past 8,000: "Gus: I've seen bigger. Once." | the Scorebook itself |
| 10 | whisperer | Deck Whisperer | `deckrun >= 10` (wins in a row, unchanged deck) | tokens | After 5 such wins, the deck editor's save tooltip: "Some decks don't need fixing." | deck editor |
| 11 | rookie-again | Rookie Again | in New Game+, beat Ryo with an unchanged starter deck | scene:rookie-again | Ryo's line in the `ngplus` scene: "Bet you couldn't do it with what you started with." | `story.txt` |
| 12 | seven-days | All Week Long | a counted win on all 7 days of one in-game week (calendar) | album:week | A pencil mark under Sunday | the calendar page (later) |

Mix: 3 scenes, 3 Album pages, 2 posters, 2 titles, 2 real prizes (Card Tokens).

### 4.6 Bounties: kept, not absorbed

The bounty board stays as built: band-gated, once per save, paid in a card from your Recipe, Gus's voice. It differs
from accomplishments in purpose: bounties **steer** a band's play toward a card you want; accomplishments **record**
and pay small. Rules:
- Both can fire on the same duel (Knockout Blow and `advanced-otk` together). They pay different things, so there is no
  double pay of one reward.
- The Accomplishments tab shows one row at the top of the duel group: "Gus's board: 7 of 18 bounties claimed",
  opening the board. Claimed bounties are not copied into the list.
- `bounties` (claimed count) is a read-out on the Career page (3.8). No career line counts them.
- `DuelTally` is untouched; the Career uses a new observer beside it, fed by the same `MessageReceived`.

**Totals:** 26 in-duel, 24 career lines (97 tiers), 10 daily, 5 weekly, 12 secrets: **77 accomplishments**.

## 5. Play-warping and farming

**Fixed points.** CPUs are never weakened and have no ban list, so nothing here may soften an opponent. The weakest
opponent is the first Beginner circuit; it stays available forever through rematches.

**Eligibility rules (recommended, all defaults in this design):**
1. **Win only** for every in-duel accomplishment. Losses pay nothing new (loss-farming unchanged).
2. **Counted duels only** (3.11). Concessions count no plays at all, so a concede loop moves no counter.
3. **First reward once per save**; New Game+ never re-pays it.
4. **Repeat reward rides the win:** at most 3 per duel, never above a fixed share of that win's own DP, and zero when
   the win paid no duel DP. Every farm through repeat DP is therefore a fixed multiple of a farm the economy already
   accepted (the rematch rate, the loaner half, the Library's repeat rate).
5. **Thresholds, not "more is more":** an in-duel accomplishment fires once per duel when its line is crossed. Ten traps
   pay the same as four.
6. **Career tiers once each**, counting all counted duels (losses included, concessions not).

### 5.1 Per in-duel accomplishment

Columns: **Warp** (does chasing it make the player play worse or stall?), **Weak** (easier against the weakest
opponent), **Concede**, **Free**, **Loaner**, **Rematch**. "Safe" means rules 1-6 bound it.

| # | Accomplishment | Warp | Weak | Concede / Free | Loaner | Rematch | Verdict |
|---|---|---|---|---|---|---|---|
| 1-3 | Heavy Hitter, Knockout, One-Turn | none: big hits win duels | yes | blocked | pays half (rule 4) | bounded by rule 4 | safe |
| 4 | Spotless | slight: plays safer, which is good play | yes | blocked | half | bounded | safe |
| 5 | Last Light | **yes**: invites taking hits on purpose. Damage only, so paying LP costs can't fake it | no (needs a hard hitter) | blocked | half | bounded | safe with the damage-only rule; it is a dare, and dares are fun |
| 6 | Turnabout | mild, as 5 | no | blocked | half | bounded | safe |
| 7-8 | Swarm, Grand Parade | none for swarm decks; others may over-extend | yes | blocked | half | bounded | safe |
| 9-11 | Effect Engine, Trapper, Spellbook | **stall risk**: holding back lethal to play more cards | yes | blocked | half | bounded | safe by rule 5 (thresholds low enough to meet naturally); flag if playtests show slow-playing |
| 12 | Full Hand | slight: may play a weak card to tick a box | yes | blocked | half | none | safe (no repeat) |
| 13 | Chain Gang | none (depends on the CPU's responses) | no | blocked | half | bounded | safe |
| 14-15 | Quick Draw, Second Wind | none: fast wins are good play | **yes**: easiest vs Beginners | blocked | half | bounded | safe only with rule 4; see hard case 1 |
| 16 | Late Surge | none | yes | blocked | half | bounded | safe |
| 17-19 | finishers | slight: picking the finishing card | yes | blocked | half | bounded | safe |
| 20 | Full Spectrum | deck-building, not play | yes | blocked | half | bounded | safe |
| 21-24 | Clean Sweep, Open Road, Deep Pockets, Steep Price | slight: Steep Price invites paying costs | yes | blocked | half | bounded | safe |
| 25 | Long Haul | **strong stall**: not taking lethal for 20 turns | yes | blocked | n/a | no repeat | **not made safe**: it pays a title only, no DP, once |
| 26 | Closing Act | slight: leaving the last hit to yourself | n/a | blocked | half | bounded | safe |

### 5.2 The three hardest cases

1. **Rematch farm on the weakest beaten opponent.** A champion deck beats a Beginner by turn 3 without damage and
   lands Quick Draw, Spotless and Knockout every time, forever. Ruling: rule 4. Repeat DP is capped per duel (3) and as a
   share of the win's own pay, so the rematch rate (150) stays the single lever: the farm becomes 150 plus at most the
   share. The Economy Designer can set the share to 0 for rematches if even that is too much (owner decision 1). First
   rewards were paid once and can't repeat.
2. **Stalling to inflate counts** (Effect Engine, Trapper, Spellbook, Long Haul, and the career lines). Ruling: in-duel
   ones are thresholds met in normal play (rule 5), so stalling past them earns nothing more. Career lines count every
   counted duel, so a slow duel adds a little faster but each tier pays once; the total is fixed. Long Haul can't be
   made safe, so it pays no DP. Flag: if playtests show players dragging duels, cut Trapper and Spellbook's repeat pay.
3. **Concede loops for career counters** (set traps, activate them, concede, repeat: a minute a duel). Ruling: a
   conceded duel counts no plays (3.11). A duel quit by closing the app is settled as a loss with no plays, because the
   tally only lives in memory. Flag, not fully closed: a player can instead **lose** quickly without conceding (let the
   CPU win). That still moves career counters. It is slow (the CPU has to win), each tier pays once, and losses pay no
   in-duel rewards, so I accept it.

### 5.3 Other cases

- **LP-cost tricks:** Last Light and Turnabout use damage only; Steep Price is the one that wants costs, and it is small.
- **Free play:** no profile, nothing counts. A player can practise a combo in free play, which is fine.
- **Loaners:** counted; repeat DP follows the loaner's half pay; `owndeckswon` and Deck Whisperer exclude loaners.
- **Tag partner doing the work:** only your plays count; team numbers stay apart; one tag accomplishment needs your hit.
- **New Game+:** the circuits restart with a champion's collection, so career counters grow fast in NG+. That is fine:
  tiers pay once and the counts are true.
- **Day and week challenges (later):** "once that day/week" is the cap. Opening Bell and Friday Lights need wins. The
  calendar must not let the player skip days for free (section 6.1), or dailies become a reroll.
- **Not made safe:** Long Haul (no DP, by design), and quick losses feeding career counters (accepted above).

## 6. How it is shown

### 6.1 The Career tab (Gus's Scorebook)

A two-page spread in Gus's handwriting style, numbers in the UI's figure font. Top strip: your plate (poster, name,
title), level, NG+ cycle, "Counting since <date>" (the save's start; or "Scorebook opened <date>" on an old save, with
back-filled sections marked "from Gus's memory").

Left page, **Who you are**:
- **Play style:** one sentence and a three-part bar: "You play 52% monsters, 17% spells, 31% traps." Under it the
  monster split (Effect / Normal / Extra Deck kinds) as a short line.
- **Favourite card:** the most-played card, shown in the existing card view (no new art), "played 412 times".
  Under it the favourite finisher.
- **Favourite deck** and its record; **nemesis** and **most-played opponent** with their portraits (existing).
- **Record:** wins, losses, draws, win rate, going first vs second.

Right page, **Your numbers**, in groups that fold open: Cards played, Summons, Damage, Duel shape, Opponents (a
sortable table: portrait, W-L, your biggest hit against them), Decks (W-L per deck), Collection, Modes, Tag duels.
A number reads as a big figure and a small label ("2,418 · traps played"). A best reads with its context on a second
line ("9,400 · biggest hit / vs Kestrel, Warrior's Charge, 2 Dec").

The best rows sit in a **Records** box at the top of the right page: the 14 bests, each with its "BEST" date.

### 6.2 The Accomplishments tab

Four groups in order: **In a duel**, **In a day**, **In a week**, **Over a career**. Day and week groups are absent
until the calendar ships (not greyed: absent). Each row: name, one-line condition, reward type icon, and state:
- in-duel: "Earned 14 times · first 3 Dec";
- career: a tier track ("Trapsmith II · 612 / 2,000") with the next tier's reward shown;
- day/week: "Today" / "This week" with progress, and earned-this-period.
A filter: All / Earned / Not yet. The bounty link row sits at the top (4.6).

**Secrets.** A row at the end of each group: "Found 2 secrets here" (the count found, never the total; owner decision 5).
A found secret appears in its group with a small wax-seal mark and its hint shown beneath it as "Gus's note", so the
player sees how it could have been read. Unfound ones show nothing: no locked rows, no question marks.

### 6.3 The after-duel moment

Fits the existing results screen (REWARDS-SPEC as built) without a new step:
- **DP:** one row "Accomplishments +n" after the win rows, before the total, only when non-zero. It counts up with the
  rest under the 4.5 s cap.
- **Badges:** up to three 32 px badges in the tray after the fact chips, then "+n more"; hover shows the name.
- **BEST:** a small gold tag on the matching fact chip; for bests with no chip (most Effect Monsters...), a fourth badge.
- **Unlock cards** (after Continue, in the existing queue): one card per first-ever accomplishment, career tier or
  secret, merged like Level and Tokens cards when there are several ("3 accomplishments"). A secret's card says
  "Found: Exact Change" with Gus's note. Action: "Scorebook".
Any input still finishes the whole count-up. Losses show nothing new (the Quiet tier stays quiet).

## 7. Interfaces and data

### 7.1 What the calendar must provide

```
interface IGameCalendar
{
    bool Running { get; }            // false until the calendar ships: day and week accomplishments are absent
    int Day { get; }                 // in-game day number since the save began, 0-based, never goes back
    int Week { get; }                // Day / 7: the week id
    int Weekday { get; }             // 0 Monday .. 6 Sunday
    event Action<int, int> DayStarted;   // (previous Day, new Day); raised only between duels, after a result is recorded
}
```
Rules the calendar owns and the Career relies on:
- A duel belongs to the day it **started** on (its `LiveDuel` start). A day never changes mid-duel.
- Day changes are driven by play, never by a free button (a "skip day" with no cost would reroll the dailies).
- On `DayStarted` the Career closes the day bucket (and the week bucket when `Week` changed), then opens new ones.
- The daily offer: which challenge is up on a day is a pure function of (save salt, `Day`), so it is the same after a
  reload. The Career asks `Offer(day)`; the calendar may show it.
- Without a calendar, a null calendar (`Running == false`) is passed; nothing else changes.

### 7.2 What the Career exposes (for the calendar and secrets)

- `CareerStats` (engine, saved in `Profile`): totals by key, bests with context, per-card and per-deck and
  per-opponent tables, and `Bucket Day`, `Bucket Week` (present only while the calendar runs).
- `DuelStats` (engine): the new per-duel observer beside `DuelTally`, fed by `DuelRunner.MessageReceived`, knowing the
  seat, the tag seat and the card data. Public fields like `DuelTally`, so a test builds one by hand.
- `Accomplishments.AfterDuel(profile, duelStats, context)` returning grants, called from `CampaignState.AfterDuel`.
  `context`: mode, opponent id, deck name and hash, loaner, tag, rematch, the win's DP, conceded.
- Story trigger `accomplish:<id>` (any accomplishment or secret first earned) and `accomplish` (the first one), and
  `scorebook` (third counted duel). Added to `story.txt`'s header list.

### 7.3 The data file: `campaign/accomplishments.txt`

```
# Duel Circuit: accomplishments (docs/dev/CAREER-CONCEPT-2026-11-30.md). Every one reads the Career's stat keys
# (section 3 of the concept). Ids are permanent: the save records them.
#   acc: <id> | <scope> | <name>       scope: duel | day | week | career
#   text: <line>                       the list's one-line condition, as the player reads it
#   need: <check> [<check>...]         all must hold; a check is <key><op><n> (ops >= <= ==) or a flag:
#                                      won second tag own (no loaner) ngplus mode:<mode> vs:<character> rematch:no
#                                      keys take the scope's prefix by default (duel: this duel; day./week./career.)
#   tiers: <n>, <n>, ...               career only: the thresholds, in order
#   pays: <reward> [; <reward> ...]    the first reward, or one per tier (";" between tiers); a reward is
#                                      dp:small|medium|large  tokens  poster:<id>  title:<id>  album:<id>  scene:<id>
#   repeat: <reward> | none            duel only: what a later earning pays (default none)
#   days: mon,tue,... | any            day only: the in-game weekdays it can be offered on
#   hidden: <hint> | <where>           a secret: unlisted until found; the hint text and where it lives (for writers)
#   tag: yes                           counts in tag duels (default: one-on-one only)

acc: knockout | duel | Knockout Blow
text: Deal 8,000 damage or more in one hit and win
need: won bighit>=8000
pays: dp:medium
repeat: dp:small

acc: trapsmith | career | Trapsmith
text: Play traps
need: traps
tiers: 100, 500, 2000, 5000
pays: dp:small; dp:medium; tokens title:trapsmith; dp:large poster:trapsmith

acc: friday-lights | day | Friday Lights
text: Win 3 duels today
need: day.wins>=3
days: fri
pays: dp:medium

acc: lucky-sevens | duel | Lucky Sevens
text: Win with exactly 777 LP left
need: won endlp==777
pays: title:lucky
hidden: Chalk on the alley wall: "7 7 7" | alley-events.txt
```
A check naming an unknown key, a reward naming an unknown poster, or a `day`/`week` scope with no `days:` fails
`--texts-check` (or a new `--career-check`).

### 7.4 Save lines (old saves load; an older build ignores them)

- `career <key> <value>` totals; `careerbest <key> <value> <opponent> <deck> <mode> <yyyy-mm-dd> <cycle>`;
- `careercard <code> <plays> <finishes>`; `careerdeck <name> <hash> <duels> <wins>`;
- `acc <id> <times> <first yyyy-mm-dd> <tier>` (tier for career lines, times for duel ones);
- `accday <id> <day>` and `accweek <id> <week>` (once the calendar runs);
- `careersince <yyyy-mm-dd>` and `careerbf 1` (back-fill done once).
A save with none of these is an old save: back-fill runs once (3.11), then `careerbf 1` is written.

## 8. Risks, and what to cut first

1. **Exactness of "played".** Spells and traps "as a card" depend on tracking each card's last place. A missed move
   (a card returned to hand by an effect, then activated) is still right; a card set by an effect is right. The rare
   miss is an activation from an unusual place. Mitigation: a harness test plays seeded CPU duels with a scripted log
   and compares the counts. Pendulum Summons are only approximate: show them, but no accomplishment reads them.
2. **Repeat DP is a new faucet.** Bounded by rule 4, but the Economy Designer must size it and run `--arbitrage` and the
   campaign sim with it on.
3. **Save size:** per-card and per-deck lines grow with play (a few hundred lines). Fine, but cap per-card lines at the
   top 300 cards by plays.
4. **Results screen creep.** One DP row, three badges, merged cards. If it still feels long, badges go first.
5. **Clutter:** 77 accomplishments. The list folds by group and filters; secrets add no rows until found.
6. **The calendar slips:** day and week content stays dormant data. Nothing in the duel or career scopes depends on it.

**Cut first, in order:** Album clipping pages (use scenes), titles (use posters), per-card and per-deck tables (keep
favourite card only), the time-in-duels stat, Pendulum and Ritual counts, then career lines 21-24. Never cut: the
owner-named stats, the in-duel bonus with its caps, the concession rule.

## 9. Owner decisions (recommendation first; the default I assumed is the first option)

1. **Repeat in-duel DP:** pays on any DP-paying win, at most 3 a duel and a share of that win's pay / only the first
   time ever / every win, uncapped (no: rematch farm). Default: the first.
2. **Concessions:** count only the duel and the loss, no plays / count everything. Default: the first (closes the
   concede loop).
3. **Home of the Scorebook:** the wallet line plus a Menu item / a ninth campaign-bar button / a Locker tab.
   Default: the first.
4. **Old saves:** career tiers met by back-filled stats (wins, duelists beaten, own decks that won) are recorded and
   paid once on first load, in one Gus scene / recorded without pay. Default: the first.
5. **Secrets count:** show "found N" only / "N of M". Default: the first (no spoiler, no checklist hunt).
6. **Titles:** a new plate cosmetic in a Locker tab / no titles (rewards become posters). Default: the first.
7. **Tag duels:** your own plays count, team damage in its own section / the team's plays all count as yours.
   Default: the first.
8. **Daily challenges (for the calendar):** one a day / three a day to pick from. Default: one.
9. **Road and alley:** count in the Career and pay first-time rewards, no repeat DP / count nothing. Default: the first.
10. **Whose scorebook:** Gus keeps it (he runs the board and the stamps) / Mika (her stream, the Season) / no voice.
    Default: Gus.
