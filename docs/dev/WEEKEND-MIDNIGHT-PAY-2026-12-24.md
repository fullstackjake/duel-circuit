# The Weekend Cup and the Midnight Open: a finish bonus (Economy Designer, 2026-12-24)

Design only, no code. Linear JAK-156. It answers the owner's decision 7 of
[ECONOMY-TARGETS-2026-12-23.md](ECONOMY-TARGETS-2026-12-23.md): "Fix the Weekend Cup and Midnight Open first, with a
finish bonus about the entry, each in its own pass." It also covers the owner's wish to reward finishing an event,
even one you lose, with no pay for not playing. The worked example is the capsule's R1-R8
([CAPSULE-PAY-PROPOSAL-2026-12-23.md](CAPSULE-PAY-PROPOSAL-2026-12-23.md)). `Camp/` = `src/Ygo.Engine/Campaign/`,
`Har/` = `src/Ygo.Harness/`, `Uni/` = `unity/Assets/Scripts/`.

Tags: **(measured)** is the harness at HEAD on 2026-12-24, run as `--arbitrage --only Weekend` and `--only Daytime`
from `build/bin/econ-weekend`. Both passed. **(model)** is an exact sum over every path at a fixed chance a duel. It
matches the measured weekend to the DP at p 0.55 and 0.75. **(Ev9)** is the bracket odds model in
[ALLEY-ECONOMY-2026-11-01.md](ALLEY-ECONOMY-2026-11-01.md) Evidence 9. **(guess)** is an assumption.

## 0. Summary

| | Weekend Cup | Midnight Open |
|---|---|---|
| Band | **Average** (2,000-5,000). It opens at the Rookie Cup, the second circuit | **End game** (2,000-10,000). It opens after The Black Market, deep in the post-game alley |
| Today, par player | -200 DP a weekend, -290 to -2,840 DP an hour by room (model; measured within 60) | -1,862 DP an entry, -3,585 DP an hour (Ev9 odds; placement pay measured) |
| Recommendation | **A finish bonus by Saturday record.** Play all three Saturday rounds and Gus returns your entry less 50, plus a fixed amount for each Saturday win. Placement pay and packs stay as today | **A finish bonus of 2,400 for playing every game out**, plus steeper placement pay (champion first): 4,000 / 1,800 / 900 / 400 / 0 |
| Par after | 1,960-2,040 DP an hour in every room (normal pace) | 2,313 DP an hour (normal pace) |
| Strong after | 2,400-2,760 an hour (p 0.75, normal pace); 4,810-5,530 at the fast pace | 2,632 (the 1,947 deck) to 3,613 (p 0.90) an hour at normal pace; 5,264-7,226 at the fast pace |
| Best case, fastest | 5,780-6,800 an hour (a 3-0 title in 30 minutes) | 9,360 an hour (a title in 5 duels, 25 minutes) |
| Throwing every duel | -50 a weekend | -100 an entry |
| Conceding or quitting | -entry (Close up, or concede every round) | -2,500 (concede or leave the round of 16) |

Both stay DP-negative for every path with no played win. Both make finishing worth far more than conceding.

## 1. Assumptions, and what the docs got wrong against the code

**Pace (ECONOMY-TARGETS §1).** Normal play is 6 duels an hour, 10 minutes a duel. The fastest pace is 12 an hour, 5
minutes a duel. A mode's floor is checked at normal pace and its ceiling at the fastest. DP an hour here is DP net of
the entry, divided by the expected duels at that pace. Calendar time units (`rounds: ... cost 3`) are not minutes and
are not used.

**Players.**
- **Weekend Cup:** p = the chance to win a duel against the room. p 0.50 is a deck rated at the room's median seat
  (measured row "c median": the model at p 0.50 is within 60 DP of it in every room). This is **par**, as gap 0 is
  par in the capsule. p 0.55 and 0.75 are DAYTIME-ECONOMY 4.2's average and strong players (measured rows a and b,
  exact). p 0.90 is a post-game deck in a low room (guess). Expected duels a weekend: 4.12 / 4.36 / 5.35 / 5.88.
  Title odds: 12.5% / 18.2% / 53.4% / 85%.
- **Midnight Open:** Ev9's three decks, solved for a chance a round (round of 16, quarter-final, semi-final) and a
  chance a game in the best-of-three final. 1,800: p 0.575, q 0.41, 2.38 duels. **1,900 ("a champion's best deck",
  title 20%): par**, p 0.711, q 0.537, 3.12 duels. 1,947 (the top-rated deck, `campaign/deck-ratings.txt:35`): p 0.761,
  q 0.592, 3.43 duels. Two stress rows stand in for human skill on top: p 0.85 / q 0.70 and p 0.90 / q 0.75 (guess).

**Which band.** ECONOMY-TARGETS §3 lists both events in the end-game band. The code says otherwise for the cup:
- The Weekend Cup opens when the Rookie Cup is beaten (`campaign/weekend.txt:30`). That is the second circuit
  (`campaign/circuits.txt:57`). Its Beginner room is open from then on, so the cup is first-hour content. **It is held
  to the average band in every room** (decision W2 offers the end-game band for the top rooms).
- The Midnight Open opens once The Black Market is cleared (`campaign/alley-events.txt:375`). The alley opens only
  after a Library cup is cleared (`Camp/BackAlley.cs:787-791`). The Library opens only after the Gauntlet
  (`Camp/Library.cs:203-210`). **The Open is end-game content.**

**One rule carried from the capsule (owner, 2026-12-23).** A worst record played out pays back almost the whole entry
but stays a little below it (CAPSULE-PAY R2). So throwing duels without conceding never pays. Here that means a
played 0-3 nets -50 at the cup and a played round-of-16 loss nets -100 at the Open.

**Docs checked against the code (the code wins):**
- ECONOMY-TARGETS §3 calls the Weekend Cup end-game content. It isn't (above).
- DAYTIME-ECONOMY §1 cites the Open's cost 3 at `calendar.txt:43`. It is `:44`, and `campaign/daytime.txt:48`
  overrides it to cost 1, Late only.
