# The Week at Gus's: economy (Economy Designer, 2026-12-01)

The numbers for [CALENDAR-CONCEPT-2026-12-01.md](CALENDAR-CONCEPT-2026-12-01.md): day length, every calendar reward and
discount, the guard against short days, DP per hour before and after, the budget stacked on the Scorebook, ledger kinds,
the `--arbitrage` loops, old saves. Design only. `Camp/` = `src/Ygo.Engine/Campaign/`. The code wins over docs.
**(measured)**, **(simulated)** and **(estimate)** mark where a number comes from; section 9 lists them.

**Sources read.** `CLAUDE.md`; the concept in full; `CAREER-SPEC-2026-12-01.md` (sections 0, 2, 4.1, 5.4, 7, 14);
`CAREER-ECONOMY-2026-11-30.md` (format, 2.6, K12); `CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md` section 3;
`ENDGAME-ECONOMY-2026-11-25.md` section 2; `NO-LIMITS-ECONOMY-2026-11-02.md` (bracket odds); `campaign/circuits.txt`;
`Camp/ShopPrices.cs`, `Packs.cs` (`PackCatalog.Open`, `LayoutOf`, foil weights), `GradeEconomy.cs` (`Pricing.Shares`,
`SellDesk`), `Profile.cs` (`SellPrice`, `OpenPack`, `Ledger`, `Circuits` pay), `PrizePacks.cs` (tournament sets),
`Brackets.cs`, `AlleyEconomy.cs`, `Library.cs`, `DeckAccess.cs` (`CopyPrice`); `src/Ygo.Harness/Arbitrage.cs`.

**Taken as true.** A conceded or quit duel pays 0 DP and 0 EXP (JAK-56, `Circuits.Forfeits`). The Scorebook's decided
repeat rule: 25 DP a repeat, at most 75 a duel, at most half the win's DP, at every level (so a rematch pays 225).

## Changes to the concept (summary)

1. **Drop Gus's tab.** Replace it with two duel minimums: **a daily pays once you've played 2 counted duels that day; a
   weekly pays once you've played 20 counted duels that week.** Keep the Scorebook's 1,500 a week cap. Same protection,
   no saved debt, nothing to explain but two numbers (section 2.5).
2. **Tournament Pack: 5 a Saturday, not 3,** priced at 1.5 times its year's booster, and it opens with the normal booster
   layout (the tournament sets have Commons, so they are not rarity sets).
3. **Gus's Pick: 15% off the first 10 single packs a day.** A limit the concept didn't have.
4. **A full-day player would see the tab every week,** not never (the concept says never): weeklies finish midweek,
   before the duels that would cover them (section 8).
5. **The daily offer must skip dailies the player can't do yet** (Weekend Table before the Library opens).
6. **Trap Day at 4 traps, not 6** (suggestion to the Career data): 6 traps in a 4-duel day is a 13% daily.

## 1. Day length

### 1.1 What each length does

Pace: 6 counted duels an hour for normal play, 12 for a fast farm (ENDGAME and CAREER estimates). A first lap and a
champion lap are about 210 counted duels each; the long post-game is about 790 more (to about 1,000 in all). The first
day of a new save lasts through the Beginner Circuit (3 matches, about 6 duels). Weekly challenges start on the first
Monday; a new save starts on a Wednesday.

| | 3 a day | **4 a day** | 5 a day |
|---|---|---|---|
| A full week | 21 duels | **28** | 35 |
| Friday comes, no Close up | every 21 duels, about 3.5 h | **every 28, about 4.7 h** | every 35, about 5.8 h |
| Friday comes, closing up after 1 duel | every 7 duels, about 70 min (35 min at farm pace) | same | same |
| First lap (210 duels) | 69 days, about 10 weeks | **52 days, about 7.4 weeks** | 42 days, 6 weeks |
| Champion lap (210) | 70 days, 10 weeks | **53 days, 7.5 weeks** | 42 days, 6 weeks |
| Long post-game (790) | 263 days, 38 weeks | **198 days, 28 weeks** | 158 days, 23 weeks |
| Dailies offered in a first lap | 69 | **52** | 42 |
| Weekly sets settled in a first lap (partial first week excluded) | 9 | **6.7** | 5.3 |
| Calendar DP a duel at the 1,500 cap, full days | 71 | **54** | 43 |
| Friday Lights (3 wins on a Friday, no hold), win rate 84% / 60% | 59% / 22% | **88% / 48%** | 97% / 68% |
| Trap Day (6 traps; 0.85 a duel, non-trap deck) | 4% | **13%** | 25% |
| Heavy Day (20,000 damage; 5,600 a duel) | mean 16,800: under | **mean 22,400** | mean 28,000 |

