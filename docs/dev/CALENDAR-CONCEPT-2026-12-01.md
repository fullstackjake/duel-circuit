# The Week at Gus's: calendar concept (Game Designer, 2026-12-01)

**Summary.** The game gets an **in-game week**, Monday to Sunday. A day is the shop's opening hours: it holds a few
counted duels, then Gus flips the sign. You can also **Close up** early, once you have played at least one duel that
day. Each weekday has a name and a job: a **Gus's Pick** pack at the top of the shop, a visitor, a daily challenge,
and on some days things that exist **only that day**: Card Shop Tag Night and Baz's alley brackets on Friday, a
Tournament Pack at the counter on Saturday, and (when the Season is built) its weekend events on Saturday and Sunday.
Nothing the campaign needs is ever locked to a weekday.

Design only. No DP numbers: places that pay or discount are named and flagged, and the Economy Designer sets them
next. Values marked [PLACEHOLDER] are guesses to measure. INFERRED marks what I did not read directly. The code wins.

Read for this: `CLAUDE.md`; `campaign/shop.txt`, `story.txt`, `circuits.txt` (Tag Cups), `guests.txt`, `library.txt`
(Locals), `alley.txt`, `ladder.txt`, `bounties.txt`, `road.txt`, `van.txt`, `alley-voice.txt`;
`src/Ygo.Engine/Campaign/Shelves.cs` (`ShopShelves.Build`, `Arrivals`), `Packs.cs`, `ShopPrices.cs`, `PrizePacks.cs`
(tournament sets), `DeckAccess.cs` (house packs), `GradeEconomy.cs` (used market epochs), `MothsVan.cs`,
`AlleyEconomy.cs`, `BackAlley.cs` (`Open`), `Brackets.cs` (`EnterBlocked`, alley kinds), `Guests.cs`, `LiveDuels.cs`,
`Profile.cs` (`Salt`, `DuelsPlayed`); `unity/Assets/Scripts/CampaignScreen.cs` (header, wallet, tabs);
`docs/dev/CAREER-CONCEPT-2026-11-30.md`, `CAREER-SPEC-2026-12-01.md` (sections 0, 5.4, 6), `CAREER-ECONOMY-2026-11-30.md`
(2.6, K12), `SEASON-SPEC-2026-11-30.md`, `CAPSULE-SPEC-2026-11-30.md`, `CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md`,
`BRACKETS-SPEC-2026-11-01.md`, `ENDGAME-ECONOMY-2026-11-25.md` (pace guess: about 6 duels an hour).

## 0. Decided (owner), built on as written

- **In-game days.** A day passes as you play, not by the computer's clock.
- **Some things are day-only.** Certain packs, events or modes exist only on their day; Tag Night truly only on Fridays.
- **Accomplishments have day and week scopes**: a daily once that day, a weekly once that week.
- **Secrets** reward mostly story, posters and Album pages, a few real prizes; a secret may be tied to a weekday.
- **Economy taste:** a bit of farming by playing duels is fine; players need DP freedom to experiment with their own
  decks. The calendar adds reasons and rewards to play, not gates that starve.
- `CLAUDE.md` owner rules bind: CPUs at full strength; every DP change through `Profile.Spend`/`Earn`, nothing
  DP-positive; old saves load; no card pictures; original characters; all-ages; the Card references rule.

## 1. What exists already (the code wins)

**Weekday flavour already in the game.** The game talks about Fridays a lot, and about little else:
- **Tag Night is Friday.** `circuits.txt`: "Friday nights at the shop are for tag duels." `story.txt` `tag-night`
  (plays when the cup *opens*, any day): Gus, "Fridays, we do things differently"; Kit, "Fridays, I'll partner anybody";
  `partner-kit`: "I'm here every Friday anyway"; `ngplus-tag-night`: "Friday again." Kit's own-deck ending: bought
  "one Friday at a time".
- **The Back Alley is Friday, after close.** `alley-rumor`: chalk on the stockroom door, "FRIDAYS. SPARES ONLY".
  `alley-kit` and the finale open with "Friday, after close." `nl-wall-opens`: "Friday again." `van.txt`: Moth,
  "Lantern's up most Fridays now"; "It'll be on a hook by Friday." `alley-voice.txt`: "Same time next Friday?", Kit's
  "That's Fridays."
- **Lists land on Mondays.** Baz and Lux in the alley: a deck "won a big room on a Saturday, lost four cards on the
  Monday"; the ladder's holder: "The list in my pocket came out on Monday."
- **Weekends are for big events.** Rue: "Summers end. Usually on a weekend." The Road's `throwback` poster is "Throwback
  Weekend". The Rookie Cup's blurb: "The shop's weekly tournament." The Season (designed) is "four weekends and a
  Regional"; Mika "runs a weekly stream".
- **Shop footer lines** about Fridays (`shop.txt`): Gus sells sleeves on Friday nights; Kit's spares come and go on
  Fridays; "Need a partner Friday?"

