# Daytime and the Weekend Cup: reality check, 2026-12-02

The concept under test: `docs/dev/DAYTIME-CONCEPT-2026-12-02.md`. Read against the code in this checkout (calendar Stage 2
part built: see assumption 5). Mechanics and rules only; prices are the Economy Designer's. Nothing was built or run.

**Verdict: NEEDS WORK.** The slot idea itself (slot = `Spent`) is sound and cheap. Overtime has no job under the held-day
rule already in the code, the Midnight Open's Late gate breaks the calendar file and is bypassable, and the Weekend Cup
collides with "one bracket at a time", New Game+ and its own opening rule.

Severity count: 5 high, 7 medium, 6 low.

## Findings, most serious first

### 1. HIGH: Overtime has no job, and paying for it during a hold buys nothing (CONFIRMED)

**Section:** A.4 (and the examples in A.4's last paragraph).

**Evidence:** `GameCalendar.cs:266-283` (`Count`: a single duel is `Spent++` and nothing else), `GameCalendar.cs:311-324`
(`TurnIfDue`: no turn while `Holding`), `GameCalendar.cs:285` (`Holds`: today's event, under `event-duels`, still in
progress). `CALENDAR-SPEC` decision 25 (uncommitted, this checkout): "single duels may run past the day's 4 time while an
event holds it". `CampaignState.Calendar.cs:123-130` (`CostOverflows` only colours the cost line; nothing refuses a start).

**Failure:**
- While any event holds the day, the player can already play as many single duels as they like; the day cannot turn.
  The concept explicitly allows buying Overtime during a hold ("so when the event lets go you have a duel left"). The
  player pays DP for a duel they could have played free a minute earlier. That is a DP sink that sells nothing.
- The three uses A.4 names do not exist: "one more Tag Night match before Saturday" (Tag Night holds Friday until the cup
  is cleared, decision 6: its matches never need time), "the daily's second duel" (at `Spent` 3 the day still has 1 unit,
  and at `Spent` 4 with nothing holding the day has already turned inside the result), "one more seat before the Weekend
  Cup" (the cup's rounds hold Saturday too).
- Any event can be started at Late whatever its cost (3.2 overflow), and once its first duel is played and you are still
  in, it holds the day: an informed player gets unlimited duels for free; Overtime only taxes the uninformed.
- A.4's "Overtime adds at most one counted duel a day" is false: buy at `Spent` 3, play a single (`Spent` 4, 1 left),
  then start a Library cup: `Spent` 7 and up to 8 more counted duels under its hold. Economy question 6's "35 time a week"
  bounds time, not duels.

**Rule missing:** what Overtime buys that a hold does not already give, or whether Overtime exists at all while
decision 25 stands.

### 2. HIGH: The Midnight Open's Late-only line turns the whole calendar off, and the gate is bypassable (CONFIRMED)

**Section:** A.2, A.7.

**Evidence:** `CalendarSchedule.cs:257-264` (`Weekdays`: "unknown weekday" for anything `ParseWeekday` rejects);
`GameCalendar.cs:435-441` (`ParseWeekday` knows only mon..sun); `CampaignState.Calendar.cs:228-233` (any problem: "the
calendar is off"). `Brackets.cs:572-580` (`EnterAlley`: DP and `profile.Bracket` set on entry, before any duel);
`CalendarEvents.cs:63-64` (`InProgress` for a bracket: you are still in). `src/Ygo.Harness/CalendarTest.cs:238` asserts
`midnight-open` costs 3.

**Failure:**
- The proposed data line `event: midnight-open | bracket:midnight | 1 | late` with today's parser is one problem, and one
  problem switches the calendar off for every player: no time, no Pick, no Tournament Pack, no challenges. "Names never
  collide" is true but the parser does not take slot ids at all; this needs a code change plus a `Check` rule, and
  `--calendar-test` step 238 fails as written.
- The gate checks entry only, and "an entered Midnight Open is never gated". Enter at Late (cost 1 is not even paid until
  a counted duel), Close up, and play the whole 16-seat bracket from tomorrow Morning at cost 1. The Open goes from 3 time
  for up to 6 duels to 1 time for up to 6 duels, any slot. The rule meant to make it "the night's last thing" makes it the
  cheapest event in the game, at any hour.

**Rule missing:** whether the slot gate applies per day's first duel (not per entry), and whether a resumed Open costs 1.

### 3. HIGH: The Weekend Cup collides with "one bracket at a time", and the bracket code is elimination-only (CONFIRMED)

**Section:** B.1, B.3, B.7, sample week C.

**Evidence:** `Brackets.cs:271-272` ("One bracket runs at a time, of any kind (`Profile.Bracket`)"),
`Brackets.cs:464-465` and `495-496` (`EnterBlocked`: "<name> running"). `Brackets.cs:30-36` and `Bracket.Pair` (slots
in a fixed elimination tree), `Brackets.cs:311` (`OrderFor`: anything not 16 gets the 8-seat order, so a 4-seat cut is
seeded wrong), `Brackets.cs:1008` (the save line is one bracket).

**Failure:**
- If the cup lives in `Profile.Bracket`, a player who makes the cut holds it from Saturday round 3 to Sunday's final.
  B.1 says Saturday's Late "is left for Last call, an alley table or the Midnight Open": the Open is blocked ("Weekend Cup
  running"), and so are Locals, the Alley Brawl and the Invitational on Sunday. A Midnight Open left open on Friday
  (Close up mid-bracket) blocks Saturday's cup entry.
- If the cup gets its own slot, every place that reads `Profile.Bracket` (`CalendarEvents.InProgress`, `RoadPlay.Blocked`
  `RoadPlay.cs:41`, `LiveDuels`, the settle-at-load paths, Weekend Table's mode) needs a second path and a new save line.
- Pairing by record, standings and a 4-seat cut are not "Locals' code": none of `Bracket`'s tree, `Placement`,
  `PlacementText` or the save format fits.

**Rule missing:** which of the two, said in the concept, because it decides what the player can do on Saturday night.

### 4. HIGH: Divisions are empty when the cup opens, and again after New Game+ (CONFIRMED)

**Section:** B.1 "Divisions", B.2, B.3 "New Game+ mid-cup", B.6.

**Evidence:** `campaign/circuits.txt:43-98` (the Beginner band is four circuits: Beginner Circuit, Rookie Cup, Town
Tournament, Regional Qualifier). `Profile.cs:2451-2452` (`IsCleared` reads `MatchWins`), `Profile.cs:1163-1176`
(`NewGamePlus` clears `MatchWins`).

**Failure:**
- The cup opens "the first Saturday after the Rookie Cup", but a division is "every band you have cleared". On that
  Saturday no band is cleared (Town Tournament and Regional Qualifier remain), so there is no room to enter. B.2's "a
  player who just cleared the Beginner Circuit and the Rookie Cup meets Beginner faces" contradicts B.1.
- New Game+ clears `MatchWins`, so `IsCleared` is false for every circuit: a champion loses every division and every
  "deck you have already beaten in that division's circuit matches" at the start of each lap. B.1's "a champion can enter
  the hardest room" fails exactly for champions. B.6's opening ("after the Rookie Cup") also re-locks unless it is a
  sticky `Seen` key.

**Rule missing:** what "cleared" and "beaten" read (ever, in any cycle, or this lap) and that the opening is sticky.

### 5. HIGH: The cup's pay rule invites a DP-positive loop (CONFIRMED in the text)

**Section:** B.4 first bullet, B.1 "you pick the room".

**Evidence:** B.4: "placement DP below the fee for every place but the title, as Locals is (1,000 in, 900 for the
title)". Locals' title pays below its fee: `Brackets.cs:288-291` (`LocalsEntry` 1000, `LocalsPay` 900 first).

**Failure:** the sentence allows a title above the fee, while the player chooses the room and the room is drawn from
decks they have already beaten. A strong player enters the Beginner room every week against decks rated far below theirs
(`Brackets.Odds` clamps at 0.97 a duel), and a title that pays more than the fee plus Tournament Packs is positive
expected DP. The claim "the cup is a net DP sink" holds only if every placement, title included, pays below the fee;
the precedent it cites already does that.

**Rule missing:** "every placement pays below the division's fee" (or a cap on dropping to rooms far below your band).
Pricing is the Economy Designer's; the structure has to forbid the loop first.

### 6. MEDIUM: Close up, a skipped Sunday and Saturday forfeits have no place to happen (CONFIRMED)

**Section:** B.3 (Close up rows, "skip Sunday", "a week without Saturday play").

**Evidence:** `GameCalendar.cs:326-344` (`Turn`: clears today's events, raises `DayStarted`, settles nothing),
`GameCalendar.cs:366-377` (`CloseUpPrompt`: "It picks up next <day>" / "picks up on a later day"),
`CampaignState.Calendar.cs:209-217` (the only `DayStarted` subscriber: challenges, Pick, a scene).

**Failure:** today every event survives Close up and resumes later. The cup needs the opposite: Saturday's unplayed rounds
become losses at the turn, and Sunday's no-show is settled at the Sunday-to-Monday turn (or at load if the turn happened
in a path that never reaches the UI). Nothing does that, so a cup left at "made the cut" stays open into next week, and
"one entry a week" (plus finding 3's single slot) blocks the next Saturday. Close up's prompt would tell the player the
rounds "pick up next Saturday", which is false under B.3. Turns happen in four places (a result, Close up, load, after New
Game+); the settle has to run in all four.

### 7. MEDIUM: The slot is read at the wrong moment for results, and First Light can be re-taken (CONFIRMED)

**Section:** 0 ("checks the slot when it starts"), A.2 First Light, D secrets hooks.

**Evidence:** `GameCalendar.cs:266-283` and `CALENDAR-SPEC` trap 13.5 ("Spend first, turn last"): the Scorebook pass runs
after `Count`. `GameCalendar.cs:257` (`Counts`: Conceded and Left never count, so they never spend).
`SECRETS-SPEC` K13 (the result's Scorebook pass reads the calendar).

**Failure:**
- A duel started in the Evening (`Spent` 2) is already `Spent` 3 when its result reaches the Scorebook, so an
  `at:late` hook ("a Late win") fires for an Evening duel, and an `at:morning` hook never fires for any counted duel.
  The start slot has to be stamped on the live duel (`LiveDuel` / `Bracket.LiveMatch` / the alley's own) and read back.
- First Light is "your first single counted duel started in the Morning, once a day". A conceded duel or a quit (`Left`)
  spends nothing, so the slot stays Morning and the "first counted duel" has not happened: First Light comes back on every
  retry. The once-a-day mark has to be taken when the toss is called, not when the duel counts.

### 8. MEDIUM: Late can be skipped outright, and day 0 can open in Late (CONFIRMED)

**Section:** 0 ("Nothing is skipped by surprise"), 0.1 ("a long night, not a lost one"), A.3 "When", A.6.

**Evidence:** `GameCalendar.cs:277` (an event's cost lands at its first counted duel), `CalendarEvents.cs:61-64`
(a bracket stops holding when you are knocked out), `GameCalendar.cs:311-324` (turn at that same result),
`GameCalendar.cs:315-319` (the first day ends by flag, without a turn).

**Failure:**
- Start Locals, the Alley Brawl or a Tag Cup in the Evening (`Spent` 2), lose the first match of a bracket: `Spent` 4,
  nothing holds, the day turns inside that result. The chip goes Evening to tomorrow's Morning; Late, Last call and
  Overtime never existed that day. Same for the Invitational (3) from the Afternoon.
- New save: the Beginner Circuit is 3 matches (`circuits.txt:49-51`). Three straight wins make `Spent` 3, the first day
  ends at that result without a turn, and day 0 continues as an ordinary day in Late. The concept hides slots "on the
  first day" and gates First Light and Overtime on it, but does not say whether "the first day" is the `FirstDay` flag or
  `Day == 0`; A.6's "first slot change after the first day" can be Late on day 0.

### 9. MEDIUM: First Light turns a luck secret into a routine (PLAUSIBLE: the secret is designed, not built)

**Section:** A.2 First Light; `SECRETS-SPEC` 23 "After You" and K9 `choosesecond`.

**Evidence:** `SECRETS-SPEC-2026-12-01.md:259` ("Win ten times after winning the toss and choosing to go second"),
`:448` (K9: "you chose (toss won, or best-of-three loser) and chose second", set from `DuelController.Toss`).
`DuelController.Toss.cs:57-66` (the toss winner comes from the duel seed; `leftChooses` overrides it).

**Failure:** First Light calls the toss through the same chooser. If it counts as "won the toss", After You becomes ten
mornings of "call second"; if it doesn't, the Toss code must tell the two apart. Neither spec says. (Other fixed or
advised tosses do not collide: Road calls are excluded, best-of-three games 2-3 are bracket-only and excluded, and
`toss-advice.txt` only writes a hint, `DuelController.Toss.cs:82`.)

### 10. MEDIUM: Last call's card floors are circular, and its pools can leak past the shop's era (CONFIRMED / PLAUSIBLE)

**Section:** A.3 "One short", "Unmarked bag", "Binder page", "Why it can never be DP-positive" point 2.

**Evidence:** `Profile.cs:428` (`SellPrice = min(Value/4, Paid/2)`), `GradeEconomy.cs:194` (grading sells through the
same `SellPrice`). `DeckAccess.cs:182`, `GradeEconomy.cs:282` (`EraLimited` binds buys to the shop year).
`CALENDAR-SPEC` trap 13.11 (tournament sets are not in the catalog).

**Failure:**
- "Costs at least what selling that copy at once returns": a bought copy's sell price is capped by half of what was paid,
  so any price, even 1 DP, satisfies the floor. It is never DP-positive (the `Paid/2` cap already guarantees that), but
  the floor bounds nothing. It has to be written against `Value/4` (or the shop's own single price), not the copy's sell.
- "One short" reads saved decks. A deck can name any card; saving a one-card deck names the card you want. With no rule
  on where the card may come from, Last call can sell cards from sets newer than the shop year, under the historic
  challenge (`EraLimited`), or from tournament and import shelves that are deliberately outside the catalog. Same for
  the bag and binder page's "whole back catalog".
- "Changes as your decks do" contradicts "fixed at the day's start and saved": say which (a snapshot at the turn).

### 11. MEDIUM: Overtime buys challenge payouts, not a duel (CONFIRMED)

**Section:** A.4 minimums row, price row.

**Evidence:** `CampaignState.Calendar.cs:306-319` (Close up's forfeit: "met but need N more duels this week to pay"),
`accomplishments.txt` dailies 100-200 DP and weeklies 300-600 (`big-week` 600).

**Failure:** on a week's last day in Late, a held weekly that needs one more counted duel pays 300-600 DP. Overtime priced
at "one average duel's DP" sells that payout. Not DP-positive by itself (the week cap holds), but the price anchor is
wrong and the concept's "never pays more the less you play" is untested against it. (Finding 1 makes the cheaper route a
free event hold.) **Rule missing:** whether an Overtime duel counts toward the minimums.

### 12. MEDIUM: "The Season is a second block, not a redesign" is overstated (CONFIRMED from the spec)

**Section:** B.7.

**Evidence:** `SEASON-SPEC-2026-11-30.md:75-79` (four rounds by points, dropping between rounds, "the lowest-ranked CPU
without a bye gets one", tiebreakers: "the cut often turns on them"), `:56` (a Wild Card extra weekend), `:62` (Season
Points), `:225-266` (zero per-duel pay), `:247` (Stage 7 takes about 21 seasons), `:293` (unlocks when the Library opens).

**Failure:**
- The block has no fields for drops, byes, Season Points, the Wild Card or the Regional's bo3 semis; the cup's
  "you never leave before round 3, no byes" is the opposite rule.
- Tying Season weekends to calendar Saturdays (one weekend event a week) makes a season at least 5 in-game weeks, and
  Stage 7's ~21 seasons about 105 in-game weeks, each needing at least 7 days of play or Close up. The Season had no
  calendar gate; this adds one to a mode that was designed without it. That is the owner's call, not a seam detail.

### 13. LOW: The slot table only works at `day-time 4` (CONFIRMED)

**Section:** 0 ("The mapping is data, so a changed `day-time` keeps working").

**Evidence:** `campaign/calendar.txt:4` (`day-time` 2-8), `CalendarChip.cs:66` (four pips hard-coded).

**Failure:** at `day-time` 2 or 3, `Spent` 3 is never reached without a hold, so Late, Last call, Overtime and the
Midnight Open's entry never happen. At 8, Late is five units. The chip draws 4 pips whatever the rule, and Overtime's
"5 pips" needs a chip change. **Rule missing:** a `Check` that the slot lines fit `day-time`.

### 14. LOW: The early Beginner room is thin and repeats faces (CONFIRMED)

**Section:** B.2.

**Evidence:** `campaign/circuits.txt:49-65`: after the Beginner Circuit and the Rookie Cup the player has beaten 6
(character, deck) pairs from 4 characters (Ryo x2, Brask x2, Gus, Tink). The band's full list adds 5 more decks and 2
characters (Vera, Hollis). `circuits.txt:395-399`: the Gauntlet is one circuit of 4 matches.

**Failure:** 7 seats from 6 beaten decks means a seat from an unbeaten deck (so not "decks you've already beaten") and
the same character sitting twice at one table (Ryo with Classic and Warriors). Not a lockout; the concept should say
duplicates are allowed or seat by deck with a second name.

### 15. LOW: Some character hooks are wrong (CONFIRMED)

**Section:** A.1.

**Evidence:** `SECRETS-SPEC:216-226, 299, 322` (S5's "old stories" are duel secrets: `fortress`, `first-page`,
`four-hours`, `throwback`); `SECRETS-SPEC:1284` (footer: "Wren and Ines were both in today"). `story.txt:446` (Kit's
"I'm here every Friday anyway" is a story line, not the profile); `personalities/mika.profile:13` ("streamer-type"; the
night stream is new); `NO-LIMITS-STORY-2026-11-02.md:962` (Moth: "Lantern's up most Fridays").

**Failure:** Wren's Afternoon lines are not "the ones secrets count", so no secret is locked by hours (good), but the
secret footer that says Wren and Ines were in can now play in the Morning or Evening when the concept says they are not.
Moth's own line ties the lantern to Fridays, not to Evening and Late. All named characters exist with the quoted titles.

### 16. LOW: Fear of missing out, small but real (CONFIRMED in the text)

**Section:** A.2, A.3, B.4.

**Failure:** Last call is a daily vanishing deal shown on a timer of play; the board posts a CPU winner for every week you
did not enter (a visible record of absence); First Light rewards a fixed habit (hardest match first). Each is mild and the
concept names some; the board is the one not mitigated (it could list only weeks you entered).

### 17. LOW: Tournament Pack prizes paid on Sunday may be a different set (PLAUSIBLE)

**Section:** B.4, B.5.

**Evidence:** `CampaignState.Calendar.cs:52-66` (`TournamentShelf.For(ShopYear)`; the shop year moves with level).

**Failure:** "This Saturday's set" paid at Sunday's final reads Sunday's shop year; a level-up in between changes the set.
Stamp the set at entry.

### 18. LOW: The map grade is a tint, not a grade (CONFIRMED)

**Section:** A.5.

**Evidence:** `CampaignScreen.cs:1457-1466` (each band is one `RawImage`; `paint.color` already dims locked bands).

**Failure:** a multiply tint can cool, warm and darken, not lighten ("pale" Morning) or add a "warm glow"; it must also
compose with the locked-band grey and with mod maps. An overlay image per band does it. The 0.6 s crossfade "when the
slot changes on screen" never plays on the map: slots change inside results, off the campaign screen.

## Assumptions: verdicts

1. **A second event can start while another holds the day: HOLDS.** Nothing in `GameCalendar` or the UI refuses a start
   while holding (only Tag Cups' weekday gate, `CampaignState.Calendar.cs:136-141`); a Road run active does not block a
   bracket entry (`Brackets.cs:462, 493` check only a live road duel, `LiveDuels.cs:65`). The limit is elsewhere: one
   bracket at a time (finding 3).
2. **The map can be colour-graded: HOLDS, with an overlay.** `art/map/<band>.jpg` per band, one `RawImage` each, mods
   first (`CampaignScreen.cs:1542-1563`). A multiply tint is not enough for the four looks (finding 18).
3. **Bracket odds can settle by-record rounds: PARTLY.** `Brackets.Odds(eloA, eloB)`, `Coin(seed, m)` and `SeriesOdds`
   are pure functions and fit any pairing (`Brackets.cs:614-646`); `Bracket`, `CoinSide`, `SimulateRound`, placement
   and the save line are elimination-only, and a 4-seat cut gets the wrong seed order (`Brackets.cs:311`). The Season
   spec already budgets a shared Swiss engine (~350 lines, `SEASON-SPEC:285`). Also verified: bracket duels pay no DP
   per duel, only placement (`Brackets.cs` `RecordYours` summary).
4. **Calling the toss outside the Road: HOLDS, little work.** `CoinToss(..., leftChooses: true)` already makes the left
   side the chooser (`DuelController.Toss.cs:57-66`); every single-duel mode calls `CoinToss` (circuit, guests
   `DuelController.Guests.cs:179,204`, Ladder `DuelController.Ladder.cs:107`, alley `DuelController.Alley.cs:384`).
   The once-a-day mark and the secret interplay are the work (findings 7, 9).
5. **Calendar Stage 2 in the tree: PART BUILT.** Committed: engine, data (10 dailies, 5 weeklies, `daily-min`,
   `weekly-min`, `week-cap`) and harness (`5feda94`, `2278920`, `dcbfd9e`). Uncommitted in this checkout: Unity screens
   and checks, `GameCalendar.cs` and `Accomplishments.cs` load fixes, and spec decision 25 (the held day). Decision 25 is
   the rule finding 1 rests on; if the owner changes it, finding 1 changes.

## What holds up

- Slot = `Spent`, no migration: an old save mid-day opens in the right slot; quit and reload, concessions and New Game+
  keep `Spent` as is (`CalendarState.ReadLine`, `GameCalendar.AfterNewGamePlus`).
- Last call fixed by `Seed(salt)` per day and saved cannot be re-rolled by reloading (`GameCalendar.cs:379`).
- Friday Tag Night cannot hold into Saturday: a hold blocks the turn, and only Close up ends the day (it then resumes next
  Friday). No clash with the cup.
- Sunday has room: the cut (2) plus the hidden Old Timers' Night (2, `SECRETS-SPEC:601`); By the Window still fits as a
  single during a hold.
- 8 seats, 3 rounds, strict pairing by record, draws replayed, forfeits scored as opponent wins: exactly one 3-0, three
  2-1, three 1-2, one 0-3, and a no-rematch pairing always exists (round 3: the two 2-0s never met; the 1-1s split as
  the two round-2 high-table losers and the two low-table winners). "Win 2 of 3 and you're in" is exact.
- No CPU is weakened anywhere; rooms change only by deck; Last call never buys from the player; every DP move named is a
  `Spend` or `Earn`; no real people or places; no card art; every named character exists with the quoted title.

## Questions only the owner can answer

1. With decision 25 (free singles during a hold), does Overtime stay? If yes, what may it buy that a hold does not?
2. The Midnight Open at Late: gate the entry only, or each day's first duel of it? And does a resumed Open cost 1?
3. The Weekend Cup: its own save slot beside `Profile.Bracket`, or one bracket at a time (no brackets while you hold a
   cut)?
4. Divisions and "beaten decks": ever, in any cycle, or this lap? (Decides what a champion sees after New Game+.)
5. May any cup placement pay above its fee? (The concept's sentence allows the title to.)
6. Should the Regional Season be tied to calendar Saturdays at all, given ~21 seasons to Stage 7?
7. Does a First Light call count as "won the toss" for After You?
