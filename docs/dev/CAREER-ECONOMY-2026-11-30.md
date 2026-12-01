# Career and Accomplishments: economy (Economy Designer, 2026-11-30)

The numbers for [CAREER-CONCEPT-2026-11-30.md](CAREER-CONCEPT-2026-11-30.md): the budget, a value for every item, the
repeat rule, ledger kinds, the farming proof, the `--arbitrage` loops and the old-save payout. Design only. `Camp/` =
`src/Ygo.Engine/Campaign/`. The code wins over docs. **(measured)**, **(simulated)** and **(estimate)** mark where a
number comes from; section 9 lists them.

**Sources read.** `CLAUDE.md`; the concept in full; `Camp/Profile.cs` (`Ledger`, `Earn`/`Spend`, `Circuits.Record`,
`PayDuel`, `WinDp`, `FirstWinDp`, `ChampionWinDp`, `LossDp` 50, `DrawDp` 100, `FirstWinBonus` 200, `RepeatWinDp` 150,
`Collection.Add`), `Leveling.cs` (EXP, level pay, `payDp`, Card Token price), `Library.cs`, `Ladder.cs`, `Guests.cs`,
`Brackets.cs` (Locals pay), `AlleyEconomy.cs` (`DuelDp = 0`), `DeckAccess.cs` (`Loaners.DpShare` 0.5),
`ShopPrices.cs`; `src/Ygo.Harness/Arbitrage.cs` and `LedgerCheck.cs`; THE-CLIMB-SPEC section 3; CHAMPIONS-CIRCUIT-SPEC
section 3; ENDGAME-ECONOMY section 2; CAPSULE-ECONOMY (format); the loss-farming note in `TODO.md`.