- The Open's numbers live in two places: `Camp/AlleyEconomy.cs:76-77` (used: `Camp/Brackets.cs:322-345`) and
  `campaign/alley-events.txt:376-380` (parsed by `Camp/BackAlley.cs:310-311`, checked equal by the alley test). Change
  both together.
- Every other number in DAYTIME-SPEC 6.6 and 8.4 and in DAYTIME-ECONOMY 4.1-4.3 matches the code and the measured run.

## 2. The Weekend Cup

### 2.1 What it costs and pays today

| Fact | Where |
|---|---|
| 8 seats. Saturday: 3 rounds by record, best of one. Sunday: the top 4, semis best of one, final best of three | `campaign/weekend.txt:32-34` |
| One entry a week. No loaners, no dropping between rounds | `weekend.txt:37`; `Camp/WeekendCup.cs:576-602` |
| Entry by room: 300 / 450 / 600 / 1,000 / 1,500 / 2,500 / 3,000, Library 1,000, spent under `weekend.entry` | `weekend.txt:40-47`; `WeekendCup.cs:617` |
| Placement pay (1st, 2nd, 3rd-4th, 1-2, 0-3): 90 / 65 / 40 / 15 / 0% of the entry, under `weekend` | `weekend.txt:40-47`; `WeekendCup.cs:836-850` |
| The parser refuses any pay at or above the entry, and any list that rises | `Camp/WeekendSchedule.cs:216-224` |
| Duels pay no DP and no repeat pay. Level-ups pay tokens | `WeekendCup.cs:732-737` |
| Prize packs 4 / 3 / 2 / 1 / 1, +1 for a 3-0. Below the cut, a pack only if all three rounds were played (`AllPlayed`). Copies are Paid 0 and sell for 0 | `weekend.txt:39-47`; `WeekendCup.cs:817-822, 853-875` |
| A concession or a duel left mid-way is a loss that isn't "played": no EXP, no Saturday pack | `WeekendCup.cs:703-706, 740` |
| Close up with rounds unplayed: each one is a loss, not played | `WeekendCup.cs:924-952` |
| Skipping Sunday pays exactly a lost semi | `WeekendCup.cs:853-875, 887-916`; guard `Har/Arbitrage.Weekend.cs:106-110` |
| First title in each room: 1 Card Token (one-time) | `weekend.txt:38`; `WeekendCup.cs:896-902` |
| Calendar (counted apart, inside the 1,500 weekly cap): Weekend Table 100, Big Week 600 | measured WEEKEND-CHALLENGES lines |

**Measured today** (`--arbitrage --only Weekend`, 20,000 weekends a room and player; net DP a weekend):

| Room | Entry | c median (par) | a p 0.55 | b p 0.75 | d best seat | DP an hour, par / p 0.75 (model, normal pace) |
|---|---|---|---|---|---|---|
| Beginner | 300 | -199 | -185 | -119 | -167 | -291 / -133 |
| Novice | 450 | -308 | -268 | -157 | -198 | -427 / -177 |
| Intermediate | 600 | -373 | -350 | -205 | -321 | -556 / -230 |
| Advanced | 1,000 | -667 | -598 | -352 | -503 | -945 / -392 |
| Expert | 1,500 | -1,038 | -895 | -528 | -630 | -1,427 / -590 |
| Master | 2,500 | -1,654 | -1,481 | -870 | -1,146 | -2,355 / -980 |
| Gauntlet | 3,000 | -2,004 | -1,787 | -1,060 | -1,341 | -2,836 / -1,177 |
| Library | 1,000 | -685 | -595 | -352 | -385 | -945 / -392 |

Packs a weekend (measured): 2.24 at p 0.55 and 3.43 at p 0.75. They are cards, never DP.

### 2.2 Why it is negative

- Every placement pays less than the entry, the title included (90% at most). The parser enforces it
  (`WeekendSchedule.cs:216-217`). That came from Locals' shape and owner decision 4 of DAYTIME-ECONOMY.
- The duels pay nothing. A weekend is 4-6 duels of unpaid time beside an entry that never comes back.
- So the cup is a pack shop paid for in DP. Every room and every player loses DP (the measured guard at
  `Har/Arbitrage.Weekend.cs:394-395` asserts it).
- Losing the room's pack is the only reason today to finish a lost Saturday.

### 2.3 Options

#### Option A (recommended): a finish bonus by Saturday record

**Rules.**
1. **The finish bonus.** Play all three Saturday rounds and the bonus is paid when round 3 is decided. It is your
   entry less 50, plus W for each Saturday round won. "Played" is today's `AllPlayed` rule
   (`WeekendCup.cs:817-822`): every round of yours ended `Natural`, `TurnCap` or `YataLock` (`GameCalendar.Counts`,
   `Camp/GameCalendar.cs:312`). It is the same rule as the room's Saturday pack.
2. **Miss it** with any conceded round, any duel left mid-way, or any round lost to Close up. Then no bonus is paid,
   not even part of it.
3. **Placement pay, packs, the sweep pack and the first-title token stay exactly as today.** Every placement stays
   below the entry, as the parser rule says.
4. **Sunday is unchanged.** The cut pays its placement steps and packs. Skipping Sunday still equals losing the semi.

**W is set by room so that par makes about 2,000 an hour in every room** (model, p 0.50, 10-minute duels). Rounded
to 50. W falls in the top rooms because their placement pay is already large. The data form is one list per room,
written beside `pay` and `packs` (§2.4):