Binomial and Poisson figures from the Career economy's measured rates (simulated).

### 1.2 Recommendation: 4

- **4 fits the Scorebook's numbers.** Its 1,500 cap assumed weeks of at least 30 duels (50 a duel). At 4 a day a full
  week is 28 (54 a duel). At 3 it would be 71 a duel and the dailies get hard; at 5 Friday is almost 6 hours away.
- **Friday stays special at 4.** A normal player meets Friday about once every long evening, and any player who wants it
  sooner closes up (7 duels at most).
- **The dailies' thresholds were written for about 4 duels:** Heavy Day, Busy Board and Extra Shift land at 4.
- **3** makes the 20-duel weekly minimum (2.5) all but full days only; **5** gives a first lap only 6 weeks of weeklies.

## 2. Every calendar number

### 2.1 Daily and weekly prizes: the Scorebook's numbers confirmed

| Prize | Value | Changed? |
|---|---|---|
| Daily | **100 DP** | no |
| Friday Lights | **200 DP** | no |
| Weekly (Five Good Days, Round Robin, Three Decks Deep, Variety Show) | **300 DP** each | no |
| Big Week | **600 DP** | no |
| Week cap, dailies and weeklies together | **1,500 DP** | no |
| Daily minimum | **2 counted duels that day** | new (2.5) |
| Weekly minimum | **20 counted duels that week** (5 x day length) | new (2.5) |
| EXP, tokens | none | no |

Why keep them: at 4 a day the cap is 54 DP a duel, within a few DP of the Scorebook's 50. What a full week realistically
pays (estimate, from the dailies' success rates in 1.1 and the weeklies' needs):

| Player | Dailies a week | Weeklies a week | Week (capped) | A duel |
|---|---|---|---|---|
| First lap, full days (no Library, so no Weekend Table or Big Week) | about 530 | about 930 | **about 1,400** | 50 |
| Post-game, full days | about 530 | about 1,100 | **about 1,450** (cap often hit) | 52 |
| Rematch farm, 7 easy duelists rotated, 3 decks | about 500 | about 1,200 | **1,500** (cap) | 54 |

### 2.2 Gus's Pick discount

**15% off single packs of the day's Pick, the first 10 a day.** Not boxes. Not the Tournament Pack.

```
PickPrice(set) = Pricing.Round5(set.Price * 0.85)      // 150->130, 200->170, 300->255, 450->385, 600->510
                                                       // house packs 200->170, 500->425, 750->640, 1250->1065
first 10 single packs of the Pick each day at PickPrice; the 11th and on at set.Price; boxes always ShopPrices.Box
```

- **Why 15%:** felt on the row, smaller than the box's 20% a pack, so the box stays the bulk deal.
- **Why 10 a day:** without a limit, Close-up cycling turns the Pick into 15% off a whole bank. A player who waits for
  the Pick to be the set they want and buys 200 packs of a 600 set saves 18,000 DP. With the limit the most a day saves
  is 10 x 90 = **900 DP** (600 sets) and usually 200-450. It's a daily treat, not where all spending goes.
- **The build must open the pack at the price paid.** `Profile.OpenPack` today splits `set.Price` into shares and caps
  the 4th-copy refund at `set.Price / 2`. A Pick pack must pass the price paid instead (a `price` parameter), so each copy's
  `Paid` share sums to 510, not 600.

**The worst buy-then-sell loop on a discounted pack** (with the real Sell desk):

- Every sale pays `min(Value / 4, Paid / 2)` (`Collection.SellPrice`). A pack's 9 shares sum to what you paid
  (`Pricing.Shares`). 4th copies refunded on arrival are sales at the same rule, capped at half the pack's price.
