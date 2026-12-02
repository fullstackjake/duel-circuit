# Daytime and the Weekend Cup: economy (Economy Designer, 2026-12-02)

The numbers for [DAYTIME-CONCEPT-2026-12-02.md](DAYTIME-CONCEPT-2026-12-02.md): Overtime, Last call, the Weekend Cup, the
Midnight Open at cost 1, First Light, a week before and after, the `--arbitrage` loops and the ledger kinds. Design only.
`Camp/` = `src/Ygo.Engine/Campaign/`. The code wins over docs.

**Where each number comes from.** **(measured)** = the harness built from this working tree (HEAD `dcbfd9e`, Stage 2
being built alongside) into `build/bin/daytime-econ`, run 2026-12-02: `--arbitrage` and `--arbitrage --only Calendar`.
**(computed)** = arithmetic on the code's formulas and data, cited by file and line. **(estimate)** = my assumption, named
where it's made. Pace: 6 counted duels an hour (the calendar spec's 8.3 pace).

**Sources read.** `CLAUDE.md`; the concept in full; `CALENDAR-SPEC-2026-12-01.md` 3, 4.3, 5, 7, 8;
`CALENDAR-ECONOMY-2026-12-01.md`; `CAREER-SPEC-2026-12-01.md` 14; `ALLEY-ECONOMY-2026-11-01.md` Evidence 9;
`NO-LIMITS-ECONOMY-2026-11-02.md`; `campaign/calendar.txt`, `circuits.txt`, `alley-events.txt`, `toss-advice.txt`,
`deck-ratings.txt`, `accomplishments.txt`; `Camp/Profile.cs`, `Brackets.cs`, `AlleyEconomy.cs`, `GameCalendar.cs`,
`DeckAccess.cs`, `GradeEconomy.cs`, `ShopPrices.cs`, `PrizePacks.cs`, `Rated.cs`, `Accomplishments.cs`.

## 0. Headlines