**Nothing is day-only in code today.** Every one of those is flavour. Mechanically:
- **The shop sells every real booster released by the shop year** (`ShopShelves.Build`: `OnSale` is `year <= shopYear`;
  `circuits.ShopYear`, `BandEra`; featured `soon:` rows lock until a level). Sections: featured shelf for the current
  circuit, New arrivals (3 visits), Gus's house packs (selection packs of your coming matches), OCG imports (Expert band
  on, never era-limited), back shelves. Boxes of 24. Nothing rotates; nothing is ever withdrawn.
- **Tournament sets** are loaded (`PrizePacks.TournamentSets`) but never sold: the catalog drops "Tournament" names. They
  fill a Prize Pack's slot 4.
- **Things that already rotate do it by duel count, from the save's salt:** the used market (24 listings, new every 5
  duels, `Market.Epoch = DuelsPlayed / 5`), Moth's used tab (every 5 duels) and shelf (every 10 alley duels), the ante
  binder refill. Reloading never rerolls them. That is the model for the calendar.
- **Tag Cups block nothing** (`circuits.txt`). The first one, Card Shop Tag Night (opens after the Rookie Cup), is the
  default `tagunlock` for guests' tag duels. The Novice Tag Cup opens on its own (after the Underdog Open).
- **The Back Alley opens** at the first Library cup cleared (`BackAlley.Open`). Its brackets (Alley Brawl, Midnight
  Open, No Limits Invitational) are entered from Baz's chalkboard (`Brackets.EnterBlocked`); a running bracket blocks
  any other. The Invitational title brings the Ladder's visitors.
- **Locals** (post-game) cost an entry, pay places and Prize Packs; any day.
- **Live duels** (`LiveDuels`): saved at Duel!, settled as a loss at the next load if the app closed mid-duel.
- **The Career** (spec 5.4) already defines `IGameCalendar` with a `NullCalendar`; the 10 daily and 5 weekly challenges
  are parsed and dormant. Its economy (2.6) assumed a week of at least 30 counted duels.

## 2. The player's experience

**Where the day shows.** A small **day chip** on the campaign screen, beside the district tabs (Circuits, Library,
Back Alley, Road): `FRIDAY · Tag Night` with four small pips for the day's duels (filled as you play) and a
**Close up** button. Click the chip for **The Week**, a one-page view of all seven days. The shop's header reads
`GUS'S CARDS · FRIDAY`. The results screen never shows the day.

**What changes when a day turns.** The chip flips like the shop's door sign (`CLOSED`, then the new day's name), Gus or
the day's announcer says one line in the shop-voice strip, and the day's things change: Gus's Pick, the visitor, the
daily challenge, and whatever is day-only. No modal, no extra click.

**A sample week** (a post-Beginner player, about 4 duels a day; the first cut's content in plain type, later parts
marked *later*):
- **Monday, List Day.** Hollis's day. Gus's Pick is from the newest sets on the shelf. The Format Library's cups wear a
  "Hollis's table" chip. Vera drops by. Daily: *Opening Bell*. You play two Town Tournament matches and a Library cup
  game, lose one, and the day fills: the sign flips.
- **Tuesday, Throwback Tuesday.** Gus's Pick comes from the back shelves. Ines is in. Daily: *Trap Day*. You play one
  duel, open three Throwback packs, and press Close up: you'd rather get to Friday.
- **Wednesday, Trade Night.** The Card Trader's tab leads the shop; Gus's Pick is a rarity set. Nocturne visits.
  *Later:* the Time Capsule's shelf is featured (Gus cuts a box midweek). Daily: *Fresh Pick*.
- **Thursday, Scouting Night.** Gus's Pick is a house pack for your next match. Seraph has tea. Daily: *Extra Shift*.
- **Friday, Tag Night.** Card Shop Tag Night is on: its three matches can only be started today, and Friday stays open
  until you finish them or close up. After the Library opens, Baz's chalkboard takes entries (Alley Brawl, Midnight
  Open, Invitational). Moth's lantern is up. Rhea drops in. Daily: *Friday Lights*.