**Measurement.** 125 CPU-vs-CPU duels in 7 pairings, run from a copy of the harness, play-by-play parsed by a scratch
script (card types from the card database). Pairings: a champion deck (Mekk-Knight Invoked, Swordsoul) against the
weakest opponent (Rookie Ryo's Beginner deck), even pairings of built-in decks, and a trap/burn deck. CPU pilots, not
people: section 9 says what that changes.

## Changes to the concept (summary)

1. **Repeat share is a sixth of the win's DP, rounded down to 25, not a half.** A half turns a 150 DP rematch into
   225 (+50%). A sixth makes it 175 (+17%).
2. **The three finisher accomplishments (Old School, Big Finish, Fireworks) pay first time only.** Every win has a
   finisher, so one of the three fires on nearly every win. A repeat there is a flat bonus, not an accomplishment.
3. **Repeat DP only on a duel that paid a win's DP** (kinds `circuit`, `tag`, `guest`, `cup`, `final`, `ladder`).
   Placement pay (Locals, Alley Brawl, Midnight Open, No Limits Invitational) is not a win's DP.
4. **On a Roll: a rematch neither extends nor breaks the streak.** Otherwise 40 wins in a row against the weakest
   opponent takes about 4 hours.
5. **Many Hands: a deck counts as new only if its main deck differs from every deck already counted by 10 or more
   cards.** By name or contents hash, a rename or a one-card swap makes a "new" deck.
6. **Thresholds retuned** to measured per-duel rates (section 2.3). Ten lines changed.
7. **Ledger kinds:** first-time and repeat split, a back-fill kind added, no secret kind (secrets pay no DP).
8. **Chain Gang at 4, not 5** (suggestion for the Game Designer): the longest chain in 125 duels was 3.

## 1. Budget

### 1.1 What the game pays today

| Stage | Duels (estimate) | DP today | Card Tokens today | Source |
|---|---|---|---|---|
| First lap to the Gauntlet's clear | ~210 (104 first wins, ~1 loss a match, guests) | ~300,000 | ~72 (47 clear + ~25 level) | CHAMPIONS-CIRCUIT 3.1 |
| Each champion lap (New Game+) | ~210 | ~68,000-73,000 | ~47 clear + level | CHAMPIONS-CIRCUIT 3.1 |
| Post-game one-time pool (Library, Every Era, Ladder, Ilse, Vera, level DP) | ~300-400 | ~130,000 | Library clear and stamp tokens | ENDGAME-ECONOMY 2 |
| Rematch, Library or Ladder repeat win | 1 | 150 (loaner 75), levels pay tokens only | 1+ per level | `RepeatWinDp`, `Leveling.AddExp` |

Prices for scale: a booster 150-600, a box 2,880-11,520, a Card Token 1,000 then +500 each, an era mat 8,000, a
Locals entry 1,000, an engraving 2,500.

### 1.2 The budget

**Target: enough to feel at every stage, never enough to replace a shop decision.** Concretely: about one booster box
across the first lap's first 45 duels, under a tenth of the first lap overall, and a fixed lifetime pool under half
of the post-game's one-time pool.

| Stage | Accomplishments add (DP) | Share of today's DP | Tokens added | Notes |
|---|---|---|---|---|
| First 45 duels (the owner's save, mid-campaign) | ~5,800 | ~11% of the 50,600 that save earned | 0 | early T1s and first-times; felt most here |
| **First lap (~210 duels)** | **~19,000** | **~6%** | ~2 | 10,000 career + 2,300 first-time + 7,000 repeat |
| **Champion lap (~210 duels)** | **~8,500** | **~12%** | ~5 | 2,300 career + 5,600 repeat + ~500 first-time |
| **Long post-game (to ~1,000 duels)** | **~16,000** | **~9%** of ~175,000 | ~13 | 2,700 career + 13,200 repeat |
| Deep tail (1,000-2,000 duels) | ~44,000 | ~30% of ~150,000 | ~3 | T4 trophies 24,000 + repeat 20,000; DP buys least here |
| **Fixed lifetime pool** (every first-time and tier) | **51,850** | 40% of the post-game one-time pool | **27** | open-ended part: repeat only, ≤25 a rematch win |

Per hour (6 duels an hour, the ENDGAME estimate): ~540 DP/h in the first lap (today ~8,600/h); ~150 DP/h of repeat pay
plus ~140 DP/h of T4s in the deep tail.

**Why this size.**
- Early DP is tight (the owner's save spent 45,600 of 50,600 by circuit 10). ~5,800 there is one box or one recipe: a
  real choice it helps, not one it removes.
- The first lap's 6% is smaller than the swing between a careful and a spending player (ENDGAME-ECONOMY: banks of
  60-300k). It moves no price.
- The champion lap is deliberately thin (a quarter rate); 12% of it is still only ~8,500.
- Tokens: +27 over a whole save against ~72 a lap today. A token traded for a card sells for 0 (`Collection.Add`, paid
  0), so tokens never become DP.

## 2. Every number

### 2.1 Reward sizes

| Type | Value |
|---|---|
| In-duel first time, small / medium | **100 / 250 DP** |
| In-duel repeat (where kept) | **25 DP** |
| Career tier 1 / 2 / 3 / 4 | **100 DP / 400 DP / 1 Card Token + title / 1,500 DP + poster** |
| Victor tier 5 | title only |
| Daily / Friday Lights | 100 / 200 DP |
| Weekly / Big Week | 300 / 600 DP |
| Secrets | no DP; Overkill 2 Card Tokens, Deck Whisperer 1 Card Token, the rest cosmetic |

### 2.2 The repeat rule (exact)

On a **counted win** whose result paid a **win's DP** `w` (the part ledgered under `circuit`, `tag`, `guest`, `cup`,
`final` or `ladder`, first-win bonus and loaner half included, the circuit prize excluded):

```
slots  = min(3, floor(w / 6 / 25))          // how many repeat earnings can pay
repeat = 25 x min(slots, earned repeats)     // earned repeats: in-duel ones earned before this duel, repeat-eligible
```

| Win | `w` | Slots | Max repeat DP |
|---|---|---|---|
| Loaner rematch | 75 | 0 | 0 |
| Rematch, Library repeat, Ladder repeat, guest rematch | 150 | 1 | 25 |
| Champion-lap first win, Beginner (188) | 188 | 1 | 25 |
| Beginner first win (350), Novice (425) | 350-449 | 2 | 50 |
| Any win paying 450 or more (most first wins, Library first wins 800) | ≥450 | 3 | 75 |
| Locals, alley, No Limits, Road, draw, loss, concession | 0 | 0 | 0 |

A first-time earning on the same duel is paid in full and does not use a slot. Which repeats fill the slots doesn't
matter (all pay 25); the results row shows the total.

**Measured fit** (68 wins): repeat-eligible accomplishments met per win, mean 2.26 (1.95-3.14 by pairing); with the cap
of 3, the mean paid count is 2.16. 97% of wins meet at least one, so a rematch nearly always pays its 25.

### 2.3 Per-duel rates used for the thresholds (measured unless marked)

| Stat | Per counted duel, mean | Range by pairing | Note |
|---|---|---|---|
| traps (as cards) | 0.85 | 0.3-1.2; trap deck 5.7 | specialist line |
| spells | 4.0 | 2.3-5.5; trap/burn deck 8.9 | |
| monsters / Effect Monsters | 8.0 / 7.5 | 4.9-12.1 | |
| Normal Monsters | 0.5 | 0-2.2 | specialist line |
| Extra Deck summons, the deck's own kind | 2.5 | 1.7-3.3 | revivals included, so a little high |
| damage dealt | 5,600 | 3,400-8,900 | |
| direct attacks | 2.5 | 1.0-3.7 | |
| your chain links | 11.7 | 7.3-20.2 | |
| cards drawn | 12 | 9.9-21.5 | |
| flawless share of wins | ~30% | 0-67% | |
| turns, median | 9 (vs weakest) to 15 | | |
| tribute, ritual, burn, battle kills, comeback | 0.3 / 0.05 / 600 / 2.0 / 5% of wins | | **estimate**, not parsed |

**Tier targets.** For a general line: T1 at ~20 duels (first evening), T2 at ~130 (late first lap), T3 at ~500
(champion lap or post-game), T4 at ~1,200-1,700 (long post-game, 200+ hours). For a specialist line, the same targets
at the specialist's rate.

### 2.4 In-duel accomplishments (26)

| # | Id | First (DP) | Repeat | Measured: share of CPU wins meeting it | Change |
|---|---|---|---|---|---|
| 1 | heavy-hitter | 100 | 25 | 25%-100% (champion deck vs weakest: 15/15) | |
| 2 | knockout | 250 | 25 | 0 of 68 | |
| 3 | one-turn | 250 | 25 | 3 of 68 | |
| 4 | spotless | 100 | 25 | 0-83% | |
| 5 | last-light | 250 | 25 | not parsed | |
| 6 | turnabout | 250 | 25 | not parsed | |
| 7 | swarm | 100 | 25 | 14 of 68 | |
| 8 | grand-parade | 250 | 25 | 0 of 68 | |
| 9 | effect-engine | 100 | 25 | 32 of 68 | |
| 10 | trapper | 100 | 25 | 0 of 62 (non-trap decks), 6 of 6 (trap deck) | |
| 11 | spellbook | 100 | 25 | 22 of 68 | |
| 12 | full-hand | 100 | none | not parsed | |
| 13 | chain-gang | 100 | 25 | 0 of 68 (longest chain seen: 3) | threshold 4 suggested |
| 14 | quick-draw | 250 | 25 | 0 of 68 | |
| 15 | second-wind | 250 | 25 | not parsed | |
| 16 | late-surge | 250 | 25 | not parsed | |
| 17 | old-school | 100 | **none** | one of 17-19 fires on ~every win | repeat cut |
| 18 | big-finish | 100 | **none** | as above | repeat cut |
| 19 | fireworks | 100 | **none** | as above | repeat cut |
| 20 | full-spectrum | 250 | 25 | 0 of 68 | |
| 21 | clean-sweep | 100 | 25 | not parsed | |
| 22 | open-road | 100 | 25 | 30 of 68 | |
| 23 | deep-pockets | 100 | 25 | not parsed | |
| 24 | steep-price | 100 | 25 | not parsed | |
| 25 | long-haul | title:marathoner | none | 15 of 68 | agree: no DP |
| 26 | tag-closer | 100 | 25 | not parsed | |

First-time total: 16 × 100 + 9 × 250 = **3,850 DP** + one title.

### 2.5 Career lines (24 lines, 97 tiers)

Rewards per tier unless noted: **100 / 400 / 1 token + title / 1,500 + poster**. "Duels to reach" uses section 2.3's
rates (simulated: rate × duels; specialist = a player running that kind of deck).

| # | Id | Counts | Concept tiers | **Tiers** | Duels to reach, general (specialist) | Changed |
|---|---|---|---|---|---|---|
| 1 | trapsmith | traps | 100/500/2,000/5,000 | **50 / 250 / 1,000 / 3,000** | 59/294/1,176/3,529 (trap deck: 9/44/175/526) | yes |
| 2 | spellwright | spells | 100/500/2,000/6,000 | **100 / 500 / 2,000 / 6,000** | 25/125/500/1,500 | |
| 3 | summoner | monsters | 100/500/2,500/8,000 | **150 / 1,000 / 4,000 / 12,000** | 19/125/500/1,500 | yes |
| 4 | effect-collector | effectmon | 100/500/2,000/6,000 | **150 / 1,000 / 3,500 / 10,000** | 20/133/467/1,333 | yes |
| 5 | plain-and-proud | normalmon | 25/100/400/1,000 | **25 / 100 / 400 / 1,000** | 50/200/800/2,000 (Normal deck at 2.2: 11/45/182/455) | |
| 6 | fuser | fusion | 10/50/200/750 | **20 / 100 / 400 / 1,200** | at 2.5: 8/40/160/480 | yes |
| 7 | tuner | synchro | 10/50/200/750 | **20 / 100 / 400 / 1,200** | as 6 | yes |
| 8 | stacker | xyz | 10/50/200/750 | **20 / 100 / 400 / 1,200** | as 6 | yes |
| 9 | linker | link | 10/50/200/750 | **20 / 100 / 400 / 1,200** | as 6 | yes |
| 10 | rite | ritual | 5/25/100/300 | **5 / 25 / 100 / 300** | ritual deck at ~1.2 (estimate): 4/21/83/250 | |
| 11 | offering | tribute | 10/50/200/600 | **10 / 50 / 200 / 600** | at 0.3 (estimate): 33/167/667/2,000 | |
| 12 | damage-dealer | dealt | 50k/250k/1M/5M | **100,000 / 500,000 / 2,000,000 / 6,000,000** | 18/89/357/1,071 | yes |
| 13 | slow-burn | burndmg | 10k/50k/250k/1M | **25,000 / 100,000 / 500,000 / 1,500,000** | at 600 (estimate): 42/167/833/2,500; burn deck faster | yes |
| 14 | straight-shot | direct | 25/100/500/2,000 | **50 / 300 / 1,000 / 3,000** | 20/120/400/1,200 | yes |
| 15 | wrecker | battlekills | 50/250/1,000/4,000 | **50 / 250 / 1,000 / 4,000** | at 2.0 (estimate): 25/125/500/2,000 | |
| 16 | victor | wins | 10/50/250/1,000/2,500 | **10 / 50 / 250 / 1,000 / 2,500** (T5 title only) | at 0.6 wins a duel: 17/83/417/1,667 | |
| 17 | well-met | beaten | 10/25/50/every profile | **10 / 25 / 50 / 80** | owner's save: 32 at 45 duels; QA champion save: 81 | T4 |
| 18 | spotless-run | flawless | 1/10/50/200 | **1 / 10 / 50 / 200** | 6/56/278/1,111 | |
| 19 | never-out | comeback | 1/10/50/150 | **1 / 10 / 30 / 100** | at 5% of wins (estimate): 20/200/600/2,000 | yes |
| 20 | from-behind | wins going second | 10/50/200/750 | **10 / 40 / 150 / 500** | 33/133/500/1,667 | yes |
| 21 | chain-maker | links | 100/500/2,500/10,000 | **250 / 1,500 / 6,000 / 18,000** | 21/128/513/1,538 | yes |
| 22 | bookworm | draws.cards | 500/2,500/10,000/30,000 | **300 / 2,000 / 6,000 / 18,000** | 25/167/500/1,500 | yes |
| 23 | many-hands | owndeckswon | 3/10/25/50 | **3 / 10 / 25 / 50** (10-card rule) | estimate: T2 by the first lap's end | rule |
| 24 | streaker | best streak | 5/10/20/40 | **5 / 10 / 20 / 40** (rematches don't count) | owner's 84% win rate: T3 plausible in a lap | rule |

Well Met T4: `personalities/` has 113 profiles, but `campaign/circuits.txt` fields 74 distinct opponents; with guests,
the Library and the Ladder a QA champion save reached 81. 80 is a full career; "every profile" may be unreachable.

**Reach by stage (simulated, generalist with one Extra Deck kind, three stage-estimated lines):**

| Counted duels | T1 | T2 | T3 | T4 | Career DP so far | Tokens |
|---|---|---|---|---|---|---|
| 45 | 17 | 2 | 0 | 0 | 2,500 | 0 |
| 210 (first lap) | 24 | 19 | 2 | 0 | 10,000 | 2 |
| 420 (champion lap) | 24 | 21 | 7 | 1 | 12,300 | 7 |
| 1,000 | 24 | 24 | 20 | 2 | 15,000 | 20 |
| 2,000 | 24 | 24 | 23 | 18 | 39,000 | 23 |

Career total if every tier is met: 24 × (100 + 400 + 1,500) = **48,000 DP** + 24 tokens + 24 titles + 24 posters.

### 2.6 Daily and weekly (calendar; off until it ships)

| # | Id | Prize |
|---|---|---|
| 1-4, 6-10 | opening-bell, trap-day, fresh-pick, extra-shift, weekend-table, old-score, heavy-day, quiet-day, effect-day | 100 DP |
| 5 | friday-lights | 200 DP |
| W1-W4 | five-days, round-robin, three-decks, variety | 300 DP |
| W5 | big-week | 600 DP |

**Weekly cap: 1,500 DP** from day and week accomplishments together in one in-game week (uncapped they could reach 800
+ 1,800 = 2,600). **Condition on the calendar:** a week must take at least 30 counted duels, so the cap stays at or
under 50 DP a duel. If the calendar makes weeks shorter, set the cap to 50 × the minimum duels a week.

### 2.7 Secrets (12)

| # | Id | Reward | DP |
|---|---|---|---|
| 1, 5 | exact-change, plain-truth | poster | 0 |
| 2, 6 | lucky-sevens, no-spells | title | 0 |
| 3, 8, 12 | thousand-cuts, full-circle, seven-days | album page | 0 |
| 4, 7, 11 | fortress-patience, mirror, rookie-again | scene | 0 |
| 9 | overkill | **2 Card Tokens** | 0 |
| 10 | whisperer | **1 Card Token** | 0 |

Secrets are about finding them. Whisperer (10 wins in a row, unchanged deck) is trivial against the weakest opponent,
so it gets 1 token, once.

### 2.8 Paste block for `campaign/accomplishments.txt`

Numbers only: merge each block with the concept's `text:` and `need:` lines (section 7.3). Rewards are written as
numbers: the parser reads `dp:<n>` and `tokens:<n>`, never small/medium/large.

```
# --- in a duel: first | repeat ---
acc: heavy-hitter | duel | Heavy Hitter
pays: dp:100
repeat: dp:25
acc: knockout | duel | Knockout Blow
pays: dp:250
repeat: dp:25
acc: one-turn | duel | One-Turn Wonder
pays: dp:250
repeat: dp:25
acc: spotless | duel | Spotless
pays: dp:100
repeat: dp:25
acc: last-light | duel | Last Light
pays: dp:250
repeat: dp:25
acc: turnabout | duel | Turnabout
pays: dp:250
repeat: dp:25
acc: swarm | duel | Swarm
pays: dp:100
repeat: dp:25
acc: grand-parade | duel | Grand Parade
pays: dp:250
repeat: dp:25
acc: effect-engine | duel | Effect Engine
pays: dp:100
repeat: dp:25
acc: trapper | duel | Trapper
pays: dp:100
repeat: dp:25
acc: spellbook | duel | Open Spellbook
pays: dp:100
repeat: dp:25
acc: full-hand | duel | Full Hand
pays: dp:100
repeat: none
acc: chain-gang | duel | Chain Gang
pays: dp:100
repeat: dp:25
acc: quick-draw | duel | Quick Draw
pays: dp:250
repeat: dp:25
acc: second-wind | duel | Second Wind
pays: dp:250
repeat: dp:25
acc: late-surge | duel | Late Surge
pays: dp:250
repeat: dp:25
acc: old-school | duel | Old School
pays: dp:100
repeat: none
acc: big-finish | duel | Big Finish
pays: dp:100
repeat: none
acc: fireworks | duel | Fireworks
pays: dp:100
repeat: none
acc: full-spectrum | duel | Full Spectrum
pays: dp:250
repeat: dp:25
acc: clean-sweep | duel | Clean Sweep
pays: dp:100
repeat: dp:25
acc: open-road | duel | Open Road
pays: dp:100
repeat: dp:25
acc: deep-pockets | duel | Deep Pockets
pays: dp:100
repeat: dp:25
acc: steep-price | duel | Steep Price
pays: dp:100
repeat: dp:25
acc: long-haul | duel | Long Haul
pays: title:marathoner
repeat: none
acc: tag-closer | duel | Closing Act
pays: dp:100
repeat: dp:25
tag: yes

# --- over a career: tiers; pays T1; T2; T3; T4 ---
acc: trapsmith | career | Trapsmith
tiers: 50, 250, 1000, 3000
pays: dp:100; dp:400; tokens:1 title:trapsmith; dp:1500 poster:trapsmith
acc: spellwright | career | Spellwright
tiers: 100, 500, 2000, 6000
pays: dp:100; dp:400; tokens:1 title:spellwright; dp:1500 poster:spellwright
acc: summoner | career | Summoner
tiers: 150, 1000, 4000, 12000
pays: dp:100; dp:400; tokens:1 title:summoner; dp:1500 poster:summoner
acc: effect-collector | career | Engine Room
tiers: 150, 1000, 3500, 10000
pays: dp:100; dp:400; tokens:1 title:effect-collector; dp:1500 poster:effect-collector
acc: plain-and-proud | career | Plain and Proud
tiers: 25, 100, 400, 1000
pays: dp:100; dp:400; tokens:1 title:plain-and-proud; dp:1500 poster:plain-and-proud
acc: fuser | career | Melting Pot
tiers: 20, 100, 400, 1200
pays: dp:100; dp:400; tokens:1 title:fuser; dp:1500 poster:fuser
acc: tuner | career | In Tune
tiers: 20, 100, 400, 1200
pays: dp:100; dp:400; tokens:1 title:tuner; dp:1500 poster:tuner
acc: stacker | career | Stacked
tiers: 20, 100, 400, 1200
pays: dp:100; dp:400; tokens:1 title:stacker; dp:1500 poster:stacker
acc: linker | career | Linked Up
tiers: 20, 100, 400, 1200
pays: dp:100; dp:400; tokens:1 title:linker; dp:1500 poster:linker
acc: rite | career | By the Rite
tiers: 5, 25, 100, 300
pays: dp:100; dp:400; tokens:1 title:rite; dp:1500 poster:rite
acc: offering | career | Heavy Offering
tiers: 10, 50, 200, 600
pays: dp:100; dp:400; tokens:1 title:offering; dp:1500 poster:offering
acc: damage-dealer | career | Damage Dealer
tiers: 100000, 500000, 2000000, 6000000
pays: dp:100; dp:400; tokens:1 title:damage-dealer; dp:1500 poster:damage-dealer
acc: slow-burn | career | Slow Burn
tiers: 25000, 100000, 500000, 1500000
pays: dp:100; dp:400; tokens:1 title:slow-burn; dp:1500 poster:slow-burn
acc: straight-shot | career | Straight Shot
tiers: 50, 300, 1000, 3000
pays: dp:100; dp:400; tokens:1 title:straight-shot; dp:1500 poster:straight-shot
acc: wrecker | career | Wrecking Crew
tiers: 50, 250, 1000, 4000
pays: dp:100; dp:400; tokens:1 title:wrecker; dp:1500 poster:wrecker
acc: victor | career | Victor
tiers: 10, 50, 250, 1000, 2500
pays: dp:100; dp:400; tokens:1 title:victor; dp:1500 poster:victor; title:victor-legend
acc: well-met | career | Well Met
tiers: 10, 25, 50, 80
pays: dp:100; dp:400; tokens:1 title:well-met; dp:1500 poster:well-met
acc: spotless-run | career | Not a Scratch
tiers: 1, 10, 50, 200
pays: dp:100; dp:400; tokens:1 title:spotless-run; dp:1500 poster:spotless-run
acc: never-out | career | Never Out
tiers: 1, 10, 30, 100
pays: dp:100; dp:400; tokens:1 title:never-out; dp:1500 poster:never-out
acc: from-behind | career | From Behind
tiers: 10, 40, 150, 500
pays: dp:100; dp:400; tokens:1 title:from-behind; dp:1500 poster:from-behind
acc: chain-maker | career | Chain Maker
tiers: 250, 1500, 6000, 18000
pays: dp:100; dp:400; tokens:1 title:chain-maker; dp:1500 poster:chain-maker
acc: bookworm | career | Bookworm
tiers: 300, 2000, 6000, 18000
pays: dp:100; dp:400; tokens:1 title:bookworm; dp:1500 poster:bookworm
acc: many-hands | career | Many Hands
tiers: 3, 10, 25, 50
pays: dp:100; dp:400; tokens:1 title:many-hands; dp:1500 poster:many-hands
acc: streaker | career | On a Roll
tiers: 5, 10, 20, 40
pays: dp:100; dp:400; tokens:1 title:streaker; dp:1500 poster:streaker

# --- in a day / in a week (calendar) ---
acc: opening-bell | day | Opening Bell
pays: dp:100
acc: trap-day | day | Trap Day
pays: dp:100
acc: fresh-pick | day | Fresh Pick
pays: dp:100
acc: extra-shift | day | Extra Shift
pays: dp:100
acc: friday-lights | day | Friday Lights
pays: dp:200
acc: weekend-table | day | Weekend Table
pays: dp:100
acc: old-score | day | Old Score
pays: dp:100
acc: heavy-day | day | Heavy Day
pays: dp:100
acc: quiet-day | day | Quiet Day
pays: dp:100
acc: effect-day | day | Busy Board
pays: dp:100
acc: five-days | week | Five Good Days
pays: dp:300
acc: round-robin | week | Round Robin
pays: dp:300
acc: three-decks | week | Three Decks Deep
pays: dp:300
acc: variety | week | Variety Show
pays: dp:300
acc: big-week | week | Big Week
pays: dp:600

# --- secrets (with the concept's hidden: lines) ---
acc: overkill | duel | Overkill
pays: tokens:2
acc: whisperer | duel | Deck Whisperer
pays: tokens:1
```

Constants beside the file (engine, not data): `RepeatDp = 25`, `RepeatSlots = 3`, `RepeatShareDivisor = 6`,
`WeeklyCap = 1500`, `NewDeckMinDiff = 10`.

## 3. Ledger kinds

In `Ledger` (Profile.cs, sources block), in the existing style:

```csharp
/// <summary>
/// Accomplishments (docs/dev/CAREER-ECONOMY-2026-11-30.md), sources only: an in-duel one's first earning, its repeat pay
/// (on a win's DP, capped), a career tier, an old save's one-time back-fill, and (with the calendar) a daily and a weekly.
/// </summary>
public const string AccomplishDuel = "accomplish.duel", AccomplishRepeat = "accomplish.repeat", AccomplishCareer = "accomplish.career",
    AccomplishBackfill = "accomplish.backfill", AccomplishDay = "accomplish.day", AccomplishWeek = "accomplish.week";
```

| Kind | Paid for |
|---|---|
| `accomplish.duel` | an in-duel accomplishment's first earning (2.4, "First") |
| `accomplish.repeat` | repeat pay (2.2); its own kind so telemetry and `--arbitrage` see the open-ended faucet alone |
| `accomplish.career` | a career tier's DP crossed in play |
| `accomplish.backfill` | tiers met by back-filled stats, paid once on an old save's first load (section 6) |
| `accomplish.day` / `accomplish.week` | calendar challenges; add them to `LedgerCheck`'s source list only when the calendar ships |

No `accomplish.secret`: secrets pay no DP. Tokens and cosmetics have no ledger (as today: `profile.Tokens +=`).
`LedgerCheck.cs` `wantSources` gains the first four kinds. Accomplishments grant **no EXP**.

## 4. The farming proof

Today's anchors: rematch 150 DP and token-only level-ups; the per-duel cap `--arbitrage` enforces is **300 DP a duel**
(Arbitrage.cs header, C3/E7). Duels per hour: 6 (ENDGAME estimate); a champion deck against the weakest opponent ends
in a median 9 turns (measured), so **12 an hour** (estimate) for that farm.

| # | Case | Before | After | Verdict |
|---|---|---|---|---|
| 1 | **Rematch farm**: champion deck vs Rookie Ryo, Beginner Circuit (won 35 of 35 measured) | 150 a win; 900-1,800 DP/h at 6-12/h | 150 + 25 = **175 a win; 1,050-2,100 DP/h** (+17%) | **safe with a rule** (2.2: slots from a sixth of the win) |
| 2 | Same with a loaner | 75 | 75 + 0 (75/6 < 25) | safe |
| 3 | Library, Ladder, guest repeat wins | 150 | 175 | safe (2.2); under the 300 cap |
| 4 | **Concede loop** (match not yet won) | ~110 a concession (loss 50 + level DP, TODO.md); ~6,600 DP/h at a minute each (estimate) | **unchanged**: a concession counts no plays, pays no accomplishment, crosses no tier | safe with a rule (concept 3.11); the existing loop is not this feature's, see decision 8 |
| 5 | **Fast-loss loop** (let the CPU win, no concession) | same as 4, slower | career counters move; each tier pays once. Worst: Trapsmith, 4 traps a ~3-minute loss, 3,000 traps in 750 losses (~37 h) for 2,000 DP = **~54 DP/h** | safe (bounded) |
| 6 | Stalling to pad counts | n/a | in-duel ones are thresholds (once a duel); career tiers once each | safe |
| 7 | Free play, replays, show duels, CPU-vs-CPU | 0 | 0: nothing counts | safe with a rule (concept 3.11; the watched bracket table must skip its tally explicitly) |
| 8 | Tag duels | tag win pay | only Closing Act; its repeat follows 2.2 on the `tag` pay | safe |
| 9 | Borrowed Road (rentals) | Miles, no DP | first-time only; `w` = 0, so no repeat | safe |
| 10 | Back Alley stakes, Alley Brawl, Midnight Open | stake returns; `AlleyEconomy.DuelDp = 0` | first-time once; no repeat (no win's DP) | safe |
| 11 | Locals (entry 1,000; title 900 + 2 packs) | −349 to −416 an entry | unchanged after the first-times: placement pay is not a win's DP, so 0 repeat | **safe with a rule** (2.2 point: win kinds only). With a half-share rule on placement pay, a title would get +75 |
| 12 | The Library cups and Every Era final | 800 first, 150 after | 875 max first, 175 after | safe |
| 13 | New Game+ and the champion lap | champion rate 188-797, prizes once | first-times and tiers never re-pay; repeat 25-75 on champion wins | safe with a rule (concept rule 3) |
| 14 | **Buy/sell to move a counter** | n/a | no accomplishment reads DP spent, packs opened, cards sold, cards or tokens owned, sets, stamps or bounties (static check, section 5) | safe with a rule |
| 15 | Many Hands via bought decks | n/a | worst loop: buy a deck (≥ hundreds of DP, a recipe pack is 300), win once, sell it all back (at most half, `SellPrice`): net ≤ −150 a deck against ~40 DP a deck of tier pay (2,000 over 50 decks) | safe; net negative |
| 16 | Many Hands via renames or one-card swaps | n/a | would count 50 "decks" in 50 rematches | **safe with a rule**: a new deck differs by ≥10 main-deck cards from every counted deck |
| 17 | On a Roll via the rematch farm | n/a | 40 in a row in ~4 h | **safe with a rule**: rematch wins don't move the streak |
| 18 | Tokens from tiers and secrets → Card Trader → Sell desk | n/a | a traded card is added with paid 0, so it sells for 0 | safe |
| 19 | Save-scumming a daily | n/a | the offer is a pure function of (save salt, Day): reloading can't reroll; `accday` pays once a day; days advance only through counted duels | safe with a rule (concept 7.1) |
| 20 | Short calendar days | n/a | weekly cap 1,500 holds only if a week takes ≥30 counted duels | safe with a rule (2.6) |

**Worst farm DP per hour.** Today's worst is the concede loop (~6,600 DP/h, estimate; unchanged). The worst loop this
feature touches is the rematch farm: **900-1,800 DP/h before, 1,050-2,100 DP/h after** (6-12 duels an hour).

**Cut or changed to non-DP:** Long Haul stays a title (stall bait). Secrets pay no DP (Overkill and Whisperer pay
tokens). The finishers' repeat is cut. Nothing else needed cutting.

## 5. What `--arbitrage` must check (new part, `Arbitrage.Career.cs`)

Every loop runs on the engine (`Accomplishments.AfterDuel` with a hand-built `DuelStats`, as `DuelTally` is built by
hand today), at a realistic champion level, and prints its per-duel DP.

| # | Loop | Steps | Expected |
|---|---|---|---|
| K1 | Rematch farm | clear the Beginner Circuit; then 200 rematch wins at match 0 with a `DuelStats` meeting every repeat-eligible accomplishment | `accomplish.repeat` = 25 × 200; nothing else under `accomplish.*` after the first duel; total ≤ 175 a duel, ≤ 300 with levels |
| K2 | First-win slots | one first win in each band (and a loaner first win), stats meeting everything | repeat = 25 × min(3, floor(w/6/25)) for each; first-time pays once in full |
| K3 | Loaner rematch | 200 loaner rematches | repeat 0 |
| K4 | Concede loop | 200 concessions with a full `DuelStats` | `accomplish.*` = 0; career totals unchanged except `duels`, `losses`, `conceded`; no tier crossed |
| K5 | Zero-pay modes | a Locals title run, an alley stake win, an Alley Brawl, a No Limits win, a Road run, a draw, a loss, each twice with full stats | repeat 0 everywhere; first-times pay on the first only; a Locals entry stays DP-negative |
| K6 | New Game+ | earn every first-time and cross tiers; New Game+; repeat the duels; a champion lap | no new `accomplish.duel`, `accomplish.career` or `accomplish.backfill` |
| K7 | Back-fill | load a fixture old save (no `career` lines) twice | `accomplish.backfill` = the expected sum after the first load, unchanged after the second; `careerbf 1` written |
| K8 | Static data check | read `accomplishments.txt` | no `need:` key from the spending set (dp, spent, packs, sold, owned, cards, tokens, sets, stamps, bounties); no `dp:` on a `hidden:` row; `repeat: none` on full-hand, old-school, big-finish, fireworks, long-haul; every amount equals section 2.8 |
| K9 | Many Hands | win with a deck, its rename, a 9-card variant, a 10-card variant | counts 1, 1, 1, 2 |
| K10 | On a Roll | 50 rematch wins after a 3-win streak | best streak stays 3 |
| K11 | Token exit | grant 2 tokens; trade both; sell both cards | DP back = 0 |
| K12 | Calendar (when it ships) | same Day reloaded; a daily met twice; 7 days of every daily and weekly | same offer; paid once; week total ≤ 1,500; Day can't advance without a counted duel |

Exit 1 if any expected value is off. Also rerun `--campaign-sim` with the feature on and compare the first lap's
`accomplish.*` total with section 1.2 (±30%).

## 6. Old saves: the back-fill payout

Back-filled stats that feed a career line: `wins` (Victor), `beaten` (Well Met), `owndeckswon` (Many Hands, from
`libdeck` lines). Everything else starts at zero, so nothing else back-fills a tier.

| Save (read only) | wins | beaten | libdeck | Tiers met | Payout |
|---|---|---|---|---|---|
| **The owner's save** (copy; mid-campaign, 45 duels, level 17) | 38 | 32 | 0 | Victor T1; Well Met T1, T2 | **600 DP** |
| A QA champion save (New Game+ 1, level 42) | 207 | 81 | 0 | Victor T1, T2; Well Met T1-T4 | **2,500 DP + 1 token + title + poster** |
| Theoretical maximum (1,000+ wins, 80 beaten, 50 own decks) | | | | Victor T1-T4, Well Met all, Many Hands all | 6,000 DP + 3 tokens |

**Recommendation: pay it in full, once, in one Gus scene, under `accomplish.backfill`.** It's at most ~2% of what any
such save earned and can never repeat (`careerbf 1`). Capping it adds a rule for nothing.

## 7. Where I disagree with the concept

| Concept | Mine | Why (numbers) |
|---|---|---|
| Repeat share: half of the win | a sixth, in 25s | half: rematch 150 → 225 (+50%), 1,350-2,700 DP/h; a sixth: 175 (+17%) |
| Finishers repeat `dp:small` | first time only | one of the three fires on nearly every win: a flat +25 on every win, not an accomplishment |
| "a win that pays no duel DP pays no repeat" | only a **win's** DP counts | a Locals title's final duel pays 900 placement; a half share would add 75 to every title |
| Streak counts every win | rematches don't move it | 40 in a row against Ryo in ~4 h (35 of 35 won, measured) |
| `owndeckswon` by name / hash | ≥10 main-deck cards differ | a rename makes a new deck: 50 decks in 50 rematches |
| Well Met T4: every profile | 80 | 113 profiles; 74 circuit opponents; a full career reached 81 |
| Ten career thresholds | retuned (2.5) | measured rates: e.g. Chain Maker 100/500/2,500/10,000 reached T4 at 830 duels; Damage Dealer T1 at 9 duels |
| Chain Gang `chainlen >= 5` | 4 | longest chain in 125 measured duels: 3 |
| `accomplish.secret` kind | none | secrets pay no DP |
| Rule 5.2.3 "fast losses accepted" | agree, quantified | ~54 DP/h at worst |

Agree with everything else: win-only, counted-only, concessions count no plays, first-time once per save, Long Haul
title only, no spending-keyed line, bounties untouched.

## 8. Owner decisions (recommendation first; the default I assumed)

1. **Repeat pay:** 25 a repeat, at most 3, slots from a sixth of the win's DP (default) / first time only (the rematch
   farm stays at 150) / the concept's half (175 → 225).
2. **Finisher accomplishments:** first time only (default) / repeat like the others.
3. **Old saves:** pay the back-fill in full once, in a Gus scene, `accomplish.backfill` (default; 600 DP for your save) /
   record without pay.
4. **On a Roll:** rematch wins don't move the streak (default) / every win counts.
5. **Tier values:** 100 / 400 / 1 token + title / 1,500 + poster (default) / one and a half times that, if the first
   lap should feel it more (~9% instead of ~6%).
6. **Calendar prizes:** daily 100 (Friday 200), weekly 300 (Big Week 600), cap 1,500 a week, a week ≥30 counted duels
   (default) / no DP for dailies (titles and stamps only).
7. **Many Hands:** a new deck differs by 10 or more main-deck cards (default) / any content-hash change.
8. **The existing concede loop (~110 DP a concession):** fix it separately, paying a concession's level-ups in tokens as
   a rematch's are (default; not part of this feature) / leave it as the owner ruled on 2026-11-21.

## 9. Not verified

- **Measured:** per-duel rates (2.3) and the share of wins meeting each accomplishment, from 125 CPU-vs-CPU duels in 7
  pairings, play-by-play parsed by a scratch script. Approximations in that parser: "spells/traps as a card" = any
  activation from hand or the Spell/Trap Zone (continuous effects counted again, so high); Extra Deck kinds = Special
  Summons of an Extra Deck card (revivals counted); tribute, ritual, burn, battle kills, comeback, second-wind,
  last-light and the other "not parsed" rows were not measured. The back-fill inputs (wins, beaten, libdeck) were read
  from a copy of the owner's save and a QA champion save, read only.
- **CPU pilots, not people.** People with combo decks likely meet Knockout, Quick Draw, Grand Parade and Full Spectrum
  more often than 0 of 68; people also stall and chase. The repeat pay is capped at 3, so this changes repeat DP by at
  most 25 a duel.
- **Simulated:** tier reach by stage (2.5), as rate × duels, no variance.
- **Estimated:** duels in a lap (210), duels per hour (6, and 12 for the farm), the concede loop's minute, the stage
  totals in 1.2 (built from those), the post-game's ~175,000, ritual/tribute/burn/battle-kill/comeback rates, Many
  Hands' pace, the calendar's week length.
- **From the code:** every pay, price, share, the 300-a-duel cap, token price, paid-0 trades, the ledger.
- **Not run:** `--arbitrage`, `--campaign-sim` or `--postgame-sim` with the feature (it doesn't exist yet); the loops in
  section 5 are the checks to run once it does.