| Room | Entry | W | Finish bonus at 0-3 / 1-2 / 2-1 / 3-0 | Placement (unchanged) |
|---|---|---|---|---|
| Beginner | 300 | 900 | 250 / 1,150 / 2,050 / 2,950 | 250, 200, 100, 50, 0 |
| Novice | 450 | 850 | 400 / 1,250 / 2,100 / 2,950 | 400, 300, 200, 50, 0 |
| Intermediate | 600 | 800 | 550 / 1,350 / 2,150 / 2,950 | 540, 400, 250, 100, 0 |
| Advanced | 1,000 | 700 | 950 / 1,650 / 2,350 / 3,050 | 900, 650, 400, 150, 0 |
| Expert | 1,500 | 600 | 1,450 / 2,050 / 2,650 / 3,250 | 1,350, 1,000, 600, 200, 0 |
| Master | 2,500 | 350 | 2,450 / 2,800 / 3,150 / 3,500 | 2,250, 1,600, 1,000, 400, 0 |
| Gauntlet | 3,000 | 250 | 2,950 / 3,200 / 3,450 / 3,700 | 2,700, 1,950, 1,200, 450, 0 |
| Library | 1,000 | 700 | 950 / 1,650 / 2,350 / 3,050 | 900, 650, 400, 150, 0 |

Superseded for the Master, Gauntlet and Library rooms by the W2 retune in §2.5 (W 600 / 500 / 950).

**DP a weekend and an hour** (model; net of the entry; the hour at 10-minute duels, "fast" at 5):

| Room | Par p 0.50: net / hour | p 0.55: net / hour | Strong p 0.75: net / hour / fast | p 0.90: net / fast | Best case (3-0, final 2-0): net / fast (30 min) |
|---|---|---|---|---|---|
| Beginner | 1,400 / 2,036 | 1,550 / 2,131 | 2,156 / 2,420 / 4,840 | 2,609 / 5,324 | 2,900 / 5,800 |
| Novice | 1,381 / 2,009 | 1,534 / 2,109 | 2,155 / 2,418 / 4,837 | 2,613 / 5,334 | 2,900 / 5,800 |
| Intermediate | 1,368 / 1,989 | 1,520 / 2,090 | 2,145 / 2,407 / 4,813 | 2,606 / 5,319 | 2,890 / 5,780 |
| Advanced | 1,350 / 1,964 | 1,509 / 2,076 | 2,175 / 2,441 / 4,882 | 2,664 / 5,438 | 2,950 / 5,900 |
| Expert | 1,369 / 1,991 | 1,542 / 2,120 | 2,274 / 2,552 / 5,105 | 2,806 / 5,728 | 3,100 / 6,200 |
| Master | 1,356 / 1,973 | 1,544 / 2,123 | 2,364 / 2,653 / 5,306 | 2,955 / 6,032 | 3,250 / 6,500 |
| Gauntlet | 1,375 / 2,000 | 1,576 / 2,167 | 2,463 / 2,764 / 5,529 | 3,097 / 6,322 | 3,400 / 6,800 |
| Library | 1,350 / 1,964 | 1,509 / 2,076 | 2,175 / 2,441 / 4,882 | 2,664 / 5,438 | 2,950 / 5,900 |