- So nine pulls sold or refunded return **at most half of what was paid**, whatever they're worth.
- **Measured today, full price** (`--arbitrage` on this tree, exit 0): the best booster loop returns **49.3%** (GLD1, 300
  packs, refunds and sell everything); the mean over 230 sets is 40.7%; house packs 48.5%; boxes 49.8%.

| 600 booster bought at the Pick price 510 | DP |
|---|---|
| Paid | 510 |
| Back at the measured best ratio (49.3% of 510) | 251 |
| **Net** | **-259 a pack** |
| Back at the hard bound (510 / 2) | 255; net -255 |
| **If the build forgets the price paid** (shares from 600, refund cap 300): back at most 49.3% of 600 = 296 | net **-214** (58% back) |
| Break-even discount even in that wrong build | 50.7% |

Every discount under half the price is DP-negative even if built wrong; 15% is far from it.

### 2.3 The Tournament Pack (Saturday only)

**The product.** One tournament set a Saturday: the latest set `PrizePacks.IsTournamentSet` accepts dated by the shop
year (the concept's rule; `PrizePacks.TournamentSet(pool)` already finds it). 48 such sets are loaded: Tournament Packs
1st Season to 8 (2002-2006, 20-30 cards), Turbo Packs One to Eight (2009-2012, 21 cards), OTS Tournament Packs 1-30
(2016-2026, 25-29 cards), Ultimate Tournament Packs 1-2 (2026, 49 cards). By band: Beginner (era 2005) Tournament Pack
7; Novice (2011) Turbo Pack Six; Intermediate (2015) Turbo Pack Eight; Advanced (2019) OTS 12; Expert (2023) OTS 23;
Master and post-game (2026) Ultimate Tournament Pack 2.

**Odds: the normal booster layout, not the rarity-set one.** Every tournament set has 9-30 Commons, so
`PackCatalog.LayoutOf` gives 7 Commons, 1 card from the rare tier (Rare and Super Rare), and 1 foil slot. Build a
`PackSet` from the set's printings (as `PackCatalog`'s constructor does, without its booster filter) and open it with
`PackCatalog.Open`; `PackOdds` then shows the real odds.

| Set kind | Pool | Foil slot | Per pack (simulated from the layout) |
|---|---|---|---|
| OTS (13 C, 9-10 SR, 3 Ultimate) | 25-29 | Ultimate 5 vs 36: 12% Ultimate, else a Super | 7 C + 2 Super (or 1 Super + 1 Ultimate) |
| Ultimate Tournament Pack (30 C, 13 SR, 6 Ultimate) | 49 | 12% Ultimate | as OTS |
| Turbo (9 C, 6 R, 4 SR, 1 Ultra, 1 Ultimate) | 21 | Ultra 31%, Ultimate 8% | 7 C + R/SR + foil |
| Tournament Pack 4-8 (11 C, 4 R, 4 SR, 1 Ultra) | 20 | Ultra 33% (the set's one Ultra card) | 7 C + R/SR + foil |

**Price: 1.5 times a booster of the same year, rounded up to 50.**

```
TournamentPrice(set) = 50 * ceil(1.5 * BoosterByYear(set.Year) / 50)
                     // to 2008: 250 · to 2013: 300 · to 2018: 450 · to 2022: 700 · later: 900
```

**Limit: 5 a Saturday** (a `calendarbought tournament-pack <day> <n>` line). Copies are shop copies, `Paid` their
share, so they sell for at most half. Ledger sink `packs.tournament`.

**Not strictly better than a booster** (simulated: raw value a DP, by `Pricing.Basis` over the layout):

| Year bracket | Booster value a DP, median of the shop's sets | Tournament Pack value a DP at its price |
|---|---|---|
| to 2008 (booster 150, TP 250) | 3.79 | 2.2-2.5 |
| to 2013 (200 / 300) | 3.06 | 1.84 |
| to 2018 (300 / 450) | 1.93 | 1.32 |
| to 2022 (450 / 700) | 1.37 | 0.85 |
| later (600 / 900) | 1.13 | 0.66 |

It gives about 60-65% of a same-year booster's raw value per DP, has no Secret or Starlight chase, sells back at most
half, and comes 5 a week.

**Worth wanting.** The pool is small and every card in it is a tournament card. A given Common comes 0.54 times a pack
in an OTS (7 picks over 13), about 0.12-0.14 in a 100-card booster; a given Super about 0.2 a pack. For a player chasing
staples to experiment with, that's about 2.5 times the hits per DP of a booster, even at 1.5 times the price.

**Prize Pack slot 4** draws one card from the same kind of set; a Saturday's 5 packs are 45 cards. They overlap, they
don't compete: slot 4 is a free card weighted to rares, the Tournament Pack is the whole set at a price.

**Its loop:** 5 packs a Saturday, open, refund, sell everything: at most half back by the same rule as 2.2. With a
25-card set, 4th copies start arriving in the second week; their refunds are capped at half the price paid.

### 2.4 Friday and weekend bonuses

**None beyond Friday Lights (200).** Section 6 says why. Saturday's Locals stay featured with no bonus (the concept
agrees); `--arbitrage` measures a Locals title at 90% of the entry back (net -100) today, so a +100 title bonus would make
it break even. Visitors pay nothing. Close up pays nothing. No attendance or login reward.

