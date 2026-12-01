# Career and Accomplishments, first cut: build spec, 2026-12-01

The build of [CAREER-CONCEPT-2026-11-30.md](CAREER-CONCEPT-2026-11-30.md) (the concept),
[CAREER-ECONOMY-2026-11-30.md](CAREER-ECONOMY-2026-11-30.md) (the economy) and
[CAREER-REALITY-CHECK-2026-12-01.md](CAREER-REALITY-CHECK-2026-12-01.md) (the check), first cut only. Where this page
and those three disagree, this page wins; section 2 lists every place it overrules one of them and why. The code wins
over all of it. Line numbers are from the working tree of 2026-12-01 and will drift.

**Base.** Another session is building the Champion's Circuit (JAK-31) in this working tree. Its changes are uncommitted
and are committed before this feature is built, so the working tree is the base. Files both features touch:
`src/Ygo.Engine/Campaign/Profile.cs`, `Guests.cs`, `Story.cs`; `src/Ygo.Harness/Program.cs`, `Arbitrage.cs`,
`CampaignTest.cs`; `unity/Assets/Scripts/CampaignScreen.cs`, `CampaignState.cs`, `DuelController.cs`;
`campaign/story.txt`. Nobody starts this build until JAK-31 is committed.

Code read for this page: `Profile.cs` (`Ledger`, `Profile.Load`/`Save`/`New`/`NewGamePlus`, `DuelReward`,
`Circuits.Record`/`RecordTag`/`PayDuel`/`ChampionWinDp`), `DuelTally.cs`, `LiveDuels.cs`, `Leveling.cs`, `Posters.cs`,
`Guests.cs`, `Library.cs`, `Ladder.cs`, `Ante.cs`, `Brackets.cs`, `DuelRunner.cs`, `TagSeat.cs`, `Constants.cs`,
`Presentation/DuelEvents.cs`; `vendor/ygopro-core/ocgapi_constants.h` (read only); the harness's `Arbitrage.cs`,
`Arbitrage.Champions.cs`, `LedgerCheck.cs` (the Road's source guard), `ChampionsTest.cs` (`--break`); in Unity
`DuelController.cs` (tally, tag seats, `ConcedeDuel`, result paths), `.Guests.cs`, `.Ladder.cs`, `.Alley.cs`,
`.Brackets.cs`, `.Road.cs`, `CampaignState.cs`, `.LiveDuel.cs`, `.Alley.cs`, `.Road.cs`, `CampaignScenes.cs` (results),
`CampaignScreen.cs` (wallet, Locker), `BoardView.cs`/`BoardView.Panel.cs` (plate), `MenuScreens.cs`, `TraderScreen.cs`,
`UiTheme.cs`; `unity/Assets/Editor/ProjectSetup.cs` (every `campaign/*.txt` ships).

## 0. Decided (owner)

Built on as written; not reopened here.

- **Decided (owner, 2026-11-30): the model.** The Career is the all-time record. Accomplishments is the umbrella, by
  scope: in a duel, in a day, in a week, over a career. Career milestones come in tiers. A secret is an accomplishment
  not listed until found.
- **Decided (owner, 2026-11-30): the build order.** This feature first, then an in-game week calendar (in-game days
  that pass as you play; some things day-only), then secrets.
- **Decided (owner, 2026-12-01): repeat pay** is the bigger bonus, up to half of what the win paid.
- **Decided (owner, 2026-12-01): the spec's eleven decisions** (section 14): the defaults in 1 and 3-11; in 2, repeat
  pay at every level with no per-duel ceiling beyond 75 a duel. Design principle with it: a bit of farming is fine;
  packs are random, and a player building their own deck needs DP freedom to experiment.
- **Decided (owner, 2026-12-01): old saves.** Milestones already met are paid once on first load, in one scene.
- **Decided (owner, 2026-12-01): a smaller first cut ships first,** as the check's section 6 defines it: the
  owner-named stats and the core ones, the 14 bests, opponent and deck records; all 26 in-duel accomplishments and all
  24 career lines; the Scorebook; the results row and badges; titles; the back-fill; hooks for day, week and hidden
  parsed and tested but switched off. The 15 daily and weekly challenges and the 12 secrets wait.
- **Decided (owner, 2026-12-01): the concede loop** is fixed in its own ticket, not here (section 7.4 gives the
  interaction and the order).
- **Decided (owner, 2026-12-01): the Scorebook** opens from the level/wallet line and a Menu item. Secrets show
  "Found N" only. Titles are a new plate cosmetic chosen in the Locker.

## 1. What the player gets

- **Gus keeps a scorebook.** From the first campaign duel, every counted duel goes into an all-time record: what you
  played (monsters, Effect Monsters, Spells and Traps by kind, the cards you play most), how hard you hit, who you beat
  and lost to, with which deck, and 14 personal bests with the date, opponent and deck of each.
- **Accomplishments.** 26 in-duel feats (a 3,000-damage hit, a win without taking damage, a chain four links long...)
  pay 100 or 250 DP the first time, once per save. 17 of them pay a small bonus again later, at most 75 DP a duel and
  never more than half of what the win itself paid. 24 career lines (traps played, wins, duelists beaten...) pay in four
  tiers: 100 DP, 400 DP, a Card Token and a title, then 1,500 DP and a trophy poster.
- **On the results screen:** one more DP row ("Accomplishments") when one paid, up to three small badges, a gold BEST
  tag on a fact chip that is a new best, and an unlock card after Continue for each first-time feat, tier, title or
  poster. A loss shows nothing new.
- **Gus's Scorebook,** a new screen with two tabs, Career and Accomplishments. It opens from the wallet line on the
  campaign bar, from "Scorebook" in the Menu, and from an unlock card.
- **Titles:** a short line under your name on your duel plate, picked in a new Titles tab of the Locker.
- **An old save** gets its milestones already met (wins, duelists beaten) paid once, on its first load, in one short
  Gus scene. Numbers the save didn't keep start at zero, "counted since" that day.
- **What doesn't count:** free play, replays, lessons, show duels and duels you watch. The Scorebook says so.

## 2. What the code says, and where this page overrules

1. **No per-duel ceiling beyond the 75 cap (owner decision 2, decided).** The check's finding 2 put `repeat <= 300 -
   (w + this duel's level-up DP)`. The owner chose instead that the repeat bonus pays on repeat wins at every level,
   also while the win's level-ups pay DP. **Design principle (owner, 2026-12-01):** a bit of farming is fine; packs are
   random, and a player building their own deck (not following recipes) needs DP freedom to experiment. So the only
   limits are the owner's earlier numbers: unit 25, at most 3 a duel, at most half the win's own DP in 25s, so at most
   75 a duel. That cap alone is the rule (4.1). The check's ceiling, and the "no repeat while level-ups pay DP" rule an
   earlier draft of this page put in its place, are gone.
2. **Champion laps take the full repeat.** Every champion-rate first win (188 to 797, `ChampionWinDp`) can take up to 75:
   about 5,600 DP a lap at the measured eligibility (2.16 a win x 25 x 104 wins), 7,800 at most (104 x 75). The check's
   row 7 figure stands.
3. **"Repeatable rate" is `!reward.FirstWin || reward.Champion`,** not `reward.Repeat`. `Library.Record`,
   `Library.RecordFinal` and the Ladder set `FirstWin` but never `Repeat`. It decides only two things now: the On a Roll
   streak (4.3) and the `repeat-rematches no` switch (4.1).
4. **On a Roll: every counted loss breaks the streak,** a rematch loss too. The economy's "a rematch neither extends
   nor breaks" needs each mode to say on a loss whether the match was won before; no loss reward carries that.
   Rematch and champion-rate wins still don't extend it. Stricter only.
5. **The win's DP is a new field, not a sum.** `DuelReward.Dp` holds the prize too (`Circuits.Record` adds it). Six
   record methods set `DuelReward.WinDp` (prize out). Nothing else changes in them.
6. **No dots inside stat keys.** The data grammar uses dots for scopes (`career.`, `day.`, `week.`), so `spellkind.<k>`
   and `finisher.<kind>` become flat keys (`spellquick`, `finextra`), as the check already did for `drawn`.
7. **The per-card table is not capped at 300** (concept risk 3). "Different cards played" needs every card. One line a
   card is small next to the save's one line a copy.
8. **Trophy posters are ink only** (`Card = 0`, as the Road's Pilot's Log posters, `Posters.RoadLog`). No card ids to
   pick, nothing drawn. Owner decision 9 offers framing a card each.
9. **Day, week and secret content is not in the shipped data file.** The grammar is parsed and validated; the tests
   use a fixture. Their numbers belong to the calendar and secrets specs.
10. **`accomplish.day` and `accomplish.week` ledger constants wait for the calendar.** `LedgerCheck` reflects every
    `Ledger` constant and fails on one it can't place; an unpayable kind would need an exception for nothing.
11. **`beaten` is read live** from `Profile.Wins` (keys with a win), not kept as a counter, so it can't drift.
12. **A quit-settled duel is counted** as a duel, a loss and `left` (new), beside `conceded`. The concept counted only
    the loss.

Everything else follows the check's rulings, except its 300 ceiling (item 1): unit 25, at most 3 a duel, at most half
the win's DP in 25s (75 a duel);
the nine no-repeat accomplishments; `Accomplishments.AfterDuel` with an end reason, outside `Circuits.Record`, called
from every place a duel settles; free text last in save lines; titles in their own key; `drawn`; the tally's numbers
where they overlap; Chain Gang at 4; the economy's tiers and rewards.

## 3. The first cut's content

### 3.1 What counts (every stat, unless its row says otherwise)

| Case | Stats | Bests | Accomplishments |
|---|---|---|---|
| One-on-one campaign duel: circuit (Champion's Circuit included), guest, Library cup, Every Era round, Locals game, Ladder, Back Alley table and bracket, No Limits, the Road | all | yes | yes; repeat pay only on the win kinds (4.1) |
| Tag duel (Tag Cup, guest tag) | your plays while **you** are the active member; damage, LP, turns, chains and finishes go to the Tag section only | no | only `tag: yes` ones (Closing Act) |
| Loaner, lent or rental deck (the Road's) | all; the deck line is marked loaner | yes | yes; `own` checks fail; Many Hands ignores it |
| Draw | plays count; `draws` + 1 | yes | none (all need a win) |
| Concession (`DuelRunner.ReasonConceded`) | only `duels`, `losses`, `conceded`, the deck's duels; streak broken | no | none |
| Quit mid-duel, settled at the next load (`LiveDuels.Settle`, `Ante.SettleAbandoned`, `Brackets.SettleAbandoned`, `RoadPlay.SettleLive`) | only `duels`, `losses`, `left`, the deck's duels; streak broken | no | none |
| Turn cap (alley), Yata-lock | all (a natural end) | yes | yes if won |
| Free play, free tag duel, replays, lessons, show duels, combo clips, exhibitions | nothing | no | none |
| CPU against CPU (a watched bracket final, coin-settled tables, the harness's own duels) | nothing | no | none |
| New Game+ | everything kept; bests record the cycle | kept | first-times and tiers never pay again |
| Old save, first load | back-filled keys from the save (section 6.3); the rest start at 0 | none | tiers met by back-filled keys paid once |

**Exactness** (E exact, N near exact: a known rare miss, A approximate) is recorded here and in the code's doc
comments. The player never sees it, except that back-filled numbers say "from Gus's memory".

### 3.2 Stats

Scope: **P** this duel (used by accomplishments and bests, not saved), **C** career total (saved), **B** a best (section
3.3). Tag: **you** counts while you are active; **team** goes to the Tag section in a tag duel; **-** not in tag duels.
Message ids from `Constants.cs` (`Msg`); reason bits from `ocgapi_constants.h` (`REASON_DESTROY 0x1`, `RELEASE 0x2`,
`MATERIAL 0x8`, `SUMMON 0x10`, `BATTLE 0x20`, `RITUAL 0x100000`); type bits from `CardType` plus three to add
(`Continuous 0x20000`, `Equip 0x40000`, `Field 0x80000`).

**Cards played**

| # | Key | Stat | Definition | Source | Scope | Tag | Ex |
|---|---|---|---|---|---|---|---|
| 1 | `played` | Cards played [owner] | `monsters + spells + traps` | derived | P C | you | N |
| 2 | `monsters` | Monsters played | a monster of yours, not a Token, arrives in your Monster Zone by a Normal, Tribute, Special or Flip Summon or a face-down Set, from any place. Not counted: moving between zones, taking control, becoming material, flipping a card already counted as set. A negated summon counts (the message comes first) | `Summoning` 60, `SpSummoning` 62, `FlipSummoning` 64, `Set` 54; a face-down Special Summon sends code 0, so take the code from the `Move` 50 just before it | P C | you | E |
| 3 | `effectmon` | Effect Monsters played [owner] | `monsters` with the Effect bit (0x20) | as 2 + card data | P C B | you | E |
| 4 | `normalmon` | Normal Monsters played | `monsters` with the Normal bit (0x10) | as 2 + card data | P C | you | E |
| 5 | `spells` | Spells played [owner] | a Spell of yours activated **as a card**: its `Chaining` comes while its last known place was your hand, or face-down in your Spell/Trap or Field Zone. Later effects of a face-up card are not plays | `Chaining` 70 + last known place and face, kept from `Move`, `Set`, `PosChange` 53 | P C B | you | N |
| 6 | `traps` | Traps played [owner] | as `spells`, for Traps (one play a card, unlike `DuelTally.TrapsActivated`, which the Career never shows) | as 5 | P C B | you | N |
| 7 | `spellnormal` `spellquick` `spellcont` `spellequip` `spellfield` `spellritual` | Spells by kind | `spells` by type bits: none, QuickPlay 0x10000, Continuous, Equip, Field, Ritual 0x80 | card data | C | you | N |
| 8 | `trapnormal` `trapcont` `trapcounter` | Traps by kind | none, Continuous, Counter 0x100000 | card data | C | you | N |
| 9 | `moneffects` | Monster effects used | a `Chaining` of a monster card of yours, from any place | `Chaining` | P | you | E |
| 10 | `distinct` | Different cards played | card codes with at least one play in the card table (row 64) | `careercard` lines | C | you | N |

**Summons**

| # | Key | Stat | Definition | Source | Scope | Tag | Ex |
|---|---|---|---|---|---|---|---|
| 11 | `summons` | Summons | your Normal (Tribute included), Special and Flip Summons; Sets are not summons | summon messages | P C | you | E |
| 12 | `specialsum` | Special Summons | `SpSummoning` of yours, Tokens included | `SpSummoning` | C | you | E |
| 13 | `fusion` `synchro` `xyz` `link` | Extra Deck summons by kind | a Special Summon of a card of that type whose last known place was your Extra Deck (a revived one doesn't count) | `SpSummoning` + the `Move` from Extra | P C | you | E |
| 14 | `tribute` | Tribute Summons | a Normal Summon or Set right after your monsters left the field with RELEASE and SUMMON reasons | `Move` reason, then `Summoning`/`Set` | C | you | N |
| 15 | `ritual` | Ritual Summons | a Ritual Monster Special Summoned in a chain where cards left with REASON_RITUAL | `Move` reason + `SpSummoning` | C | you | N |
| 16 | `turnsummons` | Most summons in one turn | your summons in any one turn | `DuelTally.MostSummonsInATurn` | P B | team | E |
| 17 | `extrakinds` | Extra Deck kinds in one duel | how many of `fusion`, `synchro`, `xyz`, `link` are 1 or more this duel | derived | P | you | E |

**Damage and LP**

| # | Key | Stat | Definition | Source | Scope | Tag | Ex |
|---|---|---|---|---|---|---|---|
| 18 | `dealt` | Damage dealt | every point the opponent lost to `Damage` (their self-damage included: the message has no source) | `Damage` 91 | P C B | team | N |
| 19 | `battledmg` | Battle damage | `Damage` to them between an `Attack` and its end, as `DuelTally` decides it | `Damage` + attack window | P C | team | N |
| 20 | `burndmg` | Effect damage | `dealt - battledmg` | derived | P C | team | N |
| 21 | `bighit` | Biggest hit [owner] | your biggest single hit on the opponent | `DuelTally.BiggestHit` | P B | team | N |
| 22 | `turndmg` | Most damage in one turn | in any one turn | `DuelTally.MostDamageInATurn` | P B | team | N |
| 23 | `taken` | Damage taken | damage you took; LP costs and "set your LP" effects are not damage | `DuelTally.DamageTaken` | P C | team | N |
| 24 | `paid` | LP paid as cost | `PayLpCost` by you | `PayLpCost` 100 | P C | team | E |
| 25 | `gained` | LP gained | `Recover` by you | `Recover` 92 | C | team | E |
| 26 | `lowlp` | Lowest LP, damage only | the lowest of (your real LP + LP costs paid so far), real LP from `LpUpdate` | `LpUpdate` 94, `PayLpCost` | P B | team | N |
| 27 | `gap` | Biggest deficit overturned | the most your real LP trailed theirs at any moment, kept only when you win | `LpUpdate` both seats | P B | team | E |

**Results and duel shape**

| # | Key | Stat | Definition | Source | Scope | Tag | Ex |
|---|---|---|---|---|---|---|---|
| 28 | `duels` | Duels counted | every counted duel, concessions and quits included | `Accomplishments.AfterDuel` | C | yes | E (back-fill A) |
| 29 | `wins` | Wins | | context winner 0 | C | yes | E (back-fill A) |
| 30 | `losses` | Losses | concessions and quits included | winner 1 | C | yes | E (back-fill A) |
| 31 | `draws` | Draws (results) | | winner 2 | C | yes | E |
| 32 | `conceded` | Concessions | end reason `ReasonConceded` (0xF1) | `DuelRunner.Result.Reason` | C | yes | E |
| 33 | `left` | Duels left mid-way | settled as a loss at the next load | the four settle calls | C | yes | E |
| 34 | `first` `second` | Went first, went second | who took turn 1 | `DuelTally.FirstPlayer` | P C | team | E |
| 35 | `firstwins` `secondwins` | Wins going first, going second | | derived | C | - | E |
| 36 | `turns` | Turns | turns begun, both players' | `DuelTally.Turns` | P C | team | E |
| 37 | `links` | Chain links you added | your `Chaining` messages | `Chaining` | P C | you | E |
| 38 | `chainlen` | Longest chain | highest chain link number this duel, either side | `Chaining` link number | P B | team | E |
| 39 | `drawn` | Cards drawn | your `Draw` amounts | `Draw` 90 | P C | you | E (tag: see 15.1) |
| 40 | `extradraws` | Extra draws | your draws outside your own Draw Phase | `Draw` + `NewPhase` 41 | P C | you | E |
| 41 | `turnextradraws` | Most extra draws in one turn | | derived | P B | you | E |
| 42 | `direct` | Direct attacks | your attacks declared with no target (declared, not landed) | `Attack` 110, target location 0 | P C | you | E |
| 43 | `attacks` | Attacks declared | | `Attack` | P C | you | E |
| 44 | `battlekills` | Monsters destroyed in battle | opponent monsters leaving their Monster Zone with DESTROY and BATTLE reasons | `Move` reason | P C | you | N |
| 45 | `turnkills` | Most battle kills in one turn | | derived | P | you | N |
| 46 | `finnormal` `finextra` `finbattle` `fineffect` | Finish by kind | this duel's `DuelTally.Finisher` as 0 or 1; career: wins finished that way | `DuelTally.Finisher` | P C | team | N |
| 47 | `youfinished` | Your finish (tag) | the opponent's last LP fell to a `Damage` while you were the active member | `Damage` + `TagSeat` | P | tag only | N |
| 48 | `flawless` | Flawless wins | wins with `taken == 0` | derived | C | - | N |
| 49 | `comeback` | Comeback wins | wins with `lowlp <= 1000` (the results' COMEBACK ribbon reads the tally, costs included, and can differ) | derived | C | - | N |
| 50 | `streak` | Win streak | current run of counted wins (rules in 4.3) | results in order | C B | yes | E |

**Opponents** (read from the save; no new counter)

| # | Key | Stat | Definition | Source | Ex |
|---|---|---|---|---|---|
| 51 | `vs` | Record per character | wins and losses against each character id | `Profile.Wins`, `Profile.Losses` | A (a tag win counts against both opponents; tag losses aren't counted) |
| 52 | `beaten` | Different duelists beaten | ids with at least one win | `Profile.Wins` | E |
| 53 | `nemesis` | Nemesis | most (losses - wins); ties: more losses, then name | derived | A |
| 54 | `regular` | Most-played opponent | most wins + losses | derived | A |

**Decks, partners, cards** (saved tables)

| # | Key | Stat | Definition | Source | Ex |
|---|---|---|---|---|---|
| 55 | deck record | Duels and wins per deck | keyed by the deck's name at the time; a rename starts a new line, shown "formerly <name>" when the main-deck hash matches | `careerdeck` | E |
| 56 | `favdeck` | Most-used deck | most duels | derived | E |
| 57 | `owndeckswon` | Own decks that won (Many Hands) | own decks (no loaner, lent or rental) with a counted win whose main deck differs by 10 or more cards from every deck already counted | `careerhand` | E |
| 58 | `loanerduels` `loanerwins` | Duels and wins with a loaner, lent or rental deck | | context | E |
| 59 | `tagduels` `tagwins` | Tag duels and wins | | context | E |
| 60 | `tagdealt` | Team damage in tag duels | `dealt` of tag duels | as 18 | N |
| 61 | partner record | Tag duels and wins per partner | | `careerpartner` | E |
| 62 | card plays | Plays per card code | `monsters` + `spells` + `traps` per code (favourite card: the most) | `careercard` | N |
| 63 | card finishes | Finishes per card code | `DuelTally.FinisherCode` on wins (favourite finisher: the most) | `careercard` | N |
| 64 | play style | Shares of `played` | "You play 52% monsters, 17% spells, 31% traps" | derived | N |

**Counted in the first cut:** 64 rows, 81 keys and tables (owner-named: rows 1-8, 10, 21 and 64). **Waiting** (as the check's section 6 says): `pendulum`, Tokens summoned, the Normal and Flip
Summon splits, `gyeffects`, `sets`, `negates`, `destroyed`, `minutes`, per-opponent biggest hit, `deckrun`, `endlp`,
`lasthit`. Per-duel keys for `need:` checks are rows 1-6, 9, 11, 13, 16-24, 26, 27, 34, 36-47 (P scope).

### 3.3 The 14 bests

Each keeps value, date (yyyy-mm-dd), New Game+ cycle, mode, opponent id and your deck's name. One-on-one duels only.

| Key | Best | Better is | Counted from |
|---|---|---|---|
| `bighit` | Biggest hit [owner] | higher | any counted duel |
| `turndmg` | Most damage in one turn | higher | any |
| `dealt` | Most damage in one duel | higher | any |
| `turnsummons` | Most summons in one turn | higher | any |
| `effectmon` | Most Effect Monsters in one duel [owner] | higher | any |
| `traps` | Most traps in one duel | higher | any |
| `spells` | Most spells in one duel | higher | any |
| `chainlen` | Longest chain | higher | any |
| `turnextradraws` | Most extra draws in one turn | higher | any |
| `fastest` | Fastest win | fewer turns | wins |
| `longest` | Longest duel | more turns | any (natural end) |
| `lowlp` | Lowest LP you won from | lower | wins |
| `gap` | Biggest deficit overturned | higher | wins |
| `streak` | Best win streak | higher | the current streak |

A tie is not a new best. "Any" excludes concessions and quits (they count no plays).

### 3.4 Read-outs on the Career page (no new counter, all from the save)

Collection: packs opened, cards owned and different, sets completed, slabs and Gem Mint slabs, Album stamps, spreads
finished, bounties claimed (of 18), Card Tokens earned (held + spent) and spent. Economy: DP earned by source and spent
by sink (the ledger), the biggest single source. Modes: circuits cleared, matches won this cycle, Tag Cups cleared,
guests beaten, Library cups cleared, Locals entries, titles and best placement, alley duels and ante wins and losses,
Ladder's highest rung, Road rank and runs, New Game+ cycles, level.

### 3.5 In-duel accomplishments (26)

All need a counted win (3.1), one-on-one unless the row says tag. "First" is paid once per save under
`accomplish.duel`; "Repeat" under `accomplish.repeat` by the rule in 4.1. `text:` is what the player reads (at most 70
characters).

| # | Id | Name | `need:` | `text:` | First | Repeat |
|---|---|---|---|---|---|---|
| 1 | `heavy-hitter` | Heavy Hitter | `won bighit>=3000` | Win after landing one hit of 3,000 damage or more | dp:100 | none |
| 2 | `knockout` | Knockout Blow | `won bighit>=8000` | Win after landing one hit of 8,000 damage or more | dp:250 | dp:25 |
| 3 | `one-turn` | One-Turn Wonder | `won turndmg>=8000` | Win after dealing 8,000 damage in a single turn | dp:250 | dp:25 |
| 4 | `spotless` | Spotless | `won taken==0` | Win without taking a point of damage | dp:100 | dp:25 |
| 5 | `last-light` | Last Light | `won lowlp<=500` | Win after damage brought you to 500 LP or less | dp:250 | none |
| 6 | `turnabout` | Turnabout | `won gap>=5000` | Win after trailing by 5,000 LP or more | dp:250 | none |
| 7 | `swarm` | Swarm | `won turnsummons>=5` | Win after summoning 5 times in one turn | dp:100 | dp:25 |
| 8 | `grand-parade` | Grand Parade | `won turnsummons>=10` | Win after summoning 10 times in one turn | dp:250 | dp:25 |
| 9 | `effect-engine` | Effect Engine | `won effectmon>=8` | Win after playing 8 Effect Monsters in one duel | dp:100 | dp:25 |
| 10 | `trapper` | Trapper | `won traps>=4` | Win after playing 4 Trap Cards in one duel | dp:100 | dp:25 |
| 11 | `spellbook` | Open Spellbook | `won spells>=6` | Win after playing 6 Spell Cards in one duel | dp:100 | dp:25 |
| 12 | `full-hand` | Full Hand | `won monsters>=1 spells>=1 traps>=1 moneffects>=1` | Win after playing a monster, a Spell, a Trap and a monster effect | dp:100 | none |
| 13 | `chain-gang` | Chain Gang | `won chainlen>=4` | Win a duel that built a chain 4 links long | dp:100 | dp:25 |
| 14 | `quick-draw` | Quick Draw | `won turns<=4` | Win by turn 4 | dp:250 | dp:25 |
| 15 | `second-wind` | Second Wind | `won second turns<=6` | Go second and win by turn 6 | dp:250 | dp:25 |
| 16 | `late-surge` | Late Surge | `won second turndmg>=8000` | Go second, deal 8,000 damage in one turn, and win | dp:250 | dp:25 |
| 17 | `old-school` | Old School | `won finnormal==1` | Finish the duel with a Normal Monster's attack | dp:100 | none |
| 18 | `big-finish` | Big Finish | `won finextra==1` | Finish the duel with an Extra Deck monster's attack | dp:100 | none |
| 19 | `fireworks` | Fireworks | `won fineffect==1` | Finish the duel with effect damage | dp:100 | none |
| 20 | `full-spectrum` | Full Spectrum | `won extrakinds>=3` | Win after summoning three kinds of Extra Deck monster | dp:250 | dp:25 |
| 21 | `clean-sweep` | Clean Sweep | `won turnkills>=3` | Destroy 3 monsters in battle in one turn, and win | dp:100 | dp:25 |
| 22 | `open-road` | Open Road | `won direct>=4` | Win after declaring 4 direct attacks | dp:100 | dp:25 |
| 23 | `deep-pockets` | Deep Pockets | `won turnextradraws>=4` | Draw 4 extra cards in one turn, and win | dp:100 | dp:25 |
| 24 | `steep-price` | Steep Price | `won paid>=4000` | Win after paying 4,000 LP or more in costs | dp:100 | none |
| 25 | `long-haul` | Long Haul | `won turns>=20` | Win a duel that lasted 20 turns or more | title:marathoner | none |
| 26 | `tag-closer` | Closing Act (`tag: yes`) | `won tag youfinished==1` | In a tag duel, land the finishing hit yourself | dp:100 | dp:25 |

First-time pool: 16 x 100 + 9 x 250 = **3,850 DP** and one title. Repeat on 17 (rows 2, 3, 4, 7-11, 13-16, 20-23, 26).
No repeat on the nine: Heavy Hitter (it met 15 of 15 measured wins of a champion deck against the weakest opponent),
Last Light, Turnabout and Steep Price (each pays a player to lose LP on purpose), the three finishers (one fires on
nearly every win), Full Hand and Long Haul.

### 3.6 Career lines (24 lines, 97 tiers)

Rewards per tier unless the row says otherwise: **T1 dp:100; T2 dp:400; T3 tokens:1 + title:<id>; T4 dp:1500 +
poster:<id>** (`<id>` is the line's id). DP under `accomplish.career`, or `accomplish.backfill` when the back-fill
crosses it (6.3). `count:` names the career value the tiers read.

| # | Id | Name | `count:` | Tiers | `text:` |
|---|---|---|---|---|---|
| 1 | `trapsmith` | Trapsmith | `career.traps` | 50 / 250 / 1,000 / 3,000 | Play Trap Cards |
| 2 | `spellwright` | Spellwright | `career.spells` | 100 / 500 / 2,000 / 6,000 | Play Spell Cards |
| 3 | `summoner` | Summoner | `career.monsters` | 150 / 1,000 / 4,000 / 12,000 | Play monsters |
| 4 | `effect-collector` | Engine Room | `career.effectmon` | 150 / 1,000 / 3,500 / 10,000 | Play Effect Monsters |
| 5 | `plain-and-proud` | Plain and Proud | `career.normalmon` | 25 / 100 / 400 / 1,000 | Play Normal Monsters |
| 6 | `fuser` | Melting Pot | `career.fusion` | 20 / 100 / 400 / 1,200 | Fusion Summon from your Extra Deck |
| 7 | `tuner` | In Tune | `career.synchro` | 20 / 100 / 400 / 1,200 | Synchro Summon from your Extra Deck |
| 8 | `stacker` | Stacked | `career.xyz` | 20 / 100 / 400 / 1,200 | Xyz Summon from your Extra Deck |
| 9 | `linker` | Linked Up | `career.link` | 20 / 100 / 400 / 1,200 | Link Summon from your Extra Deck |
| 10 | `rite` | By the Rite | `career.ritual` | 5 / 25 / 100 / 300 | Ritual Summon |
| 11 | `offering` | Heavy Offering | `career.tribute` | 10 / 50 / 200 / 600 | Tribute Summon |
| 12 | `damage-dealer` | Damage Dealer | `career.dealt` | 100,000 / 500,000 / 2,000,000 / 6,000,000 | Deal damage |
| 13 | `slow-burn` | Slow Burn | `career.burndmg` | 25,000 / 100,000 / 500,000 / 1,500,000 | Deal effect damage |
| 14 | `straight-shot` | Straight Shot | `career.direct` | 50 / 300 / 1,000 / 3,000 | Declare direct attacks |
| 15 | `wrecker` | Wrecking Crew | `career.battlekills` | 50 / 250 / 1,000 / 4,000 | Destroy monsters in battle |
| 16 | `victor` | Victor | `career.wins` | 10 / 50 / 250 / 1,000 / 2,500 | Win duels (T5: title:victor-legend only) |
| 17 | `well-met` | Well Met | `career.beaten` | 10 / 25 / 50 / 80 | Beat different duelists |
| 18 | `spotless-run` | Not a Scratch | `career.flawless` | 1 / 10 / 50 / 200 | Win without taking damage |
| 19 | `never-out` | Never Out | `career.comeback` | 1 / 10 / 30 / 100 | Win from 1,000 LP or less |
| 20 | `from-behind` | From Behind | `career.secondwins` | 10 / 40 / 150 / 500 | Win going second |
| 21 | `chain-maker` | Chain Maker | `career.links` | 250 / 1,500 / 6,000 / 18,000 | Add chain links |
| 22 | `bookworm` | Bookworm | `career.drawn` | 300 / 2,000 / 6,000 / 18,000 | Draw cards |
| 23 | `many-hands` | Many Hands | `career.owndeckswon` | 3 / 10 / 25 / 50 | Win with different decks of your own |
| 24 | `streaker` | On a Roll | `best.streak` | 5 / 10 / 20 / 40 | Win duels in a row |

Pool: 24 x (100 + 400 + 1,500) = **48,000 DP**, 24 Card Tokens, 24 titles (+ `victor-legend`), 24 posters. With 3.5:
**51,850 DP and 24 tokens, once per save.** A duel that crosses two tiers of a line pays both. No line reads DP,
packs, sales, cards or tokens owned, sets, stamps or bounties.

### 3.7 Titles (26)

At most 22 characters. Owned when its line reaches T3 (`victor-legend`: Victor T5; `marathoner`: Long Haul earned).

| Id | Text | Id | Text |
|---|---|---|---|
| `trapsmith` | Trapsmith | `straight-shot` | Straight Shooter |
| `spellwright` | Spellwright | `wrecker` | Wrecking Crew |
| `summoner` | Summoner | `victor` | Victor |
| `effect-collector` | Engine Room Regular | `victor-legend` | Shop Legend |
| `plain-and-proud` | Plain and Proud | `well-met` | Well Met |
| `fuser` | Melting Pot | `spotless-run` | Not a Scratch |
| `tuner` | In Tune | `never-out` | Never Out |
| `stacker` | Rank and File | `from-behind` | From Behind |
| `linker` | Linked Up | `chain-maker` | Chain Maker |
| `rite` | Keeper of Rites | `bookworm` | Bookworm |
| `offering` | Heavy Offering | `many-hands` | Many Hands |
| `damage-dealer` | Damage Dealer | `streaker` | On a Roll |
| `slow-burn` | Slow Burn | `marathoner` | Marathoner |

### 3.8 Trophy posters (24, ink only)

Earned at T4. `Card = 0`, drawn by `PosterView`'s ink-only branch. Listed in the Locker once the line reaches T3
(`HiddenUntil` is the Seen key `career-poster:<id>`, written at T3), so the Locker gains no 24 locked rows on day one.

| Id | Title | Tagline | Ink |
|---|---|---|---|
| `trapsmith` | Trapsmith | Three thousand traps, sprung | #8A3FB8 |
| `spellwright` | Spellwright | Six thousand spells, cast | #2F6FB8 |
| `summoner` | Summoner | Twelve thousand monsters on the field | #B8432F |
| `effect-collector` | Engine Room | Ten thousand effects, humming | #C8901E |
| `plain-and-proud` | Plain and Proud | A thousand plain monsters, no tricks | #8A8A80 |
| `fuser` | Melting Pot | Twelve hundred fusions | #7A4FB8 |
| `tuner` | In Tune | Twelve hundred synchros | #2F9AA8 |
| `stacker` | Stacked | Twelve hundred Xyz | #3F3F8A |
| `linker` | Linked Up | Twelve hundred links | #2F8A5A |
| `rite` | By the Rite | Three hundred rituals, done properly | #5A3F8A |
| `offering` | Heavy Offering | Six hundred tributes | #8A5A2F |
| `damage-dealer` | Damage Dealer | Six million damage, give or take | #B82F4F |
| `slow-burn` | Slow Burn | A million and a half, a point at a time | #D9733F |
| `straight-shot` | Straight Shot | Three thousand direct attacks | #C83F3F |
| `wrecker` | Wrecking Crew | Four thousand monsters broken in battle | #6A6F78 |
| `victor` | Victor | A thousand wins at Gus's tables | #1F8A5A |
| `well-met` | Well Met | Eighty duelists beaten | #2F6FB8 |
| `spotless-run` | Not a Scratch | Two hundred flawless wins | #3FB8A8 |
| `never-out` | Never Out | A hundred wins from the brink | #B8862F |
| `from-behind` | From Behind | Five hundred wins going second | #4F8A3F |
| `chain-maker` | Chain Maker | Eighteen thousand chain links | #5A6F8A |
| `bookworm` | Bookworm | Eighteen thousand cards drawn | #8A6A3F |
| `many-hands` | Many Hands | Fifty decks of your own, all winners | #B85A8A |
| `streaker` | On a Roll | Forty wins in a row | #C8A24A |

## 4. The rules

### 4.1 Repeat pay (exact)

Computed once per counted win, after the first-time earnings, from the recorded `DuelReward` and the `rule:` lines
(5.1; defaults in brackets):

```
eligible = in-duel accomplishments met this duel that were first earned in an earlier duel and have a repeat:
           reward (a first earning this duel pays in full and takes no slot)
w        = reward.WinDp      // the win's DP under circuit, tag, guest, cup, final or ladder; first-win bonus and
                             // loaner half in, prize out; 0 for Locals, alley, No Limits, the Road, draws, losses
half     = floor(w / share / unit) * unit       // share [2], unit [25]: half of w in 25s
if (!rules.RepeatRematches && !reward.FirstWin) half = 0   // `repeat-rematches no`: a match already won pays none
repeat   = min(slots * unit, half, unit * eligible)        // slots [3]: at most 75 a duel
```

That is the whole rule. It doesn't read the level, the duel's level-ups, the duel's EXP or the mode beyond `w`. The
repeat DP is one `Earn(Ledger.AccomplishRepeat, repeat)`; every met repeat accomplishment counts a time whether or not a
slot paid it.

| Win | w | Repeat at most | DP a duel, win + repeat |
|---|---|---|---|
| First win, any band (350-2,675), Library first win (800), Ladder first climb (800) | 350+ | 75 | w + 75 |
| Loaner first win, Beginner (175) | 175 | 75 | 250 |
| Rematch, guest rematch, Library repeat, Ladder repeat (levels pay tokens only) | 150 | 75 | 225 |
| Loaner rematch | 75 | 25 | 100 |
| Champion-rate first win, any level (levels pay DP below 99) | 188-797 | 75 | 263-872, plus level-up DP |
| Locals, alley, No Limits, the Road, draw, loss, concession, quit | 0 | 0 | unchanged |

### 4.2 First-time and tiers

- An in-duel accomplishment's first reward pays once per save. `acc <id>` keeps its times and first date; New Game+
  keeps it.
- A career tier pays once when the line's value first reaches it; the value is read after this duel's counts.
- Tokens: `profile.Tokens += n` (as every token grant today; no ledger). Titles and posters are owned by the tier
  record; nothing else is stored for them.
- Accomplishments grant no EXP.

### 4.3 On a Roll (the streak)

- A counted win extends the current streak, except a repeatable-rate win in circuit, tag, guest, cup, final or Ladder
  (`!reward.FirstWin || reward.Champion`): it neither extends nor breaks it. So New Game+ re-wins (champion rate, or
  first-lap rate with the prize paid) never extend it: the New Game+ case is closed.
- Locals, alley, No Limits and Road wins extend it (entry, stake or strike bound each).
- Every counted loss breaks it: concessions, quits and rematch losses included. A draw keeps it.
- The best is `careerbest streak`; the On a Roll line reads it.

### 4.4 Many Hands (own decks that won)

On a win with an own deck (`!context.Loaner`), the deck counts when its main deck (base codes) differs by **10 or more
cards** from every deck already in `careerhand`: `diff(a, b) = max(|a|, |b|) - |a ∩ b|` (multiset intersection). A
rename, a 9-card change or a reload counts nothing.

### 4.5 Story triggers

| Trigger | Raised | Scene |
|---|---|---|
| `scorebook` | the first accomplishment of the save, or the third counted duel if none came first; once | `scorebook` |
| `accomplish:<id>` | an accomplishment's first earning or a line's first tier | none yet (secrets use it) |
| `careertrophy` | the save's first T4 | `scorebook-trophy` |
| `careerbackfill` | an old save's first load, when the back-fill paid anything | `scorebook-memory` |

## 5. The data file: `campaign/accomplishments.txt`

### 5.1 Format (the file's own header, written by part B)

```
# Duel Circuit: accomplishments (docs/dev/CAREER-SPEC-2026-12-01.md). Stat keys are fixed in code
# (DuelStats.Keys, CareerStats.Keys); everything that pays is here. Ids are permanent: saves record them. LF only.
#   rule: <name> <value>                repeat-unit 25 | repeat-slots 3 | repeat-share 2 (half the win's DP; 6 = a
#                                       sixth) | repeat-rematches yes (no: a match already won pays no repeat)
#   acc: <id> | <scope> | <name>        scope: duel | day | week | career. Name at most 32 characters
#   text: <line>                        the one-line condition the player reads, at most 70 characters
#   need: <check> [<check>...]          all must hold. <key><op><n> with op >= <= ==, or a flag: won | second | tag
#                                       | own (no loaner, lent or rental deck) | mode:<mode>. A bare key is this
#                                       duel's value; career.<key> a career total; best.<key> a best;
#                                       day.<key> / week.<key> the calendar's buckets
#   count: <value>                      career only: what the tiers read (career.<key> or best.<key>)
#   tiers: <n>, <n>, ...                career only: thresholds, ascending
#   pays: <reward>... [; <reward>...]   duel: the first earning; career: one group per tier, ";" between tiers.
#                                       reward: dp:<n> | tokens:<n> | title:<id> | poster:<id> | album:<id> | scene:<id>
#   repeat: dp:<n> | none               duel only; default none; paid under the rule: lines
#   tag: yes                            counts in tag duels (default: one-on-one only)
#   days: mon,tue,... | any             day scope only: weekdays it can be offered
#   hidden: <hint> | <where>            a secret: not listed until found
#   title: <id> | <text>                a plate title, at most 22 characters
#   poster: <id> | <title> | <tagline> | <#RRGGBB>   a trophy poster: ink only, no card
# Modes for mode:: circuit tag guest cup final locals ladder alley bracket road.
# day, week and hidden are parsed and checked but never offered until the calendar and secrets ship.
```

### 5.2 Content

The file holds, in this order: the four `rule:` lines (values in the header), the 26 `acc:` blocks of 3.5, the 24
blocks of 3.6, the 26 `title:` lines of 3.7 and the 24 `poster:` lines of 3.8. No day, week or hidden entry. Samples:

```
rule: repeat-share 2

acc: knockout | duel | Knockout Blow
text: Win after landing one hit of 8,000 damage or more
need: won bighit>=8000
pays: dp:250
repeat: dp:25

acc: victor | career | Victor
text: Win duels
count: career.wins
tiers: 10, 50, 250, 1000, 2500
pays: dp:100; dp:400; tokens:1 title:victor; dp:1500 poster:victor; title:victor-legend

title: victor-legend | Shop Legend
poster: victor | Victor | A thousand wins at Gus's tables | #1F8A5A
```

### 5.3 Checks the parser makes (reported in `Problems`, never thrown; `--career-test` step 1 fails on any)

Unknown key, flag or mode; `count:` missing or on a non-career entry; tiers not ascending or not matching the `pays:`
groups; `repeat:` on a non-duel entry; a reward naming an unknown title or poster, or a scene `story.txt` lacks; a day
entry without `days:` or `days:` elsewhere; a `dp:` reward on a `hidden:` entry; duplicate ids; a name, text or title
over its length; a rule out of range (unit 5-100, slots 0-5, share 1-12); an unknown rule name. A missing file gives
`Accomplishments.Empty`: nothing counts, nothing pays, nothing else changes.

### 5.4 What the calendar must provide later

```csharp
public interface IGameCalendar
{
    bool Running { get; }      // false today (NullCalendar.Instance): day and week entries are absent everywhere
    int Day { get; }           // in-game day since the save began, 0-based, never goes back
    int Week { get; }          // the week id (Day / 7 unless the calendar says otherwise)
    int Weekday { get; }       // 0 Monday .. 6 Sunday, for days:
    event Action<int, int>? DayStarted;   // (old Day, new Day), raised only between duels, after a result is saved
}
```

The Career relies on these rules, which the calendar owns: a duel belongs to the day it **started** on; a day never
changes mid-duel; days pass only through play, never by a free button; which daily is offered is a pure function of
(`Collection.Salt`, `Day`), so a reload never rerolls; a week takes at least 30 counted duels, so the economy's
1,500 DP weekly cap stays at or under 50 DP a duel. On `DayStarted` the Career closes the day bucket (and the week's
when `Week` changed). The calendar ticket adds: `Ledger.AccomplishDay`/`AccomplishWeek`, the `accday <id> <day>` and
`accweek <id> <week>` save lines, `careerday`/`careerweek` bucket lines, the 15 entries and their `--arbitrage` K12.

## 6. Save format and migration

### 6.1 New lines (an older build ignores every one: `Profile.Load`'s `default:` skips unknown keys)

Free text is always last. Opponents are character ids, never names. Dates are `yyyy-mm-dd`.

| Line | Meaning |
|---|---|
| `careersince <date>` | the first day counted (a new save: its start; an old save: its first load) |
| `careerbf 1 <keys>` | the back-fill ran (once); `<keys>`: comma list of keys filled from memory, or `-` |
| `career <key> <value>` | a career total (section 3.2, scope C), only when non-zero |
| `careerbest <key> <value> <date> <cycle> <mode> <opponent id or -> <deck name>` | a best |
| `careercard <code> <plays> <finishes>` | the card table, one line a card |
| `careerdeck <duels> <wins> <loaner 0/1> <hash> <deck name>` | the deck table; hash is FNV-1a of the sorted main deck |
| `careerhand <date> <code,code,...> <deck name>` | a deck Many Hands counted, its main deck as base codes |
| `careerpartner <id> <duels> <wins>` | tag duels per partner |
| `acc <id> <times> <first date> <tier>` | an accomplishment: times earned (duel scope) or tier reached (career) |
| `title <id>` | the title you wear (none: no line). Its own key: `plate` is the binder engraving plates |

Written by `CareerStats.Write(sb)` right after `Road.Write(sb)`; read in `Profile.Load`'s `default:` branch for keys
starting with `career`, and by two new cases, `acc` and `title`. No new key clashes with an existing `case` (checked
against `Profile.Load` and `ReadAlley`). **A default `CareerStats` writes nothing,** so a save with no Career data that
nobody back-fills re-saves byte-identical (the harness loads without back-filling).

### 6.2 New saves, New Game+, Start over

- `Profile.New` sets `Career.BackfillDone = true` and `Career.Since` to the save's start, so a new save never looks
  old. Saves built with `new Profile()` (harness, checks) are "old" until `Backfill` runs; only the app runs it, at load.
- `Profile.NewGamePlus` leaves `Career` alone: totals, bests, tables, `acc`, `title` all stay.
- "Start over" copies the save to a dated backup and starts a `Profile.New` save (`careerbf 1`). Restoring a backup
  from before this feature pays its back-fill once on its own first load. No DP crosses saves.

### 6.3 The one-time back-fill

`Accomplishments.Backfill(profile)`, called by the app at load (beside `CatchUpUnlocks`), does nothing when
`BackfillDone`. Otherwise, once:

1. `wins` = the sum of `Profile.Wins`; `losses` = the sum of `Profile.Losses`; `duels` = `wins + losses`. All three
   approximate (a tag win adds one against each opponent; tag losses aren't kept). The Scorebook marks them "from
   Gus's memory". Everything else starts at 0. `beaten` needs no back-fill (read live). Many Hands starts at 0.
2. `Since` = today; `BackfillDone = true`; `careerbf 1 wins,losses,duels`.
3. Every career tier now met (Victor from `wins`, Well Met from `beaten`) is recorded and paid: DP under
   `Ledger.AccomplishBackfill`, tokens, titles, posters; `careerbackfill` raised when anything paid.
4. The caller saves.

Idempotent by `careerbf`. Loading the same old save twice pays once (the second load finds the line). Examples (the
economy's reads of real saves, read only): the owner's mid-campaign save, 38 wins and 32 beaten: Victor T1, Well Met
T1-T2, **600 DP**. A QA champion save, 207 and 81: Victor T1-T2, Well Met T1-T4, **2,500 DP, 1 token, a title, a
poster**.

## 7. The economy: ledger, proof, loops

### 7.1 Ledger kinds (in `Ledger`, sources block)

```csharp
/// <summary>Accomplishments (docs/dev/CAREER-SPEC-2026-12-01.md), sources only: an in-duel one's first earning, its
/// repeat pay (4.1), a career tier crossed in play, and the tiers an old save's one-time back-fill met.</summary>
public const string AccomplishDuel = "accomplish.duel", AccomplishRepeat = "accomplish.repeat",
    AccomplishCareer = "accomplish.career", AccomplishBackfill = "accomplish.backfill";
```

`LedgerCheck`'s scripted mix gains one counted win that earns a first-time, a repeat and a tier, and one back-fill, so
all four are in `wantSources`.

### 7.2 Why nothing is DP-positive

- The feature adds only sources. No accomplishment or line reads DP spent, packs, sales, cards or tokens owned, sets,
  stamps or bounties (K8), so no buy-sell loop can move one.
- First-times and tiers pay once per save: a fixed pool of 51,850 DP and 24 tokens. New Game+ and "Start over" can't
  re-earn it (K6, 6.2).
- Repeat pay is at most 75 a duel and at most half the win's own DP, and it needs a win of a win kind. It rides a farm
  the economy already pays and raises its DP a duel by 75 at most; it can't turn a loop that spends into one that gains
  (K1, K13-K15).
- Concessions and quits count no plays and pay nothing (K4).
- Tokens from tiers trade for cards added at paid 0 (`Collection.Add` from the Trader), which sell for 0 (K11).

**Nothing becomes DP-positive in the buy/sell sense:** no new sink, no new sale, and no accomplishment reads anything a
purchase or a sale changes. `--arbitrage`'s buy -> sell verdicts don't move.

### 7.2.1 What the farms pay now (decision 2: repeat at every level)

By hand from `Leveling`, `ChampionWinDp` and the check's rates. "Full" is 3 eligible repeats a win (75); "measured" the
economy's 2.16 a win (about 54). Duels an hour are estimates: 12 for a fast farm, 6 for normal play.

| Loop | Today, a duel | Now, a duel (full / measured) | Now, an hour (full) | Today, an hour |
|---|---|---|---|---|
| Rematch farm, weakest opponent (levels pay tokens) | 150 | 225 / 204 | about 2,700 (12/h) | 1,800 |
| Loaner rematch | 75 | 100 | about 1,200 | 900 |
| New Game+ early farm, level 20 | 273 | 348 / 327 | about 4,180 | 3,280 |
| New Game+ early farm, level 40 | 268 | 343 / 322 | about 4,120 | 3,220 |
| New Game+ early farm, level 60 | 267 | 342 / 321 | about 4,100 | 3,200 |
| New Game+ early farm, level 99 | 188 | 263 / 242 | about 3,160 | 2,260 |
| Champion lap (about 210 duels, 104 first wins) | 324-348 (68,000-73,000 a lap) | 350-385 (73,600-80,800 a lap: +5,600 measured, +7,800 full) | about 2,100-2,300 (6/h) | about 2,000 |

The early farm is the Beginner Circuit's 3 first wins at the champion rate (188 each) plus a third of the lap's level-up
DP (450 EXP a lap at the level's DP per EXP: 0.568, 0.536, 0.524, and 0 at 99). Repeat pay doesn't read the level, so
the farm is today's plus 75 at every level.

**Plainly:** the post-game's best DP an hour is now the New Game+ early farm, about 4,100 an hour below level 99, about
twice a champion lap; next the rematch farm, about 2,700. Both fall under the owner's principle (a bit of farming is
fine; DP freedom to experiment). A pre-existing finding, not this feature's: below about level 4 the early farm already
passes 300 a duel today in level DP (level 3: about 308; now about 383).

**Budget** (the check's recomputation, which had no ceiling, so it applies as written; estimates, not simulated):

| Stage | Accomplishments add (DP) | Share of that stage's DP |
|---|---|---|
| First lap (about 210 duels) | about 19,500 | about 6.5% of about 300,000 |
| Each champion lap | about 10,600 (about 2,800 tiers and first-times, 5,600-7,800 repeat) | about 15% of 68,000-73,000 |
| Long post-game, to about 1,000 duels | about 31,000 | about 18% of about 175,000 |
| Deep tail, 1,000-2,000 duels | about 67,000 | about 45% of about 150,000 |
| Fixed lifetime pool (every first-time and tier) | 51,850 and 24 tokens | once per save |

### 7.3 `--arbitrage` loops: new part `Arbitrage.Career.cs`, `--only Career`

Every loop runs on the engine (`Accomplishments.AfterDuel` with a hand-built `DuelStats`, the real `Circuits.Record`
and friends), prints its per-duel DP, and fails the run when off. "Full stats" meets every accomplishment that can be
met together.

**The bound (decision 2).** The 300 DP a duel cap stays exactly as it is for every loop that doesn't run the Career:
`Arbitrage.cs` (the cleared-cup and Locals level-up checks), `Arbitrage.Ladder.cs`, and JAK-31's `Arbitrage.Champions.cs`
(C1: the early farm pays exactly 3 x `ChampionWinDp` a lap; C2: a champion lap pays at most `ChampionLapCeiling`, 80,000,
of circuit + tag + prizes, with `other == 0`; C3: no sink). Those numbers don't change, and that file isn't edited. The
Career's loops enforce instead: **a loop's DP a duel with the Career <= the same loop's DP a duel without it + 75**, and
on every win `accomplish.repeat == min(75, floor(w / 50) * 25, 25 x eligible)`. Each K loop runs on twin profiles (same
seed, same steps), one without `AfterDuel`, and compares. Why this bound: the owner accepted farming bounded by the bonus
itself, and 75 is the bonus's own cap. An absolute 300 would fail by design (the early farm is 343 at level 40) and would
say nothing about this feature. Loops whose level-ups pay tokens only (rematches) still land under 300 (225).

| # | Loop | Expected |
|---|---|---|
| K1 | Clear the Beginner Circuit; 200 rematch wins at match 0, full stats, at levels 40 and 99 | `accomplish.repeat` = 75 x 200 at both levels; no other `accomplish.*` after the first duel; exactly 225 a duel (the twin's + 75) |
| K1b | K1 with `rule: repeat-rematches no`, then with `rule: repeat-share 6` | 150 and 175 a duel |
| K2 | One first win in each band, own and loaner; one Library first win; a Ladder first climb | repeat = min(75, half) each (75 everywhere, loaner Beginner 75); first-times once in full |
| K3 | 200 loaner rematches | repeat 25 each; 100 a duel |
| K4 | 200 concessions and 200 quit-settled losses (`LiveDuels.Settle`) with full stats passed in | `accomplish.*` = 0; only `duels`, `losses`, `conceded`/`left` and deck duels move; no tier; streak 0 |
| K5 | A Locals title run, an alley stake win, an Alley Brawl win, a No Limits win, a Road win, a draw, a loss, each twice, full stats | repeat 0 everywhere; first-times on the first only; a Locals entry stays DP-negative |
| K6 | Earn every first-time, cross tiers; New Game+; repeat every duel; a champion lap | no new `accomplish.duel`, `.career` or `.backfill` |
| K7 | Load a fixture old save (no career lines, 38 wins, 32 beaten) twice through `Backfill` | `accomplish.backfill` = 600 after the first, unchanged after the second; `careerbf` written |
| K8 | Static data check | no key from the spending set is a stat key; no `dp:` on a hidden entry; `repeat: none` on the nine; every amount equals 3.5-3.6; rules at their defaults |
| K9 | Win with a deck, its rename, a 9-card variant, a 10-card variant | Many Hands counts 1, 1, 1, 2 |
| K10 | A 3-win streak, then 50 rematch wins and 50 champion-rate wins | best streak 3; a loss then sets current to 0 |
| K11 | Grant 2 tokens through a tier; trade both; sell both cards | DP back 0 |
| K13 | The New Game+ early farm (Beginner, New Game+, again) for 30 laps at levels 20, 40, 60 and 99, full stats | `accomplish.repeat` = 75 a win at every level; DP a duel (circuit + level-up + `accomplish.*`) equals the twin's + 75 after the first lap's first-times: about 348 / 343 / 342 / 263 |
| K14 | Three champion laps at levels 40 and 99, full stats, on its own profiles (not `Arbitrage.Champions`' C2) | circuit + tag + prizes identical to the twin's (so still at most 80,000 a lap); `accomplish.repeat` = 75 x 104 = 7,800 a lap at both levels; nothing else under `accomplish.*` after the first lap |
| K15 | Sweep: every win kind x own/loaner x level 20/40/60/99 x eligible 0-5 | repeat equals the 4.1 formula; never above 75 or half of w; identical at every level |

### 7.4 The concede loop ticket: interaction and order

- **Today:** a concession pays 50 DP, EXP and DP-paying level-ups in a match not yet won (check section 7). Quitting
  the app does the same through `LiveDuels.Settle`.
- **This feature adds nothing to it:** a concession or quit counts `duels`, `losses`, `conceded`/`left` and the deck's
  duels; no plays, bests, accomplishments or tiers; no line counts losses. K4 proves it.
- **The ticket** gives `Circuits.Record`, `RecordTag`, `Library.Record`, `RecordFinal` and `GuestList.Record` a
  `conceded` flag (0 DP, 0 EXP), set from `DuelRunner.Result.Reason` and by `LiveDuels.Settle`.
- **Files both touch:** `Profile.cs` (`Record`, `RecordTag`), `Library.cs`, `Guests.cs`, `LiveDuels.cs`
  (`Settle`'s parameters), `DuelController.cs` (the result paths), `Arbitrage.cs`.
- **Order (owner decision 10):** JAK-31 is committed, then the concede ticket (small, it closes a live 6,900 DP an hour
  loop, and it sets the `Settle` and `Record` signatures), then this feature. If this feature lands first, nothing
  breaks: the ticket must keep the `WinDp` lines and `Settle`'s `career` parameter.

## 8. Parts

All engine code in namespace `Ygo.Engine.Campaign`, folder `src/Ygo.Engine/Campaign/`, C# 9, netstandard2.1. Each new
`.cs` under `src/Ygo.Engine/` or `unity/` needs a two-line `.cs.meta` with a new 32-hex guid. Parts may **add**
members; changing or dropping a listed one must be said in the report.

| Part | Agent (model) | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose (Opus) | new `DuelStats.cs`, `CareerStats.cs`, `Accomplishments.cs`, `GameCalendar.cs` (+ `.meta`); edits in `Profile.cs` (`Ledger` constants, `Profile.Career`, Save/Load, `New`, `DuelReward.WinDp` and its setter in `Circuits.Record`/`RecordTag`), `Guests.cs`, `Library.cs`, `Ladder.cs` (the setter only), `LiveDuels.cs` (`Settle`'s `career` parameter), `Posters.cs` (the career provider), `Story.cs` (trigger doc), `src/Ygo.Engine/Constants.cs` (three `CardType` bits, a `Reason` class) |
| **B** data and lines | general-purpose (Sonnet) | new `campaign/accomplishments.txt`; `campaign/story.txt` (one appended block and the header's trigger lines) |
| **C** harness | general-purpose (Opus) | new `src/Ygo.Harness/CareerProbe.cs`, `CareerTest.cs`, `Arbitrage.Career.cs`; edits in `Program.cs` (flags), `Arbitrage.cs` (register, `--only Career`), `LedgerCheck.cs` (four kinds, the mix), `CampaignTest.cs` (`TriggerOk`, `CareerTest` as a section) |
| **D** Unity: wiring, results, Locker, plate, back-fill | Unity Architect (Opus) | new `DuelController.Career.cs`, `DuelController.CareerCheck.cs`, `CampaignState.Career.cs` (+ `.meta`); edits in `DuelController.cs`, `DuelController.Guests.cs`, `.Ladder.cs`, `.Alley.cs`, `.Brackets.cs`, `.Road.cs`, `CampaignState.cs`, `CampaignState.LiveDuel.cs`, `CampaignState.Alley.cs`, `CampaignState.Road.cs`, `CampaignScenes.cs`, `CampaignScreen.cs`, `BoardView.cs`, `BoardView.Panel.cs`, `MenuScreens.cs` |
| **E** Unity: the Scorebook | Unity Architect (Opus) | new `ScorebookScreen.cs`, `ScorebookScreen.Career.cs`, `ScorebookScreen.List.cs`, `DuelController.ScorebookCheck.cs` (+ `.meta`) |

**Order.** After JAK-31 is committed (and, by default, the concede ticket):
1. A, B and C start together. C's first deliverable is `--career-probe` (8.3), within about 2 hours; A builds the
   data model, parser, rules and save first and writes `DuelStats`' message rules last, after the probe's report.
2. C builds `--career-test` and the loops against 8.1, retrying until A compiles.
3. D and E start when `--career-test` steps 1 and 5-12 pass (Unity compiles the engine package). E creates
   `DuelController.ScorebookCheck.cs` with an empty `ScorebookCheck(string folder)` coroutine on its first hour, so D's
   registration line compiles.
4. One Unity at a time: before any batch build or app run, `mkdir build/.unity-lock` (retry every 30 s); `rmdir` it
   right after; never hold it while editing.
5. Review (Code Reviewer, Opus), one fix round, evidence (Evidence Collector, Opus), docs (Technical Writer, Sonnet).

### 8.1 Part A: the shared interface (exact signatures)

```csharp
// ---------------- Constants.cs (Ygo.Engine) ----------------
public static class CardType { /* existing */ public const uint Continuous = 0x20000, Equip = 0x40000, Field = 0x80000; }
public static class Reason { public const uint Destroy = 0x1, Release = 0x2, Material = 0x8, Summon = 0x10, Battle = 0x20,
                             Effect = 0x40, Ritual = 0x100000; }   // ocgapi_constants.h REASON_*

// ---------------- Profile.cs ----------------
public static class Ledger { public const string AccomplishDuel = "accomplish.duel", AccomplishRepeat = "accomplish.repeat",
                             AccomplishCareer = "accomplish.career", AccomplishBackfill = "accomplish.backfill"; }
public sealed class DuelReward
{
    /// <summary>The win's DP under its win kind (circuit, tag, guest, cup, final, ladder): first-win bonus and loaner
    /// share in, prize out. 0 for a loss, a draw and every other mode.</summary>
    public int WinDp;
}
public sealed class Profile { public CareerStats Career = new CareerStats(); }
// Set WinDp = reward.Dp - prize on a win in: Circuits.Record, Circuits.RecordTag,
// GuestList.Record, Library.Record, Library.RecordFinal, Ladder.Record. Nothing else in them changes.

// ---------------- LiveDuels.cs ----------------
public sealed class LiveSettlement { public CareerResult? Career; }
public static LiveSettlement? Settle(Profile profile, Circuits circuits, Library library, GuestList guests,
    CardUnlocks? unlocks = null, Matchups? matchups = null, Func<string, string>? nameOf = null,
    Campaign.Ladder? ladder = null, Accomplishments? career = null);
// After unlocks?.AfterDuel: career?.AfterDuel(profile, null, <context: mode from the kind, End = Left, Winner = 1,
// Reward = s.Reward, Opponent, Loaner, Tag>), kept on s.Career.

// ---------------- Posters.cs ----------------
public static Func<Profile, IEnumerable<Poster>>? CareerPosters { get; set; }   // set by Accomplishments.Load
// AllFor(profile) = All, then CareerPosters(profile), then ForSets(profile); Find(id, profile) searches all three.

// ---------------- GameCalendar.cs ----------------
public interface IGameCalendar { /* section 5.4 */ }
public sealed class NullCalendar : IGameCalendar { public static readonly NullCalendar Instance; /* Running false */ }

// ---------------- DuelStats.cs: the observer beside the tally ----------------
public sealed class DuelStats
{
    /// <param name="tally">This duel's tally (hand-built in tests): bighit, turndmg, turnsummons, turns, first, taken
    /// and the finisher are read from it, so the results' chips and the Career agree.</param>
    /// <param name="youActive">Tag duels: true while you are your team's active member; null in a one-on-one duel.</param>
    public DuelStats(DuelTally tally, ICardDataProvider? cards = null, Func<bool>? youActive = null);
    public readonly DuelTally Tally;
    public bool IsTag { get; }
    // Your plays (tag: while you are active). Public fields, so a test builds one by hand.
    public int Monsters, EffectMonsters, NormalMonsters, Spells, Traps, MonsterEffects, Summons, SpecialSummons,
               Tribute, Ritual, Fusion, Synchro, Xyz, Link, Links, Drawn, ExtraDraws, MostExtraDrawsInATurn,
               Direct, Attacks, BattleKills, MostBattleKillsInATurn;
    public int[] SpellKinds = new int[6];   // normal, quick, continuous, equip, field, ritual
    public int[] TrapKinds = new int[3];    // normal, continuous, counter
    public Dictionary<uint, int> Plays = new Dictionary<uint, int>();   // base code -> plays this duel
    // The duel's (tag: the team's).
    public int Dealt, BattleDamage, EffectDamage, Paid, Gained, LowestLpDamage = 8000, BiggestGap, LongestChain;
    public bool YouFinished;
    public int ExtraKinds { get; }
    public void Observe(byte[] message);    // subscribe to DuelRunner.MessageReceived after the tally and the TagSeats
    public static IReadOnlyList<string> Keys { get; }   // every per-duel key of 3.2 (P scope)
    public int Value(string key);           // a per-duel key's value (tally keys included); unknown key: throws
}

// ---------------- CareerStats.cs: the saved record ----------------
public sealed class CareerBest { public string Key = "", Date = "", Mode = "", Opponent = "", Deck = ""; public int Value, Cycle; }
public sealed class CareerDeck { public string Name = ""; public uint Hash; public int Duels, Wins; public bool Loaner; }
public sealed class CareerHand { public string Date = "", Name = ""; public List<uint> Main = new List<uint>(); }
public sealed class AccRecord { public string Id = "", First = ""; public int Times, Tier; }
public sealed class CareerStats
{
    public const string Prefix = "career";
    public DateTime? Since; public bool BackfillDone; public List<string> FromMemory = new List<string>();
    public Dictionary<string, int> Totals { get; }                  // career <key> <value>
    public Dictionary<string, CareerBest> Bests { get; }            // careerbest
    public Dictionary<uint, (int plays, int finishes)> Cards { get; }
    public Dictionary<string, CareerDeck> Decks { get; }            // by deck name
    public List<CareerHand> Hands { get; }
    public Dictionary<string, (int duels, int wins)> Partners { get; }
    public Dictionary<string, AccRecord> Earned { get; }            // acc
    public string Title = "";                                       // title
    public static IReadOnlyList<string> Keys { get; }               // every C key of 3.2
    public int Total(string key);
    public bool IsDefault { get; }                                  // true: Write appends nothing
    public void Write(StringBuilder sb);
    public bool ReadLine(string key, string[] parts, string rest);  // career*, acc, title; false: not one of ours
}

// ---------------- Accomplishments.cs: data, rules, the entry point ----------------
public enum AccScope { Duel, Day, Week, Career }
public enum CareerMode { Circuit, Tag, Guest, Cup, Final, Locals, Ladder, Alley, Bracket, Road }
public enum DuelEnd { Natural, TurnCap, YataLock, Conceded, Left }
public sealed class DuelContext
{
    public CareerMode Mode; public DuelEnd End;
    public int Winner;                      // 0 you, 1 them, 2 a draw
    public string Opponent = "", Partner = "";   // character ids; tag: the lead opponent and your partner
    public bool Tag, Loaner;                // Loaner: a loaner, lent or rental deck
    public string DeckName = "";
    public IReadOnlyList<uint> MainDeck = Array.Empty<uint>();   // base codes, for the deck table and Many Hands
    public DuelReward? Reward;              // the recorded result; null for the Road and settled alley stakes
    public DateTime When = DateTime.Now;
    public static DuelEnd EndOf(int runnerReason);   // DuelRunner.Result.Reason -> DuelEnd (0: Natural)
}
public sealed class AccReward { public string Kind = "", Id = ""; public int Amount; }   // dp tokens title poster album scene
public sealed class AccDef
{
    public string Id = "", Name = "", Text = "", Count = "", HiddenHint = "", HiddenWhere = "";
    public AccScope Scope; public bool Tag, Hidden;
    public IReadOnlyList<string> Need; public IReadOnlyList<int> Tiers; public IReadOnlyList<IReadOnlyList<AccReward>> Pays;
    public IReadOnlyList<AccReward> Repeat; public IReadOnlyList<string> Days;
}
public sealed class TitleDef { public string Id = "", Text = ""; }
public sealed class AccRules { public int Unit = 25, Slots = 3, Share = 2; public bool RepeatRematches = true; }
public sealed class AccEarned { public AccDef Def; public int Tier; public bool First, Backfill; public List<AccReward> Rewards; }
public sealed class CareerResult
{
    public List<AccEarned> Earned = new List<AccEarned>();   // first-times, repeats (First false), tiers
    public int FirstDp, RepeatDp, CareerDp, BackfillDp, Tokens;
    public List<string> NewBests = new List<string>();       // keys of 3.3 that this duel set
    public List<string> Events = new List<string>();         // story triggers of 4.5
    public int Dp => FirstDp + RepeatDp + CareerDp + BackfillDp;
}
public sealed class Accomplishments
{
    public const string FileName = "accomplishments.txt";
    public static readonly Accomplishments Empty;
    public IReadOnlyList<AccDef> All { get; }  public IReadOnlyList<TitleDef> Titles { get; }
    public IReadOnlyList<Poster> Posters { get; }  public AccRules Rules { get; }  public IReadOnlyList<string> Problems { get; }
    public static Accomplishments Parse(string text, Func<string, bool>? sceneExists = null);
    public static Accomplishments Load(string campaignDir, Func<string, bool>? sceneExists = null);  // sets Posters.CareerPosters
    /// <summary>The one entry point after a duel settles; outside Circuits.Record. Null stats (a concession, a quit, a
    /// settled stake) count only the result. Pays through Profile.Earn with the four kinds; the caller saves.</summary>
    public CareerResult AfterDuel(Profile profile, DuelStats? stats, DuelContext context, IGameCalendar? calendar = null);
    public CareerResult Backfill(Profile profile);                       // 6.3; idempotent
    public int RepeatPay(DuelReward reward, int eligible);               // 4.1 alone; reads no level
    public int Value(Profile profile, string key);                       // career.<key>, best.<key>, beaten, owndeckswon
    public (int tier, int value, int next) Progress(Profile profile, AccDef line);
    public IReadOnlyList<AccDef> Listed(Profile profile, IGameCalendar? calendar = null);  // what the list shows
    public int FoundSecrets(Profile profile, AccScope scope);
    public IReadOnlyList<TitleDef> TitlesOwned(Profile profile);
    public bool WearTitle(Profile profile, string? id);                  // owned only; null takes it off
    public string? TitleText(Profile profile);                           // the worn title's text, if still owned
}
```

**Rules of the model**

- `AfterDuel` order: count the result (duels, wins/losses/draws, conceded/left, first/second, loaner, tag, deck and
  partner tables, streak); stop there when `End` is `Conceded` or `Left` or stats are null; else add plays (your plays
  always, team numbers to the Tag section in a tag duel), the card table, bests (one-on-one only), Many Hands; then
  in-duel accomplishments (wins only) with first-time pay; then repeat pay; then career tiers; then events.
- Every DP move is `profile.Earn(<one of the four kinds>, n)`. No `Spend`, no direct `Dp` write, no EXP (C's guard).
- Tag duels: `youActive` decides "your plays"; team numbers never reach the bests or the one-on-one totals.
- The card table and Many Hands use base codes (`Banlist.BaseCode`); the caller passes `MainDeck` already resolved.
- `Load` failing to find the file returns `Empty`; `Parse` reports, never throws.

### 8.2 Part A notes

- `DuelStats` follows `DuelTally`'s style: raw readers for `LpUpdate`, `ChainSolving`, `Set` 54 and `PosChange` 53
  (`DuelEvent` doesn't parse the last two), `DuelEvent.Parse` for the rest. Keep a last-known place and face per
  (controller, location, sequence) from `Move`, `Set` and `PosChange` for rows 5-6 and 13.
- Settle each item of 15.1 from the probe before writing that rule; say in the report which way each went.
- `Profile.Load`: two cases (`acc`, `title`) and, in `default:`, `key.StartsWith(CareerStats.Prefix)` beside the
  Road's prefix test. `Profile.Save`: `Career.Write(sb)` after `Road.Write(sb)`.
- `Posters.cs`: the career posters come from the data (`Posters.CareerPosters`), `Card = 0`, `HiddenUntil =
  "career-poster:<id>"`, `Earned` = the line's tier is 4. `Posters.All[^1]` stays `midnight-bill`.
- `Story.cs`: document the four triggers of 4.5 where the others are documented.

### 8.3 Part C notes (harness)

- **`--career-probe [--games N] [--seed S]`** (first, about 2 hours): N seeded CPU duels (default 12: 8 one-on-one
  over a trap deck, a ritual deck, an Xyz deck and a Link deck; 4 tag), logging message order around the cases of
  15.1. Prints one verdict line a question with counts. Read only: it changes no engine file.
- **`--career-test [--break step,...]`** (also a section of `--campaign-test`). Each step states its rule and fails
  when it is broken; `--break` feeds the step the broken rule's expectation (names in `CareerTest.Breaks`), and the run
  must then fail on that line. Scratch saves in a temp folder, removed after.

| Step (`--break` name) | What it asserts |
|---|---|
| 1 `data` | the shipped file parses with 0 problems; 26 duel, 24 career entries, 97 tiers, 26 titles, 24 posters; every amount and threshold equals 3.5-3.8; the nine have `repeat: none`; the four rules at their defaults |
| 2 `edges` | for each of the 26, a hand-built `DuelStats` one short of its line fails and one at it passes; a loss never passes; only Closing Act passes in a tag duel |
| 3 `observer` | scripted message sequences, one per counter: each summon kind, a face-down Special Summon (code 0, then `Move`), a Spell from hand, a set Trap flipped and chained, a Continuous Trap's second activation (not a play), a Token (not a monster), extra draws vs the Draw Phase, battle vs effect damage, `PayLpCost`, `Recover`, a "set LP" drop (`LpUpdate` only: `lowlp` moves, `taken` doesn't), a tag swap (plays credited to the active member) |
| 4 `seeded` | 6 seeded CPU duels (4 one-on-one, 2 tag) through `DuelRunner` with `DuelStats`: every counter equals an independent recount from the play-by-play log; the same seed twice gives the same numbers |
| 5 `repeat` | `RepeatPay` against every row of the 4.1 table, the `repeat-rematches no` and `repeat-share 6` variants, eligible 0-5; the same reward pays the same at levels 1, 40 and 99 and with DP-paying level-ups |
| 6 `once` | first-times pay once, New Game+ keeps them; a tier pays once; one duel crossing two tiers pays both; titles and posters owned at the right tiers |
| 7 `modes` | a concession and a settled quit count only their keys; a draw counts plays, no accomplishment; tag credits; a loaner fails `own` and Many Hands; a Road win: first-times, w = 0, no repeat |
| 8 `streak` | 4.3 in full |
| 9 `hands` | 4.4: 1, 1, 1, 2 for a deck, its rename, a 9-card and a 10-card change |
| 10 `save` | every line round-trips; a 60-character deck name with spaces survives; a default `CareerStats` writes nothing; an old save re-saves byte-identical when not back-filled; `title` and `plate` lines stay apart; `drawn` and `draws` stay apart |
| 11 `backfill` | the 6.3 example saves pay 600 and 2,500 DP (+ token, title, poster) once; a second call pays 0; `Profile.New` writes `careerbf 1`; `FromMemory` lists wins, losses, duels |
| 12 `dormant` | a fixture with day, week and hidden entries parses; each 5.3 error is reported; with `NullCalendar` nothing day or week pays or is `Listed`; a hidden entry isn't listed until earned; `FoundSecrets` counts it |
| 13 `guard` | a source scan of `DuelStats.cs`, `CareerStats.cs`, `Accomplishments.cs`: `.Earn(` only with the four kinds, no `.Spend(`, no `Dp`/`Exp`/`Tokens` write except the tier's `Tokens +=`; a probe file shows each form caught |
| 14 `cosmetics` | career posters appear through `Posters.AllFor`/`Find`, ink only, earned at T4, listed from T3; `WearTitle` refuses an unowned title |
| 15 `hook` | `Circuits.Record` alone moves no `career` counter (the hook is outside it); `LiveDuels.Settle` with `career` counts the loss with `left`; `WinDp` is right for each of the six record methods (win, loaner win, rematch, champion win, loss) |

- **`Arbitrage.Career.cs`:** the loops of 7.3, registered in `Arbitrage.cs` (section 18) and alone with `--only Career`.
- **`LedgerCheck.cs`:** the four kinds in `wantSources`; the scripted mix runs one `AfterDuel` and one `Backfill`.
- **`CampaignTest.cs`:** `TriggerOk` accepts `scorebook`, `accomplish:<id>` (a known id), `careertrophy`,
  `careerbackfill`; runs `CareerTest` as a section.

### 8.4 Part D notes (Unity: wiring, results, Locker, plate, back-fill)

- **Loading:** `CampaignState` loads `Accomplishments.Load(campaignFolder, story ids)` beside the Road; problems go to
  the log. `CatchUpCareer()` runs at load after `CatchUpUnlocks()`: `Backfill`, announce its cards, queue
  `careerbackfill`, save, and set the campaign screen's notice ("Gus found your old record: +600 DP").
- **The observer:** in `DuelController`, beside `_tally` (it is created where `_tally` is, made null where `_tally` is
  for replays): `_stats = _tally != null && humanSeat && !bracketWatch ? new DuelStats(_tally, _cardPack, tag != null
  ? () => TagDuel.Role(_tagSeats[0]) == 0 : null) : null`, subscribed right after `_tally.Observe`.
- **Every settle path calls the Career once:** `CampaignState.AfterDuel(reward, band, tally, loaner, tag, DuelContext?
  career = null, DuelStats? stats = null)` calls `Career.AfterDuel` after `Unlocks.AfterDuel` and the stamps, keeps the
  result as `LastCareer`, announces its cards. The eight callers (`DuelController.cs` tag, round, cup, circuit;
  `.Guests`, `.Ladder`, `.Alley`, `.Brackets` for your own match) pass `CareerContext(...)` from the new
  `DuelController.Career.cs` (mode, opponent, partner, deck and main deck, loaner, end from `_runner.Result.Reason`).
  The watched bracket final's path stays without one. `FinishRoadDuel` and `SettleRoadLive` call
  `CampaignState.CountCareer(stats, context)` (new, in `CampaignState.Career.cs`; the Road file names keep the Road's
  source guard clean). `SettleLiveDuel` passes `Career` to `LiveDuels.Settle`. `AfterAlleyLoadSettle` counts
  `Ante.SettleAbandoned` and `Brackets.SettleAbandoned` results with `End = Left`.
- **Results (9.3):** the DP row, badges and BEST tags in `CampaignScenes.cs`; unlock cards through
  `UnlockKind.Accomplishment` and `UnlockAction.Scorebook` in `CampaignState.cs`. `ShowResults` takes the career
  result from `CampaignState.LastCareer` when it belongs to the shown reward (as `LastAfterDuel` is matched).
- **Entry points to E's screen:** the wallet line becomes a button over its box with the tooltip "Your scorebook"
  (`CampaignScreen.ScorebookClicked`), first in the bar's arrow order; a "Scorebook" item in the main menu (`Choice.
  Scorebook`) between Replays and Settings, shown only with a campaign save and never mid-duel; the unlock card's
  "Scorebook" action, which opens on that row and resumes the cards on close. D creates the screen
  (`gameObject.AddComponent<ScorebookScreen>().Init(_campaign, _cardPack)`) and registers `-careercheck` and
  `-scorebookcheck` where the other checks are (`DuelController.cs`, the `checks` array included).
- **Locker:** a third tab, "Titles", beside Posters and Mats, shown once one title is owned (9.5).
- **Plate:** `BoardView.YourTitle` (`Func<string?>`), drawn as in 9.6.
- **`-careercheck <folder>`** (own scratch saves, absolute `-mods` to an empty folder, `-mute`, fast speed, screenshots
  in the folder; each row fails when its feature is broken):
  1. A circuit win through the check's result hook with stats meeting Heavy Hitter and Spotless: a row
     "Accomplishments +200"; the total equals `profile.Dp`; the ledger moved by 200 under `accomplish.duel`.
  2. The count-up's end time with that row is at most 0.25 s longer than the same result without it.
  3. Badges: 2 shown; with 5 earned, 3 and "+2 more"; hover names them.
  4. A new biggest hit puts BEST on the BIGGEST HIT chip; the same hit again doesn't.
  5. Unlock cards: two first-times merge into one card; its "Scorebook" action opens the list on the first one and
     Continue resumes the cards.
  6. A rematch with Spotless again: "Accomplishments +25"; `accomplish.repeat` 25.
  7. A concession: no row, no badge; `conceded` + 1, `played` unchanged.
  8. A live circuit duel left and reloaded: the notice; `losses` + 1, `left` + 1.
  9. A Road win: `duels` + 1, a first-time pays, no repeat; the Road panel's summary names it.
  10. A watched bracket final, a replay and a free duel: the Career's lines unchanged byte for byte.
  11. Locker: the Titles tab; wear Trapsmith (owned through a check-set tier); the next duel's plate shows it; 1280x720
      and 1920x1080 screenshots.
  12. Back-fill: a copy of an old-save fixture (38 wins, 32 beaten) loads: +600 DP under `accomplish.backfill`, the
      scene queued, the notice shown; reloaded: no change; the fixture's original file unchanged byte for byte.
  13. The wallet line and the Menu item each open the Scorebook; Esc returns to where it was opened.

### 8.5 Part E notes (Unity: the Scorebook)

- `public sealed class ScorebookScreen : MonoBehaviour` with `Init(CampaignState state, ICardDataProvider cards)`,
  `bool IsOpen`, `Open(string tab = "career", string? focusId = null)`, `Close()`, `event Action? Closed`, and for
  checks `string DebugText()` (every visible string, in order) and `IReadOnlyList<(string text, float preferred, float
  width)> DebugOverflow()`. Layout in 9.1-9.2; reads only the engine's `CareerStats`, `Accomplishments` and the save.
- **`-scorebookcheck <folder>`** (rows fail when broken):
  1. A check-made save with a rich Career: both tabs render; every figure on the page equals the engine's value.
  2. The 14 bests each show value and context; a best never set shows "-".
  3. A 60-character deck name and a 30-character character name are cut with "…" and fit.
  4. At 1280x720, 1600x900, 1920x1080 and 2560x1440 no text is wider than its box (`DebugOverflow` empty) and none
     is below `UiTheme.Floor`; screenshots at each.
  5. A fresh save: every empty state shows; no "Found" row; no day or week group.
  6. The filter (All, Earned, Not yet) counts match the engine's.
  7. Opened on `focusId`: that row is in view and highlighted.
  8. Keyboard and test pad: Tab switches tabs, arrows and the pad scroll, Esc and B close.
  9. An old save after back-fill: "Scorebook opened <date>" and the "from Gus's memory" marks on wins, losses, duels.

## 9. Screens

All sizes are reference pixels on the game's 1920x1080 canvas, scaled to the window (1280x720 and larger). Text roles
are `UiTheme`'s; nothing below `UiTheme.Floor` (14). Colours are `UiTheme.Current` roles. Numbers use the figure font
(`Typography.Counter`) and `N0` grouping. Every fixed box either shrinks to fit (`resizeTextForBestFit`, min `Small`,
or `Floor` where said) or cuts with "…"; nothing wraps in a table row.

### 9.1 The Scorebook: frame and Career tab

- **Frame** (as the Locker): full-screen overlay; header band 0-90: "Gus's Scorebook" (Title, at 40,18, 600x50); tabs
  "Career" (760,24, 170x44) and "Accomplishments" (940,24, 240x44), the open one in `T.TabOn`; Close (1740,24, 140x44).
- **Top strip** (y 100-170): your poster or emblem at 40,100 (60x80); "You" and your title (Subhead, 116,102, 520x30);
  "Level 43 · NG+1 · counting since 1 Dec 2026" (Small, dim, 116,136, 900x26; an old save: "Scorebook opened 1 Dec
  2026 · * from Gus's memory"); right: "412 W · 133 L · 4 D · 75%" (Heading, right-aligned, 1100,104, 780x40).
- **Left page, "Who you are"** (x 40-900, y 190-1030, no scroll):
  - PLAY STYLE (Caption): one sentence (Subhead, at most 2 lines) "You play 52% monsters, 17% spells, 31% traps."; a
    bar 820x18 in three parts (the deck editor's monster, spell and trap colours); a line (Small) "Monsters: 61% Effect
    · 9% Normal · 30% Extra Deck (Synchro 112, Link 210)".
  - FAVOURITE CARD: the existing card view at 120x175 (no new art), its name (Subhead, cut at 560), "played 412
    times", "finished 37 duels".
  - FAVOURITE DECK: name (Subhead, cut at 600), "88 duels · 61 wins".
  - NEMESIS and MOST PLAYED side by side (400 wide each): existing portrait 96x96, name, record "3-9".
  - RECORD: wins, losses, draws, win rate, first vs second ("Going first: 60% of 210"), concessions, left mid-way.
  - Empty states: "Nothing written here yet. Gus is waiting on your next duel." (and the like, from part B).
- **Right page, "Your numbers"** (x 960-1880, y 190-1030, scrolls; a bottom fade and "More below" when it does):
  - RECORDS box first: the 14 bests in 2 columns x 7 rows (440x96 each): the figure (Heading), its label (Small) and a
    context line (Caption, dim, cut at 420): "vs Vera · Warrior's Charge · 2 Dec 2026"; a best set in New Game+ adds
    "· NG+1".
  - Then groups that fold (header 44 high, "▸"/"▾" drawn in text, closed by default except Cards played): Cards
    played, Summons, Damage, Duel shape, Opponents, Decks, Collection, Modes, Tag duels. Rows in 2 columns: figure
    (Subhead, right-aligned in 140) and label (Body, 280).
  - Opponents: a table (portrait 40, name 300, W 80, L 80, win % 100), sortable by clicking a header, 12 rows then
    the panel's scroll. Decks: name 420 (a renamed line adds "formerly <name>" in Caption), duels, wins, win %, a
    "loaner" mark. Tag duels: team damage, duels and wins, a row per partner.
- **Footer** (Caption, dim, y 1046): "Free play, replays, lessons and duels you watch don't count."

### 9.2 The Accomplishments tab

- **Top row** (y 190): "Gus's board: 7 of 18 bounties claimed ›" (a button, 600x44) that opens the Bounties board;
  the filter All / Earned / Not yet (three 140x44 buttons from x 1440).
- **List** (x 40-1880, y 250-1030, scrolls): group headers (Caption, 44 high): "IN A DUEL · 14 of 26 earned", "OVER A
  CAREER · 31 of 97 tiers". Day and week groups are absent (not greyed) until the calendar runs. Rows 64 high:
  - name (Subhead, 360; a career row adds its tier, "Trapsmith II");
  - condition (`text:`, Body, 760, one line, shrink to Small, then "…");
  - reward (Label, 240): "250 DP · then 25", "100 DP", "Title"; career: the next tier's ("1 token + title");
  - state (Small, right-aligned, 440): "Earned 14 times · first 3 Dec"; career: four (five) pips and "612 / 2,000";
    not yet: "Not yet" in `T.TextFaint`.
- **Secrets:** a row "Found N secrets here" at a group's end only when N > 0 (never in this cut).
- Opened from an unlock card: the row is scrolled into view and drawn in `T.Good` for 1.5 s.

### 9.3 The results screen (must not lengthen it noticeably)

- **DP row:** one `Earnings` row "Accomplishments" with `CareerResult.Dp`, after the level rows and before a clear's
  prize row, only when non-zero. The alley's STAKES panel gets it as a stakes row ("Accomplishments", "+100 DP", gold).
  The row must be there whenever DP was paid, or the count-up's starting total (`TotalDp - sum(Earnings)`) is off.
- **Timing:** the row doesn't take a slot of its own: `rowTime` stays `min(0.45, 1.8 / count)` over the other rows,
  and this row counts in 0.2 s. The whole count-up may grow by at most 0.25 s, and never past the 4.5 s cap.
- **Badges:** in the tray row (y 892, or where the tray would sit), right-aligned from x 1840: up to three 32 px discs
  (`AlbumMaterials.Disc`), 8 apart, in gold (first-time), green (a tier) or blue (a best without a chip), each with
  one mark (Caption, bold): "1", the tier numeral, or "B"; then "+n more" (Small). Hover: the name ("Heavy Hitter",
  "Trapsmith II", "Best: most traps in one duel"). Order: first-times, tiers, bests, repeats. They appear with the
  tray's first tile (no added time). A loss shows none.
- **BEST tags:** a 54x18 gold tag at a fact chip's top right, only when the chip shows the same number as the best:
  TURNS (a new fastest win), BIGGEST HIT, MOST IN ONE TURN. Never on LOWEST LP or DAMAGE TAKEN (the tally counts
  costs there); `lowlp` gets a badge instead.
- **Unlock cards** (after Continue, the existing queue): `UnlockKind.Accomplishment`, one card per first-time, tier,
  title or poster, merged like Level and Tokens cards ("3 accomplishments"); a token from a tier joins the Card Tokens
  card. Lines: "Accomplished: Heavy Hitter · +100 DP", "Trapsmith II · +400 DP", "New title: Trapsmith · wear it from
  the Locker". Action: "Scorebook".
- **The Road** shows no DP rows; its panel's summary line adds "Accomplished: <name>", and the cards wait for the next
  campaign screen (`PendingUnlocks`).

### 9.4 The wallet line and the Menu

The wallet text box (`_dp`, 280,0, 484x90) gets a transparent button over it, the hover style of the bar's buttons,
and the tooltip "Your scorebook". `DebugLongWallet` must still fit. The main menu's item reads "Scorebook" with the
subtitle "Gus's record of every duel you've played".

### 9.5 The Locker's Titles tab

Tab "Titles" (170x44) after Mats. A grid of 2 columns x 13 rows (600x56 each) under the tab row, scrolling: "None"
first, then owned titles (Subhead, `T.Text`), then locked ones (`T.TextFaint`, with how to earn: "Trapsmith III").
Clicking an owned one wears it; the note line says "Your plate reads <b>Trapsmith</b> from your next duel." A preview
of the plate (poster or emblem, "You", the title) sits at the right.

### 9.6 The title on the plate

Under your name in your duel plate's name tab: one line, Caption, gold, cut with "…" at 220. Only on your own plate
in one-on-one duels where your poster shows. No title worn: nothing drawn, the plate unchanged.

## 10. Lines

All original, all-ages, in the cast's voices; Gus keeps the book. Part B drafts, the owner reviews. At most 100
characters a story line.

| What | How many | Who | When |
|---|---|---|---|
| Scene `scorebook` | 4 | Old Gus | trigger `scorebook` (4.5), once |
| Scene `scorebook-memory` | 3 | Old Gus | trigger `careerbackfill`, an old save's first load, once |
| Scene `scorebook-trophy` | 2 | Old Gus | trigger `careertrophy`, the first T4, once |
| `text:` condition lines | 50 | none (interface) | the list and the unlock cards (drafts in 3.5 and 3.6) |
| Title texts | 26 | none | 3.7 (drafts) |
| Poster titles and taglines | 48 | none | 3.8 (drafts) |
| Gus's margin notes on the Career page | 6 | Old Gus | under the play style, the nemesis, the longest duel... |
| Empty states, footer, unlock-card and notice copy | about 30 | none | 9.1-9.5 |

**Samples (voice only):**
- Old Gus (`scorebook`): "Been keeping this since you walked in. Every duel. Don't let it go to your head."
- Old Gus (`scorebook-memory`): "Found my old tally under the till. Paid you what it says. My handwriting, my rules."
- Old Gus (margin note, play style): "Thirty-one percent traps. You and me would've got along fine."

## 11. Traps

- **From the concede fix (JAK-56, built first):** `DuelReward.Conceded` means "paid nothing as a forfeit", not "the duel
  ended by a concession". It is true for a concession and for a quit settled at load, and false for a conceded Locals or
  alley game. Never derive the Career's `Conceded` or `Left` end reason from it: take it from the runner's end reason, and
  set `Left` at `LiveDuels.Settle`, as section 7 says.

1. **Inside or outside `Circuits.Record`:** the Career is called after a result is recorded, never inside a record
   method. JAK-31's `Arbitrage.Champions.cs` C1 (exactly 3 x `ChampionWinDp` an early-farm lap) and C2 (`other == 0`,
   at most 80,000 a champion lap) call only `Record`/`RecordTag`; they stay correct only while that holds. Don't edit
   that file or its numbers; the Career's champion loops are K13-K14 in `Arbitrage.Career.cs`, on their own profiles.
2. **Repeat pay reads no level and no level-up.** A builder copying the check's finding 2 or the economy's sixth would
   add a ceiling the owner rejected (decision 2). The only limits are `min(75, half of w, 25 x eligible)`.
3. **The count-up's start:** `ShowResults` starts the total at `TotalDp - sum(Earnings)`. Career DP paid without its
   row starts the count-up wrong by that much.
4. **Road file names:** `LedgerCheck`'s Road guard forbids `AfterDuel(` in any `Road*.cs`. The Road's Career call is
   in `DuelController.Road.cs` / `CampaignState.Career.cs` and is named `CountCareer`.
5. **`LedgerCheck` reflects every `Ledger` constant:** add only the four kinds, and list them the same day.
6. **Tag order:** `TagSeat.Observe` must run before `DuelStats.Observe` on `TagSwap`; subscribe `DuelStats` after the
   seats and the tally.
7. **Face-down codes:** a face-down Special Summon carries code 0; a Spell from the hand is already in the zone when
   its `Chaining` arrives. Track last known places; don't read `Chaining`'s location as "where it was played from".
8. **`DuelReward.Dp` includes the prize;** use `WinDp`. Ladder, Library and the final never set `Repeat`: use
   `!FirstWin || Champion` (it decides the streak and `repeat-rematches no`, nothing else).
9. **Free text last** in every save line; `Profile.Load` splits on spaces. Use `rest` for the name.
10. **`plate` is taken** (the binder engraving plates). Titles use `title`.
11. **Old-looking new saves:** saves made with `new Profile()` in checks are "old"; app checks that make saves must
    call `Profile.New` or set `Career.BackfillDone`, or their DP moves by a back-fill.
12. **Watched bracket final:** it has a tally; `_stats` must be null there, and its path never calls the Career.
13. **JAK-31 and the concede ticket** share files (header, 7.4): build on their committed versions.
14. Only one Unity at a time (the lock); app checks muted (`-mute`), fast speed, one at a time, fresh absolute
    `-mods`; the owner's save is read or copied only, never under the game's own save folders.
15. LF only; no `bin/`/`obj/` under `src/`; harness builds in `build/bin/<name>`; no card pictures anywhere (tests make
    flat-colour files; the posters are ink only).

## 12. How to verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/career
dotnet build/bin/career/Ygo.Harness.dll --career-probe --games 12 --seed 1
dotnet build/bin/career/Ygo.Harness.dll --career-test
dotnet build/bin/career/Ygo.Harness.dll --career-test --break repeat      # must FAIL on step 5's line (each name in turn)
dotnet build/bin/career/Ygo.Harness.dll --arbitrage --only Career     # K loops: today's + 75 against twin runs
dotnet build/bin/career/Ygo.Harness.dll --arbitrage --only Champions  # JAK-31's C1-C3, unchanged numbers
dotnet build/bin/career/Ygo.Harness.dll --arbitrage
dotnet build/bin/career/Ygo.Harness.dll --campaign-test
dotnet build/bin/career/Ygo.Harness.dll --champions-test
dotnet build/bin/career/Ygo.Harness.dll --road-test
dotnet build/bin/career/Ygo.Harness.dll --deckbuilding-test
dotnet build/bin/career/Ygo.Harness.dll --texts-check
```

App: a fresh build after the last source change; `-careercheck`, `-scorebookcheck`; then `-campaigncheck`,
`-rewardscheck`, `-layoutcheck` (the wallet), `-roadcheck`, `-alleycheck`, `-laddercheck`, `-tagcheck`,
`-championscheck` (the touched result paths); a load of a copy of the owner's save (back-fill expected: 600 DP, read
from the copy), with the original compared byte for byte afterwards.

## 13. Estimate

| Part | Model | Agent-hours |
|---|---|---|
| A engine (observer, record, rules, data parser, save, back-fill, hooks) | Opus | 9-11 |
| B data file and lines | Sonnet | 3 (+ the owner's read of about 170 strings) |
| C harness (probe, 15-step test, loops, ledger) | Opus | 8-9 |
| D Unity wiring, results, Locker, plate, back-fill, `-careercheck` | Opus | 8-10 |
| E Unity Scorebook, `-scorebookcheck` | Opus | 7-8 |
| Review (Code Reviewer) | Opus | 3 |
| One fix round | the same agents | 3-4 |
| Evidence pass | Opus | 3-4 |
| Docs (`docs/CAMPAIGN.md`, `docs/PLAYING.md`, `docs/MODDING.md` for the data file) | Sonnet | 1-2 |
| **Total** | | **about 45-54 agent-hours** |

## 14. Owner decisions

**Decided (owner, 2026-12-01):** the first option in decisions 1, 3, 4, 5, 6, 7, 8, 9, 10 and 11. One differs:

- **Decision 2: the repeat bonus pays on rematches at every level,** also while level-ups pay DP. The owner's reason:
  "a bit of farming should be ok. There is a lot of rng and we want the player to have the freedom to experiment",
  since a seasoned player building their own deck needs DP for pulls, "as opposed to having a path just built for you
  with something like recipes." The 300-a-duel check in `--arbitrage` is raised to fit this rule.

What gets built, by decision. The options not taken stay named so a later change knows where to look.

1. **Repeat numbers. Decided:** unit 25, at most 3 a duel, at most half the win's DP in 25s, so at most 75 a duel
   (`rule:` lines). Not taken: unit 100.
2. **Repeat at every level. Decided (the alternative to the draft's default):** no per-duel ceiling; the repeat bonus
   pays on every repeat win at every level, also while its level-ups pay DP; the 75 cap and the half are the only
   limits (4.1, one formula). Consequences: the New Game+ early farm pays today's plus 75 a duel (about 343 at level
   40, about 4,100 DP an hour); a champion lap gains about 5,600-7,800 (7.2.1). "The 300-a-duel check is raised" is
   built as 7.3's bound: the Career's loops enforce "today's + 75" against a twin run; the existing 300 checks, which
   never run the Career, stay as they are. Not taken: no repeat while level-ups pay DP; the literal `300 - (w +
   level-up DP)`.
3. **The fast farms out-earn a champion lap. Decided: accepted.** The rematch farm about 2,700 DP an hour and (since
   decision 2) the New Game+ early farm about 4,100, against about 2,100-2,300 for a champion lap. Not taken (each one
   line in `campaign/accomplishments.txt`): `rule: repeat-rematches no` (rematches pay no repeat, first wins keep it;
   the early farm is first wins, so it keeps it too) or `rule: repeat-share 6`.
4. **No repeat pay on nine. Decided:** Heavy Hitter, Last Light, Turnabout, Steep Price, the three finishers, Full
   Hand, Long Haul. Not taken: only the economy's five.
5. **On a Roll. Decided:** rematch and champion-rate wins don't extend it; every counted loss breaks it. Not taken: the
   economy's "a rematch neither extends nor breaks".
6. **The Road. Decided:** counted, first-times and tiers, no repeat (w = 0); the Road itself still pays no DP. Not taken:
   left out.
7. **The entry point. Decided:** `Accomplishments.AfterDuel` with an end reason, from every settle (campaign results,
   `LiveDuels.Settle`, the alley's two settles, the Road's finish and settle), outside `Circuits.Record`. Not taken:
   only `CampaignState.AfterDuel`.
8. **"Kinds of cards played." Decided:** by type and kind, plus different cards played. Not taken: by type only.
9. **Trophy posters. Decided:** ink only, no card. Not taken: framing a card each.
10. **Order with the concede ticket. Decided:** JAK-31 committed, then the concede ticket, then this feature. Not
    taken: this first.
11. **Dormant content. Decided:** day, week and secret entries stay out of the data file until their features. Not
    taken: shipping them now, switched off.

**Build-time defaults (2026-12-01, the owner asleep; each can be turned):**

12. **Tag wins set the best win streak.** 3.3 says bests are one-on-one only, 4.3 lets tag wins extend the streak; built
    as 4.3. Other option: the streak ignores tag wins.
13. **The Career's `DuelContext` keeps this page's name** though the CPU code has a class of the same name; two Unity
    files carry an alias. Other option: rename it.
14. **A well-formed `career <key> <n>` line with a key this build doesn't know is kept** on load and re-save, so a newer
    build's total survives. Other option: drop it.
15. **A concession by the CPU pays nothing and counts no plays** (only checks make one). Other option: count it as an
    ordinary win.
16. **The plate title sits above the name tab** (see "As built"). Other option: move the LP row to make room under it.
17. **Gus's margin notes are fixed lines** with no figure in them. Other option: notes that quote your numbers.

## As built (2026-12-01)

Built as specified, with the differences below. Agents: engine (general-purpose, Opus); data and lines (general-purpose,
Sonnet); harness (general-purpose, Opus); Unity wiring and the Scorebook screen (two Unity Architects, Opus); two
independent reviews (Code Reviewer, Opus), one fix round each; Evidence Collector (Opus); docs (Technical Writer,
Sonnet). The interface copy the screens use is in [CAREER-COPY-2026-12-01.md](CAREER-COPY-2026-12-01.md).

**The probe (15.1), `--career-probe --games 60 --seed 11`, 40 one-on-one and 20 tag CPU duels plus two scripted duels.**
All six went the way this page assumed.

| # | Question | Seen |
|---|---|---|
| 1 | Tag swap and the draw | the swap comes before the team's draw, 155 of 155 turns |
| 2 | Face-up timing | a set card is flipped by `PosChange` before its `Chaining`, 306 of 306 |
| 3 | Face-down Special Summons | code 0 in `SpSummoning`; the `Move` just before carries the code, 10 of 10 |
| 4 | "Set your LP" effects | `LpUpdate` alone, no `Damage`, 8 of 8 |
| 5 | A negated summon | the summon message comes first, 15 of 15 |
| 6 | A Spell from the hand | a `Move` hand to zone right before its `Chaining`, 318 of 318 |

**Stat definitions corrected (section 3.2).**

- Row 40, `extradraws`: the opening hand is not an extra draw, and the turn player's first draw in their own Draw Phase
  is the normal draw. `drawn` (row 39) still counts the opening hand. Without this, Deep Pockets was met by every duel.
- Row 15, `ritual`: every Ritual Monster Special Summoned in a chain that had a ritual-reason `Move` counts, until the
  chain ends.
- Row 14, `tribute`: a pending tribute is cleared by any summon message, so a tribute for a Special Summon doesn't
  count a later Normal Summon.
- Row 2, `monsters`: a monster set or summoned by someone else (the opponent, your tag partner) and then flipped by
  you is a summon, not a new play. Not covered: a monster an effect turns face-down with no Set or summon message
  counts again when you flip it.
- Row 32, `conceded`: counts your concessions only. A duel ended by anyone's concession counts no plays and pays
  nothing; a CPU's concession (only checks make one) is a plain win in the record.

**Rules and numbers that differ.**

- **A champion lap's repeat pay is 6,750 DP, not 7,800** (7.2.1 row 7, K14): 83 one-on-one first wins at 75 and 21 Tag
  Cup wins at 25. A tag win can meet only Closing Act, the one `tag: yes` entry.
- **Career tiers keep paying during the farm loops** (K1, K13, K14), as the once-per-save pool. "No other `accomplish.*`
  after the first duel" can't hold with full stats; the loops hold circuit + level-up + repeat to the twin's + 75, print
  the pool, and K6 proves it never pays twice.
- **Tiers are checked on every counted duel that isn't a concession or a quit,** also when the duel is counted without
  stats (8.1 said "stop there when stats are null").
- **Ids** of accomplishments, titles and posters may hold only lower-case letters, digits and "-". The parser reports
  anything else and doesn't load the entry (a spaced id lost its save line and paid again on every load). A
  `repeat: dp:<n>` must equal `rule: repeat-unit`; a hidden entry may not have one.
- **Repeat pay reads only the `rule:` lines;** an entry's `repeat: dp:25` marks it eligible.
- **`CareerResult.Tokens`** is a computed property, not a field. Added members: `CareerResult.Scenes`,
  `Accomplishments.Find`/`Diff`/`Roman`/`ValidId`, `CareerStats.BestKeys`/`Hash`, `LiveDuels.ModeOf`,
  `ScorebookScreen.BountiesClicked`/`ClosedThisFrame`, `CampaignState.FlushCareerCards`/`DebugLastContext`,
  `BoardView.DebugPortraitPlaced`, `CampaignScreen.OpenBounties`.
- **A duel left for the menu in the same session** (an alley stake or bracket game) also counts as left, not only at the
  next load.
- **The back-fill** takes the larger of the save's record and the existing total, lists in `careerbf` only keys above
  0, and runs after the save's story queue is read (it erased pending scenes before the fix).
- **Unlock cards** that no results screen showed go to the pending cards, once.

**Screens that differ (section 9).**

- **The plate title (9.6) is drawn just above your name tab,** on a dark strip, not under the name: the row under the
  tab is the LP number's.
- **The Locker's Titles grid (9.5)** is 2 columns of 420x56, so the plate preview fits the Locker's panel.
- **The Scorebook (9.1-9.2):** an "Economy" group for 3.4's DP read-outs; the top strip on both tabs; two margin notes
  under the bests grid, not beside their cells; filter buttons show counts; a finished career row reads "Done"; the
  list's condition and state columns are 740 and 420 wide.
- **The Menu (9.4):** small items sit 72 px apart when Scorebook shows (10 items), 80 as before when it is hidden.
- **Results badges (9.3):** a repeat shows as a soft-gold "+" badge. A career tier crossed on a loss shows its row and
  card; badges show on wins only.
- **The Road's "Accomplished:" line** rides the panel's opponent string; it wants a hook of its own.

**Checks as built.** `--career-test`: 15 steps, 96 checks, each step with a `--break`. `--arbitrage --only Career`:
K1-K11 and K13-K15, K5 on the real Locals, alley, Alley Brawl, No Limits and Road record paths. `-careercheck`: 20
lines, with one played-out circuit win, a concession after a play and a watched bracket final. `-scorebookcheck`: 13
lines. `-roadcheck`'s scratch save now starts with every accomplishment earned (setup only; no expected number moved).

**Evidence (fresh builds, 2026-12-01).** Every harness check of section 12 passes; all 15 breaks fail on their own
step's lines. Of 15 source mutants, 12 were caught by the harness; not caught: a best recorded on a tie (only
`-careercheck` row 4 covers it), the "lowest LP below 8,000" guard, and the back-fill's early return (harmless: the tier
records stop a second payment). First lap's pay: the campaign sims don't run the Career, so the evidence is full
`--arbitrage` on the pre-feature build against this one (no difference but the new Career section) and the twin
loops: K1 150 a duel without and 225 with, K13 exactly +75 a duel at levels 20, 40, 60 and 99, K14 circuit + tag +
prizes 47,935 a lap on both. A copy of the owner's save (38 wins, 32 beaten): +600 DP, all under
`accomplish.backfill` (Victor I, Well Met I-II), `careerbf 1 wins,losses,duels`, the scene queued; a second load wrote
nothing; the original's 27 files byte-identical before and after. App checks: `-careercheck`, `-scorebookcheck`,
`-campaigncheck`, `-rewardscheck`, `-layoutcheck`, `-roadcheck`, `-laddercheck`, `-tagcheck`, `-typecheck` with no
failure; `-alleycheck` fails rows 7, 8 and 23, as on the build before this feature.

## 15. Not verified

Nothing was built or run for this page. Every number is from the code, the three documents, or by hand, and says so.

### 15.1 The build must settle first (`--career-probe`, part C, before part A writes the observer's rules)

1. **Tag swap and the draw:** does a team's `Draw` for the new turn come before or after its `TagSwap`? Inferred from
   `TagSeat`'s comment (turn, then swap), not traced. If the draw comes first, `DuelStats` credits a Draw-Phase draw to
   the member who plays that turn.
2. **Face-up timing:** does the core flip a set card face up (`PosChange`/`Move`) before or after `Chaining`? The
   last-known-face rule covers both; the probe says which, and whether a set Spell activated from the field always
   shows face-down just before.
3. **Face-down Special Summons:** code 0 in `SpSummoning` with the `Move` just before it carrying the code (the check
   read `operations.cpp`; not observed).
4. **"Set your LP" effects:** only `LpUpdate`, no `Damage` (read in `libduel.cpp`; not observed).
5. **A negated summon:** the summon message comes before the negation.
6. **A Spell from the hand:** a `Move` hand to zone before its `Chaining`.

### 15.2 Carried over from the three documents

- The economy's per-duel rates and shares of wins meeting each accomplishment come from 125 CPU-vs-CPU duels in 7
  pairings, parsed by a scratch script that counted continuous effects again and revivals as Extra Deck summons;
  tribute, ritual, burn, battle kills, comeback and several accomplishments were not parsed. CPU pilots, not people:
  people chase and stall more; the repeat cap bounds that to 75 a duel.
- Tier reach by stage was simulated as rate x duels, no variance.
- Estimates, not measured: duels a lap (210), duels an hour (6, and 12 for the farm), a concession's minute, the stage
  totals, the post-game's size, Locals' -349 to -416 an entry (not rerun), Many Hands' pace, the calendar's week.
- The back-fill examples (600 and 2,500 DP) are the economy's read of real saves; not re-read for this page.
- The concede loop's 6,900 DP an hour and the early farm's 268 a duel are by hand from the code.

### 15.3 New on this page

- The farm and lap numbers of 7.2.1 (225, 343, 4,100 an hour, 5,600-7,800 a lap) and K13's expected averages are by
  hand from `Leveling`, `ChampionWinDp` and the economy's measured eligibility; `--arbitrage` (twin runs) must confirm
  them. Duels an hour are estimates.
- Not checked: whether any app check or harness step outside this feature asserts a profile's DP after a campaign win
  (for example `-championscheck` row 3's "DP moved by 188", `-rewardscheck`'s totals): with the Career wired, a win that
  earns a first-time or a repeat moves DP by more. Part D runs those checks and, where one fails for this reason only,
  makes its scratch save start with the accomplishment already earned or passes no stats; it doesn't change their
  expected numbers.
- Section 3's message sources are read from `Constants.cs`, `DuelEvents.cs` and `ocgapi_constants.h`; the exact
  behaviour of each case waits for the probe.
- The results' timing budget (+0.25 s at most) is a target; the feel is the owner's to judge. Audio is never heard
  (checks run muted). A real gamepad, Windows and window sizes above 2560x1440 are not planned in the checks.

### 15.4 After the build (2026-12-01)

- 15.1 is settled by the probe ("As built"). 15.3's farm numbers are confirmed by the twin loops except the champion
  lap's repeat pay (6,750, not 7,800).
- Closed later the same day (`-careercheck` rows 14-24, `-scorebookcheck` rows 10-11): the guest, guest tag, Ladder,
  Library cup, Tag Cup, Locals bracket, alley bracket, Every Era round and alley settle paths each run through their
  own door to a real duel that the CPU concedes, and the rows assert one counted win, the right mode, opponent, tag
  and partner, and a wallet that matches the ledger. Also covered now: unlock cards handed over once when no results
  screen showed; a result attached only to its own results screen; the Opponents table's sort; the Locker with no
  title earned (the Titles tab doesn't exist until one is). Every one of these rows was run against a game broken on
  purpose (16 mutations of the settle paths, the hand-over, the matching, the sort and the Locker) and failed.
- Still not played (JAK-61): a concession pays no accomplishments and moves no Tag or partner table, so accomplishment
  pay and those tables rising are played out only on the circuit path and checked unit-style for tag duels.
- For the owner or the PC (JAK-62) and the owner's eye (JAK-63): the next two points and the screenshot notes below.
- No check row covers: a real gamepad; Windows; window sizes above 2560x1440; text sizes above 100%.
- The sort arrows "▴" and "▾" are in no Barlow face; they draw through the symbols fallback, and `-typecheck`'s own
  list doesn't name them.
- Hand-edited or corrupt saves, hardened later the same day (`--career-test` steps 16 and 17, 104 checks): a
  duplicated `careerhand` line counts once; an `acc <id> 0 ...` line reads as earned once and can't pay again; counters
  stop at 100,000,000; a duplicate id in the data file is reported and only its first entry loads. A tie records no new
  best and a no-damage win records no lowest-LP best: both now have a check that fails without the rule.
- `Accomplishments.AfterDuel` now refuses a second count of one duel: the same context object, or the same stats on
  the same profile, counts and pays nothing (marks that are never saved; break `hardtwice`). Two different context
  objects built for one quit duel (no stats) would still count twice; every caller builds one.
- Seen in screenshots, left for the owner's eye: locked titles are hardly fainter than owned ones; BEST shows on TURNS
  for any first counted win; the Scorebook's first group row is cut by the bottom fade; an empty card box and style bar
  on a fresh save.
- `--campaign-sim` and `--postgame-sim` were not rerun (they don't call the Career). Audio was never heard.
- `-alleycheck` rows 7, 8 and 23 fail on the build before this feature too; one run also failed row 17 (a CPU combo
  route), which touches no Career code.