- **Against the average band:** par sits on the 2,000 floor in every room. The strong player at the fastest pace makes
  4,810-5,530. That is up to 11% over the 5,000 ceiling, in the Expert room and above. The best case stays under
  the 10,000 flag by a third. (The capsule's +300 player is 20% over its ceiling at 50 minutes; CAPSULE-PAY R3.)
- **Pushing up is never a trap:** par pays the same in every room (1,964-2,036). A strong player earns more the harder
  the room: at p 0.75, 2,420 in the Beginner room and 2,764 in the Gauntlet. The best case is 2,900 in the Beginner
  room and 3,400 in the Gauntlet.
- **A week is small:** one entry a week means 1,350-1,575 at par and 2,150-2,460 when strong. Add at most 700 from the
  calendar, under its own cap.

**What each path nets** (all three rounds played unless stated; Sunday as named):

| Room | 0-3 | 1-2 | 2-1, semi lost | 2-1, final lost | 2-1, title | 3-0, title |
|---|---|---|---|---|---|---|
| Beginner | -50 | +900 | +1,850 | +1,950 | +2,000 | +2,900 |
| Advanced | -50 | +800 | +1,750 | +2,000 | +2,250 | +2,950 |
| Master | -50 | +700 | +1,650 | +2,250 | +2,900 | +3,250 |
| Gauntlet | -50 | +650 | +1,650 | +2,400 | +3,150 | +3,400 |

A losing Saturday played out now nets +650 to +900, and the room's pack still comes with it. That is the owner's
"finishing is rewarded."

**Worst cases** (exact):

| Case | Net |
|---|---|
| Close up before round 1, or concede every round | **-entry** (-300 to -3,000) |
| A played 0-3, every duel thrown | **-50** in every room (and a loss's EXP, paid in tokens) |
| 0-2, then Close up (round 3 lost unplayed) | -entry, against -50 for playing it out |
| One real win, two concessions | -entry + the 1-2 pay: -250 (Beginner) to -2,550 (Gauntlet) |
| 2-0, concede round 3, skip Sunday | -entry + the 3rd-4th pay (in the cut at 2-1, no bonus): -200 to -1,800 |
| A duel left mid-way, settled at the next load | as a concession: no bonus |
| Re-entering | impossible: one entry a week (`WeekendCup.cs:589-596`) |

Every path with no played win loses DP. Every abandoned path pays less than its played twin, because the twin gets
the bonus. Conceding a hopeless round costs the whole bonus, about the entry and up to 3W. That is the intended
price: losing is fine, quitting is not.

**Room choice for a post-game deck (model; its odds in each room are unmeasured).** At p 0.97 (the odds cap,
`Camp/Brackets.cs:299`) the Beginner room nets 2,814 a weekend (2,819 an hour). The Gauntlet at p 0.70 nets 2,235
(2,623 an hour). So a post-game deck makes up to about 580 DP a week more in the Beginner room. Its five prize packs
there are TP7 (250 at the counter), against UP02 (900) in the Gauntlet. Decision W5.

**Sunday in the low rooms.** Sunday's DP over a lost semi is small there. In the Beginner room it is about 60 (par)
to 110 (p 0.75) for 2.2-2.8 duels, about 170-230 an hour. In the Gauntlet it is 560-1,040, about 1,500-2,240 an
hour. In the low rooms Sunday is played for the title, its packs, the token and Big Week (600). Decision W4 offers
a richer Sunday.

#### Option B: pay as it lands, like the capsule

Each played win, Saturday or Sunday, pays W' as it lands. Playing all three Saturday rounds pays a finish bonus of
the entry less 50. W' is set by room for par 2,000: 650 / 600 / 600 / 500 / 450 / 250 / 200, Library 500.

- Par 1,936-2,055 an hour. Strong (p 0.75): 2,894-3,087 at normal pace, 5,789-6,174 fast. p 0.90 fast: 6,803-7,390.
- **Two flaws:**
  - One real win plus two concessions is DP-positive in the three low rooms: +400 / +200 / +100. The capsule kept this
    case negative (R6).
  - The title nets more in the Beginner room (+4,100) than in the Gauntlet (+3,850). A harder room pays less for the
    best player.
- It is closer to the capsule's feel: every win shows its DP at once.

#### Option C: the owner's line as written, a finish bonus of the entry less 50 and nothing else

- Par (p 0.50) makes 73 an hour in the Beginner room and 1,455 in the Gauntlet. Strong (p 0.75, fast) makes 295 to
  4,266. The best case makes 400 to 5,300.
- Every room's par is below the 2,000 floor. The low rooms barely break even, because their entries, and so their
  bonuses, are small.
- It is the simplest to build. The worst cases match Option A's (a played 0-3 nets -50).

A finish bonus above the entry (with no win pay) was rejected. It would make a thrown 0-3 pay, against the
capsule's rule.

### 2.4 Guards that change (Option A)

**Ledger kinds.** One new source: **`weekend.finish`**, earned only in `WeekendCup.AfterRounds`
(`WeekendCup.cs:853`) when `AllPlayed`. `weekend` (placement) and `weekend.entry` are unchanged
(`Camp/Profile.cs:881`). The bonus is paid once a weekend. Record it in the `weekendpaid` line as a third number
(`WeekendCup.cs:181-183`; old saves read it as 0). Run `--renumber-test` for the changed line.

**Data and parser.**
- The division line (`WeekendSchedule.cs:358`, 7 parts) gains an optional 8th part, `finish <0-3>,<1-2>,<2-1>,<3-0>`.
  The list holds `Rounds + 1` numbers and never falls with a better record.
- The parser rule: `finish[0] + pay[last] < entry`, so a played 0-3 nets below 0. Each step adds at most 2,000.
- Keep "every pay below the entry" (`:216-217`) for placement only. Update the format comment at `weekend.txt:20-24`.

**Harness.**
- `Har/WeekendTest.cs`:
  - `Rig.DpBack` (`:304`) sums `weekend` and `weekend.finish`;
  - `Want` (`:455-456`) adds the bonus when the path played all three rounds;
  - Step 1 (`:504`) checks each room's finish list.
  - Two new paths, "1 win then 2 concessions" (`WCC`) and "3-0 with round 3 thrown". The existing "0-3" path (`LLL`) is
    the throw case.
- `Har/Arbitrage.Weekend.cs` D9:
  - `:86-87` and `:104-105`: the placement-below-entry checks read `weekend` only.
  - New: a played 0-3 nets exactly -50 in every room. Every path with no played win nets at most -50. A conceded
    path never earns `weekend.finish`.
  - `:111-112` (the twin rule) stays and gets stronger.
- D10 `:244-247`: its `allIn < 1` counts the cup's pay against the counter's packs. Restrict it to `weekend`, or drop
  it. The pack point (at most 50% back) stands.
- The measured weekend, `:382` and `:394-395` ("no room and player is DP-positive"), is replaced by **D13, the band
  row** (ECONOMY-TARGETS §6):
  - It prints c median at 10-minute duels and notes any room below 2,000.
  - It prints b (p 0.75) at 5-minute duels and notes any room above 5,000.
  - It fails if the best case (a 3-0 title at 5-minute duels) is above 10,000 an hour in any room.
  - "Skipping Sunday never pays more" stays.
- WEEKEND-CHALLENGES (`:180`) prints the finish beside the best placement.
- `Har/LedgerCheck.cs`:
  - the scripted weekend (`:561-571`) expects `div.Pay[2]` under `weekend` and `entry - 50 + 3W` under
    `weekend.finish`;
  - `wantSources` (`:617-622`) adds `weekend.finish`.
  - `PayTo`'s news allowance (`:1633-1636`) and `NewsDpOk` (`:1697-1712`) allow one `Earn(Ledger.Weekend, ...)`. The
    bonus's method needs its own entry, or `NewsDpOk` accepts either kind.
  - New: no `weekend*` key is earned except `weekend` and `weekend.finish`.
- `Har/Arbitrage.Concede.cs`: add the cup. 200 conceded rounds and 200 left rounds earn no `weekend.finish` and no EXP.

**Unity.**
- `Uni/WeekendScreen.cs`: the pay rows gain the finish row ("Play all three rounds: +X DP").
- `Uni/DuelController.WeekendCheck.Screens.cs:256-257`: its "place pays at or above the entry" problem stays for
  placement; add the finish rows. Also `Uni/DuelController.WeekendCheck.cs:318`.
- The Saturday result line names the bonus.

### 2.5 Owner decisions: the Weekend Cup (recommendation first)

**Decided (owner, 2026-12-24): W2 takes the second option, the end-game band (2-10k DP/h) for the Master, Gauntlet and Library rooms; the other rooms stay in the average band. Every other recommendation (W1, W3-W6) as written. The W table for those three rooms is not worked out here: it is retuned for the end-game band before building.**

#### W2 retune (Economy Designer, 2026-12-24)

The Master, Gauntlet and Library rooms move to the end-game band. Only their W changes. The entry less 50, the
all-played rule, placement pay, packs and Sunday stay as in Option A. The model was rebuilt from §1 and §2.3: every
8-seat, 3-round path at a fixed p, the cut exactly the 3-0 and the 2-1s, the semi best of one and the final best of
three. At the old W it gives the old §2.3 DP table to the DP in all eight rooms (model).

**W by room** (the five lower rooms unchanged):

| Room | Entry | W | Finish bonus at 0-3 / 1-2 / 2-1 / 3-0 | Placement (unchanged) |
|---|---|---|---|---|
| Beginner | 300 | 900 | 250 / 1,150 / 2,050 / 2,950 | 250, 200, 100, 50, 0 |
| Novice | 450 | 850 | 400 / 1,250 / 2,100 / 2,950 | 400, 300, 200, 50, 0 |
| Intermediate | 600 | 800 | 550 / 1,350 / 2,150 / 2,950 | 540, 400, 250, 100, 0 |
| Advanced | 1,000 | 700 | 950 / 1,650 / 2,350 / 3,050 | 900, 650, 400, 150, 0 |
| Expert | 1,500 | 600 | 1,450 / 2,050 / 2,650 / 3,250 | 1,350, 1,000, 600, 200, 0 |
| **Master** | 2,500 | **600** (was 350) | 2,450 / 3,050 / 3,650 / 4,250 | 2,250, 1,600, 1,000, 400, 0 |
| **Gauntlet** | 3,000 | **500** (was 250) | 2,950 / 3,450 / 3,950 / 4,450 | 2,700, 1,950, 1,200, 450, 0 |
| **Library** | 1,000 | **950** (was 700) | 950 / 1,900 / 2,850 / 3,800 | 900, 650, 400, 150, 0 |

The §2.4 parser rules hold in every room: `finish[0] + pay[last]` is the entry less 50, the list rises by W, and the
largest step is 950.

**DP a weekend and an hour, the three rooms** (model; net of the entry; the hour at 10-minute duels, "fast" at 5):

| Room | Par p 0.50: net / hour | p 0.55: net / hour | Strong p 0.75: net / hour / fast | p 0.90: net / fast | Best case (3-0, final 2-0): net / fast (30 min) |
|---|---|---|---|---|---|
| Master | 1,731 / 2,518 | 1,956 / 2,690 | 2,927 / 3,284 / 6,569 | 3,630 / 7,410 | 4,000 / 8,000 |
| Gauntlet | 1,750 / 2,545 | 1,988 / 2,734 | 3,026 / 3,396 / 6,791 | 3,772 / 7,700 | 4,150 / 8,300 |
| Library | 1,725 / 2,509 | 1,922 / 2,643 | 2,738 / 3,072 / 6,145 | 3,339 / 6,816 | 3,700 / 7,400 |

**What each path nets** (all three rounds played; Sunday as named):

| Room | 0-3 | 1-2 | 2-1, semi lost | 2-1, final lost | 2-1, title | 3-0, title |
|---|---|---|---|---|---|---|
| Master | -50 | +950 | +2,150 | +2,750 | +3,400 | +4,000 |
| Gauntlet | -50 | +900 | +2,150 | +2,900 | +3,650 | +4,150 |

The worst cases don't move: conceding every round is -entry, and one real win with two concessions is -2,100 (Master),
-2,550 (Gauntlet) and -850 (Library).

**Why these W:**
- **Par is level across the three rooms:** 2,509-2,545 an hour, against 1,964-2,036 in the five average rooms. The
  step up from the Expert room (1,991) is the band the owner chose. Inside the band, par is the same, so pushing from
  the Master room to the Gauntlet is never a trap.
- **A strong player earns more the harder the room:** at p 0.75, 2,552 in the Expert room, 3,284 in the Master room and
  3,396 in the Gauntlet. The Library room's field is the Format Library's older-era decks, so it is placed below the
  Gauntlet (guess): 3,072. The best case climbs the same way: 6,200, 8,000, 8,300 (Library 7,400).
- **The ceiling keeps a margin:** the best case is 17-26% under 10,000 and p 0.90 tops out at 7,700. Duel length is
  unmeasured (§4). At 4-minute duels the Gauntlet's best case would be 10,375. The most the 10,000 rule allows is
  W 900 / 750 / 1,350 (best case 9,800). Raising W after D13 is a gift; lowering it is a takeback.
- **W5 nearly closes:** a post-game deck in the Beginner room at p 0.97 nets 2,814 a weekend (2,819 an hour). In the
  Gauntlet at p 0.70 it now nets 2,760 (3,240 an hour, was 2,235), and in the Master room at p 0.80 it nets 3,172. The
  gap was 580 a week for the Beginner room. It is now 54, and the top rooms pay more an hour and better packs. W5's
  recommendation stands, with less to accept.
- **A week stays small:** one entry a week, so 1,725-1,750 at par and 2,738-3,026 when strong.

**D13's band row for these three rooms** uses the end-game band. It notes c median below 2,000 at 10-minute duels and
b (p 0.75) above 10,000 at 5-minute duels, not above 5,000. The best-case fail line (above 10,000) is the same in all
eight rooms. Where §0, §2.3 and §4 give these three rooms' old numbers, this subsection supersedes them.

**Expected measured D13** (model; net DP a weekend; the harness within ±60 a weekend, as in §4):

| Room | c median (p 0.50) | b (p 0.75) | c median an hour, normal | b an hour, fast |
|---|---|---|---|---|
| Beginner | 1,400 | 2,156 | 2,036 | 4,840 |
| Novice | 1,381 | 2,155 | 2,009 | 4,837 |
| Intermediate | 1,368 | 2,145 | 1,989 | 4,813 |
| Advanced | 1,350 | 2,175 | 1,964 | 4,882 |
| Expert | 1,369 | 2,274 | 1,991 | 5,105 |
| Master | 1,731 | 2,927 | 2,518 | 6,569 |
| Gauntlet | 1,750 | 3,026 | 2,545 | 6,791 |
| Library | 1,725 | 2,738 | 2,509 | 6,145 |

1. **W1, the shape.**
   - **A finish bonus by Saturday record: the entry less 50 plus W a Saturday win, all three rounds played (Option A,
     recommended).**
   - Pay as it lands (Option B): one win plus two concessions pays in three rooms, and the title pays less in harder
     rooms.
   - The entry less 50 only (Option C): below the floor in every room.
2. **W2, the band.**
   - **The average band in every room (recommended):** the cup opens at the Rookie Cup.
   - The end-game band for the Master, Gauntlet and Library rooms only: they could pay about twice as much at the top.
     A post-game player would then always pick them. There is no farm, because the cup runs once a week.
3. **W3, what "finished" means.**
   - **All three Saturday rounds played, the bonus whole or nothing: today's `AllPlayed`, the Saturday pack's rule
     (recommended).**
   - A third of the bonus for each played round: gentler on one concession, but a Close up mid-Saturday then still
     pays.
4. **W4, Sunday.**
   - **As today: placement steps and packs, nothing else (recommended).**
   - Raise 2nd and 1st to at least 600 and 1,200 in the five low rooms (W lowered to 750 / 750 / 750 / 700, Library
     700). Sunday then pays about 1,070 an hour at par in the Beginner room. But 1st would rise above the entry there,
     which breaks the owner's 90% rule of 2026-12-03, and the Beginner title would pay as much as the Gauntlet's
     (3,400 each).
5. **W5, a post-game deck in a low room.**
   - **Accept it (recommended):** at most about 580 DP a week more than the Gauntlet room, for packs worth a quarter
     as much.
   - Make rooms two bands below your highest beaten band pay no finish bonus.
6. **W6, an entry under way at the update.**
   - **It finishes under the new rules (recommended).** `AllPlayed` reads saved table state (`Swiss` tables keep
     `Played`), so nothing is guessed.
   - Old rules for old entries.

## 3. The Midnight Open

### 3.1 What it costs and pays today

| Fact | Where |
|---|---|
| 16 seats, single elimination; you are seed 2, Ilara Gale seed 1; the final best of three | `campaign/alley-events.txt:372-392`; `Camp/Brackets.cs:419-447` |
| Entry 2,500 under `alley.brackets`, never refunded | `Camp/AlleyEconomy.cs:76`; `Brackets.cs:577-586` |
| Placement pay (champion, finalist, semi, quarter, round of 16): 1,500 / 1,000 / 600 / 300 / 100 under `alley`, paid at the knockout or at the title | `AlleyEconomy.cs:77`; `Brackets.cs:816-823, 892-893` |
| Contraband Packs 4 / 2 / 1 / 0 / 0 (Paid 0, sell for 0); 1 Card Token on the first title (one-time) | `AlleyEconomy.cs:76-77`; `Brackets.cs:283-284` |
| Duels pay no DP; level-ups pay tokens | `Brackets.cs:832-834` |
| `RecordYours` gets no duel end: a concession and a played loss are the same | `Brackets.cs:779` (no `DuelEnd`); `Uni/DuelController.Brackets.cs:566-568` has `reason` but doesn't pass it |
| Leaving mid-duel is a loss (`SettleAbandoned`) | `Brackets.cs:848-858`; `Uni/DuelController.Brackets.cs:504-519` |
| Entry: Late only, cost 1; one entry a day, unless Overtime (1,500 post-game) lets you re-enter, free to the event's 8th duel | `campaign/daytime.txt:48, 69`; measured D11 |

**Measured today** (D11, net DP an entry by placement): champion -1,000, finalist -1,500, semi -1,900, quarter
-2,200, round of 16 -2,400. Never positive. With Overtime, measured: three entries the same day, each -2,400, plus
1,500 for the Overtime.

**Today by player** (Ev9 odds over the placement pay):

| Deck | Title | Duels | Net an entry | DP an hour, normal / fast |
|---|---|---|---|---|
| 1,800 | 7% | 2.38 | -2,075 | -5,236 / -10,473 |
| **1,900 (par)** | 20% | 3.12 | **-1,862** | **-3,585** / -7,169 |
| 1,947 | 28% | 3.43 | -1,758 | -3,074 / -6,149 |
| p 0.90, q 0.75 | 62% | 4.44 | -1,378 | -1,861 / -3,723 |

Packs (Ev9, cards only): 1,333 / 2,455 / 3,016 an entry at 1,800 / 1,900 / 1,947.

### 3.2 Why it is negative

- The title pays 1,500 for a 2,500 entry, so every placement loses DP. ALLEY-ECONOMY named it "the prestige sink" on
  purpose.
- A round-of-16 exit, the most common result for a par deck (29%), returns 100 for a 10-minute duel.
- There is no reason to play a hopeless game out. A concession costs exactly what a played loss costs.

### 3.3 Options

#### Option A (recommended): 2,400 back for playing every game out, and a steeper placement list

**Rules.**
1. **The finish bonus: 2,400.** It is paid when you are knocked out or crowned, under a new `alley.finish`, if none
   of your games in this Open was conceded or left. A game is played if it ended `Natural`, `TurnCap` or `YataLock`.
2. **Placement pay: champion 4,000, finalist 1,800, semi 900, quarter 400, round of 16 0.** It is paid at the
   knockout or the title, as today, whatever the ends. The record earns it: every DP of it comes from a won match.
3. **A concession or a leave** loses the whole bonus. It keeps the placement its wins already earned.
4. The entry (2,500), the Contraband Packs, the first-title token and the field are unchanged.

The round of 16 moves from 100 to 0. That is a takeback only for a conceded exit. A played exit now gets 2,400 back
instead of 100.

**What each placement nets:**

| | Champion | Finalist | Semi | Quarter | Round of 16 |
|---|---|---|---|---|---|
| Played out | **+3,900** | +1,700 | +800 | +300 | **-100** |
| With a conceded or left game | +1,500 | -700 | -1,600 | -2,100 | **-2,500** |
| Today, either way | -1,000 | -1,500 | -1,900 | -2,200 | -2,400 |

**DP an entry and an hour** (Ev9 odds; model):

| Deck | Net an entry | DP an hour, normal | Fast |
|---|---|---|---|
| 1,800 | +620 | 1,565 | 3,131 |
| **1,900 (par)** | **+1,202** | **2,313** | 4,627 |
| 1,947 | +1,505 | 2,632 | 5,264 |
| p 0.85, q 0.70 | +2,213 | 3,272 | 6,544 |
| p 0.90, q 0.75 | +2,674 | 3,613 | 7,226 |
| Best case: a title in 5 duels | +3,900 | | **9,360** (25 min) |

- **Against the end-game band:** par sits just above the 2,000 floor. The strongest stress row reaches 7,226 at the
  fastest pace. The best case, a title every time at 5-minute duels, is 9,360, under the 10,000 ceiling. It is half
  the 20,000 flag.
- **Beside the capsule:** par is the same (capsule par 1,968-2,430 an hour, CAPSULE-PAY R3). Skill pays less here
  (capsule +300: 8,600 at normal pace). So the capsule stays the skilled player's main income, as decided in R8-6.
- **A week:** one Open a day at par is about +8,400. With Overtime and three entries a day: 3 × 1,202 - 1,500 =
  +2,106 for about 94 minutes, roughly 1,350 an hour. That is below a single Open's rate, so Overtime stays a sink.

**Worst cases** (exact):

| Case | Net |
|---|---|
| Concede or leave the round of 16 | **-2,500** |
| Throw the round of 16, played out | **-100** (and a loss's EXP, paid in tokens: EXP bought at 100 DP a duel) |
| Throw it three times in a day with Overtime | -300 - 1,500 = -1,800 |
| Leave mid-duel and relaunch (the live duel settles as `Left`) | as a leave: no bonus |
| Concede a hopeless final game at 0-1 | -700 against +1,700 for playing it out and losing |
| Quit and re-enter to fish for a better draw | impossible mid-bracket: one bracket at a time (`Profile.Bracket`), and leaving loses the bonus. Playing on beats leaving from every state, so no deposit is needed |

Every path with no played win loses DP. A played match won always nets more than any path that concedes.

#### Option B: the owner's line as written, a finish bonus of 2,300 with today's placement pay

- A played round-of-16 exit nets -100, the same as in A.
- Par makes +438 an entry, 843 an hour. The 1,947 deck makes 947 an hour (1,894 fast). p 0.90 makes 1,246 an hour
  (2,492 fast). The title nets +1,300.
- **It is below the end-game floor for every player.** The 1,500 title can't carry a 3-6 duel night. It is the
  smallest code change: one number and the played-or-conceded rule.

#### Option C: richer, toward the end-game ceiling

- The bonus is 2,400. Placement is 6,500 / 2,800 / 1,300 / 500 / 0.
- Par makes +1,941 an entry, 3,736 an hour. The 1,947 deck makes 4,265 an hour (8,529 fast). p 0.85 makes 10,661
  fast, over the ceiling. The best case makes 15,360, under the flag.
- A conceded final still nets +300 (from three played wins).
- It makes the Open the best repeatable income for any good deck, ahead of the capsule's par. It is also daily and
  can be re-entered with Overtime.

### 3.4 Guards that change (Option A)

**Ledger kinds.** One new source: **`alley.finish`**, earned at two sites. They are the knockout in
`Brackets.RecordYours` (`Brackets.cs:816-823`) and the title in `Brackets.Finish` (`:892-893`). It is paid only for
the Midnight Open. The Brawl's and the Invitational's finish stays 0, and placement stays `alley`. The entry stays
`alley.brackets` (`Camp/Profile.cs:860, 892`).

**Engine.**
- `AlleyEconomy.cs:76-77`: `OpenPay = { 4000, 1800, 900, 400, 0 }`, a new `OpenFinish = 2400`, and `BrawlFinish` and
  `InvitationalFinish` at 0. Rewrite the header's "no loop is DP-positive" rule (`:7-12`) as "no path without a
  played win is DP-positive". `campaign/alley-events.txt:378` changes in step.
- `Brackets.RecordYours(Profile, Library, Bracket, int winner, bool loaner, DuelEnd end, Matchups?)`:
  - an end that `GameCalendar.Counts` refuses sets a new `Bracket.Forfeited`;
  - `SettleAbandoned` (`:848-858`) passes `Left`;
  - Locals pass their end too; their finish is 0.
- Save: a new line `bracketforfeit 1`, written only when true, beside `Brackets.cs:1013`. The `bracket` line ends in a
  name with spaces, so it can't take a new field. Put the key in `KeysWithoutIds` (`Camp/CardRenumbers.cs:211`) and
  run `--renumber-test`.

**Harness.**
- `Har/Arbitrage.Daytime.cs` D11:
  - `:121-127`: "per-entry DP unchanged from today, never positive" becomes: each placement played out pays the table
    above; each conceded twin pays its placement only; a played round-of-16 exit nets -100.
  - `:141`, `:172`, `:204`: re-entry rows. Each entry nets its table. A day of three thrown entries with Overtime is
    negative.
- New **D14, the Open's band row:**
  - It prints par (1,900) and 1,947 at 10- and 5-minute duels. The odds are `Brackets.Odds` on the shipped field,
    measured like the weekend's rows.
  - It fails if the best case (a title in 5 duels at 5 minutes) is above 20,000 an hour. It notes anything above
    10,000.
- `Har/Arbitrage.cs` (the Back Alley loops):
  - `:850-866`: "every placement under 100%" and "both won < 0" keep the Brawl. For the Open they keep only the
    conceded paths. The Open's played placements must pay their table exactly.
  - `:867-872` (graded prizes): the same.
  - `:873-893` (the 1,463-sequence search): "open title" and "open final lost" add exactly +3,900 and +1,700. Count a
    sequence DP-positive only above the Open's table.
- `Har/Arbitrage.NoLimits.cs:233-245`, loop 8 ("all three alley brackets won, net < 0"): it becomes +2,300 with the
  Open's title. Subtract the Open's table, or check the Brawl and the Invitational only.
- `Har/LedgerCheck.cs`:
  - `:234`: the scripted Open title adds 2,400 under `alley.finish`. Fix the text at `:609-614`.
  - `wantSources` (`:617-622`) adds `alley.finish`.
  - The key list check (`:637-643`, "the alley's 7") becomes 8.
  - New: `alley.finish` is earned only for `midnight`.
- `Har/AlleyTest.cs:1908-1930` ("every placement pays its kind's knob into alley") adds the finish under
  `alley.finish` for the Open. Also `Har/BracketStudy.cs:908-910` (the finalist's DP).
- `Har/AlleyProbe.cs:60-68, 345`: the pre-build model keeps its own copy of the Open's numbers, and checks "title
  below the entry". Update it or mark it historical.
- `Har/Arbitrage.Concede.cs`: add the Open. 200 conceded and 200 left round-of-16 games earn no `alley.finish`.

**Unity.**
- `Uni/DuelController.Brackets.cs:566-568` passes the end from `reason`. `:512` (leaving) passes `Left`.
- The pay rows in `Uni/BracketScreen.cs:603, 871` and `Uni/CampaignScreen.Alley.cs:680` gain the finish line: "Play
  every game out: +2,400 DP back when you're done."
- The result line names the bonus, or its loss.

### 3.5 Owner decisions: the Midnight Open (recommendation first)

**Decided (owner, 2026-12-24): every recommendation below (M1-M6), as written.**

**Placement retuned after D14 (lead, 2026-12-24).** D14 ran this table on the shipped field through `Brackets.Odds`
(20,000 entries a row). The shipped field is softer than Ev9: a 1,900 deck takes the title 29.8% of the time (Ev9
20%) and netted +1,609 an entry, against §3.3's +1,202. That is outside §4's ±150, so the placement list was scaled by
0.76 and rounded to 50: **3,050 / 1,350 / 700 / 300 / 0**. The finish (2,400), the entry and every worst case are
unchanged. Measured: the 1,900 deck +1,204 an entry (2,039 an hour, 4,078 fast); the 1,947 deck +1,460 (2,297 /
4,594); the best case +2,950 in 5 duels, 7,080 an hour at 5-minute duels. Played out: +2,950 / +1,250 / +600 / +200 /
-100; with a conceded or left game: +550 / -1,150 / -1,800 / -2,200 / -2,500. At Ev9's own odds the new table nets
+888 an entry. See [WEEKEND-OPEN-PAY-SPEC-2026-12-24.md](WEEKEND-OPEN-PAY-SPEC-2026-12-24.md) §2.3.

1. **M1, the shape.**
   - **2,400 back for playing every game out, plus a placement list of 4,000 / 1,800 / 900 / 400 / 0 (Option A,
     recommended).**
   - A 2,300 bonus with today's placements (Option B): about 850-950 an hour, below the floor.
   - Richer (Option C): par 3,736 and up to 15,360 at best, ahead of the capsule.
2. **M2, what loses the bonus.**
   - **Any conceded or left game, the whole bonus (recommended).** A bracket has one finish, and single elimination
     already ends at the first lost match.
   - A share per match played: harder to explain, and it pays a conceded match its share.
3. **M3, the round of 16's 100.**
   - **Move it into the bonus: 0 placement, a 2,400 bonus (recommended).** Every placement DP is then earned by a won
     match.
   - Keep 100 and a 2,300 bonus: the same net when played out, but a conceded exit keeps 100.
4. **M4, the Alley Brawl and the Invitational.**
   - **Unchanged in this pass (recommended).** They stay below their entries; flag them as the next outliers.
   - Give them the same rule now.
5. **M5, an Open under way at the update.**
   - **It finishes under the new table, with its earlier games counted as played (recommended).** Old saves never
     recorded how a game ended.
   - Old rules for an Open already entered.
6. **M6, the Open's prizes.**
   - **Keep the Contraband Packs and the token as they are (recommended).** They are cards, reported apart.
   - Trim the packs now that the Open pays DP.

## 4. What wasn't measured, and what to run after building

- **The Open's odds on the shipped field.** Ev9 is the 2026-11-01 probe's field model. The shipped field
  (`alley-events.txt:381-392`) was never run through `Brackets.Odds`. D14 measures it.
- **Human skill.** Every Elo gap and every p above is a deck's rating or a guess. The stress rows stand in for human
  skill on top.
- **Duel length.** 10 and 5 minutes are the targets' paces. Alley duels against the Open's meta decks average 5-14
  turns (`deck-ratings.txt`), and no app run timed them.
- **A post-game deck's odds in each Weekend room** (W5). D13 can add a "1,947 deck" row.
- **How often humans concede.** If many do, the all-or-nothing rules cost them a lot, by design.
- **Whether players accept per-win amounts that fall in harder rooms** (A's table shows the bonus by record, not per
  win, to soften this).

**To run, after each pass is built:**
- Weekend: `--weekend-test`, `--arbitrage --only Weekend` (D9 with the finish, D13), `--campaign-test` (the ledger),
  `--renumber-test`. D13's c-median and p 0.75 rows must match §2.3 within ±60 a weekend.
- Open: `--alley-test`, `--arbitrage --only Daytime` (D11, D14), the full `--arbitrage` (the alley loops, the
  1,463-sequence search, No Limits loop 8), `--campaign-test`, `--renumber-test`. D14's par row must match §3.3
  within ±150 an entry, or the placement list is retuned.
- Then update ECONOMY-TARGETS §3's two rows with the measured numbers. Today's rows there are superseded by this page
  once the owner decides.

The numbers were computed by four short scripts in the session scratchpad (`wk.py`, `wkA.py`, `wkB.py`, `mo.py`):
- the Weekend Cup: every 8-seat, 3-round path at a fixed p, with the cut exactly the 3-0 and the 2-1s;
- the Open: three rounds at p and a best-of-three final at q.

Both are a few lines each, and §1 states their inputs.