### 2.5 The guard: duel minimums instead of a per-duel ceiling and Gus's tab

The problem, without any guard: one win a day, Close up, repeat. A week is 7 duels; a single win meets Quiet Day, Busy
Board or Opening Bell about half the time, and 7 wins across rotated duelists and decks meet four weeklies. The week's
1,500 over 7 duels is **214 DP a duel on top of the duel's own pay**: a rematch farm at 439 a duel, about 5,300 DP an
hour. That pays for skipping time. It must close.

**Recommended rule (no tab).**

```
DailyMinDuels  = 2                  // calendar.txt: rule: daily-min 2
WeeklyMinDuels = 5 * DayLength      // 20; rule: weekly-min 20
WeeklyCap      = 1500               // the Scorebook's, unchanged

state (saved): paidWeek; duelsWeek; for each day/week challenge met this day/week: paid or held
Settle()   // after every counted duel's Career pass, and when a challenge is met
    foreach daily met today and not paid, if calendar.DuelsToday >= DailyMinDuels:
        pay = min(prize, WeeklyCap - paidWeek); Earn(Ledger.AccomplishDay, pay); paidWeek += pay; mark paid
    foreach weekly met this week and not paid, if duelsWeek >= WeeklyMinDuels:
        pay = min(prize, WeeklyCap - paidWeek); Earn(Ledger.AccomplishWeek, pay); paidWeek += pay; mark paid
DayStarted:  unpaid dailies of the old day are forfeited (as the concept already forfeits an unearned daily)
Week change: unpaid weeklies are forfeited; paidWeek = 0; duelsWeek = 0
```

What the player reads: "Today's challenge pays from your 2nd duel." "Weekly prizes pay from your 20th duel this week
(14 of 20)." A daily met in the first duel shows "met: pays after one more duel today".