| Thing | Number | Kind |
|---|---|---|
| Overtime | 250 / 400 / 500 / 600 / 1,000 / 1,250 / 1,500 (Beginner ... Gauntlet; post-game pays the Gauntlet's) | computed |
| Overtime's true return | 0: the extra duel would pay the same tomorrow. It is a pure sink at every band | computed |
| Last call, best buy-then-sell | at most 50% back (packs, measured 49.0-49.8%); cards at most 32.5% straight, 50% through the Grading Desk | measured / computed |
| Last call, a week, every deal bought | rich player about 6,500 (theoretical top about 26,000); early player about 2,100 | estimate |
| Weekend Cup entry | the division's recipe-pack price: 300 / 450 / 600 / 1,000 / 1,500 / 2,500 / 3,000; Library 1,000 | computed |
| Weekend Cup pay | 90 / 65 / 40 / 15 / 0 % of the entry (Locals' shape); the title is below the entry too | computed |
| Weekend Cup net, average / strong | -185 / -119 (Beginner room) to -1,787 / -1,049 (Gauntlet room) a weekend, plus 2.2 / 3.4 Tournament Packs | computed |
| Midnight Open at cost 1, Late | removes the "Open marathon" day (2.3-2.6 entries for 3 time) unless Overtime is bought; DP an hour of an Open day rises from -2,600..-3,050 to -1,080..-1,240 | computed |
| First Light | +0.034 win rate on one duel a day typical, +0.134 at a measured wall: about +1% DP a duel in a first lap, +5% at a wall, about 0 post-game | measured / computed |
| Rich player, a week of everything | absorbs about 18,000 DP more than before (Overtime 9,000, Last call 6,500, the cup 2,600) | estimate |

## 1. What the floors rest on (the code)

| Fact | Where |
|---|---|
| A sale pays `min(Value / 4, Paid / 2)`: any copy sells for at most half of what you paid | `Camp/Profile.cs:428` |
| A pack's copies are `Paid` shares that sum to the price paid; the 4th-copy refund is capped at price / 2 | `Camp/Profile.cs:1257-1281` |
| A Raw Near Mint copy is worth its shop price (Common 40, Rare 80, Super 150, Ultra 250, Secret 400); Raw 9-10 is 1.3x; a slab 10 is 6x | `Camp/DeckAccess.cs:170`, `Camp/GradeEconomy.cs:16-43` |
| Make it yours: copies at that price plus a service fee of (band recipe pack - 300) per 9 copies, rounded up | `Camp/DeckAccess.cs:147-167` |
| Recipe packs by band: 300, 450, 600, 1,000, 1,500, 2,500 (Master and Gauntlet), Library 1,000 | `Camp/DeckAccess.cs:147-156`, `Camp/ShopPrices.cs:17` |
| A box is 24 packs less 20% | `Camp/ShopPrices.cs:83-95` |
| Boosters by year: 150 to 2008, 200 to 2013, 300 to 2018, 450 to 2022, 600 later | `Camp/ShopPrices.cs:28` |
| A circuit win: `(150 + 75 x circuit) x 1.5` in Expert, Master, Gauntlet; +200 on a first win; a loss 50, a draw 100; a rematch 150 (+75 repeat pay) | `Camp/Profile.cs:1983, 2630, 2654`; `campaign/accomplishments.txt:31-34` |
| A champion-lap first win: 150 + 25% of the win | `Camp/Profile.cs:2036, 2139` |
| Bracket duels pay no DP and no repeat pay; their level-ups pay tokens; placement pays at the loss or the title | `Camp/Brackets.cs:765, 816, 828, 888` |
| Prize-pack copies are Paid 0, so they sell for 0 | `Camp/PrizePacks.cs:279` |
| Locals 1,000 in, 900 / 650 / 400 / 150 out; the Open 2,500 in, 1,500 / 1,000 / 600 / 300 / 100 out, packs 4 / 2 / 1 | `Camp/Brackets.cs:289-291`, `Camp/AlleyEconomy.cs:76-77` |
| An event's later duels the same day are free up to `event-duels` 8, **also a fresh entry** ("Already under way today") | `Camp/GameCalendar.cs:266-283, 405` |
| The Open costs 3 today | `campaign/calendar.txt:43` |

## 2. Overtime

### 2.1 The price: flat per band, the highest band you've reached

`rule: overtime <band> <price>`. The band is the highest one this save has reached (New Game+ keeps it), so a champion
lap and every post-game day pay the Gauntlet's line. Each price is about what an average player's frontier duel pays at
that band, prize share left out (the concept's rule), rounded.

| Band | Price | Frontier duel, average (p 0.5): own pay / with prize share | Strong (p 0.8): own / with prize | Post-game rematch (p 0.6 / 0.9) |
|---|---|---|---|---|
| Beginner | **250** | 256 / 406 | 380 / 620 | |
| Novice | **400** | 388 / 588 | 590 / 910 | |
| Intermediate | **500** | 500 / 775 | 770 / 1,210 | |
| Advanced | **600** | 613 / 963 | 950 / 1,510 | |
| Expert | **1,000** | 1,053 / 1,897 | 1,655 / 3,005 | |
| Master | **1,250** | 1,278 / 2,466 | 2,015 / 3,915 | |
| Gauntlet and post-game | **1,500** | 1,419 / 3,294 | 2,240 / 5,240 | 155 / 208 |

(computed: `p x (win + 200) + (1 - p) x 50`, plus `p x prize / matches` in the "with prize" columns, averaged over the
band's circuits; `Camp/Profile.cs:1983, 2630`, `campaign/circuits.txt` prizes.)

**Who breaks even, as the concept asks it:** in a first lap everyone's extra duel "pays" more than the price once the
prize share counts, and a strong player's even without it. Post-game, nobody: a rematch pays 155-208 against 1,500.

**Who breaks even, honestly:** nobody, at any band. Time is not scarce: Close up is free and every duel Overtime buys
would be played tomorrow for the same DP (first wins are finite; rematches pay the same any day). So Overtime's true
return is 0 and its cost is the price. It also lowers calendar DP an hour: a 35-time week pays the same 1,500 as a 28-time
week, spread over more duels.

### 2.2 DP an hour with and without (Overtime every day, 35 time instead of 28; 1,500 calendar a week)

| Point of the game | Without | With | Change |
|---|---|---|---|
| Early (Novice frontier, p 0.55, 642 a duel) | 4,173 | 3,629 | -544 |
| Mid (Advanced frontier, 1,054 a duel) | 6,645 | 5,861 | -784 |
| Post-game (champion lap, 383 a duel before the calendar) | 2,619 | 755 | -1,864 |

(computed; the duel figures are section 2.1's at p 0.55, the post-game one the calendar spec 8.3's 2,620 an hour less its
calendar share.)

### 2.3 Is it a real sink for a player holding hundreds of thousands?

**A flow sink, not a stock sink.** Bought daily it takes 10,500 a week, more than a post-game player's week of play earns
(about 12,200, section 8), but 3.5% a week of a 300,000 wallet. And a rich player buys it only when one more unit today
is worth something: a Friday Tag Night match, a Saturday, the Midnight Open's re-entries (5.2). Most days it isn't.

**What would make it a stock sink without touching early players:** from the Gauntlet band on, each further Overtime in
the same week doubles: 1,500, 3,000, 6,000 ... (7 in a week: 190,500). Bands before the Gauntlet stay flat. I don't
recommend it: a price nobody pays absorbs nothing, and doubling reads as a penalty for wanting the feature. Real stock
sinks are things a rich player wants to own (JAK-29). Owner decision 1.

### 2.4 Rules the numbers need

- **One unit, not one duel.** The concept says Overtime "adds at most one counted duel a day". The code says otherwise: the
  unit is one more start, and an event started with it holds up to `event-duels` 8 (`GameCalendar.cs:266-283`). Fine for
  the economy (every event that can fill those duels is a sink or pays the same any day), but the text should say "one
  more unit".
- **The 75-a-duel bound holds** (question 6). Weeklies need 20 counted duels and a week pays at most 1,500, whatever the
  time; Overtime only adds duels (35 time a week at most). Measured today: 53.6 a duel at 28 singles, 71.4 at 21, 35.7 at
  about 42 (`--arbitrage --only Calendar`, Q6).
- **Not on the first day; once a day; nothing refunded by Close up, a concession, a quit or a reload.**

## 3. Last call

### 3.1 The rule every kind obeys

Whatever Gus charges, the copies' `Paid` is the price actually paid (shares summing to it), so a copy sells for at most
half its share (`Profile.cs:428`). That alone makes every buy-then-sell loop lose at least 50%. The floors below protect
the shop's own prices (Make it yours, the box, the Pick) from being undercut, and they keep each deal's best loop well
under 50%.

| Kind | Weight | Price rule | Discount band (data) | Floor | Best loop and its margin |
|---|---|---|---|---|---|
| **One short** | 30 | One Raw Near Mint shop copy at Make it yours' price for one copy, 25% off: `max(CopyPrice, Round5(0.75 x (CopyPrice + ServiceFee(1, PackPrice(card's era band)))))` | 0-25% | `CopyPrice` (the copy's Raw NM value) | sell at once: at most 32.5% back (V / 4, V at most 1.3 x CopyPrice); through the Grading Desk: at most 50% less fees |
| **Box end** | 25 | 3 packs of a set on sale (not today's Pick, not an import) at the box's per-pack rate: `Round5(3 x Box(set) / 24)` = 2.4 x P | 0-20% (never past the box's own 20%) | 2.4 x P | open, refund, sell: at most 50% (booster box loop measured 49.8%) |
| **Unmarked bag** | 20 | 3 boosters drawn from one year bracket of the back catalog (the Pick's `back` rule; no house, rarity or import sets): `Round5(3 x bracket price x 0.85)` | 0-15% (the Pick's) | 2.55 x bracket price | at most 50% (Pick loop measured best 49.0%, mean 42.5%) |
| **Binder page** | 25 | 3-9 Raw Near Mint copies from one shop year: `Round5(0.9 x sum of their values)` | 0-20% | 0.8 x sum of values | sell at once: at most 27.8% (31.25% at the floor); graded: at most 50% less fees |
| **Last Tournament Pack** | Saturdays: 50 (the others share the rest) | The counter's price, no discount | none | the counter's price | at most 50% (measured best 49.0%, TP7) |

- **One short reads the card's era, not your band:** the band whose era first holds the card's first printing year
  (Beginner to 2005, Novice 2011, Intermediate 2015, Advanced 2019, Expert 2023, Master later). An old Common stays cheap
  for everyone; a modern staple carries the modern fee. Shown only when a saved deck is short of a card the shop may sell
  (era-limited saves: `InEra`); otherwise the kind is skipped by weight.
- **Never two days running, never stacked with the Pick:** a Box end or bag never draws today's Pick set.

### 3.2 Worked examples (computed)

| Kind | Example | Price | Saved | Bought, then sold at once |
|---|---|---|---|---|
| One short | A 2005-era Common | 40 (floor; 0.75 x 40 = 30) | 0 | 10 back: -30 |
| One short | A 2011-era Rare (fee 150) | 175 | 55 on 230 | 20 back: -155 |
| One short | A 2019-era Super (fee 700) | 640 | 210 on 850 | 37 back: -603 |
| One short | A 2026-era Ultra (fee 2,200) | 1,840 | 610 on 2,450 | 62 back: -1,778. Graded to a 10 (V 1,500): 375 back less the fee |
| Box end | A 150 booster / a 600 booster / a 2,100 rarity set | 360 / 1,440 / 5,040 | 90 / 360 / 1,260 | about 42% back on average (Pick mean), at most 50% |
| Unmarked bag | Brackets 150 / 200 / 300 / 450 | 385 / 510 / 765 / 1,150 | 65 / 90 / 135 / 200 | as above |
| Binder page | 2005, 6 cards: 3 Commons, 2 Rares, 1 Super (430) | 385 | 45 | 107 back: -278 |
| Binder page | 2026, 9 cards: 4 Commons, 2 Supers, 2 Ultras, 1 Secret (1,360) | 1,225 | 135 | 338 back: -887 |
| Last TP | 2005 / 2026 shop year | 250 / 900 | 0 | at most 125 / 450 back |

### 3.3 How much it can absorb in a week (every deal bought; estimate)

| Player | Average deal | A week | Most a week |
|---|---|---|---|
| Rich, post-game (modern One short about 1,600; Box end about 840 at a 350 average set; bag 510; binder about 600; Saturday's Last TP 900) | about 940 | **about 6,500** | about 26,000 (a rarity-set Box end every other day, a 1,950 One short between; never the same kind two days running) |
| Early, Beginner-Novice (One short about 120; Box end about 420; bag 385; binder about 350) | about 300 | **about 2,100** | about 3,400 |

It never pays for not playing: Late needs 3 time spent, and Close up after one duel never reaches it.

## 4. The Weekend Cup

### 4.1 Entry, pay and packs (computed; owner decision 4)

Entry is the division's recipe-pack price (`DeckAccess.cs:147`), a number the player already knows by band. Pay is
Locals' shape (`Brackets.cs:291`: 90 / 65 / 40 / 15 % of the entry), rounded to 50, so **every placement, the title
included, pays less than the entry**. Prize packs are Tournament Packs opened at price 0 (Paid 0, refund cap 0, sell for
0), from **the division's era set** (4.4).

| Division | Entry | 1st | 2nd | 3rd-4th | 5th-7th (1-2) | 8th (0-3) | Prize set's counter price |
|---|---|---|---|---|---|---|---|
| Beginner | 300 | 250 | 200 | 100 | 50 | 0 | 250 |
| Novice | 450 | 400 | 300 | 200 | 50 | 0 | 300 |
| Intermediate | 600 | 550 | 400 | 250 | 100 | 0 | 450 |
| Advanced | 1,000 | 900 | 650 | 400 | 150 | 0 | 700 |
| Expert | 1,500 | 1,350 | 1,000 | 600 | 200 | 0 | 900 |
| Master | 2,500 | 2,250 | 1,600 | 1,000 | 400 | 0 | 900 |
| Gauntlet | 3,000 | 2,700 | 1,950 | 1,200 | 450 | 0 | 900 |
| Library | 1,000 | 900 | 650 | 400 | 150 | 0 | 900 |

**Packs:** 1st 4, 2nd 3, 3rd-4th 2, 5th-7th 1, 8th 1, and +1 for a 3-0 Saturday. **A Saturday pack for 5th-8th needs all
three rounds played as counted duels;** a round lost to Close up or a concession pays no Saturday pack.

**First title versus repeat:** the first title in each division pays 1 Card Token on top (Seen key
`weekend:token:<division>`, kept by New Game+; Trader copies are Paid 0, measured loop "tokens -> Card Trader -> Sell desk"
0.0%). No first-title DP: the cup stays below its entry at every placement, every week. Repeat titles pay the same.

**Duels:** no per-duel DP and no repeat pay (the brackets' rule, `Brackets.cs:765, 828`; question 3); EXP as a repeat
Library duel; level-ups in tokens. They are counted duels.

### 4.2 What a weekend returns

Computed: win rate 0.55 average, 0.75 strong, against a room of decks you've beaten; Saturday records binomial, the semi
best of one, the final best of three.

| Division | Average: net DP / packs / duels | Strong: net DP / packs / duels | Average: DP a cup duel / an hour | Title, avg / strong |
|---|---|---|---|---|
| Beginner | -185 / 2.24 / 4.4 | -119 / 3.43 / 5.4 | -42 / -255 | 18% / 53% |
| Novice | -269 / 2.24 | -158 / 3.43 | -62 / -369 | |
| Intermediate | -348 / 2.24 | -200 / 3.43 | -80 / -479 | |
| Advanced | -596 / 2.24 | -350 / 3.43 | -136 / -819 | |
| Expert | -898 / 2.24 | -526 / 3.43 | -206 / -1,235 | |
| Master | -1,484 / 2.24 | -873 / 3.43 | -340 / -2,040 | |
| Gauntlet | -1,787 / 2.24 | -1,049 / 3.43 | -409 / -2,457 | |
| Library | -596 / 2.24 | -350 / 3.43 | -136 / -819 | |

Packs at the counter's price: an average Master-room weekend loses 1,484 DP for 2.24 packs the counter sells for 2,015;
a strong one 873 for 3,089. A cheaper way to Tournament Packs than the counter, paid for by playing; never DP back.

**Time:** Saturday 3 of 4 (3 duels, about 30 minutes). Sunday 2 of 4 (1 to 4 duels; 2.4 average, 2.8 strong if in the
cut; about 25 minutes).

### 4.3 Losing on Saturday, skipping Sunday, abandoning (questions 3 and 4)

| Path | DP | Packs | Verdict |
|---|---|---|---|
| Enter, Close up before round 1 | -entry | 0 | worst |
| 0-2, then Close up (round 3 lost unplayed) | -entry | 0 | worse than playing round 3 |
| 0-3, all played | -entry | 1 | "the room's pack": the reason to finish |
| 1-2, all played | -entry + 15% | 1 | |
| 2-0, then Close up (2-1: in the cut, all 2-1s make it) | as 3rd-4th | 2 | loses the 3-0 pack and the top seed by skipping one duel |
| In the cut, skip Sunday | as 3rd-4th (paid at round 3) | 2 | **equals losing the semi; never more** |
| In the cut, play Sunday | +71 to +1,037 DP and +0.87 to +1.38 packs over skipping | | playing is never worse |

Sunday's edge over skipping (computed): average 71 (Beginner) to 650 (Gauntlet) DP plus 0.87 packs; strong 107 to 1,037
plus 1.38. Against 2.4-2.8 rematch singles (about 370-560 DP) a post-game player in the Master or Gauntlet room does
better playing Sunday on DP alone; in low rooms the packs carry it. A first-lap player would earn more DP that hour at the
frontier, but that DP is deferred, not lost (first wins are finite).

### 4.4 Why the prize set must follow the division

With "this Saturday's set" (the concept), a post-game player enters the Beginner room: entry 300, title 85% at a 0.9 win
rate, **4.4 Ultimate Tournament Pack 2s a week (900 each at the counter) for -71 DP**. The lowest room becomes the best
pack farm, and the highest room is a pure loss beside it. With the division's era set (Beginner: Tournament Pack 7 at 250;
Novice: Turbo Pack Six; ... Master, Gauntlet and Library: Ultimate Tournament Pack 2; `CALENDAR-ECONOMY` 2.3's list),
each room's packs match its entry. A player in their own band's room still sees "this Saturday's set" (the same set), so
the one card story holds.

### 4.5 The cap, the minimums and Stage 2 (question 7)

- **The cup's pay sits outside the 1,500 weekly cap,** under its own ledger kind, as Locals and the alley's brackets do.
  The cap bounds pay that costs nothing to earn; the cup's pay is backed by an entry it never repays.
- **Minimums:** Saturday's three rounds meet the daily 2; a semi lost on Sunday is 1 duel, and Sunday has 2 time left
  for the second. A cup weekend adds 4.4-5.4 counted duels toward the weekly 20.
- **Weekend Table:** yes, add `weekend` to its modes (`won mode:locals,alley,bracket,ladder,weekend`). It's a Saturday
  daily (100) inside the cap.
- **Big Week (`bigevent`, 600):** yes for a cup title (set by Sunday's final). Inside the cap; Sunday is the week's last day,
  so it pays only if the week already has 20 counted duels.

### 4.6 DP an hour beside the calendar spec's 8.3 (new rows; the old ones unchanged)

| Loop | DP an hour | A counted duel | vs champion lap (2,620) |
|---|---|---|---|
| Normal play, first lap | about 9,370 | | |
| Champion lap | about 2,620 | 437 | 1.0x |
| Rematch farm, full days | about 3,350 | | 1.28x |
| New Game+ early farm, level 40 | about 4,760 | | 1.82x |
| **Weekend Cup duels, Beginner room, avg / strong** | -255 / -133 | -42 / -22 | sink |
| **Weekend Cup duels, Master room, avg / strong** | -2,040 / -980 | -340 / -163 | sink |
| **Weekend Cup duels, Gauntlet room, avg** | -2,457 | -409 | sink |
| **A cup weekend, post-game, Master room (Sat: cup + 1 single; Sun: cut + singles), avg / strong** | 145 / 398 | 24 / 66 | 0.06x / 0.15x (a singles weekend: 2,620) |
| **A cup weekend, post-game, Gauntlet room, avg** | -76 | -13 | |
| **A cup weekend, early, Novice room, avg** | about 1,610 (frontier singles: 3,852; the gap is deferred frontier DP; the real cost is -269) | | |
| **Overtime every day** | see 2.2: -544 to -1,864 | | |
| **Midnight Open days** | see 5 | | |
| **First Light** | about +1% (first lap), +5% at a wall, about 0 post-game | | |

(computed; the first four rows are 8.3's, measured where 8.3 says so.)

## 5. The Midnight Open at cost 1, Late only (question 5)

### 5.1 What the code allows today

The concept says today's day is "the Open + 1 single". The code allows two more:
1. **3 singles, then the Open:** an event may start while time is left, and overflows (`Spent` 3 + 3 = 6).
2. **The Open marathon:** the Open first (3), then re-enter as often as you like: a fresh entry the same day is "already
   under way today" and free until the event's 8th duel (`GameCalendar.cs:266-283, 405`), then 1 single. About 2.3-2.6
   entries a day.

After the change, (1) is unchanged; (2) needs Overtime: 3 singles, Overtime, the Open (Spent 4 of 5), re-entries free to
the 8th duel, then 1 single. Without Overtime the day turns the moment you're out (Spent 4 of 4).

### 5.2 Before and after (computed from `ALLEY-ECONOMY` Evidence 9's odds; rematch singles at p 0.85, 199 a duel; no calendar DP)

| Day | Deck | DP a day | Duels | DP an hour | Opens an hour | DP a week |
|---|---|---|---|---|---|---|
| Before: one Open + 1 single | 1,900 / 1,947 | -1,663 / -1,560 | 4.1 / 4.4 | -2,424 / -2,112 | 1.46 / 1.35 | -11,642 / -10,917 |
| Before: the Open marathon + 1 single | 1,900 / 1,947 | -4,581 / -3,900 | 9 | -3,054 / -2,600 | 1.71 / 1.55 | -32,066 / -27,302 |
| Before or after: 3 singles + one Open | 1,900 / 1,947 | -1,266 / -1,162 | 6.1 / 6.4 | -1,242 / -1,084 | 0.98 / 0.93 | -8,860 / -8,135 |
| After: 3 singles, Overtime (1,500), the marathon, 1 single | 1,900 / 1,947 | -5,485 / -4,804 | 12 | -2,742 / -2,402 | 1.28 / 1.17 | -38,392 / -33,629 |

(An entry: 3.1 duels and -1,862 DP with a 1,900 deck; 3.4 and -1,758 with a 1,947 deck. `ALLEY-ECONOMY` Evidence 9 has
-1,825 / -1,727 by its own pack accounting; the difference doesn't move a verdict.)

**Verdict.** No week gets better in a way that matters: the Open stays a sink in every row, and nothing turns positive.
The change takes away the marathon day for free; the marathon costs Overtime now (a bigger sink, -38,400 a week at most).
An Open player's DP an hour rises (-3,050 to -1,240) only because three paying singles come first and fewer Opens fit an
hour. The player who already played singles first sees nothing change.

## 6. First Light (calling the toss in the Morning's first single)

| Measure | Gain from calling over the coin | Source |
|---|---|---|
| 90 rated decks, round robin | half the first/second gap: mean 3.8 points, most 15.5 | measured: `campaign/deck-ratings.txt` |
| The game's own toss model, typical splits | about 3.4 points | computed: `Rated.cs` `TossCall` with the mean edge 0.068 |
| 15 measured walls (64 games each) | mean 13.4 points, 1.5 to 29.5 | measured: `campaign/toss-advice.txt` |

**Income:** one duel a day at +0.034 (typical) or +0.134 (a wall). A first-lap win is worth `win + 200 + prize share - 50`:

| Player | A week (6 mornings) | Share of DP a duel |
|---|---|---|
| Novice frontier | +219 typical, +860 at a wall | about +1%, +5% |
| Advanced frontier | +362, +1,430 | about +1%, +5% |
| Champion lap | +138 | under 1% |
| Rematch farm | +36 | about 0 |

In a first lap this is DP sooner, not more (the first wins are the same); it shortens walls, which is its job.

**Closing up after one duel** gets First Light on every duel, so it pays a little more a duel the fewer duels a day you
play. Bound (computed): a rematch farm calling every toss gains at most 12 x 0.15 x 175 = 315 an hour, so closing up after
one duel tops out near 3,015 an hour, still below the full-day rematch farm's 3,350. Within the owner's taste; not closed.

## 7. The other questions

- **Q4, pay as you go:** never better to skip Sunday than to play it (4.3): skipping equals losing the semi.
- **Q6, the 75-a-duel bound with Overtime:** holds (2.4).
- **Q8, Tournament Packs as prizes:** no effect on the Tournament Pack loop (49.0% measured, best TP7) if they open at
  price 0 (shares 0, refund cap 0, `Profile.cs:1257-1281`), as prize packs do. Prize copies push bought copies to
  4th-copy refunds sooner; those are capped at half the bought pack's price. The loop below proves it.

## 8. A week, before and after (estimate; one table)

28 time a week, 1,500 calendar DP for everyone (each plays 20+ counted duels). "After" uses the new things as each player
plausibly would: early and mid players buy 3 Last calls and 1 Overtime and enter their own band's cup room at average
skill; the post-game average player the same in the Master room; the farmer does everything every day. Pack buying (the
Pick, the counter's 5) is the same before and after and left out.

| Player | Duels / hours, before | DP before | Duels / hours, after | DP after | Change | First Light | Last call | Overtime, net of its duel | Cup, net of the singles it displaces |
|---|---|---|---|---|---|---|---|---|---|
| Early (Novice band, first lap, 642 a duel) | 28 / 4.7 | 19,476 | 29.2 / 4.9 | 16,104 | -3,372 | +219 | -900 | +242 | -2,933 (of which -2,664 deferred frontier DP; real -269) |
| Mid (Advanced band, first lap, 1,054 a duel) | 28 / 4.7 | 31,012 | 29.2 / 4.9 | 25,088 | -5,924 | +362 | -1,770 | +454 | -4,970 (of which -4,374 deferred; real -596) |
| Post-game average (champion lap, 383 a duel) | 28 / 4.7 | 12,224 | 29.2 / 4.9 | 5,351 | -6,873 | +138 | -2,820 | -1,117 | -3,073 |
| Post-game farmer, everything (3 rematches + one Open a day before; adds daily Overtime for one more single, daily Last call, the Gauntlet room, First Light) | 45 / 7.5 | -6,448 | 52.2 / 8.7 | -24,648 | -18,200 | +36 | -6,540 | -9,048 | -2,648 |

Read it as: early players lose about 1,000-1,300 DP a week in real terms if they use everything, about 6% (the rest is
frontier DP moved to the next week); a rich player who uses everything absorbs about 18,000 a week. Every line is
optional; nothing is lost by ignoring all of it.

## 9. New `--arbitrage` loops (`Arbitrage.Daytime.cs`, `--only Daytime`)

| # | Bought | Sold | Expected |
|---|---|---|---|
| D1 | One short: every rarity at every era band, at the quote | at once; and graded to 10s then sold | at most 32.5% straight, at most 50% graded; quote never under `CopyPrice`; Paid = the price |
| D2 | Box end: every set that can be drawn, 3 packs | open, refund, sell all | at most 50%; quote = Round5(2.4 x P); never today's Pick set; shares sum to the price |
| D3 | Unmarked bag: every year bracket | open, refund, sell all | at most 50%; no house, rarity or import set in a bag; shares sum to the price |
| D4 | Binder page: every shop year | at once; and graded to 10s | at most 31.25% straight, at most 50% graded; price at least 0.8 x the values |
| D5 | Last Tournament Pack on a Saturday, again after a reload; on every other day | open, sell | one a Saturday, refused after reload and on other days; at most 50% |
| D6 | One day: 10 Pick packs, Last call, Overtime | sell everything; Close up | DP back below DP in; Overtime refunds 0 |
| D7 | Overtime: then Close up; then concede; on the first day; twice a day; reload 50 times | nothing | 0 DP back; refused on the first day and the second time; one `calendarot` line |
| D8 | A week of 35 time (Overtime daily) beside the 28-time twin | nothing | calendar DP never above 75 a counted duel; a counted duel pays the same with or without Overtime |
| D9 | The Weekend Cup: every division x every path (3-0 to 0-3, semi and final won or lost, Sunday skipped, Close up at each round, concessions, a quit settled at load) | sell every prize copy | every placement's DP below the entry (most: 90%); skip Sunday = lose the semi; an abandoned round never pays more than playing it; prize copies Paid 0, refund 0, sell for 0 |
| D10 | 5 counter Tournament Packs + the cup's prize packs of the same set, 10 weeks | sell everything | at most 50% of the DP paid (prize copies add 0) |
| D11 | The Midnight Open entered in Late: once; re-entered with and without Overtime; an entry from an old save resumed in the Morning | prizes sold | per-entry DP unchanged from today; never positive; the day turns when you're out unless Overtime was bought |
| D12 | First Light: 70 days calling the toss vs the coin, full days and Close up after one duel | nothing | prints DP a duel; the close-up player's DP an hour stays below the full-day player's |

## 10. New ledger kinds

```csharp
/// <summary>Daytime (docs/dev/DAYTIME-ECONOMY-2026-12-02.md), sinks: Overtime; Last call's One short and Binder page;
/// Last call's packs (Box end, Unmarked bag, the Last Tournament Pack); the Weekend Cup's entry.</summary>
public const string Overtime = "calendar.overtime", LastCallCard = "lastcall.card", LastCallBinder = "lastcall.binder",
    LastCallPacks = "packs.lastcall", WeekendEntry = "weekend.entry";
