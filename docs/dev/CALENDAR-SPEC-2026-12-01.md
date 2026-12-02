# The Week at Gus's (the calendar): build spec, 2026-12-01

The build of [CALENDAR-CONCEPT-2026-12-01.md](CALENDAR-CONCEPT-2026-12-01.md) (the concept),
[CALENDAR-ECONOMY-2026-12-01.md](CALENDAR-ECONOMY-2026-12-01.md) (the economy) and
[CALENDAR-REALITY-CHECK-2026-12-01.md](CALENDAR-REALITY-CHECK-2026-12-01.md) (the check), in two stages, with the
owner's answers of 2026-12-01 (section 16). The owner replaced the concept's day clock with a **time budget**: every
activity costs time, a day has 4, and the day ends when the time is spent. Where this page and those three documents
disagree, this page wins; section 2 lists where and why. The code wins over all of it. `Camp/` is
`src/Ygo.Engine/Campaign/`, `UI/` is `unity/Assets/Scripts/`. Line numbers are from the working tree of 2026-12-01 and
will drift.

**Base and order (decided).** The concede fix (JAK-56, `CONCEDE-FIX-SPEC-2026-12-01.md`) is finished and uncommitted in
this tree; it is committed first, and this page treats it as landed. Then the Scorebook (`CAREER-SPEC-2026-12-01.md`,
JAK-57) is built. Then **Stage 1** (the clock, events, the shop's day things; no calendar DP). Then **Stage 2** (daily and
weekly challenges on the Scorebook). Appendix A keeps the other order on record only.