- **Saturday, Tournament Day.** A **Tournament Pack** sits at the counter, today only. Locals are featured ("full
  room"). Mika streams. *Later:* the Regional Season's weekend event takes registrations. Daily: *Weekend Table*.
- **Sunday, Quiet Sunday.** Gus's Pick is the week's box deal. The Champion's Ladder and the Road are featured. Ilse
  plays a slow game by the window. *Later:* the Season's weekend (second day) and the Regional. Daily: *Old Score*.
  The week closes; the weekly challenges (*Five Good Days*, *Round Robin*...) settle.

**First meeting.** A new save starts on **Wednesday** [PLACEHOLDER], so the first Friday is the third day, about when a
new player opens Tag Night (after the Rookie Cup). The **first day lasts through the Beginner Circuit**: no pips, no
Close up, no sign flip until it's cleared (the first hour is busy enough). The first day-turn plays a short Gus scene
(new trigger `calendar`): he turns the sign, says the shop keeps hours now, and points at the chip. When Tag Night opens
on a day that isn't Friday, its row reads `Fridays · in 2 days`, and Gus's existing line ("Fridays, we do things
differently") now lands on a real Friday to come.

**Old saves** start the calendar on first load at day 0, a **Friday** [PLACEHOLDER], with no scene beyond one Gus line.
Everything day-only that a player may have been mid-way through (Tag Night, a running bracket) is open that first day,
and nothing feels taken away on load.

## 3. The day clock

### 3.1 The rule (the open question; my pick, owner decision 1)

**A day holds up to 4 counted duels [PLACEHOLDER]. It turns on its own after the 4th, or earlier when you press Close
up, which needs at least one counted duel played that day. There is no free skip.**

- **Counted for the clock:** a campaign duel of yours that reaches a natural end: a win, a loss, a draw, a turn cap, a
  Yata-lock. Every mode counts (circuit, Champion's Circuit, Tag Cup, guest, Library cup and final round, Locals game,
  Ladder, alley table and bracket, No Limits, the Road; the Season and the Capsule when built). A loss counts: you never
  have to win to move time.
- **Not counted:** a concession, a duel left mid-way and settled at the next load, free duels, lessons, replays, show
  duels and exhibitions, CPU-vs-CPU tables. (A concession that ticked the clock would be a free skip with one more click.)
- **When it turns:** only at a calm point: the campaign screen opening after a result, its scenes and unlock cards. Never
  in a duel, never on the results screen, never mid-scene. The Career's `DayStarted` is raised there, after the save.
- **The day-only hold.** If you started a day-only event today and it is unfinished (Tag Night's matches, a bracket
  entered today, a Season weekend), the day does not turn by count while it lasts: Friday stays Friday until you finish.
  Close up still works, with a warning.

**Alternatives considered.**

| Option | Answers view (a): reach Friday without filler | Answers view (b): no reroll, weeks mean something | Verdict |
|---|---|---|---|
| A. Duels only: a fixed number a day, no skip | No: Friday is up to 24 duels (~4 h) away | Yes | Too slow for day-only content |
| B. Free "rest until tomorrow" any time | Yes, instantly | No: a week costs 0-7 duels; dailies cycle for free | Turns the week into a menu |
| **C. Duel-sized days + Close up after one counted duel** | **Mostly: any day is 1 real duel away, any mode, so Friday is at most 6 duels away and usually 0 extra** | **Yes: every day passed costs a played duel; dailies are fixed per day; skipping forfeits, never rerolls** | **Pick** |
| D. Close up costs DP or a token | Yes | Yes | A DP gate on time; against the owner's taste |
| E. A day per app session or per circuit | Session: quit-and-relaunch is a free skip. Circuit: days of 1 to 12 duels | Session no; circuit uneven | Rejected |
| F. The computer's clock | n/a | n/a | Ruled out by the owner |

**How C answers both views.**
- **View (a), the session architect:** the one duel that moves a day can be *any* duel the player wants to play anyway
  (a circuit match, a Library game, a Road stop). From Saturday, Friday costs at most 6 duels (about an hour at the
  guessed pace) and usually costs nothing extra, because the player is progressing elsewhere. No grinding filler.
- **View (b), the Scorebook's designer:** no free way to skip. The daily is a pure function of the save's salt and the
  day number, so a reload can't reroll it, and closing up only forfeits today's daily; tomorrow's was always going to be
  tomorrow's. "Win on five different days" still means five days you came back and won.
- **What a week is worth:** at full days, 28 counted duels (about 4.5 hours); at the shortest, 7. That range breaks the
  Career economy's assumption of 30 duels a week, so the calendar replaces the flat weekly cap with a **per-duel
  ceiling** (section 5.1). With it, closing up early can't raise DP per duel.

### 3.2 What belongs to which day

- **A duel belongs to the day it started on** (Career 5.4). Because days turn only at calm points, the day a duel ends
  is always the day it started; the saved `LiveDuel` needs no new field.
- **Mid-match:** a match is one duel; nothing to do.
- **Mid-circuit, mid-Tag Cup, mid-Locals bracket, mid-Road run:** days turn between their duels as anywhere else. None
  of these are day-only except Tag Night (and the alley brackets and the Season, below), so nothing is interrupted.
- **Day-only events: you may only *start* them on their day.** Starting means playing the first duel of it that day (Tag
  Night) or paying its entry (a bracket, a Season weekend). The hold keeps the day open while you play it. If you close
  up anyway:
  - a **paid** event (an alley bracket, a Season weekend) can be finished on any later day ("the night ran late"). Its
    entry is never stranded, and it keeps blocking other brackets as it does today;
  - an **unpaid** one (Tag Night) keeps its progress (matches won stay won) and resumes next Friday.
- **Mid-live-duel, quit and resume:** no time passes while the game is closed. A duel left mid-way settles as a loss at
  the next load (as today) on the same day, and doesn't tick the clock.
- **New Game+:** the calendar carries on. The day number never goes back (the Career relies on it). Tag Night in a
  champion lap is Friday-only too.
- **Start over:** a new save, a new salt, day 0 again on a Wednesday.
- **The first day** of a new save has no duel limit and no Close up until the Beginner Circuit is cleared (2).

### 3.3 Determinism (no save-scumming)

- **Everything a day offers is fixed at the day's start** from `Hash.Mix(Collection.Salt, <feature salt>, Day)`: the
  daily challenge (the Career's `Offer(day)`), Gus's Pick, the visitor if it rotates, a day-only product's contents
  rule. Same save, same day, same offers after any reload.
- **Gus's Pick is saved** when the day starts (`calendarpick`), so clearing a circuit mid-day (which can widen the shop)
  doesn't change it.
- **The day number, the start weekday and today's duel count are in the save**, written with the result. There is no
  window between a result and the day turn where a reload helps: the turn is computed from saved state.
- **No reroll through skipping:** closing up moves to the next day's fixed offer. Weekly offers (if any rotate) are a
  function of the week id.

### 3.4 Weeks

- Weeks run Monday to Sunday. `Week = (Day + StartWeekday) / 7`; `Weekday = (Day + StartWeekday) % 7` (0 Monday). The
  Career's "Day / 7 unless the calendar says otherwise": the calendar says otherwise.
- A new save's first week is partial (Wednesday to Sunday); an old save's first week is Friday to Sunday. **Weekly
  challenges start on the first Monday**; the partial first week shows "Weekly challenges start Monday".

## 4. The weekly schedule

### 4.1 The seven days

"Day-only" can be started only that day. "Featured" leads its list with a chip and may carry a bonus (section 5).
"Flavour" is lines and labels only.

| Day | Name | Day-only | Featured | Flavour, visitor | Daily pool (Career) |
|---|---|---|---|---|---|
| Mon | List Day | none | Gus's Pick: newest year on sale; Format Library cups ("Hollis's table") | Hollis on lists; Vera visits | opening-bell, any-day |
| Tue | Throwback Tuesday | none | Gus's Pick: back shelves, older half | Ines visits; Gus's old-shop stories | trap-day, any-day |
| Wed | Trade Night | none | Gus's Pick: a rarity set; the Card Trader; *later* the Time Capsule shelf | Nocturne visits | fresh-pick, any-day |
| Thu | Scouting Night | none | Gus's Pick: a house pack for your next match; Scout and the bounty board | Seraph has tea | extra-shift, any-day |
| Fri | Tag Night | **Card Shop Tag Night**; **Baz's brackets** (Alley Brawl, Midnight Open, Invitational) | all Tag Cups and guest tag duels; Moth's van ("lantern's up"); Gus's Pick from the current circuit's featured shelf | Kit partners anybody; Rhea drops in | friday-lights, any-day |
| Sat | Tournament Day | **Tournament Pack** at the counter; *later* **Season weekend** registration | Library Locals ("full room"); booster boxes | Mika streams; Gus busy | weekend-table, any-day |
| Sun | Quiet Sunday | *later* **Season weekend** (second day) and **the Regional** | Gus's Pick: the week's box; the Champion's Ladder; the Road ("the Sunday bus") | Ilse by the window; Gus does the books | old-score, any-day |

Every day has the circuits, the Library, the alley tables, the Road, guests, lessons, bounties, the Trader, the Sell
desk, the used market, the Grading Desk and Orvel's table, as today.

### 4.2 Gus's Pick (the shop's day pack)

The owner's "different packs in shop on different days", without taking anything off the shelves.
- **One real set already on sale** is the day's pick: a `TODAY AT GUS'S` row above the featured shelf, with the
  weekday's reason ("Throwback Tuesday: from 2004") and a discount chip on single packs (5.2).
- **How it's picked:** from `ShopShelves.OnSale` *at the day's start*, so it obeys the shop year, the band's era, the
  level-gated `soon:` rows (never picked while locked), the Import shelf's Expert gate and era-limited play. Filter by
  the weekday's rule (`newest`, `back`, `rarity`, `house`, `circuit`, `box`), then pick with `Hash.Mix(Salt, PickSalt,
  Day)`, never the same set twice in a week. If the filter is empty, fall back to any set on sale with Commons.
- **Nothing is ever only on sale on its day.** A set that is Tuesday's pick is on the back shelves every other day at its
  normal price. So no day sells something the player shouldn't see yet, and no day hides something they could buy
  yesterday.

### 4.3 Day-only things, chosen with care

| Day-only thing | Why this one | What it takes from today's players | How nobody is stranded |
|---|---|---|---|
| **Card Shop Tag Night** (Fri) | The owner's own example; the game already says Friday six times | Starting it any day | Blocks nothing in the campaign. Opens after the Rookie Cup with two Beginner circuits still to play. Progress kept across Fridays. The Novice and later Tag Cups and guest tag duels stay any day, so tag wins (Rhea's `tagwins:12`) never wait on Friday |
| **Baz's brackets** (Fri) | "FRIDAYS. SPARES ONLY" is chalked on the door; Mika streams the Brawl | Entering a bracket any day | Post-game only. A paid bracket can always be finished later. The tables, the van, Orvel and No Limits stay open every night |
| **Tournament Pack** (Sat) | A new product, so it takes nothing away; real tournaments are weekend things | Nothing | Optional; nothing needs it |
| **Season weekend, Regional** (Sat, Sun; later) | The Season is already "four weekends" | Nothing: not built yet | Two days a week to enter; a paid weekend can be finished later; the Season counts weekends you enter, not calendar weeks (4.5) |

**Not day-only, on purpose:** any circuit or Library cup, the Every Era final, the Gauntlet, lessons, bounties, the
alley tables, guests (their unlocks gate tag duels and the Ladder), Locals (a favourite repeat mode; a weekly limit
would starve it), the Road (a run spans many days), the Ladder, the used market and the van (their rotations stay
duel-based). The data file's checker refuses an `only:` line that names a circuit, a Library cup or the final (6.3).

**Considered and rejected:** the whole Back Alley on Fridays (the story leans that way, but it is a full mode of tables
and headliners: 4 duels a week of it would starve its fans); Locals on Saturdays only (same); day-only real boosters
(would take a set off the shelf six days a week).

### 4.4 Visitors

Each weekday names a visitor (4.1): a guest already unlocked, or a regular. On their day they're featured: first in the
Guests list, one line in the shop strip, and the daily may name them (a `vs:` check). Not day-only: a guest locked to a
weekday would strand unlocks. A visitor not yet unlocked is simply not mentioned (no spoilers).

### 4.5 The Regional Season and the Time Capsule

- **Season weekends** are entered on Saturday or Sunday. Registering a deck and paying the entry starts it; the hold
  keeps the day open for all four rounds and the cut (up to about 9 duels). Sunday is the second chance to enter.
- **Season weeks are the Season's, not the calendar's.** "Weekend 2" is the next weekend event you enter. Missing a
  calendar weekend costs nothing. Week 0 (choosing a window, naming the Regional deck) happens any day.
- **The Wild Card** is a weekend event too. **The Regional** starts on Sunday only [PLACEHOLDER: or any weekend day].
- **Mika's Friday Brawl stream** and her Saturday streams tie her two appearances together.
- **The Time Capsule** stays any day (it pays no DP and needs no scarcity); featured on Wednesday.
- So nothing contradicts: the Season spec's "weeks 1-4" become "your weekends 1-4", each on a real weekend.

### 4.6 The daily challenge slot

One a day (Career decision 8 default). Offered from the Career's day entries whose `days:` include today's weekday,
chosen with `Hash.Mix(Salt, DailySalt, Day)`. Shown on the chip's tooltip and The Week. Forfeited at the day turn if
unearned. The weekly challenges (5) are all listed all week.

## 5. Rewards and economy hooks (no numbers)

### 5.1 The per-duel ceiling (replaces "a week takes 30 duels")

The Career economy kept day and week prizes at or under a set DP per counted duel by assuming a long week. With Close
up, a week can be 7 duels. So: **the calendar's prizes (dailies and weeklies) can never total more than a set amount
per counted duel played that week.** A prize over the ceiling pays what fits now; the rest goes on **Gus's tab** and pays
out as you play more counted duels, never faster than the ceiling (a `calendartab` save line; `Ledger.AccomplishDay` /
`AccomplishWeek` as the Career spec names). Nothing earned is ever lost. A normal 4-duel-a-day player never sees the tab.
The Economy Designer sets the per-duel amount and checks the weekly total still fits.

### 5.2 Every place the calendar pays or discounts

| Hook | What | Farming risk | Ruling |
|---|---|---|---|
| Daily challenge | Career day prize | Close up after an easy daily, every day | The per-duel ceiling; dailies should need a few duels' play (the Career's *Opening Bell* needs re-checking) |
| Weekly challenge | Career week prize | Short weeks of 1 win a day | Same ceiling |
| Gus's Pick discount | Single packs of the day's set | Close up to cycle to a wanted set; buy hundreds at the discount | One counted duel a day to cycle; the pick is saved; singles only, no boxes; the Sell desk pays a share of the price paid, so no resale profit |
| Tournament Pack | Day-only product (Sat) | Odds better than a booster; resale; devalues Prize Pack slot 4 | Opens under the existing rarity-set rules; priced by expected value like rarity sets; pulls are shop copies (Paid their share); a small per-Saturday limit [PLACEHOLDER] |
| Visitor of the day | Featured guest | A DP bonus on rematches would be a farm | No DP bonus; featured and named by dailies only |
| Trade Night | The Trader featured | A token discount is a scarce-currency faucet | Flavour in the first cut; any token deal is the Economy Designer's call |
| Locals "full room" (Sat) | Featured | A bonus at 1st place could make a bracket pay for itself | No bonus by default; if one is added, `--arbitrage` must show it DP-negative |
| Tag Night, Kit's Friday table (later) | Cup prize (exists); repeat tag duels | A repeatable Friday table paying DP | Repeat pay at the rematch rate, inside the Career's caps |
| Close up, the day turn | Nothing | A "come back tomorrow" reward would make Close up a faucet | Pays nothing, ever. No attendance or login reward |
| Selling day-only stock | Sell desk | Buy on the day, sell on another | No price ever depends on the weekday at the Sell desk, the van or the used market |

### 5.3 Checks the economy pass should add (`--arbitrage`, Career's K12 extended)

Same day reloaded gives the same offers; a daily paid once; a week of Close-up-after-one-win pays no more per duel than
a week of full days; Gus's Pick bought and sold is DP-negative; a Saturday's Tournament Packs opened and sold are
DP-negative; the day can't advance without a natural-end counted duel; a concession never advances it.

## 6. Interfaces

### 6.1 What the calendar exposes (to the Career, the shop, secrets)

```csharp
public interface IGameCalendar          // Career spec 5.4, unchanged, plus the members below
{
    bool Running { get; }
    int Day { get; }                     // 0-based since the save's calendar began; never goes back
    int Week { get; }                    // (Day + StartWeekday) / 7
    int Weekday { get; }                 // 0 Monday .. 6 Sunday
    event Action<int, int>? DayStarted;  // (old Day, new Day), only at a calm point, after the result is saved
}

public sealed class GameCalendar : IGameCalendar
{
    public int StartWeekday { get; }                 // the weekday of Day 0 (new save Wed, old save Fri)
    public int DuelsToday { get; }                   // natural-end counted duels so far today
    public int DayLength { get; }                    // from calendar.txt (rule: day-duels)
    public bool FirstDay { get; }                    // Day 0 before the Beginner Circuit is cleared: no limit, no Close up
    public string? CloseUpBlocked();                 // null: you may; else why ("Play a duel first.")
    public void CountDuel(DuelEnd end);              // from CampaignState.AfterDuel; ignores concessions, settles, free play
    public bool TurnIfDue();                         // at the campaign screen's calm point; raises DayStarted
    public bool CloseUp();                           // the button; same path as TurnIfDue
    public uint Seed(uint featureSalt);              // Hash.Mix(Collection.Salt, featureSalt, (uint)Day)
    public CalendarDay Today { get; }                // the schedule's entry for Weekday
    public string? StartBlocked(string thing);       // null if a day-only thing can start today; else "Fridays · in 2 days"
    public int DaysUntil(string thing);              // 0 today
    public void Hold(string thing);                  // a day-only event started today; cleared when it finishes
}
```

- **The daily offer** stays the Career's: `Accomplishments.Offer(profile, calendar)` uses `calendar.Seed(DailySalt)`.
- **Story triggers** (new, added to `story.txt`'s header): `calendar` (the first day turn), `dayturn:<mon..sun>` (the
  first time each weekday starts; once each, as every trigger), `week:<n>` (the n-th week starts).
- **Shop lines:** a new pool gate `day: <mon,...>` in `shop.txt` (beside `after:`, `before:`, `band:`), and a new hook
  `pool: dayturn` (the line said when a day turns) gated the same way.
- **Weekday-tied secrets** are declared in `campaign/accomplishments.txt`, not here: a new `need:` flag
  `on:<mon..sun>` (the weekday the duel started on), allowed on any scope including `hidden:` entries, and a `day.`
  key `day.number` for day-number secrets (day 100, say). A secret can also sit in the schedule as a weekday's
  `flavour:` line that hints it. The Career parser must accept `on:` (today it would report an unknown flag).

### 6.2 The data file: `campaign/calendar.txt`

```
# Duel Circuit: the week at Gus's (docs/dev/CALENDAR-CONCEPT-2026-12-01.md). Read by GameCalendar.Parse. A missing
# file keeps the calendar off (NullCalendar): nothing is day-only, nothing changes. LF only. "#" starts a comment.
#   rule: <name> <value>        day-duels 4 | start-new wed | start-old fri | closeup-after 1
#                               | first-day-until clear:<circuit> | pick-repeat week
#   day: <mon..sun> | <name> | <tag line>
#                               the strip's name ("Tag Night") and The Week's one line for it
#   pick: <mon..sun> | <rule> | <reason>
#                               Gus's Pick filter over the sets on sale: newest | back | rarity | house | circuit | box | any
#                               reason: shown on the row; {year} {set} filled
#   only: <mon,...> | <thing>   day-only: may be started only those days. things: tagcup:<Tag Cup name>
#                               | bracket:<brawl|midnight|invitational> | product:<id> | season:weekend | season:regional
#                               a circuit, a Library cup or the final is refused (Problems)
#   feature: <mon,...> | <thing> | <chip text>
#                               featured: first in its list, with the chip. things: library | trader | locals | boxes
#                               | tagcups | van | ladder | road | capsule | scout | guest:<character>
#   visitor: <mon..sun> | <character>     the day's visitor (featured only once unlocked)
#   product: <id> | <kind> | <name> | <limit a day>
#                               a day-only shop product; kind: tournament (the tournament set dated by the shop year)
#   flavour: <mon..sun> | <speaker>: <text>   a line for The Week's column (the hook for a weekday secret's hint)
# Lines said when a day turns and the shop's weekday lines live in shop.txt (pool: dayturn, day: gate).

rule: day-duels 4
rule: start-new wed
rule: start-old fri
rule: first-day-until clear:Beginner Circuit

day: fri | Tag Night | Tag duels at the shop. After close, the alley.
pick: fri | circuit | For the {circuit}: Gus keeps it by the register on Fridays
only: fri | tagcup:Card Shop Tag Night
only: fri | bracket:brawl
only: fri | bracket:midnight
only: fri | bracket:invitational
feature: fri | tagcups | Tonight
feature: fri | van | Lantern's up
visitor: fri | rhea

day: sat | Tournament Day | A full room and a box at the counter.
only: sat | product:tournament-pack
product: tournament-pack | tournament | Tournament Pack | 3
feature: sat | locals | Full room
visitor: sat | mika
```

**Checks the parser makes** (in `Problems`, never thrown): unknown key, weekday or thing; a day without `day:`; an
`only:` naming a circuit, cup or the final; a `product:` without its `only:`; a visitor who isn't a character; a
`pick:` rule unknown; `day-duels` outside 2-8; a Tag Cup or bracket kind that doesn't exist.

### 6.3 Save lines (old saves load; an older build ignores them: `Profile.Load`'s `default:` skips unknown keys)

| Line | Meaning |
|---|---|
| `calendar <day> <start weekday 0-6> <duels today> <first day 0/1>` | the clock; absent: the calendar starts at first load (old save: Friday) |
| `calendarpick <day> <set code>` | today's Gus's Pick, fixed at the day's start |
| `calendarhold <thing> <day>` | a day-only event started that day and not finished (the hold; Tag Night's resume) |
| `calendarbought <product> <day> <n>` | day-only product bought today (for its limit) |
| `calendartab <dp>` | prizes held over the per-duel ceiling (5.1), when non-zero |
| `accday`, `accweek`, `careerday`, `careerweek` | the Career's, as its spec 5.4 names them |

New Game+ keeps every line. Start over writes none (a new save). A default calendar writes only `calendar`.

## 7. Screens in words (the UI Designer sets the layout)

- **The day chip** (campaign screen, by the district tabs): weekday in caps, the day's name, four pips, and a small
  **Close up** button that shows once a counted duel has been played today. Tooltip: today's daily and what's on.
  While the hold is on: "Tag Night: Friday stays open until you finish."
- **Close up** asks once per save ("Close up for the day? Today's challenge and Gus's Pick go with it."), then never
  again unless something day-only is unfinished.
- **The Week** (click the chip): seven columns, today bright, past days of this week ticked or crossed for the daily.
  Each column: name, day-only items (a small "only" tag), featured items, visitor (if unlocked). Today's daily in full;
  other days' dailies hidden (no planning by skipping). Weekly challenges and their progress along the bottom. Gus's
  tab, if any, in one line.
- **The day turn** (about one second, any input skips): the chip flips like a door sign, `CLOSED` then the new name; one
  line in the shop-voice strip; the pips empty. No modal except the first time (the `calendar` scene).
- **Day-only things on their off days:** shown greyed, never hidden, with the day and a countdown in days:
  `Fridays · in 2 days`. Hover adds "Close up after a duel to move the day on." The Tag Cups list, Baz's chalkboard and
  the Season's schedule all use this. The one exception is a day-only **product**: it appears in the shop only on its
  day, with a teaser line the day before ("Tomorrow: Tournament Packs at the counter").
- **The shop:** header `GUS'S CARDS · SATURDAY`; a `TODAY AT GUS'S` section on top (Gus's Pick, any day-only product);
  the rest unchanged.

## 8. Lines needed

**Who announces the day:** Gus by default (it's his shop and his sign); the day's owner on its days: Hollis on Monday,
Kit on Friday, Mika on Saturday (once met), Baz on Friday after the alley opens. One line a turn, from `pool: dayturn`
with a `day:` gate. About 4-6 lines a weekday, plus 2-3 shop footer lines a weekday, plus the `calendar` scene (5-6
lines), plus greyed-row and Close-up strings. Original writing for the Narrative Designer; samples in the cast's voice:

```
pool: dayturn
day: mon
hollis: Monday. Somewhere a new list came out and somebody lost four cards. Here, we read the old ones.

pool: dayturn
day: fri
after: tag-night
kit: Friday! I brought two decks in case you forgot yours. You didn't forget yours. I brought two anyway.

pool: footer
day: sat
old-gus: Tournament packs at the counter. One box. When it's gone, it's next Saturday.
```

No franchise characters or quotes, no real places or people. The calendar scene's premise: Gus has kept hours all along;
the sign by the door has a CLOSED side; he's started turning it.

## 9. The starvation and frustration check

Pace guess: about 6 duels an hour (endgame economy's guess); a full day is 4 duels, about 40 minutes.

| Day-only thing | When it first matters | Worst wait | What the player does meanwhile | Required to finish? |
|---|---|---|---|---|
| Card Shop Tag Night (Fri) | After the Rookie Cup, early in the Beginner band | 6 days: 6 counted duels if closing up after each, about an hour; 24 if never closing up | The Town Tournament and the Regional Qualifier (two circuits) are open and needed anyway, so usually zero extra duels. New saves start Wednesday so the first Friday is day 3 | No. It blocks nothing; it gates guest tag duels, which also open the Novice Tag Cup's way |
| Baz's brackets (Fri) | After the first Library cup (post-game) | Same: at most 6 duels with Close up | Alley tables, Library cups, the Road, Locals | No. The Invitational's title brings the Ladder's visitors (post-game, optional) |
| Tournament Pack (Sat) | Any time | 6 duels | Anything | No |
| Season weekend (Sat/Sun, later) | With the Library | 5 duels (two days a week) | Building decks for it, which is the Season's midweek anyway | No (a post-game mode) |
| The Regional (Sun, later) | After a seat | 6 duels | Same | No |

- **The real frustration case** is the player who never presses Close up: Friday comes every 28 duels. Mitigations:
  the greyed rows always say "Close up after a duel to move the day on"; the first Close up is taught in the `calendar`
  scene; Tag Night's opening (likely mid-week) shows the countdown in days.
- **Losing on Friday** can't cost Tag Night: the hold keeps Friday open until the cup is finished or the player leaves.
- **A Friday already full** (4 duels played before starting Tag Night): Tag Night can't start that Friday. The chip warns
  on any Friday before the 4th duel ("Tag Night is tonight: start it before closing"). Owner decision 8 offers the
  alternative (day-only events can start until the sign turns, whatever the count).
- **Nothing required to finish the campaign** (any circuit, Gus's lessons, the bounty board, Library cups, the Every Era
  final, the Gauntlet) is day-only, and the parser refuses an `only:` line that would make one so.

## 10. Risks, cuts, the first cut

**Risks.**
1. **The week feels like a chore** if the player must manage days. Kept small: one chip, one button, no modal, nothing
   lost that was earned.
2. **Close up as a skip loop.** Covered by the per-duel ceiling and the no-concession rule; `--arbitrage` must prove it.
3. **The hold** keeps a day open while a day-only event is unfinished; a player could stretch a Friday. The only gain is
   an easier Friday daily. Acceptable.
4. **Two kinds of "finish later"** (paid events any day, Tag Night next Friday) is one rule more than ideal. If it
   confuses testers, make Tag Night "finish any day" too (owner decision 8).
5. **The shop changing under the player mid-day** (a circuit cleared opens a year): the saved pick covers it.
6. **The Career's numbers** assumed 30-duel weeks; the per-duel ceiling must be sized before day and week prizes ship.
7. **Save-scumming by backup copies** of the save file is out of scope (as for every rotation today).

**Cut first, in order:** Kit's Friday tag table, the Trade Night and Scouting Night features (keep their names), the
Tournament Pack, visitors, Gus's Pick discount (keep the pick as a featured row), then the week page (keep the chip and
tooltip). **Never cut:** the clock and its rules, Close up, Tag Night on Fridays, determinism.

**The first cut (ships something good quickly):**
- The clock: `GameCalendar`, `calendar.txt` with the seven `day:` lines and rules, the save lines, `Running = true`, the
  Career's 10 dailies and 5 weeklies switched on with the per-duel ceiling.
- The day chip with pips, Close up and its tooltip; the day-turn flip and one line; the `calendar` scene.
- Gus's Pick, featured with its reason (discount if the Economy pass is ready).
- Day-only: Card Shop Tag Night (Fri) and Baz's brackets (Fri), with greyed `Fridays · in N days` rows and the hold.
- Weekday shop lines: a `dayturn` pool and 2 footer lines a day.
- Harness: `--calendar-test` (determinism, no advance without a counted duel, concessions don't tick, the hold, old save
  starts Friday, NG+ keeps the day) and the `--arbitrage` checks of 5.3.
- **Later:** The Week page, the Tournament Pack, visitors, the Season and Capsule hooks, secrets on `on:<day>`.

## 11. Owner decisions (recommendation first; the default I assumed is the first option)

1. **How a day ends.** **C: a day holds 4 counted duels and turns on its own; Close up ends it early once you've played
   one counted duel that day; no free skip** / A: duels only, no Close up / B: a free "rest until tomorrow" / D: Close up
   costs DP. Default: C (answers both views, 3.1).
2. **Day length.** **4 counted duels** / 3 (Fridays come sooner; Friday Lights' 3 wins gets harder) / 5.
3. **The economy guard.** **A per-duel ceiling on day and week prizes, with Gus's tab for any excess** / keep the flat
   weekly cap and drop Close up. Default: the first (the Economy Designer sets the amount).
4. **What is day-only.** **Tag Night and Baz's brackets on Friday, the Tournament Pack on Saturday, the Season's weekend
   events on Saturday and Sunday** / also Locals on Saturday / only Tag Night.
5. **The Back Alley.** **Brackets Friday-only; tables, van and Orvel open every night, Friday featured** / the whole
   alley on Fridays (as the story reads; starves its fans) / the alley untouched.
6. **Start days.** **New saves on Wednesday (first Friday on day 3), old saves on Friday** / both on Monday.
7. **The first day.** **Lasts through the Beginner Circuit, the calendar introduced at its first turn** / normal from
   minute one.
8. **Finishing day-only events.** **Start on its day; the day stays open while you're in it; if you close up, a paid
   event finishes any day and Tag Night resumes next Friday** / anything started finishes any day / day-only events can
   start any time before the sign turns, whatever the count.
9. **Off-day display.** **Greyed with "Fridays · in 2 days"; products appear only on their day with a teaser the day
   before** / hidden entirely.
10. **Gus's Pick.** **A featured set each day with a small discount on single packs** / featured, no discount / none.