/// <summary>Source: the Weekend Cup's placement pay (outside the calendar's weekly cap, as Locals' pay is).</summary>
public const string Weekend = "weekend";
```

Prize packs and the first-title token move no DP and need no kind. `LedgerCheck`'s mix gains an Overtime, one Last call
of each kind and a cup entry with its pay on one day.

## Owner decisions (recommendation first, one alternative)

1. **Overtime: flat by the highest band reached, 250 to 1,500** / from the Gauntlet on, doubling with each use in a week.
2. **One short priced by the card's era band** (old cards stay cheap) / by your band (every card costs more as you climb).
3. **Last call's discounts: One short 25% off Make it yours' single price, Box end at the box rate (20%), the bag at the
   Pick's (15%), the binder page 10% off value, the Last Tournament Pack at the counter's** / packs only (the concept's
   alternative), at the Pick's 15%.
4. **Weekend Cup entry = the division's recipe-pack price; pay 90 / 65 / 40 / 15 / 0 %; packs 4 / 3 / 2 / 1 / 1, +1 for
   3-0** / Locals' exact numbers in every room (1,000 in, 900 / 650 / 400 / 150).
5. **The cup's prize packs come from the division's era set** / this Saturday's set, with the Beginner to Advanced rooms
   paying half the packs.
6. **A Saturday pack for 5th-8th needs all three rounds played** / pay by record however it was reached.
7. **Cup duels pay no per-duel DP (the brackets' rule)** / the Library's rematch 150 a win, with every entry raised so the
   title still pays less than it.
8. **The cup counts for Weekend Table and Big Week** / neither (the cup stays outside Stage 2 entirely).
9. **The Midnight Open at cost 1, Late only, with the marathon day now bought with Overtime** / cost 3 any slot (today).

## What the concept should change

1. **A.2 and the Midnight Open's line, "same time a day as before (3 singles + the Open, where it was the Open + 1
   single)":** today's code already allows 3 singles then the Open (overflow), and an Open marathon of 2.3-2.6 entries
   for 3 time (free re-entry to the 8th duel). Say: "the change removes the Open marathon unless you buy Overtime".
2. **A.4, "Overtime adds at most one counted duel a day":** it adds one unit, which can start an event of up to 8 duels.
   Say "one more unit of time".
3. **A.4, "it costs about what a duel pays ... a strong player may roughly break even":** nobody breaks even; the duel
   pays the same tomorrow. Say "it buys timing, not DP".
4. **A.3, the floors "at least what selling that copy at once returns, times a margin":** the sale rule already makes
   that true for any price once `Paid` is the price paid. The floors that matter are against the shop's own prices (3.1).
   Add: "a copy's Paid is its share of what you paid for the deal".
5. **B.4, "placement DP below the fee for every place but the title":** the title too, as Locals (900 of 1,000).
6. **B.4 and B.5, prize packs from "this Saturday's set":** from the division's era set (4.4), or the Beginner room becomes
   the best pack farm in the game for post-game players.
7. **B.3, "you lose on Saturday ... 1-2 or 0-3 paid by record":** a round lost to Close up or a concession pays no
   Saturday pack (4.3), so finishing is always better than abandoning.
8. **B.4's scorebook line, "Weekend Cup duels count as counted duels":** keep, and add that they pay no per-duel DP
   (`Brackets.cs:765, 828`), the open point in "assumed, not read".
9. **D, Stage 2:** Weekend Table gains `weekend`; `bigevent` gains a cup title (4.5).

## Not verified

- Win rates in a cup room (0.55 average, 0.75 strong) and the binomial Saturday: estimates. The build's `--arbitrage` D9
  prints the real placements on the seeded tables.
- Last call's average deal prices (3.3) rest on an assumed mix of sets on sale; the build should print the real average
  per band once the pool exists.
- First Light's gain uses round-robin and wall splits, not a measured First Light run (D12 measures it).
- The week table (8) is a model, not a simulation. The deferral argument assumes a first lap's first wins are finite and
  unchanged by the calendar, which the code says (`Profile.cs:2139-2145`).
- Whether a second event can start while the Weekend Cup's Saturday holds the day (the concept's own open point); 5.1 needs
  only the Open re-entering itself, which the code shows.