**The bound.** Weeklies need 20 duels and the week pays at most 1,500, so a week with weeklies pays at most 75 a duel.
A week without them pays dailies only, each needing 2 duels (Friday's needs 3 wins): at most 800 over 15 duels, 53 a
duel. **No week can pay more than 75 calendar DP a counted duel,** the same as the Scorebook's repeat cap.

**What each player gets in a week** (every challenge met that can be; "tab" is the concept's rule at C = 55 a duel, its
tab capped at 1,500):

| Player | Duels | Met (capped 1,500) | **Recommended pays** | A duel | Tab rule pays now | Left on the tab |
|---|---|---|---|---|---|---|
| Full days | 28 | 1,500 | **1,500** (weeklies on Friday night, duel 20) | 54 | 1,500 (but the tab shows midweek) | 0 at week's end |
| 3 a day | 21 | 1,500 | **1,500** | 71 | 1,155 | 345 |
| 2 a day | 14 | 1,500 | **600** (dailies; no Friday Lights) | 43 | 770 | 730 |
| 1 a day: one win, Close up | 7 | about 1,500 | **0** | 0 | 385 | 1,115 |

**Why drop the tab.**
- **It never empties for the people it's for.** A full week's allowance is 28 x 55 = 1,540 against about 1,400-1,500
  met, so a full week repays 40-140 of the tab. One week of closing up after a duel (1,115 owed) takes 8-28 full weeks
  to repay. Capped or not, "nothing earned is lost" is not what the player experiences.
- **The full-day player sees it every week anyway.** By Tuesday night (8 duels, allowance 440) a full-day player has
  typically met two dailies and Variety Show and Three Decks Deep: 800 met, 360 on the tab.
- **It is saved debt:** a balance to show, explain, migrate, and test against New Game+ and old saves.
- **It still pays for skipping, later:** the tab makes a short week's prizes payable by any later full week.

The duel minimums give the same protection with less: two numbers the player can see, nothing carried past a week, and
closing up after one duel pays exactly what the duel pays. Owner decision 2 keeps the tab as the alternative, with its
formula:

```
// Alternative (not recommended): per-duel ceiling with Gus's tab
C = 55; TabCap = 1500
on prize p met:   tab += p; Flush()
on counted duel:  duelsWeek++; Flush()
Flush(): room = min(WeeklyCap, C * duelsWeek) - paidWeek; pay = min(tab, max(0, room)); Earn(kind, pay); tab -= pay; paidWeek += pay
week change: paidWeek = 0; duelsWeek = 0; tab = min(tab, TabCap)      // the tab carries over, capped
```

## 3. DP per hour, before and after

"Today" is the game now (concessions pay nothing). "+ Scorebook" is the Career as decided (repeat at every level).
"+ Calendar" adds this document's recommended rules on top. Normal play 6 duels an hour, farms 12 (estimates).

| Loop | Today | + Scorebook | **+ Calendar** | Calendar adds | Verdict |
|---|---|---|---|---|---|
| Normal play, first lap (about 300,000 over 210 duels) | about 8,600 | about 9,100 | **about 9,370** | +280/h (9,800 over 35 h) | fine |
| Champion lap (about 70,500 over 210) | about 2,000 | about 2,300 | **about 2,620** | +310/h (10,900 over 35 h) | fine |
| Rematch farm, weakest duelist (12/h; 225 a duel with the Scorebook) | 1,800 | 2,700 | **about 3,350** | +54 a duel | fine: 1.28x a champion lap |
| New Game+ early farm, level 40 (12/h; 343 a duel) | 3,220 | 4,120 | **about 4,720** | +50 a duel (same 3 duelists: no Round Robin) | watch: 1.8x a champion lap |
| One win, Close up, repeat (12/h) | 1,800 | 2,700 | **2,700** | 0 | closed (no rule: about 5,270; the tab rule: 3,350) |
| Friday-chaser (6 rematches Sat-Thu with Close up; Friday full, two Alley Brawls) | about 550 | about 650 | **about 670** | +200 a week (Friday Lights only) | fine; DP up, brackets down (6) |

How the Friday-chaser's row is built (estimate): 6 rematch wins at 225 (1,350) in half an hour; Friday 4 duels plus the
holds, two Brawls at today's 77.6% title odds (-215 an entry, 1.62 Contraband Packs each) in about 1.2 hours. 13 duels a
week, under the weekly minimum, so only Friday Lights (200). About 1,120 DP in 1.7 hours, plus 3.2 Contraband Packs.

**What I consider too much, and the findings.**
- **Too much (forbidden): any loop that pays more per duel the fewer duels a day you play.** That is pay for not playing.
  The concept's rule without a guard does it (214 a duel). The duel minimums close it. Done.
- **Too much (flag): a repeatable farm above twice a champion lap's DP an hour.** Above that, a lap stops feeling worth
  playing for DP. The New Game+ early farm is the closest: 4,720 against 2,620, **1.8x** (with the Scorebook alone it
  was 1.77x, accepted by the owner, Career decision 3). The calendar doesn't change the ratio. Watch it in telemetry;
  no change recommended.
- **Too much (flag): the calendar adding more than the Scorebook's repeat cap, 75 a duel.** It can't (2.5's bound).
- Everything else is the owner's taste: generous pay for playing duels. Nothing else is closed.

## 4. The budget: calendar on top of the Scorebook

Realistic weeks of about 1,400 (first lap) and 1,450 (later); first lap's first 22 duels (the long first day and the
partial first week) pay dailies only, about 380. Estimates.

| Stage | Today (DP) | Scorebook adds | Calendar adds | **Combined adds** | Combined, % of today |
|---|---|---|---|---|---|
| First lap (about 210 duels, 7.4 weeks) | about 300,000 | about 19,500 (6.5%) | **about 9,800 (3.3%)** | **about 29,300** | **about 10%** |
| Each champion lap (210, 7.5 weeks) | about 68,000-73,000 | about 10,600 (15%) | **about 10,900 (15%)** | **about 21,500** | **about 30%** |
| Long post-game (about 790 more duels, 28 weeks) | about 175,000 | about 31,000 (18%) | **about 39,500 (23%)** | **about 70,500** | **about 40%** |
| Deep tail, per 1,000 more duels (36 weeks) | about 150,000 | about 67,000 (45%) | about 51,000 (34%) | about 118,000 | about 79% |
| Upper bound, any stage | | | 75 a counted duel | | |

Read it as: the calendar is a small part of a first lap, a steady 50 DP a duel later on. In the long post-game the two
together add 40% to what the game pays; in the deep tail, where DP buys least, they become most of it. That is the
owner's "DP freedom to experiment" in numbers. If it feels like too much, owner decision 5 trims the calendar half.

## 5. Ledger kinds and `--arbitrage` loops

### 5.1 Ledger kinds

In `Ledger` (`Profile.cs`), in the existing style:

```csharp
/// <summary>
/// The week at Gus's (docs/dev/CALENDAR-ECONOMY-2026-12-01.md). Sources: a daily's and a weekly's prize (paid from the
/// 2nd duel of the day and the 20th of the week, at most 1,500 a week). Sinks: Gus's Pick single packs at the day's
/// discount, and the Saturday Tournament Pack.
/// </summary>
public const string AccomplishDay = "accomplish.day", AccomplishWeek = "accomplish.week";
public const string PickPacks = "packs.pick", TournamentPacks = "packs.tournament";
```

| Kind | Side | Paid for |
|---|---|---|
| `accomplish.day` | source | a daily's prize (reserved by the Scorebook) |
| `accomplish.week` | source | a weekly's prize (reserved by the Scorebook) |
| `packs.pick` | sink | a Pick single pack at the discount (boosters and house packs alike), so telemetry sees the Pick alone; packs 11+ of the day go to the set's own sink |
| `packs.tournament` | sink | a Tournament Pack |
| `refund.pack`, `sell` | existing | 4th-copy refunds and sales of either, unchanged |

`LedgerCheck`'s scripted mix gains a paid daily, a paid weekly, a Pick pack and a Tournament Pack, so all four are in
its lists. No calendar kind for the tab (there is none).

### 5.2 The loops: new part `Arbitrage.Calendar.cs`, `--only Calendar`

All on the engine, with the real `GameCalendar`, `Accomplishments.AfterDuel` with hand-built `DuelStats` (full stats
meet every challenge that can be met), the real shop and Sell desk. Exit 1 on any miss.

| # | Loop | Steps | Expected |
|---|---|---|---|
| Q1 | **Discounted Pick: buy, sell** | every set that can be a Pick (every set on sale, house packs, imports), 10 packs at the Pick price, refunds, sell everything; then 300 packs of the best set | back at most 50% of DP paid; best about 49%; every copy's `Paid` shares sum to the price paid; refund cap = price paid / 2 |
| Q2 | Pick limit | buy 11 single packs of the Pick; a box of it | packs 1-10 at `Round5(0.85 P)` under `packs.pick`; the 11th at P; the box at `ShopPrices.Box` |
| Q3 | **Tournament Pack: buy, sell** | every tournament set as Saturday's: 5 packs, open, sell all; then 300 packs (4th copies) | at most 50% back; price = `50 * ceil(1.5 * year price / 50)` |
| Q4 | Tournament limit and day | Saturday: buy 5, a 6th; reload; buy again; Sunday and every other day | the 6th refused; still 5 after reload; nothing for sale on other days |
| Q5 | **Day-cycling for the Pick** | 70 days of one win and Close up | the day never advances without a counted natural-end duel; a concession or a quit-settle never advances it; no set twice in a week; calendar DP = 0 (every day under 2 duels); DP a duel equals a twin run without the calendar |
| Q6 | **The guard** | one week each at 28, 21, 14 and 7 duels, full stats every duel | calendar DP 1,500 / 1,500 / 600 / 0; never above 75 a duel; unpaid challenges forfeited at the day and week change |
| Q7 | **Save-reload of a daily offer** | same day reloaded 50 times; a daily met, reloaded, met again | the same daily, Pick and Tournament set each time; the daily paid once; `accday` written with the result |
| Q8 | Sell desk by weekday | sell copies of one card on each weekday; buy at the van and the used market on each | the same DP every day |
| Q9 | New Game+ | a week's challenges paid; New Game+ on the same day; play on | Day unchanged; nothing re-pays for the same day or week id |
| Q10 | Static data check | read `calendar.txt` | `daily-min 2`, `weekly-min 20` (= 5 x `day-duels`), `day-duels 4`; the product's limit 5; no `only:` on a circuit, cup or the final |

If the owner keeps the tab (decision 2), add Q11: 10 weeks of one duel a day then 10 full weeks; paid per duel never
above 55; the tab never above 1,500.

## 6. Day-only Tag Night and Baz's brackets: what a player loses

| Thing | What it pays | DP an hour lost by making it Friday-only | Why |
|---|---|---|---|
| Card Shop Tag Night | first lap: 3 wins at 425 (the Rookie Cup's rate, `TagFirstWinDp`) + 900 prize + loss pay, once a cycle; champion lap: 3 at 206; rematches 150 | **0** | Its pay is per first win per cycle. The same duels happen on a Friday, and meanwhile the open circuits' first wins pay about as much (350-575 in the Beginner band, more later). Its rematches pay 150, as every Tag Cup's do, any day |
| Alley Brawl, Midnight Open, Invitational | sinks: -215 (Brawl at today's odds), about -1,500 to -2,600 an entry for the others; Contraband and No Limits Packs, Paid 0 | **0 DP; DP an hour goes up** | They cost DP. What a bracket grinder loses is throughput: today 2 Brawls an hour; with the calendar about 2 a Friday (the hold lets a second start before the 4th duel), so about 1.2 an hour for someone closing up to Friday. About 40% fewer Contraband Packs an hour |

**Should a Friday bonus make up for it? No DP bonus.** Nobody loses DP. A DP bonus on bracket entries would push the
Brawl toward paying for itself (it's at -100 on a title already). Friday already pays 200 for Friday Lights, the biggest
daily. If the alley's packs feel starved in play, owner decision 6 offers a DP-neutral fix: one more Contraband Pack to
every Friday bracket finalist (prize copies are Paid 0, sell for 0).

## 7. Old saves and New Game+

- **Old saves: nothing owed, nothing back-paid.** No calendar existed, so nothing was earned under it; paying for past
  days would be an attendance reward. The calendar starts at day 0 on a Friday; weeklies start the next Monday (a
  partial week pays dailies only). The Scorebook's back-fill is untouched.
- **An old save mid-way through Tag Night or a paid bracket** loses nothing: day 0 is Friday, and a paid bracket finishes
  on any day anyway.
- **New Game+: nothing resets.** The day number goes on; dailies and weeklies pay per day id and week id, so a champion
  lap's week pays like any week, and nothing re-pays the same id. The Pick follows the shop year, which a champion lap
  rewinds, so early-lap Picks are old sets (cheap). The Tournament Pack follows the shop year the same way.
- **Start over** is a new save: a new salt, day 0 on a Wednesday.
- **The tab, if kept (decision 2):** carried through New Game+, never paid on load.

## 8. Where I disagree with the concept

| Concept | Mine | Why (numbers) |
|---|---|---|
| A per-duel ceiling with Gus's tab; "a normal 4-duel-a-day player never sees the tab" | duel minimums: dailies from the 2nd duel of the day, weeklies from the 20th of the week; no tab | Weeklies finish midweek: by Tuesday (8 duels, allowance 440) a full-day player has about 800 met, 360 on the tab. A short week's tab (1,115) takes 8-28 full weeks to repay at 40-140 a week. The minimums cap the calendar at 75 a duel with two visible numbers |
| "Nothing earned is ever lost" | an unpaid daily is forfeited at the day's turn, an unpaid weekly at the week's | The concept already forfeits an unearned daily. Forfeiting a met-but-unpaid one is the same rule, and the player sees "pays after one more duel" before closing up (the Close-up prompt should say so) |
| Tournament Pack "opens under the rarity-set rules" | the normal booster layout | Every tournament set has 9-30 Commons; `IsRaritySet` is false for them. The layout gives 7 C, a rare-tier card and a foil slot |
| Tournament Pack limit 3 [PLACEHOLDER] | 5 a Saturday | 3 packs is 27 cards of a 25-card set a week: too thin to feel like a product. 5 is about 2.7 copies of each Common a week. The shop line "One box" should become "Five a customer" |
| Pick discount: singles, no limit | 15%, first 10 a day | Without a limit, waiting for a set's Pick day saves 15% of any spend (18,000 on 200 packs of a 600 set); with it, at most 900 a day |
| Daily offered from the weekday's pool | skip dailies whose need names a mode not open yet | Weekend Table needs a Locals, alley or Ladder win: all post-game (the Library opens after the Gauntlet). Without the filter, about one Saturday in four offers a daily nobody can do all first lap (1 of Saturday's 4 candidates) |
| Trap Day `day.traps >= 6` (Career data) | 4 | At 4 duels and 0.85 traps a duel, 6 is a 13% daily for most decks; 4 is 44% (a trap deck does it in one duel) |

Agreed with the rest: Close up pays nothing; no attendance reward; visitors pay nothing; Locals featured with no bonus;
no price at the Sell desk, van or used market depends on the weekday; the Pick only from sets on sale; everything fixed
by `Hash.Mix(Salt, feature, Day)`; boxes not discounted.

## 9. Owner decisions (recommendation first; the default I assumed)

1. **Day length: 4 counted duels** (default) / 3 (Friday every 3.5 h; 71 a duel) / 5 (Friday every 5.8 h; 6 weeks a lap).
2. **The guard: duel minimums (dailies from the 2nd duel of the day, weeklies from the 20th of the week) and the 1,500
   cap, no tab** (default) / the concept's per-duel ceiling with Gus's tab (55 a duel, tab capped at 1,500; 2.5's formula).
3. **Gus's Pick: 15% off the first 10 single packs a day** (default) / 10% with no limit / featured, no discount.
4. **Tournament Pack: 1.5 times its year's booster price, 5 a Saturday, the latest tournament set by the shop year**
   (default) / 1.25 times / the concept's 3 a Saturday.
5. **Calendar prizes: the Scorebook's 100 / 200 / 300 / 600 and the 1,500 cap** (default; about 50 a duel, 40% combined in
   the long post-game) / 75 / 150 / 250 / 500 and a 1,200 cap (about 43 a duel) if the combined total feels too much.
6. **Friday: no bonus beyond Friday Lights** (default) / one more Contraband Pack to every Friday bracket finalist (DP-neutral).
7. **Daily offer filter: skip dailies the save can't do yet** (default) / offer any.
8. **Trap Day at 4 traps** (default; a Career data change) / keep 6.

## 10. Not verified

- **Measured:** `--arbitrage` on this tree's harness (built into its own folder, the other agent's uncommitted changes
  included), exit 0, no loop DP-positive: best booster loop 49.3% back (GLD1), mean 40.7% over 230 sets; house packs
  48.5%; boxes 49.8%; Locals title 90.0% (net -100); Alley Brawl title net -100 on 1,000.
- **From the code:** every price, share and sale rule (`SellPrice`, `Shares`, `OpenPack`'s refund cap), the booster and
  box prices, the foil weights and layouts, the tournament set name rules, Locals and alley pay, `ChampionWinDp`, the
  Library opening after the Gauntlet.
- **Simulated (scratch script over the card data, not the engine):** the tournament sets' contents and dates, per-pack
  odds and raw value a DP for tournament sets and the shop's boosters (the layout rules re-implemented, the commonest-
  printing floor approximated by rarity); Friday Lights, Trap Day and Heavy Day odds (binomial and Poisson from the
  Career economy's measured rates).
- **Estimated:** duels an hour (6, 12 for farms); duels a lap (210) and in the long post-game (790); a full week's
  realistic pay (1,400-1,500); every daily's and weekly's success rate; the stage totals in 4; the Friday-chaser's row;
  win rates 84% and 60%; the tab rule's repayment.
- **Not run:** nothing of the calendar exists. Section 5.2's loops are the checks to run once it does. `--campaign-sim`
  and `--postgame-sim` were not run.