Code read for this page: `Camp/Profile.cs` (`Hash.Mix`, `Collection.Salt`, `SellPrice`, `DuelReward`, `Ledger`,
`OpenPack`, `NewGamePlus`, `New`, `Save`, `Load`'s `default:`, `Circuits.TagKey`, `IsTagCupOpen`, `IsTagCupCleared`,
`TagPrizeKey`, `ShopYear`), `Shelves.cs`, `Packs.cs` (`PackSet`, the catalog's filters, `IsRaritySet`, `CommonFloor` 5,
`LayoutOf`), `ShopPrices.cs`, `PrizePacks.cs` (tournament names), `ImportShelf.cs`, `DeckAccess.cs` (`SelectionPacks`),
`Guests.cs` (`Meets`), `Brackets.cs` (sizes 8 and 16, `FinalBestOf`, `YourMatch`, `IsAlley`), `BackAlley.cs` (title
duels), `Road.cs` (6 stops, 3 strikes), `src/Ygo.Engine/DuelRunner.cs` (reason bytes); `UI/DuelController.cs`
(`Conceded`, `AnnounceResult` and its branches, `ShowVersus` calls, Rematch, the check list), `.Guests.cs`,
`.Ladder.cs`, `.Road.cs`, `.Alley.cs`, `.Brackets.cs`, the checks that call `_runner.Concede(1, ...)`,
`UI/CampaignState.cs`, `UI/CampaignScreen.cs`, `UI/ShopScreen.cs`; `campaign/circuits.txt` (7 Tag Cups of 3 matches),
`library.txt` (12 cups of 3-4 matches, Every Era's 6 rounds), `road.txt`, `shop.txt`, `story.txt`, `personalities/`.

## 0. Decided (owner)

Built on as written; not reopened here.

- **Decided (owner, 2026-11-30 / 2026-12-01): a week calendar, Monday to Sunday.** In-game days that pass as you play,
  not by the computer's clock.
- **Decided (owner, 2026-11-30 / 2026-12-01): some things are day-only.** Different packs in the shop or different
  features on different days; Card Shop Tag Night truly on Fridays.
- **Decided (owner, 2026-11-30 / 2026-12-01): accomplishments have day and week scopes** (the Scorebook's daily and
  weekly challenges). Secrets come later and may be tied to a weekday.
- **Decided (owner, 2026-11-30 / 2026-12-01): the economy taste** (`CAREER-SPEC` section 14): a bit of farming by
  playing duels is fine; players need DP freedom to experiment with their own decks. Repeatable income is not closed by
  reflex: show DP per hour, and close only what pays for not playing, pays more the less you play, or is DP-positive in
  the buy/sell sense.
- **Decided (owner, 2026-11-30 / 2026-12-01): the build order:** the concede fix, then the Scorebook (JAK-57), then the
  calendar (Stage 1, then Stage 2), then secrets.
- **Decided (owner, 2026-12-01): events cost time.** Every activity has a time cost: a single duel costs 1, a small
  event 2, a big one the whole day. A day has 4. The day ends when the time is spent. Events are Tag Cups, tournaments
  (Locals and the Back Alley brackets), Library cups and an Every Era run, and a Borrowed Road run; a circuit's matches
  stay single duels. More events will be added later, as data. The day may turn at the result, but the turn must be
  plainly visible on the main campaign screen. Close up ends the day early once at least 1 time has been spent.
- `CLAUDE.md` owner rules bind: CPUs at full strength; every DP change through `Profile.Spend`/`Earn` with a ledger
  kind, nothing DP-positive; old saves load; no card pictures; original characters, no real people or places; the card
  references rule.

## 1. What the player gets

### 1.1 Stage 1: the week, its time and its day-only things (no new DP source)

- **A day has 4 time.** The day chip on the campaign bar shows the weekday, the day's name and 4 pips: lit pips are the
  time left. A single duel (a circuit match, a guest, a ladder seat, an alley table, a rematch) takes 1. An event takes
  what its line in `campaign/calendar.txt` says: a Tag Cup 2, a Library cup 3, Locals 2, the Alley Brawl 2, the Midnight
  Open and the Invitational 3, an Every Era run and a Borrowed Road run the whole day.
- **An event, once started, is never cut off.** Its time is spent at its first counted duel of the day; its other duels
  that day are free; the day waits for it to finish (or for 8 of its duels that day), then ends if the time is spent.
- **Every start shows its time:** "Takes 2 of today's 4", "Takes the whole day", "Takes 2: today has 1 left, so the day
  ends when it's over".
- **Close up** ends the day early once at least 1 time has been spent today. There is no free skip.
- **The turn is never missed.** The result that ends a day says so on the results screen. The next time the campaign
  screen opens, the chip flips and glows and a line under the bar says what changed: "Since you were last here: 3 days
  went by. It's Monday, List Day. Gus's Pick: <set>." It shows even if you went results, Rematch, Rematch, shop and only
  later came back.
- **Gus's Pick:** every day one set already on sale sits at the top of the shop under `TODAY AT GUS'S`, with the day's
  reason. Its single packs are 15% off, the first 10 packs a day, whatever they cost. Nothing leaves the shelves.
- **Saturday: the Tournament Pack.** A real tournament set from the loaded card data, dated by the shop's year, sold at
  the counter on Saturdays only: 5 a Saturday at 1.5 times a booster of its year, opened like a normal booster.
- **Friday: Card Shop Tag Night.** Its matches not yet won this cycle start only on Fridays; rematches of won matches are
  single duels on any day. On other days its row is greyed with `Fridays · in 2 days`.
- **Old saves** start on a Friday (day 0). **New saves** start on a Wednesday, and the first day lasts through the
  Beginner Circuit.

### 1.2 Stage 2: daily and weekly challenges (built on the Scorebook)

- **One daily challenge a day** from the Scorebook's 10, fixed when the day starts: 100 DP (Friday Lights 200), paid from
  your 2nd counted duel that day.
- **Five weeklies** from the first Monday: 300 DP each (Big Week 600), paid from your 20th counted duel that week.
- **At most 1,500 DP a week** from dailies and weeklies together.
- Shown on the chip's tooltip, in the Scorebook (TODAY and THIS WEEK groups) and on the results' "Accomplishments" row.

### 1.3 A sample week (a post-game player; Stage 1 plain, *Stage 2 in italics*)

- **Monday, List Day.** Two Gauntlet rematches (2 time) and a Locals entry (2): the Locals runs three rounds, you take
  the title, and the day ends with it. *Daily: Opening Bell.*
- **Tuesday, Throwback Tuesday.** One alley table (1), three packs of the Pick at 130 DP instead of 150, then Close up.
- **Wednesday, Trade Night.** A Library cup (3): four matches and a loss, five duels; then one guest duel (1). The day
  ends.
- **Thursday, Scouting Night.** A Borrowed Road run: "Takes the whole day". Six stops and one strike, then the sign turns.
- **Friday, Tag Night.** Card Shop Tag Night is on in the champion lap. Two circuit matches (2), then Tag Night (2): you
  lose its second match twice; the day waits until you clear it. *Friday Lights: 3 wins today, 200 DP.*
- **Saturday, Tournament Day.** Five Tournament Packs at the counter. The Midnight Open (3) and one ladder seat (1).
- **Sunday, Quiet Sunday.** An Every Era run (the whole day). *The week closes.*

## 2. What the code says, and where this page overrules

1. **The time budget replaces the concept's and the check's clock (owner, 2026-12-01).** The earlier clock (4 counted
   duels, then a Tag-Night-only hold up to 8 duels) is rejected; see 3.10. Its intent (a Tag Night started on Friday is
   never cut off; decision 6) is kept by the event rule (3.4).
2. **The day turns in the result's own save (decision 2's first half, taken for the budget).** The check's B2 fix would run
   a turn check at every campaign surface and every versus screen: 27 `ShowVersus` calls in 12 files and eight Rematch
   paths (`UI/DuelController.cs:1347,1642,1736,6437`, `.Guests.cs:308`, `.Ladder.cs:241`, `.Alley.cs:545`,
   `.Brackets.cs:661`). Here the spend and the turn are one engine step inside the result, written in its save, so chained
   Rematch can't hold a day open, a reload can't land between them, and every versus screen sees the current day. The
   turn's presentation waits for the campaign screen (3.7), and a saved "last seen day" makes it impossible to miss.
3. **The count rides the Scorebook's per-branch context.** B1 is taken: each mode's own result branch decides, from the
   runner's end reason. The Scorebook passes a `DuelContext` (`End` from `_runner.Result.Reason`) in each of the nine
   branches and none on the watched final, show duels, free play and the Road's "already settled" path (`CAREER-SPEC`
   8.4). Stage 1 spends time inside `CampaignState.AfterDuel` and `CountCareer` exactly when a context is passed; five
   branches also pass the event the duel belongs to.
4. **Any concession, either side, never counts and never spends time.** CPUs never concede in play; checks win duels with
   `_runner.Concede(1, DuelRunner.ReasonConceded)` (`.ChampionsCheck.cs:105`, `.LadderCheck.cs:266`,
   `.RoadCheck.cs:296,367`, `.ShowCheck.cs:150,194`), so existing checks never move the clock.
5. **Imports are never the Pick;** the Pick's set appears once (lifted out of its section; `ShopScreen._rowOf` is keyed
   by set); a saved Pick that goes off sale is hidden for the day, never re-chosen; the Tournament Pack's set is read live
   from the saved shop year; start weekdays are code constants.
6. **The Pick has no DP ceiling (owner decision 5, not the check's recommendation).** Up to about 3,150 DP saved a day on
   a 2,100 DP rarity set. 8.1 redoes the proof.
7. **Event ids replace `only: tagcup:`.** A weekday gate is a field of an `event:` line; `only:` remains for counter
   products.
8. **Cut from both stages:** Baz's brackets Friday-only (decision 9), The Week page, visitors, featured rows, Trade and
   Scouting Night features, `flavour:` lines, the `dayturn:<day>`/`week:<n>` triggers, weekday secrets, the Season and
   Capsule hooks, the concept's `calendartab`.
9. **`CAREER-SPEC` 5.4's "a week takes at least 30 counted duels" is superseded** by Stage 2's duel minimums (7.3), and
   its "the daily is a pure function of (`Salt`, `Day`)" becomes "fixed at the day's start from them and saved" (S1). In
   the decided order nothing in `CAREER-SPEC` is edited before the Scorebook is built.

Everything else follows the check's rulings (B1, S1-S11) and the economy's numbers.

## 3. The rules (Stage 1)

### 3.1 What a counted duel is

A **counted duel** is a campaign duel of yours whose result was recorded and whose end reason maps to `Natural`,
`TurnCap` or `YataLock`:

```
DuelEnd EndOf(int reason) = 0xF1 (ReasonConceded) -> Conceded | 0xF2 (ReasonTurnCap) -> TurnCap
                          | 0xF0 (ReasonYataLock) -> YataLock | anything else -> Natural   (wins, losses, draws)
Counts(end) = end is Natural or TurnCap or YataLock         // Left is set only by the settle paths
```

`DuelReward.Conceded` (JAK-56) means "paid nothing as a forfeit"; it is false for a conceded Locals or alley game. Never
derive the end from it.

| Mode | Branch | Spends | Event id passed |
|---|---|---|---|
| Circuit match (Champion's Circuit included) | circuit branch (`UI/DuelController.cs:6267`) | 1 | none |
| Tag Cup match not won this cycle | tag branch (`:6215`) | the event | `tagcup:<cup name>` |
| Tag Cup match already won this cycle (a rematch) | tag branch | 1 | none |
| Library cup match not won this cycle / won | cup branch (`:6245`) | the event / 1 | `library:<cup name>` / none |
| Every Era round not won this cycle / won | round branch (`:6230`) | the event / 1 | `everyera` / none |
| Guest, one on one and tag | `FinishGuestDuel` (`.Guests.cs:247`) | 1 | none |
| Champion's Ladder seat | `FinishLadderDuel` (`.Ladder.cs:145`), after `RecordLadder` returned a result | 1 | none |
| Back Alley table, No Limits table | `FinishAlleyDuel` (`.Alley.cs:422`) | 1 | none |
| Your bracket match | `FinishBracketDuel`'s own path (`.Brackets.cs:532`) | the event | `locals` or `bracket:<brawl / midnight / invitational>` |
| The Borrowed Road | `FinishRoadDuel` after `RecordRoad` (`.Road.cs:141`) | the event | `road` |
| Watched bracket final; a Road duel "already settled"; a ladder seat "not yours" | their early paths | nothing | none |
| Any concession; a duel settled at load (`Left`) | | nothing | none |
| Free play, lessons, replays, show duels, coin-settled tables; check helpers with no context | | nothing | none |

"Not won this cycle" is read **before** the record: `!profile.MatchWins.ContainsKey(<that match's key>)`.

### 3.2 Time

- `DayTime` (rule `day-time`, 4) a day. `Spent` counts time spent today; the chip shows `max(0, DayTime - Spent)` lit
  pips.
- **A single counted duel** spends 1.
- **An event's first counted duel of the day** spends the event's cost (a number 1-4, or `day` = `DayTime`). Its next
  counted duels that day spend nothing, up to `event-duels` (8) of its duels that day; each one past that spends 1.
- **Overflow:** an event may start whenever the day has time left (always true while you can act: a spent day has
  already turned). If its cost is more than what's left, `Spent` goes past `DayTime`; the day ends when the event lets go
  of it. **Nothing carries to tomorrow.**
- **An event resumed on a later day** (a bracket or a Road run left open, a Tag Cup half done) spends its cost again at
  its first counted duel that day (decision 14).

```
Count(end, eventId):                       // inside the result, before the Scorebook's pass
    if !Counts(end): return false
    DuelsToday += 1; DuelsWeek += 1
    if eventId has no event line: Spent += 1; return true
    e = Events[eventId] today, else (create: Spent += Cost(eventId); e.Duels = 0)
    e.Duels += 1
    if e.Duels > EventDuels: Spent += 1
    return true
```

### 3.3 When the day turns

```
TurnIfDue():                               // last step of the result, before the branch's Save(); also at load, after New Game+
    if FirstDay:
        if !firstDayDone(): return false   // the first-day circuit (Beginner Circuit) not cleared yet
        FirstDay = false
    if Spent < DayTime: return false
    if any event e of today Holds: return false
    Turn(); return true

Holds(e) = e.Duels < EventDuels && InProgress(e.Id)
InProgress(id):  tagcup:<n>  the cup has a match not won this cycle
                 library:<n> the Library cup has a match not won this cycle
                 everyera    the final has a round not won this cycle
                 locals, bracket:<k>  profile.Bracket is that kind and b.YourMatch() >= 0 (you are still in)
                 road        profile.Road.Active != null

Turn():                                    // also Close up's path
    old = Day; Day += 1; Spent = 0; DuelsToday = 0
    Events.Clear(); Bought.Clear()         // both are today's only
    if Week changed: DuelsWeek = 0; drop the Picks of earlier weeks
    raise DayStarted(old, Day)             // the subscriber writes the new day's Pick (and in Stage 2 the daily)
```

`Week = (Day + StartWeekday) / 7`; `Weekday = (Day + StartWeekday) % 7`, 0 Monday. A day never turns mid-duel, mid-scene
or on any screen: only in a result, on Close up, at load and after New Game+.

### 3.4 The event rule replaces the hold (decision 6's intent)

- **A started event is never cut off:** while it Holds, the day doesn't turn, whatever `Spent` is. A Tag Night started on
  Friday keeps Friday until the cup is cleared.
- **The old 8-duel limit is now `event-duels`, per event:** an event holds the day for at most 8 of its own counted duels
  that day. Every event the game has fits in 8 when played through: a Tag Cup needs 3 wins, a Library cup 3-4, an Every
  Era run 6, a Road run at most 8 (6 stops; the 3rd strike ends it), an 8-bracket 3 duels, a 16-bracket with a best-of-three
  final at most 6. Only losing the same match again and again reaches 8; then each further duel of it spends 1, and the day
  turns once the time is spent. The event stays open and resumes on a later day (Tag Night: the next Friday).
- **Close up** ends the day even while an event holds it (with a warning).
- **No deadlock:** some counted duel is always open, each spends at least 1 once its event lets go, and Close up always
  works after 1 time spent.

### 3.5 Close up

- **Allowed** when `!FirstDay` and `Spent >= 1` (rule `closeup-after`, 1). `CloseUpBlocked()` otherwise returns "The
  first day runs through the Beginner Circuit." / "Spend some time first: play a duel."
- **Asks once per save** (Seen key `calendar:closeup`): "Close up for the day? Gus's Pick and today's counter deals go
  with it." Asked every time while an event holds the day: "<Event> is still on. Close up anyway? It picks up on a later
  day and takes its time again." (Tag Night: "...picks up next Friday.") Stage 2 adds what is forfeited (7.4).
- **Pays nothing, ever.** Close up saves at once.

### 3.6 Starting events: cost shown, weekday gate

- **Cost text** (`GameCalendar.CostText(eventId)`), on every place an event starts (section 10):

| Case | Text |
|---|---|
| already started today and holding | "Already under way today" |
| cost <= time left | "Takes 2 of today's 4" (with today's left: "Takes 2 of the 3 left today") |
| cost > time left | "Takes 2: today has 1 left, so the day ends when it's over" |
| `day`, nothing spent today | "Takes the whole day" |
| `day`, some spent | "Takes the rest of today" |
| the first day | "Free today: the first day runs through the Beginner Circuit" |

- **Weekday gate:** an `event:` line may name weekdays. An event duel of it (3.1: a match not won this cycle) may start
  only on those days; `StartBlocked(eventId)` returns `Fridays · in 2 days` / `Fridays · tomorrow` otherwise. Rematches
  of won matches are single duels and never gated. The gate is checked where the row is drawn
  (`UI/CampaignScreen.cs:1354` for Tag Cups), when the versus screen opens and on its Start; it lives in `Camp/` helpers
  called by the UI and `CampaignState`, **never in `Circuits.RecordTag`, `Library.Record` or `Brackets.Enter*`** (S9).
- **Checks:** `-weekday <mon..sun>` (app) and `--weekday <mon..sun>` (harness) set `GameCalendar.WeekdayOverride`, never
  saved. `-campaigncheck` and `-championscheck`, which start Tag Night matches (`UI/DuelController.cs:3939,4003,4063`,
  `.ChampionsCheck.cs:397-452`), set the override to Friday in their own code first.

### 3.7 How the turn shows

- **On the results screen** (the result that ended the day): one line under the result's summary, Small, `T.Gold`: "The
  sign turns: Thursday is done. Friday next." Nothing else changes on the results screen.
- **On the campaign screen, always:** `calendarseen <day>` saves the last day the campaign screen showed. When the screen
  opens and `Day > SeenDay` (or the save has just started its calendar):
  1. the chip flips: its text fades to `CLOSED` (Label, `T.Sign`) for 0.4 s, then the new day's text; the pips refill one
     by one over 0.4 s;
  2. a gold ring (`T.Gold`, 3 px) pulses around the chip twice over 2 s, then a small `NEW DAY` tag (Caption, `T.Gold`
     on `T.Deep`) stays on the chip's top-right corner until the player clicks or starts anything on the campaign screen;
  3. the notice line under the bar (the existing notice slot) reads, until dismissed or the next action: "Since you were
     last here: 3 days went by (Thursday to Saturday). It's Sunday, Quiet Sunday. Gus's Pick: <set name>." With one day:
     "A new day: Friday, Tag Night. Card Shop Tag Night is on." Saturday adds "Tournament Packs at the counter.";
  4. one `dayturn` line from Gus in the shop-voice strip;
  5. `SeenDay = Day`, saved.
  Any input skips the animation (1 and 2), not the note. The first turn of a save also plays the `calendar` scene.
- **In the shop:** the header reads `GUS'S CARDS · FRIDAY`.

### 3.8 Quit, resume, New Game+, Start over, old saves

| Case | Rule |
|---|---|
| Quit mid-duel, relaunch | No time passed while closed. The duel settles as a loss at load (pays 0) and spends nothing (`Left`). An event started today still holds |
| Quit between a result and the next screen | The spend and any turn were in the result's save; the campaign screen shows the turn next launch (`calendarseen`) |
| New Game+ | `Day`, `Spent`, today's events and purchases carry on; `TurnIfDue()` runs after it (cup events no longer in progress stop holding). Today's saved Pick is hidden if the rewound shop doesn't sell it. Tag Night in a champion lap is Friday-gated like any lap |
| Start over | A new save: new salt, day 0, Wednesday, first day. The dated backup keeps the old lines |
| Old save, first load with the calendar | `CalendarState.OldSave()`: day 0, Friday, `FirstDay` (ends at once if the Beginner Circuit is cleared), today's Pick written, saved. The note says "Gus has started keeping a week. Today is Friday, Tag Night." A bracket or Road run already open is charged when its next counted duel ends |
| `campaign/calendar.txt` missing or failing `Check` | The calendar is off: nothing spends, gates or turns; no chip, Pick or Tournament Pack. Lines already in a save are kept and written back |
| An older build saves a newer save | It drops the `calendar*` lines; back on a newer build the save starts again as an old save (trap 13.14) |

### 3.9 Determinism

- `GameCalendar.Seed(featureSalt) = Hash.Mix(profile.Collection.Salt, featureSalt, (uint)Day)`; `PickSalt = 0x5049434Bu`,
  `DailySalt = 0x4441494Cu` (Stage 2). The salt is saved (`copies <salt> <next id>`), kept by New Game+, new at Start over.
- **Every offer is fixed at the day's start and saved** in the save of the result or Close up that started the day (the
  Pick `calendarpick`; Stage 2's daily `calendardaily`). Inputs are saved state only, sorted by set code or id, so shop
  visits and list order change nothing.
- **Time is spent from the saved end reason and event state only;** the event map is data. A reload re-reads the same
  lines; it can't reroll an offer or refund time. Restoring a backup by hand can roll a day back: out of scope, as for
  every rotation the game has.

### 3.10 The rejected clock (for the record)

The concept and the check counted days in duels: 4 counted duels a day, every mode alike, plus a Tag-Night-only hold
that kept a Friday open up to 8 duels. The owner replaced it with the time budget: events now cost what they are worth
in time, the hold became the general event rule (3.4), and 8 survives as `event-duels`.

## 4. The schedule: `campaign/calendar.txt`

### 4.1 Format (the file's own header, written by part B)

```
# Duel Circuit: the week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md). Read by CalendarSchedule.Parse. A missing
# file keeps the calendar off: no time, no turns, nothing day-only, no Pick, no Tournament Pack. LF only.
# "#" starts a comment. Weekdays: mon tue wed thu fri sat sun.
#   rule: <name> <value>     day-time 4 (2-8) | closeup-after 1 (1-day-time) | event-duels 8 (3-12)
#                            | first-day-until <circuit name> | pick-off 15 (0-30, percent off a single pack)
#                            | pick-packs 10 (0-20 a day) | tournament-price 150 (100-300, percent of a year booster)
#                            | Stage 2: daily-min 2 | weekly-min 20 (counted duels) | week-cap 1500
#   day: <weekday> | <name> | <line>       the chip's name (at most 18 characters) and its tooltip line (at most 70)
#   pick: <weekday> | <rule> | <reason>    Gus's Pick: newest | back | rarity | house | circuit | any;
#                            reason at most 60 characters, {year} {set} {circuit} filled
#   event: <id> | <target> | <cost> [| <weekday>,<weekday>...]
#                            an event: its duels spend <cost> once a day (1-4, or "day" for the whole day).
#                            targets: tagcup:<Tag Cup name> | tagcup:* | library:<Library cup name> | library:*
#                            | everyera | locals | bracket:brawl | bracket:midnight | bracket:invitational | road
#                            A named target wins over "*". Weekdays: its unwon matches start only on those days.
#                            Anything not named by an event is a single duel and costs 1.
#   only: <weekday>[,...] | product:<id>   a counter product sold only those days
#   product: <id> | <kind> | <name> | <limit a day>   kind: tournament (the latest tournament set dated by the shop year)
#
# How to add an event later: if it is one of the targets above (a new Tag Cup, Library cup or bracket of a known kind),
# add one event: line, run --calendar-test, done. A new kind of activity (say, a Season weekend) needs a small code change
# first: its result branch passes an event id, and CalendarEvents.InProgress learns when it is finished. Then add its
# target name to the list above and one event: line.
```

### 4.2 Content (paste as is)

```
rule: day-time 4
rule: closeup-after 1
rule: event-duels 8
rule: first-day-until Beginner Circuit
rule: pick-off 15
rule: pick-packs 10
rule: tournament-price 150

event: tag-night | tagcup:Card Shop Tag Night | 2 | fri
event: tag-cup | tagcup:* | 2
event: library-cup | library:* | 3
event: every-era | everyera | day
event: locals | locals | 2
event: alley-brawl | bracket:brawl | 2
event: midnight-open | bracket:midnight | 3
event: invitational | bracket:invitational | 3
event: road-run | road | day

day: mon | List Day | Somewhere a new list came out. Here, we read the old ones.
pick: mon | newest | Monday's pick: fresh off the {year} shelf
day: tue | Throwback Tuesday | Old sets, older stories, and Gus telling them.
pick: tue | back | Throwback Tuesday: from {year}
day: wed | Trade Night | Binders open on every table.
pick: wed | rarity | Trade Night: a binder set
day: thu | Scouting Night | Gus pulls packs for the tables ahead.
pick: thu | house | Scouting Night: for the tables ahead
day: fri | Tag Night | Tag duels at the shop. Bring a partner, or borrow Kit.
pick: fri | circuit | For the {circuit}: Gus keeps it by the register
day: sat | Tournament Day | A full room and a box at the counter.
pick: sat | any | Tournament Day: Gus's pick for the room
only: sat | product:tournament-pack
product: tournament-pack | tournament | Tournament Pack | 5
day: sun | Quiet Sunday | Slow games by the window.
pick: sun | any | Quiet Sunday: whatever Gus feels like
```

Stage 2 appends `rule: daily-min 2`, `rule: weekly-min 20`, `rule: week-cap 1500`.

### 4.3 Event costs (defaults; owner decision 13)

| Event | Target | Duels inside | Time a play-through takes (6 duels an hour) | Cost | Why |
|---|---|---|---|---|---|
| A single duel | anything not named | 1 | about 10 min | 1 | the unit |
| Card Shop Tag Night, every Tag Cup | `tagcup:` | 3 matches, about 4 duels with a loss (tag duels run long) | about 45 min | 2 | a "small event": two singles' worth for a cup's worth of tag duels; Friday keeps room for two more duels |
| Library cup | `library:*` | 3-4 matches (12 cups, the boss last), about 5 duels | about 50 min | 3 | longer and harder than a Tag Cup; leaves 1 for a duel |
| Every Era run | `everyera` | 6 rounds, about 7-8 duels | about 75 min | day | a "big one": the final's long table is a day out |
| Locals | `locals` | an 8-player bracket: at most 3 duels (16 if resized: 4) | about 30 min | 2 | a small tournament; the entry already costs DP |
| Alley Brawl | `bracket:brawl` | 8 players, at most 3 duels | about 30 min | 2 | as Locals |
| Midnight Open | `bracket:midnight` | 16 players and a best-of-three final: at most 6 duels | about 60 min | 3 | twice the Brawl |
| No Limits Invitational | `bracket:invitational` | its size from the data (8 or 16); at most 6 duels | about 60 min | 3 | the alley's biggest night; the build reports its size and the owner may make it `day` |
| Borrowed Road run | `road` | 6 stops, at most 8 duels (3 strikes) | about 70 min | day | Kit's bus tour is a day trip |

A whole-day event started mid-day takes "the rest of today". Every play-through above fits in `event-duels` 8.

### 4.4 The Pick's rules

Candidates come from `ShopShelves.Build(...)` at the day's start (`CampaignState.Shelves()`): its `OnSale` (shop year,
era band, locked `soon:` rows already out) and its live `Featured` rows; never an import, never a locked row.

| Rule | Candidates |
|---|---|
| `newest` | real sets (not house, not import) of the newest year among real sets on sale |
| `back` | real sets at or below the median year of real sets on sale |
| `rarity` | real rarity sets (`PackCatalog.IsRaritySet`) |
| `house` | house packs (`SelectionPacks.IsHousePack`) |
| `circuit` | the featured shelf's live rows |
| `any` | real sets with Commons |

```
Choose(day): list = Rule(day.PickRule) minus this week's earlier Picks; empty: Rule(any) minus them; empty: Rule(any)
             empty: calendarpick <Day> -;  else sort by Info.Code (ordinal) and take list[Seed(PickSalt) % count]
Shown: the saved code's set if it is in this build's OnSale and not an import; else no Pick row
```

### 4.5 The checker

`CalendarSchedule.Parse` reports into `Problems` (never throws): an unknown key, rule, weekday, pick rule, event target
kind or product kind; a weekday without `day:` or with two; a rule out of range; an event cost not 1-4 or `day`; two
events with one target, or a duplicate id; a `product:` without `only:`; a text over its length; Stage 2: `weekly-min`
below 5 x `daily-min`.

`CalendarSchedule.Check(Circuits circuits, Library? library)` reports: a `tagcup:`/`library:` name that doesn't exist;
**a weekday gate on anything the campaign requires**: on `library:` (any cup), on `everyera`, or on a Tag Cup that any
circuit's or Library cup's opening rule needs; `first-day-until` naming no circuit. Circuits can't be events (no target
exists for them), so no cost or gate can touch one. The app turns the calendar off on any `Check` problem and logs them;
`--calendar-test` step 1 fails on any.

**Nothing required is unaffordable or unreachable:** every event may start whenever the day has time left (3.2), costs
never block a start, and required content is never weekday-gated (the checker).

## 5. The shop (Stage 1)

### 5.1 Gus's Pick

- **Chosen** by 4.4 when the day starts (`DayStarted`'s subscriber), at `Start` for day 0, and at load when today's line
  is missing (`GusPick.EnsureToday`), always before the save that follows.
- **Shown** first under `TODAY AT GUS'S`, lifted out of its own section for the day (`ShopShelves.LiftToday`); `OnSale`
  unchanged.
- **The quote** (decision 5: no DP ceiling). `PackSet.Price` is never written (S3).

```
Quote(set, k)   // the price of the k-th next single pack of set today
    P = set.Price
    if set is not today's Pick or bought.Count + k >= pick-packs: return P
    return Pricing.Round5(P * (100 - pick-off) / 100)
```

| Price | Pick price | Saved a pack | Saved at 10 packs (the most a day) |
|---|---|---|---|
| 150 | 130 | 20 | 200 |
| 200 (booster or house) | 170 | 30 | 300 |
| 300 | 255 | 45 | 450 |
| 450 | 385 | 65 | 650 |
| 600 | 510 | 90 | 900 |
| 750 (house) | 640 | 110 | 1,100 |
| 1,250 (house) | 1,065 | 185 | 1,850 |
| 1,500 (Super-base rarity set) | 1,275 | 225 | 2,250 |
| 2,100 (Ultra-base rarity set) | 1,785 | 315 | **3,150** |

- **Boxes** always at `ShopPrices.Box(set)`. **"Buy 5" across the 10th** charges the sum of quotes and says so (a 150 Pick
  with 7 bought): "Buy 5 packs · 690 DP (3 at Gus's price)".
- **Spending:** discounted packs under `Ledger.PickPacks` (`packs.pick`), the rest under `set.Sink`, after one check of
  the sum; then `calendarbought <day> <n> pick`; the shop saves.
- **Opening:** `Profile.OpenPack(set, rng, price, out refund)`: shares sum to `price`, refund cap `price / 2`.
- **Every buy path quotes:** `ShopScreen.Buy`, "Another"/"Next pack" (`ShopScreen.cs:955-956,983`), both confirms
  (`:2206,2566`), the not-enough-DP texts (`:819,2187-2191`), and `BuyAndOpenOver` (the Album's and the editor's Find
  Packs). A multi-pack buy keeps a queue of prices and opens each pack at its own.

### 5.2 The Tournament Pack (Saturday)

- **Sets:** `TournamentShelf` builds a `PackSet` for every set in `printings.Sets` that `PrizePacks.IsTournamentSet`
  accepts, with `PackCatalog`'s pool rule (majority name, cards the game knows with `Alias == 0`, by printing rarity), kept
  only with at least 5 Commons or Short Prints (so `IsRaritySet` is false and the layout is 7 Commons, 1 Rare-tier, 1 foil)
  and a card above Common. The catalog never sells them (name filter, 30-card floor).
- **Today's set:** the latest kept set dated by `{shopYear}-12`, else the earliest. New Game+ rewinds it.
- **Verify first** (the check counted 48 in a JSON file, not the loaded database): `--calendar-test --tournament` prints
  every kept set (date, pool, Commons, price) and the set for each band's shop year, and fails if a band gets none.
- **Price:** `50 * ceil(1.5 * BoosterByYear(year) / 50)`: to 2008 250, to 2013 300, to 2018 450, to 2022 700, later 900.
  Sink `packs.tournament`. **Limit:** 5 a Saturday, none other days, no box. Opens through `OpenPack(set, rng,
  set.Price, ...)`: shop copies, `Paid` their share. Friday shows "Tomorrow: Tournament Packs at the counter."

### 5.3 Ledger kinds

```csharp
/// <summary>The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md), sinks: Gus's Pick single packs at the day's
/// discount (packs past the day's limit go to the set's own sink), and the Saturday Tournament Pack.</summary>
public const string PickPacks = "packs.pick", TournamentPacks = "packs.tournament";
```

`LedgerCheck`'s mix gains a Pick pack and a Tournament Pack the same day. Stage 2 adds sources `AccomplishDay =
"accomplish.day"`, `AccomplishWeek = "accomplish.week"`. No price at the Sell desk, the van or the used market reads the
weekday or the time.

## 6. Save format and migration

Free text last. Lines starting `calendar` go to `CalendarState.ReadLine` from `Profile.Load`'s `default:`; `Profile.Save`
calls `Calendar.Write(sb)` after `Career.Write(sb)`. No new key equals an existing `case`. An older build skips them all.

### 6.1 Stage 1 lines

| Line | Meaning | Written |
|---|---|---|
| `calendar <day> <start weekday 0-6> <spent> <duels today> <duels this week> <first day 0/1>` | the clock | whenever `Started` |
| `calendarseen <day>` | the last day the campaign screen showed (3.7) | when it shows a day |
| `calendarevent <day> <duels> <event id>` | an event that spent its time today, and its counted duels today | today's only |
| `calendarpick <day> <set code or ->` | the Pick of that day | this week's only |
| `calendarbought <day> <count> <thing>` | today's purchases; thing `pick` or `product:<id>` | today's only |

A default `CalendarState` (`Started == false`) writes nothing: a `new Profile()` save re-saves byte-identical.
`Profile.New` sets `CalendarState.NewSave()`; an old save gets `OldSave()` at its first load with a schedule (and
`calendarseen` one below its day, so the note shows). New Game+ keeps every line.

### 6.2 Stage 2 lines

| Line | Meaning |
|---|---|
| `calendardaily <day> <id or ->` | today's daily, fixed at the day's start |
| `accday <day> <paid 0/1> <id>` | a daily met today: held or paid |
| `accweek <week> <paid 0/1> <id>` | a weekly met this week: held or paid |
| `calendarpaid <week> <dp>` | calendar DP paid this week |
| `careerday <day> <key> <value>` / `careerweek <week> <key> <value>` | day and week buckets, only non-zero |
| `careerweekset <week> <set> <v,v,...>` | `windays`, `beaten`, `owndecks` (`|`-separated), `accs` |
| `careerlast <character id> <W/L/D>` | your last counted result against each opponent |

These replace `CAREER-SPEC` 5.4's draft shapes (nothing of them is built).

## 7. Stage 2: challenges on the Scorebook

### 7.1 The 15 entries (`campaign/accomplishments.txt`, appended by B2)

| Id | Scope | Name | `days:` | `need:` | `tag:` | `pays:` |
|---|---|---|---|---|---|---|
| `opening-bell` | day | Opening Bell | mon | `won day.duels==1` | | dp:100 |
| `trap-day` | day | Trap Day | tue | `day.traps>=4` | | dp:100 |
| `fresh-pick` | day | Fresh Pick | wed | `won own newdeck` | | dp:100 |
| `extra-shift` | day | Extra Shift | thu | `day.extra>=5` | | dp:100 |
| `friday-lights` | day | Friday Lights | fri | `day.wins>=3` | yes | dp:200 |
| `weekend-table` | day | Weekend Table | sat | `won mode:locals,alley,bracket,ladder` | | dp:100 |
| `old-score` | day | Old Score | sun | `won revenge` | | dp:100 |
| `heavy-day` | day | Heavy Day | any | `day.dealt>=20000` | | dp:100 |
| `quiet-day` | day | Quiet Day | any | `won taken==0` | | dp:100 |
| `effect-day` | day | Busy Board | any | `day.effectmon>=10` | | dp:100 |
| `five-days` | week | Five Good Days | | `week.windays>=5` | yes | dp:300 |
| `round-robin` | week | Round Robin | | `week.beaten>=7` | yes | dp:300 |
| `three-decks` | week | Three Decks Deep | | `week.owndecks>=3` | | dp:300 |
| `variety` | week | Variety Show | | `week.accs>=5` | | dp:300 |
| `big-week` | week | Big Week | | `won bigevent` | | dp:600 |

Trap Day at 4 traps (decision 11). `text:` lines are B2's.

### 7.2 Grammar and stats added to the Scorebook

- `mode:a,b,...` matches any listed mode. New per-duel key `extra` = `fusion + synchro + xyz + link`.
- **Buckets:** after a counted duel, every per-duel key of `DuelStats.Keys` (one-on-one only) adds to `careerday`; `duels`
  and `wins` add in every counted duel, tag included; week buckets keep `duels` and `wins`.
- **Week sets:** a counted win adds the weekday to `windays` and the opponents to `beaten`; an own-deck win adds the deck
  to `owndecks`; each in-duel accomplishment met adds its id to `accs`.
- **Flags:** `newdeck` (an own deck not yet in this week's `owndecks`, read before this duel adds it); `revenge`
  (`careerlast` for this opponent was `L`); `bigevent` (`DuelContext.BigEvent`, set by the caller for a Locals title, a
  Library cup cleared by this win, or a Ladder rung first climbed).
- Only counted duels touch buckets, sets and `careerlast`.

### 7.3 The guard: minimums in counted duels, and the week cap

The minimums stay **in counted duels, not time** (decision 15): they measure play, and events make one unit of time hold
several duels.

```
DailyMin = 2 counted duels today; WeeklyMin = 20 counted duels this week; WeekCap = 1,500 DP (decided)
WeekliesOpen = StartWeekday == 0 || Week >= 1
After each counted duel's Scorebook pass (time already spent for it):
    the offered daily is checked; met: accday <Day> 0 <id>;  each weekly when WeekliesOpen; met: accweek <Week> 0 <id>
    Settle(): DuelsToday >= DailyMin  -> pay held dailies;  DuelsWeek >= WeeklyMin -> pay held weeklies
              pay = min(prize, WeekCap - paidWeek); Earn(AccomplishDay / AccomplishWeek, pay); mark paid
On DayStarted: held dailies forfeited, careerday dropped; on a new week: held weeklies forfeited, calendarpaid and the
    week's buckets and sets dropped; the new daily chosen and saved
```

**The bound:** weeklies need 20 counted duels and a week pays at most 1,500: at most 75 calendar DP a counted duel. A week
without weeklies pays at most 6 x 100 + 200 over at least 15 duels: 53 a duel. Events only add duels to a day, so they
can only lower DP a duel.

**Who gets paid (a week's 28 time):**

| Player | Counted duels a week | Calendar DP (all met) | A counted duel |
|---|---|---|---|
| Full days of single duels | 28 | 1,500 | 54 |
| Full days, an event a day (a Tag Cup or Locals plus 2 singles: about 6 duels a day) | about 42 | 1,500 | 36 |
| Full days of Road and Every Era runs | about 50 | 1,500 | 30 |
| 3 single duels a day, then Close up | 21 | 1,500 | 71 |
| 2 single duels a day, then Close up | 14 | 600 (dailies only; no Friday Lights) | 43 |
| 1 duel a day, then Close up (or a whole-day event abandoned after 1 duel) | 7 | 0 | 0 |

### 7.4 The daily offer

```
Offerable = day entries whose days: include Weekday or "any", whose mode: flags name a mode open in this save
            (circuit always; locals, alley, bracket, ladder once each opens), sorted by id
Daily     = Offerable[Seed(DailySalt) % count] -> calendardaily <Day> <id>; "-" when empty
```

Fixed at the day's start; a mode opening mid-day changes nothing until tomorrow. Old saves are paid nothing back; New
Game+ resets nothing. Close up's prompt names what it forfeits: "Trap Day is met but needs one more duel today to pay."

## 8. The economy

### 8.1 Why nothing is DP-positive

- **Stage 1 adds no source.** Time, events, Close up and the turn pay nothing. The Pick is a discount on spending; the
  Tournament Pack is a sink.
- **The Pick with no DP ceiling (decision 5).** Any copy sells for at most `Paid / 2`; a pack's shares sum to the price
  used; 4th-copy refunds are capped at half that price. So a pack returns at most half of what was paid, whatever the
  discount or the set:
  - correct build, Pick at 0.85 P: at most 0.425 P back, **net at least -0.425 P a pack**: a 2,100 rarity Pick nets at
    least -892 a pack, -8,925 over the day's 10, for a 3,150 saving on what the player chose to spend;
  - a build that forgot the price paid (shares from full P): at most 0.5 P back on 0.85 P, 58.8%, net -0.35 P (-735 a
    2,100 pack);
  - break-even needs 50% off; the parser refuses `pick-off` above 30.
  The saving is not a source: it lowers the cost of buying a set the player wanted anyway. Waiting for a set's Pick day
  by closing up costs a played duel a day and saves at most 15% of 10 packs.
- **Tournament Pack:** at most half back; about 60-65% of a same-year booster's raw value a DP (economy 2.3, simulated).
- **No price reads the weekday or the time.**
- **Stage 2** adds only sources, at most 1,500 a week and 75 a counted duel, read from nothing a purchase or sale changes.
- **Plainly (check N1):** fewer duels a day still pays a little more a duel (54 at full days, 71 at three a day); the 75
  bound caps the gap. Inside the owner's taste; not closed.

### 8.2 `--arbitrage` loops (`Arbitrage.Calendar.cs`, also `--only Calendar`)

| # | Stage | Loop | Expected |
|---|---|---|---|
| Q1 | 1 | Every set that can be a Pick (real sets on sale, house packs, every band's shop year): 10 packs at the quote, refunds, sell all; then 300 packs of the best set | at most 50% of DP paid back; every copy's `Paid` shares sum to the price paid; refund cap = price paid / 2 |
| Q2 | 1 | 12 single packs of a 600, a 2,100 and a 1,250 house Pick; a box of each | 600: 10 at 510 under `packs.pick`, 2 at 600; 2,100: 10 at 1,785 (saved 3,150), then 2,100; 1,250: 10 at 1,065; boxes at `ShopPrices.Box`; no `PackSet.Price` changed |
| Q3 | 1 | Every kept tournament set: 5 packs, open, sell; then 300 packs | at most 50% back; price by 5.2 |
| Q4 | 1 | Saturday: buy 5, a 6th; reload; buy again; every other weekday | the 6th refused, also after reload; none on other days |
| Q5 | 1 | 70 days of one counted single win then Close up; 70 days of concessions only; 70 days of settled quits only; 70 days of one whole-day event abandoned after its first counted duel | 70, 0, 0 and 70 days pass; no Pick twice in a week; DP a duel equals a twin run without the calendar |
| Q6t | 1 | Time: a day of 4 singles; 2 singles and a Tag Cup cleared in 5 duels; 3 singles and a Library cup (overflow); a Road run losing the same stop 9 times | turns after 4 duels; after the cup's 5th; after the cup is cleared (Spent 6, nothing carried); after the 8th Road duel the next spends 1 and the day turns |
| Q7 | 1 | The same day reloaded 50 times; a day turned by a result, then reloaded | the same Pick, Tournament set, `Spent` and events |
| Q8 | 1 | Sell copies on each weekday; buy at the van and used market on each | the same DP every day |
| Q9 | 1 | A Friday with Tag Night under way; New Game+ that day | `Day` unchanged; the cup stops holding (not in progress in the new lap); the day turns if the time is spent |
| Q10 | 1 | Static data | `day-time 4`, `event-duels 8`, `pick-off` at most 30, the product's limit 5 with its `only:`, no weekday gate on required content, every cost 1-4 or `day` |
| Q5b | 2 | Q5's first loop with full stats | calendar DP 0; DP a duel equals the twin's |
| Q6 | 2 | One week each at 28, 21, 14 and 7 counted single duels; one at about 42 with an event a day; full stats | 1,500 / 1,500 / 600 / 0 / 1,500; never above 75 a counted duel; held challenges forfeited at the day and week change |
| Q7b | 2 | A daily met, reloaded, met again; one day reloaded 50 times | the same daily; paid once |
| Q9b | 2 | Challenges paid; New Game+ the same day; play on | nothing pays twice for one day or week id |
| Q11 | 2 | Loss padding: 7 rematch wins and 13 natural losses a week, 10 weeks | prints DP a counted duel and a week; fails only above the cap |

### 8.3 DP per hour, before and after

Today = this tree with JAK-56. 6 counted duels an hour for normal play, 12 for farms (estimates). Week cap 1,500.

| Loop | Today | + Scorebook | + Stage 1 | + Stage 2 | vs champion lap (2,620) |
|---|---|---|---|---|---|
| Normal play, first lap | about 8,600 | about 9,100 | 9,100 | about 9,370 | n/a |
| Champion lap | about 2,000 | about 2,300 | 2,300 | about 2,620 | 1.0x |
| Rematch farm, full days of single rematches | 1,800 | 2,700 | 2,700 | about 3,350 (225 + 54 a duel) | 1.28x |
| Rematch farm, Close up after 3 | 1,800 | 2,700 | 2,700 | about 3,550 (+71) | 1.36x |
| New Game+ early farm, level 40, full days | 3,220 | 4,120 | 4,120 | about 4,760 | 1.82x |
| Event-heavy post-game week (Locals, cups, Road; about 42-50 duels a week) | as today | as Scorebook | same | +30 to +36 a duel (about +200 an hour) | n/a |
| One win, Close up, repeat | 1,800 | 2,700 | 2,700 | 2,700 (closed by the 2-duel minimum) | 1.03x |
| Loss padding (any played duel counts, decision 4) | n/a | n/a | n/a | about 3,700 | 1.4x |
| Pick cycling (Close up for a wanted Pick) | | | a saving, at most 15% of 10 packs a day (3,150 on the dearest set) | same | n/a |
| Tournament Pack bought and sold | | | negative | negative | n/a |

Stage 1 moves no DP-an-hour figure. Events lower Stage 2's DP a duel (more duels a week). The biggest farm stays the New
Game+ early farm, about 1.8x a champion lap (the Scorebook alone: 1.77x, accepted).

**Week length and Friday:** a week is 28 time. In duels: 28 at full days of singles, about 42-50 with an event a day, 7
at the shortest (Close up after one duel). Friday comes every 28 time: about 4.7 hours of singles without Close up,
somewhat longer in real time with events (an event's duels are cheaper in time, so a day holds more play); at most 6
duels away when closing up after one duel a day (about an hour).

## 9. Parts

Engine code in namespace `Ygo.Engine.Campaign`, `src/Ygo.Engine/Campaign/`, C# 9, netstandard2.1. Each new `.cs` under
`src/Ygo.Engine/` or `unity/` needs a two-line `.cs.meta` with a new 32-hex guid. Parts may add members; changing a listed
one must be said in the report.

### 9.0 Order (decided)

The Scorebook, then Stage 1, then Stage 2. Within a stage: A, B and C start together (C builds against the signatures
below and retries until A compiles); D and E start when `--calendar-test` steps 1-11 pass; E creates
`DuelController.PickCheck.cs` with an empty `PickCheck(string folder)` coroutine in its first hour so D's registration
compiles. One Unity at a time (`mkdir build/.unity-lock`, retry every 30 s, `rmdir` right after). Then review (Code
Reviewer, Opus), one fix round, evidence (Evidence Collector, Opus), docs (Technical Writer, Sonnet).

### 9.1 Stage 1 parts and owned files

| Part | Agent (model) | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose (Opus) | new `CalendarSchedule.cs`, `CalendarEvents.cs`, `GusPick.cs`, `TournamentShelf.cs` (+ `.meta`); edits in `GameCalendar.cs` (add `CalendarState`, `CalendarEventDay`, `CalendarBought`, `GameCalendar`; keep `IGameCalendar` and `NullCalendar` as the Scorebook built them), `Profile.cs` (two `Ledger` sinks; `Profile.Calendar`; Save/Load; `New`; the `OpenPack` overload), `Shelves.cs` (`ShelfSection.Today`, `ShopShelves.Today`, `LiftToday`), `ShopVoice.cs` (`day:` gate, `dayturn` hook), `Guests.cs` (the `cup:` rule, decision 8), `Story.cs` (trigger doc: `calendar`) |
| **B** data and lines | general-purpose (Sonnet) | new `campaign/calendar.txt`; `campaign/story.txt` (the `calendar` scene and header line); `campaign/shop.txt` (header lines, appended pools) |
| **C** harness | general-purpose (Opus) | new `src/Ygo.Harness/CalendarTest.cs`, `Arbitrage.Calendar.cs`; edits in `Program.cs` (`--calendar-test`, `--weekday`, `--tournament`), `Arbitrage.cs` (register, `--only Calendar`), `LedgerCheck.cs` (two sinks, the mix), `CampaignTest.cs` (`TriggerOk` accepts `calendar`; `CalendarTest` as a section) |
| **D** Unity: clock, campaign screen, events | Unity Architect (Opus) | new `CampaignState.Calendar.cs`, `CalendarChip.cs`, `DuelController.CalendarCheck.cs` (+ `.meta`); edits in `CampaignState.cs` (load, `Start`, `NewGamePlus`, `AfterDuel`'s spend and turn, its `dayEvent` parameter), `CampaignState.Career.cs` (`CountCareer`'s), `DuelController.cs` (tag, cup and round branches pass their event; the gate and cost note at versus screens; the results' turn line; `-weekday`; check registration; the `-campaigncheck` override), `DuelController.Brackets.cs` and `DuelController.Road.cs` (pass their event; the entry dialogs' cost line), `DuelController.ChampionsCheck.cs` (override), `CampaignScreen.cs` (chip, Close up, the turn's presentation and note, cost lines on event rows, greyed Tag Night row, old-save note) |
| **E** Unity: the shop | Unity Architect (Opus) | edits in `ShopScreen.cs` (`TODAY AT GUS'S`, quotes on every buy path, the Tournament Pack row, the header's weekday, the teaser); new `DuelController.PickCheck.cs` (+ `.meta`) |

### 9.2 Stage 1 shared interface (exact signatures)

```csharp
// ---------------- GameCalendar.cs (IGameCalendar and NullCalendar as CAREER-SPEC 8.1 built them, unchanged) ----------------
public sealed class CalendarEventDay { public int Day, Duels; }
public sealed class CalendarBought { public int Day, Count; }

public sealed class CalendarState                       // Profile.Calendar; saved (6.1)
{
    public const string Prefix = "calendar";
    public const int NewSaveWeekday = 2, OldSaveWeekday = 4;      // Wednesday, Friday
    public bool Started;
    public int Day, StartWeekday, Spent, DuelsToday, DuelsWeek, SeenDay = -1;
    public bool FirstDay;
    public Dictionary<string, CalendarEventDay> Events = new Dictionary<string, CalendarEventDay>();  // event id -> today
    public SortedDictionary<int, string> Picks = new SortedDictionary<int, string>();                // day -> code or "-"
    public Dictionary<string, CalendarBought> Bought = new Dictionary<string, CalendarBought>();      // thing -> today
    public static CalendarState NewSave();
    public static CalendarState OldSave();               // SeenDay = -1, so the note shows
    public bool IsDefault { get; }
    public void Write(StringBuilder sb);
    public bool ReadLine(string key, string[] parts, string rest);
}

public sealed class GameCalendar : IGameCalendar
{
    public const uint PickSalt = 0x5049434Bu, DailySalt = 0x4441494Cu;
    /// <param name="inProgress">CalendarEvents.InProgress bound to this campaign (the app: profile, circuits, library).</param>
    public GameCalendar(CalendarSchedule schedule, Profile profile, Func<bool> firstDayDone, Func<string, bool> inProgress);
    public CalendarSchedule Schedule { get; }
    public CalendarState State { get; }
    public bool Running { get; }                         // true
    public int Day { get; }  public int Week { get; }    // (Day + StartWeekday) / 7
    public int Weekday { get; }                          // WeekdayOverride ?? (Day + StartWeekday) % 7; 0 Monday
    public int? WeekdayOverride { get; set; }            // never saved
    public event Action<int, int>? DayStarted;           // raised inside Turn, before the caller saves
    public CalendarDay Today { get; }
    public int DayTime { get; }  public int Spent { get; }  public int TimeLeft { get; }   // max(0, DayTime - Spent)
    public int DuelsToday { get; }  public int DuelsThisWeek { get; }
    public bool FirstDay { get; }
    public static bool Counts(DuelEnd end);              // Natural, TurnCap, YataLock
    /// <summary>3.2: spends 1, or the event's cost at its first counted duel today; false when the end doesn't count.</summary>
    public bool Count(DuelEnd end, string? eventId);
    public bool Holding { get; }                         // some event of today holds the day (3.3)
    public string? HoldingName { get; }                  // its display name ("Card Shop Tag Night")
    public bool TurnIfDue();
    public string? CloseUpBlocked();
    public bool CloseUp();
    public uint Seed(uint featureSalt);                  // Hash.Mix(profile.Collection.Salt, featureSalt, (uint)Day)
    public string? StartBlocked(string eventId);         // null, or "Fridays · in 2 days" / "Fridays · tomorrow"
    public string CostText(string? eventId);             // 3.6's table; a single duel: "Takes 1 of the 3 left today"
    public void MarkSeen();                              // SeenDay = Day
    public int DaysSinceSeen { get; }                    // Day - SeenDay (0: nothing to show)
    public void AfterNewGamePlus();                      // TurnIfDue()
    public static string DayName(int weekday);  public static string ShortName(int weekday);
    public static int ParseWeekday(string text);         // "mon".."sun" or full names; -1
}

// ---------------- CalendarEvents.cs ----------------
public sealed class CalendarEvent { public string Id = "", Target = "", Name = ""; public int Cost; public bool WholeDay; public IReadOnlyList<int> Days = Array.Empty<int>(); }
public static class CalendarEvents
{
    public static string TagCup(TagCup cup);              // "tagcup:" + cup.Name
    public static string LibraryCup(Circuit cup);         // "library:" + cup.Name
    public const string EveryEra = "everyera", Locals = "locals", Road = "road";
    public static string Bracket(string kind);            // "bracket:" + kind
    /// <summary>3.3's InProgress for a target; false for an unknown target.</summary>
    public static bool InProgress(Profile profile, Circuits circuits, Library? library, string target);
    /// <summary>The event id a tag result belongs to: TagCup(cup) when wasUnwon, else null (a single duel).</summary>
    public static string? ForTag(Circuits circuits, int cup, bool wasUnwon);
    public static string? ForCup(Library library, int cup, bool wasUnwon);
    public static string? ForRound(bool wasUnwon);
    public static string ForBracket(Bracket b);            // Locals or Bracket(b.Kind)
}

// ---------------- CalendarSchedule.cs ----------------
public sealed class CalendarDay { public int Weekday; public string Name = "", Line = "", PickRule = "any", PickReason = ""; }
public sealed class CalendarProduct { public string Id = "", Kind = "", Name = ""; public int Limit; }
public sealed class CalendarSchedule
{
    public const string FileName = "calendar.txt";
    public static readonly CalendarSchedule Empty;
    public bool IsEmpty { get; }
    public int DayTime { get; }  public int CloseUpAfter { get; }  public int EventDuels { get; }
    public string FirstDayUntil { get; }
    public int PickOff { get; }  public int PickPacks { get; }  public int TournamentPrice { get; }
    public int DailyMin { get; }  public int WeeklyMin { get; }  public int WeekCap { get; }   // Stage 2; 0 until set
    public IReadOnlyList<CalendarDay> Days { get; }        // 7, Monday first
    public IReadOnlyList<CalendarEvent> Events { get; }
    public IReadOnlyList<CalendarProduct> Products { get; }
    public IReadOnlyList<string> Problems { get; }
    public static CalendarSchedule Parse(string text);
    public static CalendarSchedule Load(string campaignDir);
    public IReadOnlyList<string> Check(Circuits circuits, Library? library);
    /// <summary>The event for an id passed by a result ("tagcup:Card Shop Tag Night"): the named line, else the
    /// kind's "*" line, else null (a single duel).</summary>
    public CalendarEvent? EventFor(string? eventId);
    public CalendarProduct? ProductToday(int weekday);
}

// ---------------- GusPick.cs ----------------
public static class GusPick
{
    public const string Thing = "pick";
    public static string Choose(GameCalendar calendar, ShopShelves shelves);           // writes calendarpick
    public static bool EnsureToday(GameCalendar calendar, Func<ShopShelves?> shelves);
    public static PackSet? Today(GameCalendar? calendar, ShopShelves shelves);
    public static IReadOnlyList<int> Quote(GameCalendar? calendar, PackSet set, PackSet? pick, int n);
    public static bool Buy(Profile profile, GameCalendar? calendar, PackSet set, PackSet? pick, IReadOnlyList<int> prices);
    public static string Reason(CalendarDay day, PackSet set, string circuit);
}

// ---------------- TournamentShelf.cs ----------------
public sealed class TournamentShelf
{
    public TournamentShelf(PrintingIndex printings, ICardDataProvider cards);
    public IReadOnlyList<PackSet> Sets { get; }
    public PackSet? For(int shopYear);
    public static int Price(PackSet set, int percent);
    public int Left(GameCalendar? calendar, CalendarProduct product);
    public bool Buy(Profile profile, GameCalendar calendar, CalendarProduct product, PackSet set);
}

// ---------------- Profile.cs ----------------
public static class Ledger { public const string PickPacks = "packs.pick", TournamentPacks = "packs.tournament"; }
public sealed class Profile
{
    public CalendarState Calendar = new CalendarState();
    public List<(Pull pull, bool isNew, Added added)> OpenPack(PackSet set, Random rng, int price, out int refund);
    // New: Calendar = CalendarState.NewSave(). Save: Calendar.Write(sb) after Career.Write(sb).
}

// ---------------- Shelves.cs ----------------
public enum ShelfSection { Featured, NewArrivals, House, Imports, BackCatalog, Today }
public sealed class ShopShelves
{
    public const string TodayHeader = "TODAY AT GUS'S";
    public List<ShelfRow> Today = new List<ShelfRow>();
    public void LiftToday(PackSet? pick, string pickReason, PackSet? product, string productNote);   // OnSale unchanged
}

// ---------------- ShopVoice.cs ----------------
// Pool gate "day: <weekday>[,...]"; hook "dayturn". public Func<int?>? Weekday { get; set; }

// ---------------- Guests.cs ----------------
// Meets("cup:<name>"): IsTagCupCleared(cup, profile) || profile.Unlocks.Contains(Circuits.TagPrizeKey(cup)) (any cycle).
```

**Unity side** (D's `CampaignState.Calendar.cs`, read by E):

```csharp
public GameCalendar? Calendar { get; }                 // null when the schedule is Empty or fails Check
public CalendarSchedule Schedule { get; }
public TournamentShelf? Tournament { get; }
public PackSet? TodayPick();
public (PackSet set, CalendarProduct product, int left)? TodayProduct();
public string? TurnLine { get; }                       // the results' line for the result that ended a day; null otherwise
public bool CloseUp();                                 // Calendar.CloseUp() then Save()
public string SinceLastNote();                         // 3.7's note text; "" when DaysSinceSeen == 0
```

**The order inside a result** (the Scorebook's `CampaignState.AfterDuel(reward, band, tally, loaner, tag, DuelContext?
career, DuelStats? stats)` gains `string? dayEvent = null`; `CountCareer(stats, context)` gains the same):

```
branch: wasUnwon read -> Record(...) -> EndLiveDuel()
        -> CampaignState.AfterDuel(..., career: context, stats, dayEvent: CalendarEvents.ForTag/ForCup/ForRound/ForBracket):
               if (career != null) Calendar?.Count(career.End, dayEvent)   // first: the Scorebook sees today's count
               Unlocks, stamps, Career.AfterDuel(...)
               TurnLine = Calendar?.TurnIfDue() == true ? "The sign turns: ..." : null   // last
        -> Save()
The Road: CountCareer(stats, context, CalendarEvents.Road) around its Career call, the same three steps.
```

### 9.3 Stage 1 notes

- **A:** `Load`: in `default:`, `key.StartsWith(CalendarState.Prefix)`. `TournamentShelf` copies `PackCatalog`'s pool rule
  and doesn't touch `PrizePacks`. `CalendarEvents.InProgress` reads only saved state.
- **B:** the `calendar` scene (`when: calendar`, the save's first day turn, `place: shop-floor`); `shop.txt` pools of 11.
  Lines at most 100 characters; LF; `--texts-check` clean.
- **D:** the calendar is rebuilt whenever `Profile` changes (`LoadSave`, `Start`; dropped at `StartOver`), `DayStarted`
  subscribed once per instance (`GusPick.Choose`, the `calendar` trigger at the first turn). Old saves: `OldSave()` before
  `EnsureToday`, then `Save()`. `NewGamePlus()` calls `Calendar.AfterNewGamePlus()` before its `Save()`. The campaign
  screen calls `MarkSeen()` and saves after the turn presentation starts. Event starts show `CostText` and refuse on
  `StartBlocked`.
- **E:** every `set.Price` read on a buy path goes through `GusPick.Quote`; the Tournament row buys through
  `TournamentShelf.Buy`.

### 9.4 Stage 1 tests (each fails without its part)

**`--calendar-test [--break <step>,...] [--weekday <d>] [--tournament]`** (also a section of `--campaign-test`); `--break`
feeds a step the broken rule's expectation and the run must fail on that line. Scratch saves in a temp folder.

| Step (`--break`) | Part | What it asserts |
|---|---|---|
| 1 `data` | B | the shipped file parses with 0 problems and `Check` gives 0; 7 days; rules at 4.2's values; 9 events with 4.3's costs; Tag Night gated to Friday; the product's 5 on Saturday |
| 2 `grammar` | A | fixtures each give one problem: unknown target kind; a missing Tag Cup or Library cup name; cost 0, 5, "half"; two events on one target; a weekday gate on `library:*`, on `everyera`, on a needed Tag Cup; a product without `only:`; `event-duels` 2; a named target wins over `*` |
| 3 `count` | A | `Counts` true for Natural, TurnCap, YataLock, false for Conceded and Left; `EndOf` maps 0xF0-0xF2 and 0x00/0x01 |
| 4 `budget` | A | 4 singles turn the day at the 4th; 3 do not; Close up refused at 0 spent and on the first day, allowed after 1; FirstDay holds until its predicate, then turns at once if spent; `DayStarted` once with (old, new); Week and Weekday for starts 2 and 4; `DuelsWeek` resets on Monday |
| 5 `events` | A | an event's first counted duel spends its cost and the next ones nothing; a second event spends its own; a concession inside it spends nothing and starts nothing; the cost spent again on a later day; `day` spends 4 (or the rest); the 9th duel of an event spends 1 |
| 6 `overflow` | A | a cost-3 event with 1 left starts; the day waits while it holds; it turns when the cup is cleared; the next day starts at 0 spent (nothing carried); `CostText` for each 3.6 case |
| 7 `hold` | A | Tag Night unwon on Friday holds past 4 time; clearing releases; 8 duels of it release; Close up ends it; New Game+ stops a cup holding; a bracket you're out of and a finished Road run don't hold |
| 8 `gate` | A | `StartBlocked("tagcup:Card Shop Tag Night")` null on Friday, "Fridays · in 2 days" on Wednesday, "tomorrow" on Thursday; won matches never gated (`ForTag` returns null for them); `--weekday fri` lifts it; ungated events never blocked |
| 9 `pick` | A | `Choose` the same on 50 reloads and after 10 shop visits; no set twice in a week over 8 weeks; each rule and fallback on a fixture shelf; never a locked row or an import; a won house-pack Pick hidden; hidden after New Game+ rewinds the year |
| 10 `quote` | A | 5.1's table for 1-12 packs; no ceiling (3,150 saved on a 2,100 Pick); mixed "Buy 5"; boxes at full; no `PackSet.Price` changed; counts survive a reload |
| 11 `open` | A | `OpenPack(set, rng, price)`: shares sum to `price`, refund at most `price / 2`; the old overload unchanged against a twin |
| 12 `tournament` | A | kept sets have 5+ Commons and aren't rarity sets; `For(year)` per band; prices; 5 a Saturday, 0 other days, after reload too; `--tournament` prints the list |
| 13 `save` | A | every 6.1 line round-trips; a default state writes nothing; old save -> Friday day 0, `SeenDay` -1; `Profile.New` -> Wednesday; only today's `calendarevent`/`calendarbought` and this week's `calendarpick` written |
| 14 `seen` | A | `DaysSinceSeen` after 3 turns with no `MarkSeen` is 3, survives a reload, 0 after `MarkSeen` |
| 15 `wiring` | C (source scan) | in `UI/DuelController*.cs` (not `*Check.cs`) the nine branches pass a context; tag, cup, round, bracket and Road pass a `dayEvent` from `CalendarEvents`; the watched-final, show-duel and settled-Road paths pass none; `Calendar?.Count(` only in `CampaignState.cs` and `CampaignState.Career.cs`; no `Weekday`/`Calendar` read in `GradeEconomy.cs`, `MothsVan.cs`, `SellPrice` or the used market; a probe file shows each form caught |
| 16 `guests` | A | a guest's tag duel gated on `cup:Card Shop Tag Night` opens after the cup was cleared in an earlier cycle |

**`--arbitrage --only Calendar`:** Q1-Q10. **`LedgerCheck`:** both sinks placed.

**`-calendarcheck <absolute folder>`** (D; scratch saves, empty absolute `-mods`, `-mute`, fast speed; rows fail when
broken):

1. New save: chip `WED · Trade Night`, the first day's tooltip, no Close up; clearing the Beginner Circuit through results
   with contexts turns the day: the results line, then on the campaign screen the flip, ring, `NEW DAY` tag, note and the
   `calendar` scene.
2. Four single results light down four pips and turn the day once; a conceded duel, a watched final, a free duel and a
   replay change nothing (the `calendar` line byte for byte).
3. Tag Night on Friday after 3 singles: its row reads "Takes 2: today has 1 left, so the day ends when it's over"; it
   starts; two losses and two wins: the day waits, then turns after the cup is cleared.
4. Wednesday: Tag Night greyed `Fridays · in 2 days`, its versus Start refused; a won match's rematch starts and spends 1.
5. A Road run start reads "Takes the whole day"; a Locals entry "Takes 2 of today's 4".
6. Close up: hidden at 0 spent, shown after 1, asks once; with Tag Night holding, the warning.
7. "Never missed": results, Rematch, Rematch, Rematch across two turns, the shop, then the campaign screen: the note says 2
   days went by; quit and relaunch before the campaign screen: the note still shows.
8. Quit and reload mid-day: same day, pips, events, Pick.
9. An old-save fixture copy: Friday day 0, the note; the original unchanged byte for byte.
10. Layout at 1280x720, 1600x900, 1920x1080, 2560x1440: chip, Close up, wallet (`DebugLongWallet`) and the note fit; no text
    below `UiTheme.Floor`; screenshots at each.

**`-pickcheck <absolute folder>`** (E): `TODAY AT GUS'S` first with the reason and "15% off · 10 left at Gus's price", the
set once; Buy 1, Buy 5 across the 10th, box and "Another" charge as 5.1; a 2,100 Pick discounts all 10; `-weekday sat` in
code: the Tournament row, "5 left today", a 6th refused; Sunday none; Friday the teaser; header `GUS'S CARDS · SATURDAY`;
Find Packs paths quote; overflow at the four sizes with screenshots.

Existing checks rerun: `-shopcheck`, `-campaigncheck` and `-championscheck` (Friday override), `-tagcheck`,
`-layoutcheck`, `-rewardscheck`, `-roadcheck`, `-alleycheck`, `-laddercheck`, `-finalcheck`, `-careercheck`,
`-scorebookcheck`.

### 9.5 Stage 2 parts

| Part | Agent (model) | Owns |
|---|---|---|
| **A2** engine | general-purpose (Opus) | `Accomplishments.cs` (`mode:` lists, `extra`, flags, buckets, sets, `Settle`, `OnDayStarted`, `Offerable`, `ChooseDaily`, `CareerResult.DayDp`/`WeekDp`), `CareerStats.cs` (6.2's lines), `GameCalendar.cs` (interface additions), `CalendarSchedule.cs` (three rules, the minimum check), `Profile.cs` (two sources) |
| **B2** data and lines | general-purpose (Sonnet) | `campaign/accomplishments.txt` (15 entries, header lines), `campaign/calendar.txt` (three rules) |
| **C2** harness | general-purpose (Opus) | `CalendarTest.cs` (steps 17-21), `Arbitrage.Calendar.cs` (Q5b, Q6, Q7b, Q9b, Q11), `LedgerCheck.cs`, `CareerTest.cs` (counts: 26 duel, 24 career, 10 day, 5 week) |
| **D2** Unity | Unity Architect (Opus) | `CampaignState.Calendar.cs` (`DayStarted` -> `Career.OnDayStarted`, `modeOpen`, `BigEvent`), `DuelController.Career.cs`, `CampaignScreen.cs` (tooltip, forfeit prompt), `ScorebookScreen.List.cs` (TODAY, THIS WEEK), `CampaignScenes.cs` (unlock card lines), `DuelController.CalendarCheck.cs` (rows 11-15), `DuelController.ScorebookCheck.cs` (one row) |

```csharp
// IGameCalendar additions (NullCalendar: 0, 0, null, false, 0, 0, 0)
int DuelsToday { get; }  int DuelsThisWeek { get; }  string? DailyOffer { get; }  bool WeekliesOpen { get; }
int DailyMin { get; }    int WeeklyMin { get; }      int WeekCap { get; }
// Accomplishments
public IReadOnlyList<AccDef> Offerable(IGameCalendar calendar, Func<string, bool> modeOpen);
public string? ChooseDaily(Profile profile, GameCalendar calendar, Func<string, bool> modeOpen);
public void OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Func<string, bool> modeOpen);
// DuelContext: public bool BigEvent;   CareerResult: public int DayDp, WeekDp;  Dp includes both
public static class Ledger { public const string AccomplishDay = "accomplish.day", AccomplishWeek = "accomplish.week"; }
```

Stage 2 test steps: 17 `daily` (saved at the day's start, the same on 50 reloads, a mode opening mid-day changes nothing
until tomorrow); 18 `minimums` (a daily met in duel 1 pays at duel 2 even with a reload between; forfeited at Close up
after 1 duel; weeklies at the 20th counted duel, an event's free duels included; none in a partial first week); 19 `cap`
(Q6's numbers); 20 `buckets` (each key and set over a scripted week; tag duels add only `duels`, `wins`, `windays`,
`beaten`); 21 `results` (`CareerResult.Dp` includes `DayDp`/`WeekDp`). `-calendarcheck` rows 11-15: the tooltip's daily
and state; the forfeit prompt; "Accomplishments +100" from a daily; the Scorebook groups ("14 of 20 duels"); a reload
between a daily's meet and its pay pays once.

## 10. Screens

Reference pixels on the 1920x1080 canvas, scaled (1280x720 and larger). `UiTheme` roles; nothing below `UiTheme.Floor`
(14). Fixed boxes shrink to fit (minimum `Small`, or `Floor` where said) or cut with "…"; nothing wraps in a row.

- **The day chip** (campaign bar, y 22, 46 high, 260 wide, packed first after the wallet by the routine that packs Guests,
  Lessons and Bounties): `FRI` (Label, bold, `T.Gold`, 52 wide), the day's name (Small, cut at 136), four 10 px pips
  right-aligned: lit (`T.Gold`) = time left, hollow (`T.TextFaint`) = spent. When an event holds the day with the time
  spent, the pips show hollow and a small `ON` mark (Caption, `T.Good`). Tooltip: the day's line; "2 of 4 time left
  today"; holding: "Card Shop Tag Night is on: the day waits until it's done"; first day: "The first day runs through
  the Beginner Circuit". Hidden while the calendar is off.
- **Close up** (120x46, right of the chip, Label): shown only when `CloseUpBlocked()` is null.
- **The turn:** 3.7 (results line; flip 0.4 s and pips 0.4 s; ring 2 s; `NEW DAY` tag until the first action; the note
  until dismissed or the next action; skip by any input except the note).
- **Cost lines:** under each event's row or button, Small, `T.TextMuted`, right-aligned in 320: Tag Cup rows
  (`CampaignScreen.cs` Tag Cups list), Library cup rows, the Every Era row, Locals and Baz's entry dialogs (above Enter),
  the Road's start dialog, and every versus screen's note line for event duels ("Takes 2 of today's 4"); single duels'
  versus note: "Takes 1 of the 3 left today". When the cost is more than what's left, the text is `T.Warn`.
- **Off-day rows:** Card Shop Tag Night's row dims (`T.TextDim`); its button is replaced by `Fridays · in 2 days` (Small,
  right, 220); hover adds "Close up after a duel to move the day on." A won match's Rematch stays live.
- **The shop:** header `GUS'S CARDS · FRIDAY`; `TODAY AT GUS'S` first. The Pick's row: a `15% OFF` chip (54x22, `T.Good`),
  "130 DP" with "150" struck in `T.TextDim`, the reason (Small, dim, cut at 560). Buttons "Buy a pack · 130 DP", "Buy 5
  packs · 650 DP" or "Buy 5 packs · 690 DP (3 at Gus's price)" (shrinking to `Small`); under them "Gus's price on 7 more
  packs today" / "Gus's price is done for today". The Tournament row: "Tournament Pack · <set name>" (cut at 600), "900
  DP", "5 left today"; no box button. Friday's teaser row: Small, dim.
- **Stage 2:** the tooltip adds "Today: Trap Day · play 4 Trap Cards · met, pays after one more duel"; the Scorebook list
  gains "TODAY · <weekday>" and "THIS WEEK · 14 of 20 duels · 600 of 1,500 DP" above IN A DUEL; before the first Monday
  "Weekly challenges start Monday".

## 11. Lines

Original, all-ages, in the cast's voices; part B drafts, the owner reviews. At most 100 characters. No franchise
characters or quotes, no real places or people.

| What | How many | Who | When |
|---|---|---|---|
| Scene `calendar` | 5-6 | Old Gus (one Kit line allowed) | the save's first turn |
| `pool: dayturn` with `day:` | 3 a weekday, 21 | Old Gus; Hollis Monday, Kit Friday (`after: tag-night`), Mika Saturday (`after:` their first scenes) | each turn shown |
| `pool: footer` with `day:` | 2 a weekday, 14 | Old Gus, Kit | the shop footer |
| Chip, Close up, cost lines, turn line, note templates, off-day, shop rows | about 30 | none | 3.5-3.7, 10 |
| Stage 2: `text:` lines; tooltip, prompt, group, unlock-card strings | 15 + about 12 | none | 7, 10 |

**Samples (voice only):**
- Old Gus (`calendar`): "See the sign on the door? It's had a CLOSED side all along. I've started using it."
- Old Gus (`dayturn`, Tuesday): "Tuesday. Slow day. Good day to dig through the back shelves with me."
- Kit (`dayturn`, Friday): "It's Friday! Grab a partner before the good ones go. I'm one of the good ones."
- Old Gus (footer, Saturday): "Tournament packs at the counter. Five a customer, and yes, I'm counting."

## 12. What existing players lose or see change

| Today | After | Mitigation |
|---|---|---|
| Card Shop Tag Night's first clears any day | its unwon matches on Fridays | old saves start on a Friday; at most 6 duels to Friday closing up after one; the countdown row; a started Tag Night is never cut off |
| Tag Night rematches | single duels, any day | none needed |
| Guest tag duels before the first Tag Night clear | wait for a Friday | the Novice and later Tag Cups and one-on-one guests stay any day |
| Guest tag duels relocked each champion lap | open once cleared in any cycle | decided (8) |
| A Friday of 4 single duels before Tag Night | that Friday is spent | tooltip on a Friday with Tag Night unstarted: "Tag Night is tonight: start it before your time runs out" (decided, 7); with 1 left Tag Night still starts |
| Events had no time | a Library cup, a bracket or a Road run takes 2, 3 or the whole day | nothing is refused: any event starts with any time left; Close up and the cost line make the cost visible |
| Scenes `tag-night-clear`, `partner-kit` | later by up to a week | delay only |
| Shop | the Pick discounts a set already on sale; the Tournament Pack is new | none needed |
| Baz's brackets, Locals, the alley, the Road, the Ladder | any day as today (they now cost time) | decided (9) |

## 13. Traps

1. **`DuelReward.Conceded` is not the end reason.** Take `End` from the runner; `Left` only from the settle paths.
2. **Checks win by CPU concession:** those duels spend nothing. `-calendarcheck` drives results with contexts.
3. **The watched final, the settled Road duel and the "not yours" ladder seat** pass no context and spend nothing.
4. **Read `wasUnwon` before the record.** After `RecordTag`/`Library.Record`/`RecordFinal` the match is won, and the
   duel would look like a rematch (cost 1, no event).
5. **Spend first, turn last, save after.** The Scorebook's pass must see today's count, and `DayStarted` must run before
   the branch's `Save()`.
6. **An event spends once a day, not once a run.** Keyed by event id per day (`calendarevent`); the bracket or Road run
   left open is charged again on its next day.
7. **`InProgress` from saved state only.** A Tag Cup cleared, a bracket you were knocked out of (`YourMatch() < 0`), a
   Road run ended: no hold. Getting one wrong freezes a day until 8 duels.
8. **Never write `PackSet.Price`;** every buy path quotes; boxes read `set.Price` on purpose.
9. **Sort Pick candidates by code;** `OnSale`'s order moves with shop visits. **The Pick's set appears once.**
10. **`LedgerCheck` reflects every `Ledger` constant:** add constants and their mix entries the same day.
11. **Tournament sets are not in the catalog;** never add them to `PackCatalog.Sets`. Check a tournament pull shows in the
    Album without a crash.
12. **`-weekday` is never saved;** saves written under it are scratch saves.
13. **The gate lives in the UI and `CampaignState`,** never in `RecordTag`, `Library.Record` or `Brackets.Enter*`.
14. **An older build drops the calendar lines on save.** Back on a new build the calendar restarts at day 0; in Stage 2
    restarted day and week ids could pay again. Accepted (it needs an older build installed).
15. **`calendarseen` must be written by the campaign screen,** not by the turn, or the note never shows after
    results-Rematch chains.
16. **The Road's source guard** forbids `AfterDuel(` in `Road*.cs`: its spend is in `CountCareer`.
17. One Unity at a time; app checks muted, fast, one at a time, fresh absolute `-mods`; never write under the game's own
    save folders; the owner's save read or copied only. LF only; no `bin/`/`obj/` under `src/`; harness builds in
    `build/bin/<name>`; no card pictures (tests make flat-colour files).

## 14. How to verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/calendar
dotnet build/bin/calendar/Ygo.Harness.dll --calendar-test --tournament      # first: tournament sets in the loaded data
dotnet build/bin/calendar/Ygo.Harness.dll --calendar-test
dotnet build/bin/calendar/Ygo.Harness.dll --calendar-test --break overflow  # must FAIL on step 6's line (each name in turn)
dotnet build/bin/calendar/Ygo.Harness.dll --calendar-test --weekday fri
dotnet build/bin/calendar/Ygo.Harness.dll --arbitrage --only Calendar
dotnet build/bin/calendar/Ygo.Harness.dll --arbitrage --only Career
dotnet build/bin/calendar/Ygo.Harness.dll --arbitrage --only Concede
dotnet build/bin/calendar/Ygo.Harness.dll --arbitrage --only Champions
dotnet build/bin/calendar/Ygo.Harness.dll --arbitrage
dotnet build/bin/calendar/Ygo.Harness.dll --campaign-test
dotnet build/bin/calendar/Ygo.Harness.dll --career-test
dotnet build/bin/calendar/Ygo.Harness.dll --champions-test
dotnet build/bin/calendar/Ygo.Harness.dll --road-test
dotnet build/bin/calendar/Ygo.Harness.dll --deckbuilding-test
dotnet build/bin/calendar/Ygo.Harness.dll --texts-check
```

App: a fresh build into `build/qa-calendar`; `-calendarcheck` and `-pickcheck` (absolute scratch folders, `-mute`, fast);
the existing checks of 9.4; a load of a copy of the owner's save (expected: Friday, day 0, the note, no DP change; the
original compared byte for byte).

## 15. Estimate

| Stage 1 part | Model | Agent-hours |
|---|---|---|
| A engine (time, events, schedule and checker, Pick, Tournament shelf, save, gate) | Opus | 10-12 |
| B data and lines | Sonnet | 2-3 (+ the owner's read of about 70 strings) |
| C harness (16 steps, loops, ledger, source scan) | Opus | 8-10 |
| D Unity (spend wiring with events, chip, Close up, turn presentation and note, cost lines, Tag Night, `-calendarcheck`) | Opus | 10-12 |
| E Unity shop, `-pickcheck` | Opus | 5-6 |
| Review / one fix round / evidence | Opus | 3 / 3 / 3-4 |
| Docs (`docs/CAMPAIGN.md`, `docs/PLAYING.md`, `docs/MODDING.md` with the add-an-event recipe) | Sonnet | 1-2 |
| **Stage 1 total** | | **about 45-55** (was 37-50) |

| Stage 2 part | Model | Agent-hours |
|---|---|---|
| A2 engine | Opus | 6-8 |
| B2 data and lines | Sonnet | 1-2 |
| C2 harness | Opus | 5-6 |
| D2 Unity | Opus | 4-6 |
| Review / fix / evidence | Opus | 2 / 2 / 2-3 |
| Docs | Sonnet | 1 |
| **Stage 2 total** | | **about 23-30** (unchanged) |

## 16. Owner decisions

**Decided (owner, 2026-12-01):**

1. **Order:** the Scorebook, then Stage 1, then Stage 2.
2. **The clock: events cost time.** A day has 4 time; a single counted duel costs 1; Tag Cups, Locals and the Back Alley
   brackets, Library cups and an Every Era run, and a Borrowed Road run are events with a cost in `calendar.txt` (a
   number or the whole day); a circuit's matches stay single duels; the day ends when its time is spent; more events can
   be added later as data. The day may turn at the result; it must be plainly visible on the main campaign screen. Close
   up ends the day early after at least 1 time spent.
3. **Week cap:** 1,500 DP.
4. **Minimums:** any played (counted) duel counts toward them, losses included.
5. **Gus's Pick:** 15% off the first 10 single packs a day, **no DP ceiling** (up to about 3,150 saved a day).
6. **The hold** (its intent): a Tag Night started on Friday is never cut off. Now the general event rule (3.4), 8 duels
   kept as `event-duels`.
7. **The short Friday:** a tooltip warning only.
8. **Guest tag duels:** open once Card Shop Tag Night was cleared in any cycle.
9. **Baz's brackets:** not day-only.
10. **Tournament Pack:** 5 a Saturday at 1.5x a booster of its year.
11. **Trap Day:** 4 traps.
12. **Start days:** new saves on Wednesday, old saves on Friday.

**Open (new with the time budget; recommendation first; building can start on the defaults):**

**Decided (owner, 2026-12-01, second round):** the first option in decisions 13 to 17: the event costs as listed, an
event resumed on a later day costs its time again, the minimums count duels, rematches of cleared event matches cost 1
on any day, and `event-duels` is 8 for every event. One exception was decided with the secrets (SECRETS-SPEC decision
5): the hidden guest's duels are Mondays only, always, so a `guest:` event may carry a weekday gate that also covers
rematches.

13. **Event costs. Tag Cup 2, Library cup 3, Every Era run the whole day, Locals 2, Alley Brawl 2, Midnight Open 3,
    Invitational 3, Borrowed Road run the whole day** (4.3) / the alternative the owner names (each is one data line).
14. **An event resumed on a later day. It costs its time again on that day** (an open bracket or Road run takes time each
    day you play it; otherwise a run left open would make later days endless) / it costs time only on the day it started.
15. **The minimums' unit. Counted duels (2 a day, 20 a week)** (they measure play; an event's free duels count) / time
    (2 time a day, 20 a week: a day of one whole-day event would meet the daily minimum with a single duel).
16. **Rematches of won event matches. Single duels at 1, any day** (a cleared cup is not an event any more; Tag Night
    rematches are never gated) / they cost the event's time like a new run.
17. **`event-duels`. 8 own duels a day for every event** (all play-throughs fit; only repeated losses reach it) / a cap
    per event in its `event:` line.

**Build-time defaults (the build, 2026-12-01; the probes of "As built" made them necessary; each is the owner's to
change):**

18. **The Tournament Pack's price follows the set's own year,** not the shop's ("a booster of its year"): the 2012 set
    sold in shop years 2013 to 2015 costs 300, not 450 / the shop year.
19. **Tournament sets use their English printings only.** For 13 sets the loaded data's most common printing is the
    Portuguese one; the shelf skips those names / none.
20. **A Library cup and Every Era are events until first cleared, for the whole save.** Their wins are never cleared by
    New Game+ (unlike Tag Cup wins), so after the first clear every match of them is a single duel at 1, in every lap
    / clear them at New Game+ (a change to the Library, outside this ticket).
21. **The optional champion match of a cleared Library cup is a single duel** at 1 (the cup no longer holds a day) / it
    costs the cup's time.
22. **`day:` shop lines never play while no calendar runs** / they play any day.
23. **Where the chip sits:** in the status row at the bottom of the campaign screen, not in the top bar (the bar has no
    room for it as section 10 drew it): see "As built" / move it into the bar by shrinking the wallet.
24. **A conceded or abandoned result never turns the day,** even a past-due one (a hold released by a knock-out): the day
    then turns at the next counted result, at Close up or at load / it turns at once.

**Build-time defaults for Stage 2 (the build, 2026-12-02; each is the owner's to change):**

25. **A held day stays as specified: single duels may run past the day's 4 time while an event holds it, and Stage 2
    adds no rule against it** / single duels past the day's time are refused, or stop counting for challenges, while an
    event holds. Why it is bounded already: a day id pays one daily, once (`accday`), however long the day is; a longer
    day only adds counted duels, so it lowers calendar DP a duel; a held day also delays the next day's daily. Weeklies
    still need 20 counted duels and the week still pays at most 1,500, so the 75 DP a counted duel bound of 7.3 holds
    (the best case is one endless day that meets every weekly but Five Good Days, which needs wins on 5 weekdays: 1,500
    over at least 20 duels). What it does change: the bucket dailies (Trap Day, Extra Shift, Friday Lights, Heavy Day,
    Busy Board) are easier to meet on a held day, as section 17 already says of Friday Lights on a Tag Night. That is
    more play for the same 100 DP, inside the owner's taste (farming by playing is fine). `--arbitrage` Q6 gains a
    held-day loop that proves the bound.
26. **A Stage 1 save gets today's daily at its first load with Stage 2** (`EnsureDaily`), and nothing is paid back / it
    waits for the next day's start.
27. **"First duel of the day" and the minimums read the clock's counts** (`DuelsToday`, `DuelsThisWeek`), not the
    challenge buckets, so a save that joins mid-day can't meet Opening Bell late / the buckets.
28. **A tag win adds only the lead opponent to Round Robin's list,** and tag duels never write `careerlast` or
    `owndecks` (the result's context names one opponent) / both opponents.
29. **A challenge met by the same result that ends the day or week is lost,** and the results say so ("Trap Day was
    met, but the day ended before it could pay.") / it pays at the turn. 7.3's table already pays 0 for a day of one
    duel.
30. **A challenge the week cap cuts to 0 is still marked paid** (it can't pay later in the week) and gets a card line
    "the week's challenge DP is all paid" / it stays held.
31. **`week-cap` may be at most 75 times `weekly-min`** in `calendar.txt`, and the three rules come all or none: a
    file that breaks either is refused by the checker / any values.
32. **An older Stage 1 build that saves a Stage 2 save drops the challenge lines,** so back on a new build that day's
    daily and that week's cap start again. Accepted with trap 13.14 (it needs the older build installed) / keep the
    records in the `calendar` line.
33. **The `-weekday` override also steers the daily and the week's win days.** It is for checks and is never saved by
    itself, but a daily chosen under it is saved: scratch saves only (trap 13.12) / the daily ignores the override.
34. **`ModeOpen` reads what the save has opened, not what is enterable right now:** Weekend Table can be offered on a
    Saturday when Locals can't be entered at that moment (too little DP, a run open) / check the entry too.

## 17. Not verified

Nothing was built or run for this page when it was written; "As built" below records the build.

**Carried from the three documents:**
- The economy's measured `--arbitrage` figures (best booster loop 49.3%, mean 40.7%, house 48.5%, boxes 49.8%, Locals 90%
  back, Alley Brawl net -100) were not re-measured.
- Tournament sets: 48 counted in `data/ygoprodeck/cardsets.json`, not in the loaded card data; contents, dates, odds and
  value a DP simulated. `--calendar-test --tournament` settles them first.
- Rarity-set prices (up to 2,100) from the price rule and the data's rarity spread, not a built catalog.
- Estimates, not measured: duels an hour (6; 12 farms), duels a lap (210) and post-game (790), challenge success rates, a
  week's realistic pay, stage totals, the fast loss (about 2 minutes), win rates 84% and 60%.
- Whether tag wins meet dailies depends on the `tag:` flags of 7.1, not built.

**New on this page:**
- **Event costs and their times** (4.3) are from the data's match counts, bracket sizes and the Road's stops and strikes,
  at the guessed pace; play-through times were not measured. The Invitational's size was not read from data.
- **Event-heavy weeks** (about 42-50 counted duels) and their 30-36 calendar DP a duel are estimates.
- **Friday Lights on a Tag Night Friday** can run past 4 duels now: about 95% at a 60% win rate over 8 duels (binomial, by
  hand), only on Fridays with Tag Night under way.
- The Scorebook's per-branch context (`CAREER-SPEC` 8.4) is not built; step 15's scan is the guard. The `dayEvent`
  parameter is added to its `AfterDuel` and `CountCareer` by part D.
- `bigevent`'s sources are named by mode, not by field: part D2 names the fields.
- `Library.Final`'s per-cycle round state for `InProgress("everyera")` and the Every Era "won this cycle" key were not
  read; part A names them.
- The chip's room in the bar at 1280x720 beside `FitWallet` and the packed buttons is not measured; nor whether the notice
  slot can hold the two-sentence note at 1280x720.
- Whether `-tagcheck` starts Card Shop Tag Night (it would need the Friday override) was not read.
- Line numbers in the `DuelController` files and `Profile.cs` are from this tree with the uncommitted JAK-56 change.
- Audio is never heard (checks run muted).

## 18. As built (2026-12-01, Stage 1 only)

Stage 1 is built. Stage 2 (section 7, the challenges) is not. The code wins where this section and the ones above differ.

**Commits (local):** engine, data and lines, harness, review fixes, docs, Unity shop, Unity clock, then this record; all
carry JAK-59.

**Parts and who built them:** A engine, C harness, D Unity clock, E Unity shop, the review and the Evidence pass on Opus;
B data and lines and the docs on Sonnet.

**What differs from the sections above**
- **The strip sits in the status row** (canvas 1920x1080): chip at (1486, 1020, 260x46), Close up at (1760, 1020,
  120x46), the note in its own box at (40, 1014, 1432x58) over the status line until its OK, the next click or key. The
  status line is 1432 wide only while the strip shows. Close up asks inside the note: the button reads "Sure?", a second
  click closes.
- **The turn runs only when this result counted** (default 24). The review found the first build turned a past-due day
  on a Conceded or Left result.
- **While an event holds a spent day** the cost line reads "Takes 1: today waits on <event>", not "...so the day ends
  when it's over".
- **A `calendar` save line with a day over 100,000,000 is skipped** as malformed (the save then loads as an old save).
- **8.2 Q6t's Road row:** the day turns at the 8th Road duel (`Duels < EventDuels`), as 3.3 and 3.4 say; the "next
  spends 1" wording in the table is stale.
- **Whole-day events** spend the rest of the day, at least 1. A new save's `calendarseen` starts at 0, an old save's at -1.
- **The first day:** time still accrues on day one; only the turn and Close up wait for the Beginner Circuit.
- **`GusPick.Buy` refuses a stale quote** (prices that don't match today's).
- **The gate is in four places:** when the Tag Night versus opens, on its Duel!, in `StartCampaignTag` (the "play again"
  path) and on the board's Rematch.
- **Cost lines** on the Road's offer and the bracket entry dialogs are drawn from part D's files, not from
  `CampaignScreen.Road.cs` or `BracketScreen.cs`.
- **Members beyond 9.2:** `CalendarEvents.TagUnwon/CupUnwon/RoundUnwon`, `GameCalendar.HoldingName/EventName/
  CloseUpPrompt/TurnText`, `CalendarState.MaxDay/WeekOf/AfterLoad`, `CalendarSchedule.Check(..., neededTagCups)`,
  `GusPick.Candidates/BoughtToday/LeftToday`, `TournamentShelf.Keeps`, `ShopVoice.DayTurnHook`,
  `ShopScreen.PriceToday`, `DeckEditor.PackPrice`, `AlbumScreen.PackPrice`, `FindPacksPanel.Spec.Price`.
- **Probes kept:** `--calendar-probe` and `CalendarProbe.cs` (its shelf print is `--calendar-test --tournament`).

**Measured on the final code (fresh builds)**
- Harness: `--calendar-test` 74 of 74 (also with `--weekday fri` and `--tournament`); each of its 14 `--break` cases
  fails exactly one check; `--career-test` 104, `--champions-test` 44, `--road-test` 95, `--campaign-test`,
  `--nolimits-test`, `--deckbuilding-test`, `--texts-check` pass; `--arbitrage` reports no DP-positive loop (best Pick
  loop 49.0% back, best Tournament Pack loop 49.0%).
- App checks (ok / FAIL): `-calendarcheck` 17 / 0, `-pickcheck` 51 / 0, `-campaigncheck` 453 / 0, `-championscheck`
  18 / 0, `-tagcheck` 11 / 0, `-layoutcheck` 85 / 0, `-rewardscheck` 76 / 0, `-roadcheck` 74 / 0 on its second run,
  `-laddercheck` 42 / 0, `-finalcheck` 46 / 0, `-careercheck` 31 / 0, `-scorebookcheck` 15 / 0. `-shopcheck` 171 / 4
  and `-alleycheck` 226 / 4: the same rows fail on builds from before this feature.
- Tournament sets: 48 kept; every shop year 2005 to 2026 has one.
- An old save (a copy of the owner's) loads as day 0, Friday, nothing owed. The 600 DP it gains on load is the
  Scorebook's back-fill (`accomplish.backfill`, JAK-57); the build before this feature pays the same.

**Not verified**
- The Album's Find Packs price on the Pick in the running game (read in code only; no app check opens that panel).
- Event duels played for real through the game's result branches: `-calendarcheck` records most results through
  `AfterDuel` itself; the branch wiring is guarded by the harness's source scan (step 15) only.
- New Game+ with the calendar in the running game; the game with `calendar.txt` missing (engine side tested).
- The Every Era cost line on screen; the watched final and replay paths; gamepad input for the chip's skip.
- `GusPick.Choose` in the running game (`-pickcheck` sets the Pick by hand).
- Sound (every check ran muted). Play-through times and the pace figures of section 15.

**Open, low (in `docs/dev/TODO.md`)**
- `-roadcheck` row 15b can hang on a save whose route has no reroll offer (older than this feature).
- The Tag Night header says "Takes 2 of today's 4" on a day its unwon matches are gated.
- `-calendarcheck` row 9 does not assert DP; rows 2 and 8 have clauses that pass with the feature off.
- A malformed `calendar` line silently restarts the week (Friday, day 0); a `calendarseen` ahead of today hides turn notes.
- Shop: on days without the teaser row the next shelf header sits flush under Today's rows; the product row repeats its name.
- `CalendarSchedule.NeededTagCups` returns empty; single duels can run past a day's time while an event is open.

## 19. As built (2026-12-02, Stage 2)

Stage 2 (section 7, the challenges) is built. The code wins where this section and the ones above differ. Build-time
defaults are decisions 25 to 34.

**Commits (local, not pushed):** engine, data, harness, review fixes, the game, docs, then this record; all carry
"JAK-59 Calendar Stage 2".

**Parts and who built them:** A2 engine, C2 harness, D2 Unity, both reviews (engine and harness; Unity) and the
Evidence pass on Opus; B2 data and the docs on Sonnet.

**What differs from the sections above**
- **`Accomplishments.ChallengeState` is a nested enum.** Members beyond 9.5: `EnsureDaily`, `Weeklies`, `DailyDef`,
  `StateOf`, `PaidThisWeek`, `ForfeitNote`, `DailyLine`, `CareerResult.ChallengesMet`, `GameCalendar.ChallengesOn`,
  `CalendarSchedule.Challenges`, `CareerStats.AfterLoad(day, week)`, `EncodeDeck`/`DecodeDeck`; in the game
  `CampaignState.ModeOpen`, `DailyTipLine`, `CloseUpForfeit`, `HeldChallenges`, `MoreDuels` and the check seam
  `DebugSchedule("on" | "nochallenges" | "off")`.
- **The three rules come all or none** (`daily-min` 1-12, `weekly-min` 1-100, `week-cap` 100-5000). A file without
  them (Stage 1's) keeps challenges off: nothing offered, listed or paid; lines already in a save are kept.
- **Save lines (6.2):** `owndecks` names are `|`-separated and percent-encoded (`My%20Deck`). Lines for another day or
  week than the calendar's are dropped at load, so a stale or far-future line can't wipe today's records.
  `calendarpaid` above the cap reads as the cap. `careerlast` is one-on-one only.
- **Only today's offered daily can be held or paid;** weeklies only while `WeekliesOpen`. A hand-added `accday` for
  another entry pays nothing.
- **A day or week entry pays exactly one `dp:` reward** (the checker refuses anything else). Challenge records never
  enter `career.Earned`: the old-save back-fill, tiers and the Scorebook's Earned filter ignore them.
- **A paid challenge shows as a card** ("Today's challenge: Trap Day · +100 DP") and in the results' Accomplishments
  row; a held one as a note ("Trap Day is met: it pays after one more duel today."); one lost at the turn as a note
  (decision 29). The Road's panel names a paid challenge the same way.
- **Close up's prompt** names the held daily, and on the week's last day at most two weeklies "and N more"; it asks
  every time something is held.
- **The Scorebook groups** show under the All filter only and stay out of the filter counts; the duels figure stops
  at the minimum ("20 of 20 duels").
- **`BigEvent` reads:** a Library cup first cleared by this win (`reward.ClearedCircuit`), a Ladder rung first taken
  (`RungTaken > 0` on this result's own ladder result), a Locals title (a non-alley bracket done, placement 0, this
  duel its final).
- **The save never throws on a broken deck name:** `Profile.Save` writes with a non-throwing UTF-8 encoder (found by
  the new tests; the cause was older than the calendar).
- **`-calendarcheck` has rows 11 to 16** (14b and 10b added): row 16 turns days by a result and by Close up without
  pinning the daily, and fails when the day-start hook is removed.
- **Quiet Day's line** reads "Win a duel today without taking any damage" (it was word for word Spotless's).

**Measured on the final code (fresh builds)**
- Harness: `--calendar-test` 102 of 102 (103 with `--weekday fri`); each of its 25 `--break` cases fails exactly one
  check; `--career-test` 104, `--champions-test` 44, `--road-test` 95, `--campaign-test`, `--nolimits-test`,
  `--deckbuilding-test`, `--texts-check` pass; `--arbitrage` reports no DP-positive loop. Q6: weeks of 28 / 21 / 14 /
  7 / about 42 counted duels pay 1,500 / 1,500 / 600 / 0 / 1,500, never above 75 a counted duel. The held day
  (decision 25): 31 counted duels in one held day pay the daily once, 48.4 a duel. Q11 (7 rematch wins and 13 losses
  a week): 1,000 to 1,300 calendar DP a week, 57.5 a counted duel.
- Mutations (scratch copies): the daily minimum ignored, the cap ignored, the daily re-chosen on reload, a held daily
  surviving the turn and conceded duels counting are each caught by `--calendar-test`.
- Awkward saves: 41 of 41 probes (bad `calendarpaid`, duplicate and stale lines, unknown ids, huge buckets, a week
  crossed by Close up with five held weeklies, the rules removed, `week-cap 5000` refused). Nothing threw, paid twice
  or passed 1,500 a week.
- App checks (ok / FAIL): `-calendarcheck` 29 / 0, `-scorebookcheck` 16 / 0, `-campaigncheck` 453 / 0, `-pickcheck`
  51 / 0, `-roadcheck` 74 / 0, `-careercheck` 31 / 0 (see below).
- A copy of the owner's save loads as day 0, Friday, weeklies closed, a daily chosen, 0 challenge DP. The real save
  folder's SHA-256 list is identical before and after.

**Found by the Evidence pass and fixed:** `-careercheck` row 6 failed on about three saves in four: its second duel of
the day met Quiet Day when that was the save's daily, so the row read 125, not 25. The game was right; the check now
runs with challenges off.

**Not verified**
- `BigEvent` through a real Locals final, Library cup clear or Ladder climb in the running game (read in code and
  reviewed; no check plays one). A weekly paid by real played duels in the game; the week cap in the game.
- New Game+ with challenges in the running game (the harness covers it below the cap).
- The Road panel's challenge line and the week-ended forfeit note on screen.
- The new screens at 1600x900 and 2560x1440 (only the strip's layout row measures those sizes).
- Sound (every check ran muted). The Windows build.

**Open, low (in `docs/dev/TODO.md`)**
- The check screenshots pin dailies on weekdays they can't fall on in play (Opening Bell on a Thursday).
- The Scorebook's group headers and the tooltip body are small at 1280x720.
- A `calendardaily` naming an unknown or weekly id leaves that day without a daily.
- `--break` cases swap the expected value; they don't break the engine (the mutation runs above did, by hand).

## Appendix A: the other order (not taken)

Decision 1 chose the Scorebook first. Had Stage 1 gone first, it would have created `GameCalendar.cs` (`IGameCalendar`,
`NullCalendar`) and a shared `DuelEnd.cs` (`enum DuelEnd { Natural, TurnCap, YataLock, Conceded, Left }`,
`DuelEnds.Of(int)`), added a `CountDay(DayEnd, dayEvent)` call in each of the nine branches, and `CAREER-SPEC` 5.4, the
Parts table, 8.1 (enum moved, `EndOf` forwarding), 8.4 and 11 would have been rewritten first. Kept for the record only.
