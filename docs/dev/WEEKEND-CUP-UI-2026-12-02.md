# The Weekend Cup's screens: layout and words (UI design, 2026-12-02)

Stage D3, part E3 of [DAYTIME-SPEC-2026-12-02.md](DAYTIME-SPEC-2026-12-02.md) (the spec): its brief is 13.3, the rules are
1.3, 6, 9 and 14. This page fixes every box, role and string of the cup's screens so the Unity builder makes no design
choice. Design only: no code was changed. Where the spec and the code disagree the code wins; section 11 lists each case.

Read for this page, and the source of every "today" statement: `CampaignScreen.cs` (the day strip 2702-3030, the status
line 360), `CalendarChip.cs`, `BracketScreen.cs` (the frame 256-330, the situation line 354-395, the buttons 397-432, the
slot 455-531, the plaque and ladder 577-618, the entry dialog 626-769 and the alley's 802-939), `DuelController.Brackets.cs`
(`EntryDayCost` 47-73), `GameCalendar.cs` (`CostText` 542-562, `StartBlocked` 532-540, `CloseUpPrompt` 509-523),
`CampaignState.Calendar.cs` (`CloseUpForfeit` 429-455, `SinceLastNote` 88-118), `ShopScreen.cs` (`LastCallPack` 714-738,
`OpenPrize` 2752-2797, `OpenRecipePack` 2977-3002), `AlbumScreen.cs` (tabs 406-425), `DeckEditor.cs` (toolbar 864-911,
`Delete` 2158-2169), `UiTheme.cs`, `Ui.cs` (`BoxButton`, `OneLine`), `campaign/weekend.txt`, `campaign/circuits.txt`,
`campaign/library.txt`, `personalities/`, `decks/`.

---

## 0. Conventions

- **Boxes** are `x, y, w, h` in layout units of the 1920x1080 root (`Ui.Box`, top-left origin). A box inside another is
  local to it. At 1280x720 the whole canvas scales by 0.667 (`CanvasScaler` Expand); no box moves.
- **Type roles** (`UiTheme.RoleSizes`): Caption 14, Small 16, Body 18, Label 20, Subhead 22, Heading 26, Title 34.
  Faces: Caption and Subhead Barlow SemiBold; Small and Body Barlow Regular; Label and Heading Barlow Condensed SemiBold;
  Title Barlow Condensed Bold. "strong" is `Typography.Strong`. Floor: `UiTheme.Floor` = 14.
- **Fit words.** "OneLine" = `Ui.OneLine(text, UiTheme.Floor)`: the role's size, shrinking one step at a time to 14, then
  cut with "…". "best fit" = `resizeTextForBestFit`, min `UiTheme.Floor`, max the role's size. Nothing in a row wraps. A
  cut text gets a `TipOnHover` with the whole string.
- **Measured** widths come from the game's own font files (advance widths, no kerning), the method of
  REWARDS-UI-2026-11-30 section 0 (its three examples re-measure to the same pixel). Symbols (▶ ♛ ● ▲ ▼) come from the
  Noto Sans Symbols 2 fallback and are not in these widths; each row that has one keeps 20 px spare.
- **Colours** are theme roles of `UiTheme.Current` (`T.Gold`, `T.RowSelected`, ...), taken at the top of each Build.
  The cup is Gus's: never `AlleyMaterials`, whatever theme is current.
- **Numbers** use `N0` with the invariant culture ("1,350 DP"), as the strip does.
- **Plurals:** "1 Tournament Pack", "2 Tournament Packs"; "a Card Token" / "+1 Card Token" as the bracket code writes them.
- **Placements** in words: `1st`, `2nd`, `3rd-4th`, `5th-7th`, `8th` (board placement 0-4). The pay table's first row is
  `♛ Champion`, as every prize ladder in the game.
- **Never in a player-facing string:** "Swiss", any real organiser's or format's name, "don't miss", countdowns other than
  the game's existing neutral `Saturdays · in 3 days`.

---

## 1. The `Weekend Cup` button on the day strip

### 1.1 Where it sits

The strip today (`CampaignScreen.cs` 2702-2916): the chip at `DayStripX` 1486, y 1020, 260x46; Close up at 1760, 120x46;
Overtime (while buyable) at 1526, 220x46, with the chip moved to 1252; the status line and the day note end 14 short of
the chip. The cup's button goes 14 left of the chip, and the status line and the note end 14 short of **the cup's button**
while it shows.

| Strip state | Cup button | Chip | Overtime | Close up | Status line and note |
|---|---|---|---|---|---|
| No cup button, no Overtime (today) | — | 1486 | — | 1760 | 40 to 1472 (w 1432) |
| No cup button, Overtime (today, D2) | — | 1252 | 1526 | 1760 | 40 to 1238 (w 1198) |
| **Cup button, no Overtime** | **1292, 1020, 180x46** | 1486 | — | 1760 | **40 to 1278 (w 1238)** |
| **Cup button and Overtime** | **1058, 1020, 180x46** | 1252 | 1526 | 1760 | **40 to 1044 (w 1004)** |

- `cupX = chipX - 14 - 180` (1292 or 1058). `LayDayStrip` gains the cup: `left = cupShown ? cupX : chipX`; the note is
  `left - 14 - 40` wide, its text box that minus 90, its OK at `width - 66`; `_status` the same width.
- **It fits.** 180 fits beside chip + Overtime + Close up at every size: the widest strip runs 1058 to 1880 with 14 px
  gaps, and the left part keeps 1004 px. What gives is the status line and the note (section 7.4 proves the note's worst
  text still fits). At 1280x720 the layout is the same in layout units (scale 0.667); nothing collides.
- **Built** with the strip (`BuildDayStrip`), hidden until shown: `Ui.BoxButton(_root, cupX, 1020, 180, 46, label,
  CupClicked, TextRole.Label)`, fill `T.Button`, name `WeekendCupButton`, label OneLine with min `Size(Small)` 16 then
  cut (Overtime's rule). Never a two-click button: it only opens the screen, so it needs no "Sure?" (trap: the strip's
  confirms live in the note). A press on it while Close up or Overtime is armed is the "next action" and disarms them,
  as any click on the screen does today.

### 1.2 When it shows

`_state.Cup != null && _state.CupShownToday()` (Saturday or Sunday with the cup open, an unfinished entry of yours, or
packs owed). Not on the first day. Never while the calendar is off (`Cup` is null then).

| Day and state | Shown | Label | Gold underline | Packs badge | Tooltip (`TipOnHover`, Title `Weekend Cup`) |
|---|---|---|---|---|---|
| Friday, cup open | no | | | | The chip's tooltip gains one line: "Tomorrow: the Weekend Cup at Gus's." |
| Saturday, cup open, not entered | yes | `Weekend Cup` | no | if owed | "Saturday: three rounds, best of one. Win 2 of 3 and you're in Sunday's top four. Pick a room and one of your decks." |
| Saturday, entered, a round of yours to play | yes | `Weekend Cup · 1-0` (your record; `0-0` before round 1) | yes | if owed | "Round 2 of 3 · your table: Tink (Gadgets)." |
| Saturday, rounds done, in the cut | yes | `Weekend Cup · 2-1` | no | yes | "2-1: into Sunday's top four." |
| Saturday, rounds done, out | yes | `Weekend Cup · 1-2` | no | if owed | "1-2: 5th-7th. The top four plays Sunday." |
| Sunday, in the cut, your semi to play | yes | `Weekend Cup · Semi` | yes | if owed | "Your semi-final: Kit (Swordsouls), best of one." |
| Sunday, in the cut, your final to play | yes | `Weekend Cup · Final` | yes | if owed | "Your final, game 2 (best of three, 1-0): Kit (Swordsouls)." |
| Sunday, finished (title, 2nd, 3rd-4th) | yes | `Weekend Cup` | no | if owed | "This week: 2nd in the Novice room." |
| Sunday, entered, out of the cut | yes | `Weekend Cup` | no | if owed | "The top four plays today. You finished 5th-7th on Saturday." |
| Sunday, not entered | yes | `Weekend Cup` | no | if owed | "The Weekend Cup runs on Saturdays, the top four on Sundays." |
| Any other day, packs owed | yes | `Weekend Cup` | no | yes | (only the packs line) |
| Saturday, cup not open (too early) | no | | | | The chip's tooltip gains: "Gus's Weekend Cup opens after you clear the Rookie Cup." (`opens:`'s circuit name) |
| Calendar off, first day | no | | | | |

- **Tooltip packs line**, added under any body above while packs are owed: "2 Tournament Packs at the counter: open them on
  the cup's screen." (1: "1 Tournament Pack at the counter: ...").
- **Gold underline** (a duel of yours waits today): `Ui.Box(button, 0, 43, 180, 3)`, `T.Highlight`, no raycast (the
  Album's picked-tab bar). It says "your move", nothing more: no pulse, no count.
- **Packs badge**: the chip's NEW DAY tag look. `Ui.Box(button, 106, -14, 74, 22)`, fill `T.Deep`, text Caption strong
  `T.Gold`, centred: `2 PACKS`, `1 PACK`, `99+ PACKS` above 99. Widest `99+ PACKS` 67 px. It sits over the button's top
  edge (y 1006-1028), clear of the chip's NEW DAY tag (chip x + 176). No raycast.
- Labels measured at Label 20: `Weekend Cup` 96, `Weekend Cup · 0-0` 133, `Weekend Cup · Semi` 143, `Weekend Cup · Final`
  142. Room inside the button 164: all fit at 20; OneLine is only a guard.
- The chip's two new tooltip lines go after the "short Friday" lines in `ShowDayStrip` (before "In now").

---

## 2. `WeekendScreen`: the frame

A full screen, the bracket screen's frame (`BracketScreen.Refresh` 272-289): `Ui.Overlay(transform, "Weekend", 13)`
(over the campaign screen's 12, under versus, results and the shop's 14), a stretched `View`.

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Background | stretched | `T.Base` | |
| Header band | `0, 0, 1920, 90` | `T.Deep` | |
| Title | `40, 0, 900, 90` | Title, `T.Sign`, strong, `T.Title(title)`, left | `WEEKEND CUP · SATURDAY` (any day: the weekday in capitals: `WEEKEND CUP · WEDNESDAY`, 345 px) |
| Sub line | `900, 0, 980, 90` | Body, `T.TextMuted`, right, rich | `{stage}  ·  <gold>{DP} DP</gold>` (stages in 2.2). Worst 615 px |
| Tabs | `60 + i*208, 104, 200, 48` | Label; `T.TabOn` picked, `T.Button` not; a disabled tab `T.ButtonOff`, label `T.TextDim`, not interactable | `Enter`, `Rounds`, `Board` |
| Picked tab's bar | `60 + i*208, 149, 200, 3` | `T.Gold` | (the Album's tabs, `AlbumScreen.cs` 406-425) |
| View switch (Rounds only) | `1620, 104, 240, 48` | Label, `T.Button` | `The top four` / `Saturday's standings` (3.3) |
| Content | `0, 170` to `1920, 860` | per tab | sections 3-6 |
| Gus's line (Enter, Board) | `60, 868, 1800, 40` | Small: speaker `T.GoldSoft`, quote `T.Quote`, OneLine | one line of the tab's hook (`weekend:enter`, `weekend:board`), picked once per screen open |
| Situation (Rounds) | `60, 868, 1800, 56` | Label, `T.TextSoft`, rich, best fit 14-20 | 4.4 |
| Reason line (Enter) | `460, 912, 1000, 34` | Body, `T.Bad`, centred, OneLine | 3.6 |
| Back | `60, 966, 180, 56` | Label, `T.Button` | `Back` (Esc and the pad's back do the same) |
| Primary action | `760, 950, 400, 76` | Heading, `T.Primary` | `Enter · 300 DP`, `Duel: Round 2`, or `Collect 2 Tournament Packs` (one red action) |
| Scout | `1180, 960, 200, 56` | Label, `T.Button` | `Scout` (your opponent's report; only beside a Duel button) |
| Collect, secondary | `1400, 960, 460, 56` | Label, `T.Button` | `Collect 2 Tournament Packs` (5.1) |

### 2.1 The tabs by state

| State | Enter | Rounds | Board | Opens on |
|---|---|---|---|---|
| Saturday, not entered this week | on | off | on | **Enter** |
| Saturday or Sunday, entered this week | on (read-only: 3.7) | on | on | **Rounds** |
| An unfinished entry on another day (a settle pending) | on (read-only) | on | on | **Rounds** |
| Sunday, not entered | on (Enter off: `Saturdays · in 6 days`) | off | on | **Board** if it has a row, else Enter |
| Monday to Friday (opened for owed packs) | on (Enter off: `Saturdays · in 3 days`) | off | on | **Board** |

- The off Rounds tab's tooltip: "The rounds show here once you've entered."
- The screen remembers the picked tab while it is open (memory only); every open starts on the table's tab.
- Only one overlay at a time: opening the cup screen closes nothing else because the strip lives on the campaign screen,
  under it. The bracket screen (Locals, the Midnight Open) is a different overlay with its own entry points; both entry
  points can show on the same day (the cup is never `Profile.Bracket`).

### 2.2 The sub line's stage

| State | Stage text |
|---|---|
| Saturday, not entered | `Saturday: three rounds  ·  Sunday: the top four` |
| Entered, round n to play | `{Novice room}  ·  Round 2 of 3` |
| Rounds done, in the cut (Saturday) | `{Novice room}  ·  2-1, into the top four` |
| Rounds done, out | `{Novice room}  ·  1-2, 5th-7th` |
| Sunday, your semi / final to play | `{Novice room}  ·  Semi-finals` / `{Novice room}  ·  Final, best of 3` |
| Finished | `{Novice room}  ·  Finished: 2nd` |
| Not entered, Sunday or another day | `Saturdays at Gus's` |

---

## 3. The Enter tab

Three columns: the rooms, the room's eight seats, your deck and what it pays. Then the entry line, the cost line, the
reason and the Enter button.

### 3.1 Rooms (left column)

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Caption | `60, 170, 540, 26` | Small, `T.Caption` | `ROOMS` |
| Row i (open rooms only, file order) | `60, 200 + i*80, 540, 72` | fill `T.RowA` / `T.RowB` alternating; picked `T.RowSelected` and a `0, 0, 4, 72` `T.Highlight` stripe; hover `HoverStyle.Row` | |
| Name | `20, 8, 330, 30` | Body strong, `T.Text`, left, OneLine | `Beginner room` ... `Library room` (`division:` name) |
| Fee | `360, 8, 160, 30` | Body strong, `T.Gold`, right | `300 DP` |
| Second line | `20, 40, 500, 24` | Small, `T.TextFaint`, left, OneLine | `{era set name} · pays 4 packs to the winner` (4 = the division's first `packs` value) |

- Eight rows end at y 832. A closed room is not listed (no greyed rows, no "opens when"). The Beginner room is always
  there while the cup is open.
- The era set name is `TournamentShelf.For(era).Info.Name`. Without card data (no set): `Tournament Pack of {era}` and
  Enter is refused by `CupEnterBlocked`.
- Picked at open: the room of your latest board row if it is open; else the first row. A click picks (sound `click`),
  then the seats, the deck list and the pay table redraw for that room.
- Longest: `Intermediate room` 148 px strong (box 330); `Ultimate Tournament Pack 2 · pays 4 packs to the winner` 390 px
  (box 500).

### 3.2 The room's seats (middle column)

The same draw the entry will make (`Cup.Room(profile, division, week)`), you first, then the seven by seed.

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Caption | `640, 170, 620, 26` | Small, `T.Caption` | `THE ROOM · 8 SEATS` |
| Row i (0 you, 1-7 the CPUs by seed) | `640, 200 + i*50, 620, 46` | `T.RowSelected` for you, else `T.RowA` / `T.RowB` | the bracket entry dialog's row (`BracketScreen.cs` 661-677) |
| Face | `4, 3, 40, 40` | `T.Placeholder` (you) / `T.Well`; `Portraits.PlaceHead`, else the initial in Label strong `T.TextMuted` | |
| Seed | `52, 0, 44, 46` | Body strong, `T.Gold` | `#1` ... `#8` (you are `#1`, 6.3) |
| Name | `98, 0, 200, 46` | Body strong, `T.Text` (you: `You`, `T.Gold`), best fit | the character's name |
| Deck | `300, 0, 200, 46` | Small, `T.TextFaint`, OneLine | the deck's title (`DeckTitle`); your row: the deck picked in 3.3 |
| Last column | `506, 0, 106, 46` | Small, `T.TextQuiet`, right | `Elo 1,414` / `unrated`; for a seat drawn from decks you have not beaten: the tag below instead |
| New face tag | `528, 12, 84, 22` | fill `T.Inset`, Caption strong `T.InfoSoft`, centred | `new face`; tooltip: "A deck you haven't beaten in this room yet. Elo 1,414." |
| Note | `640, 606, 620, 52` | Small, `T.TextQuiet`, wraps (2 lines) | "Drawn from decks you've beaten in this room; a new face is one you haven't beaten yet. The others bring their decks as built." |
| Note 2 | `640, 662, 620, 26` | Small, `T.TextQuiet`, OneLine | "Round 1 is drawn when you enter; later rounds pair players on the same record." |

- A character seated twice stays tellable apart by the deck column ("Ryo" / `Warriors`, "Ryo" / `Dragons`); every place
  that has no deck column writes `Ryo · Warriors` (4.2, 4.3).
- A click on a CPU row opens its scouting report (the bracket slots' `ScoutClicked` pattern).
- Longest measured: name `Commander Alma Sotelo` 196 px at Body strong (box 200, fits); deck `Dark Magician Chaos Ritual`
  186 px (box 200).

### 3.3 Your deck (right column, top)

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Caption | `1300, 170, 560, 26` | Small, `T.Caption` | `YOUR DECK` |
| List viewport | `1300, 200, 560, 196` | `RectMask2D`, vertical `ScrollRect` when more than 5 rows (the campaign list's pattern) | |
| Row i | `0, i*40, 560, 36` | `T.RowA` / `T.RowB`; picked `T.RowSelected` + `0, 0, 4, 36` `T.Highlight` | |
| Deck title | `14, 0, 330, 36` | Body, `T.Text`, OneLine | your saved deck's title |
| State | `350, 0, 196, 36` | Small, right | legal: `legal here` (`T.Good`); not legal: `not legal here` (`T.BadStrong`) |

- **Which decks:** your own saved decks (no built-ins, no loaners, no rentals), legal ones first, then by title; your
  campaign deck first among the legal ones. Picked at open: the campaign deck if legal, else the first legal one.
- **A deck not legal for the room:** the row at `CanvasGroup.alpha 0.55`, title `T.TextDim`, not clickable; tooltip
  "Not legal here: {first problem's message}" (the bracket dialog's wording, e.g. "Not legal here: Dark Magician: 3
  copies, Limited (1).").
- **Empty state, no legal deck** (you have decks, none legal here): instead of the list, `1300, 200, 560, 76` `T.Well`,
  text `16, 0, 528, 76` Small `T.TextSoft`, 2 lines: "None of your decks is legal in the {Novice room}. Fix one in the
  deck editor, or pick another room." Enter is off with the reason `No legal deck for this room`.
- **Empty state, no decks of your own:** the same box: "The Weekend Cup takes your own saved decks only. Build one in the
  deck editor." Enter off: `No deck of your own yet`.

### 3.4 What it pays (right column, middle)

Every row is a total for the week, read from the division's `pay` and `packs` lists. The player sees that every place
pays less DP than the entry before paying it.

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Caption | `1300, 412, 560, 26` | Small, `T.Caption` | `WHAT IT PAYS · ENTRY 300 DP` |
| Row p (0-4) | `1300, 440 + p*40, 560, 36` | p 0 `T.GoldWash`, else `T.RowA` / `T.RowB` | |
| Place | `14, 0, 180, 36` | Body, p 0 `T.Gold`, else `T.Text` | `♛ Champion`, `2nd`, `3rd-4th`, `5th-7th`, `8th` |
| DP | `190, 0, 120, 36` | Body, `T.Gold`, right | `+250 DP` ... ; a 0: `no DP` in `T.TextDim` |
| Packs | `320, 0, 226, 36` | Body, `T.Text`, right | `4 Tournament Packs` ... `1 Tournament Pack` |
| Sweep | `1300, 644, 560, 22` | Caption, `T.GoldSoft` | "Win all three Saturday rounds: +1 Tournament Pack" (`sweep-pack`; hidden at 0) |
| First title | `1300, 668, 560, 22` | Caption, `T.GoldSoft` | "Your first title here: +1 Card Token" (only while `weekend:token:<division>` is unseen; the alley entry's wording) |
| Rule | `1300, 694, 560, 44` | Small, `T.TextSoft`, wraps (2 lines) | "5th-8th get their pack only when all three rounds were played. Every place pays less DP than the entry: the packs are the prize." |
| Sell rule | `1300, 738, 560, 22` | Small, `T.TextSoft`, OneLine | "Prize cards sell for nothing: they're for your binder and your decks." |

Beginner room as drawn: `♛ Champion +250 DP 4 Tournament Packs` / `2nd +200 DP 3 Tournament Packs` / `3rd-4th +100 DP
2 Tournament Packs` / `5th-7th +50 DP 1 Tournament Pack` / `8th no DP 1 Tournament Pack`.

### 3.5 Entry and cost lines (right column, bottom)

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Entry | `1300, 768, 560, 30` | Body, `T.Text`, rich | "Entry: <gold>300 DP</gold> (not refunded) · you have 1,234 DP" (the bracket dialog's line; worst 416 px) |
| Cost | `1300, 800, 560, 26` | Small, `T.TextMuted`; `T.Warn` when `CostOverflows(roundsEventId)`; OneLine | `_state.CostText(block.RoundsEventId)` as it stands |

The cost line reuses `CostText`'s forms unchanged: "Takes 3 of today's 4" (nothing spent), "Takes 3 of the 3 left today",
"Takes 3: today has 1 left, so the day ends when it's over" (`T.Warn`, 375 px), "Takes 3: today waits on {event}"
(another event holds the day). With the calendar off there is no cup, so no empty line case. The line is drawn by
`WeekendScreen` itself from `_state` (not by `DuelController.EntryDayCost`, which searches the bracket's canvas).

### 3.6 Enter, its off states and the reason line

- **Button:** primary slot `760, 950, 400, 76`, Heading, `T.Primary`, `Enter · 300 DP` (worst `Enter · 3,000 DP` 146 px).
  `interactable = CupEnterBlocked(division, deck) == null`. While off, the reason line `460, 912, 1000, 34` (Body,
  `T.Bad`, centred, OneLine) says why; while on, the reason line is empty.
- **No confirm.** Entry spends at the first click, as the Locals and alley entry dialogs do (`BracketScreen.cs` 719,
  753-769: one click on `Enter · 1,000 DP` spends). The tab is the confirm: it shows the price twice (button and entry
  line), "(not refunded)", and every place's pay. On success: `Sounds.Play("token")`, the state saves, the screen opens
  on Rounds with the situation of 4.4.
- **Reasons**, in the order `CupEnterBlocked` checks them, verbatim:

| Case | Reason line |
|---|---|
| The cup not open (a stale screen; normally there is no button) | `Gus's Weekend Cup opens after you clear the Rookie Cup.` |
| Not Saturday (`StartBlocked(rounds)`) | `Saturdays · in 3 days` / `Saturdays · tomorrow` / `Saturdays · in 6 days` |
| Already entered this week | `One entry a week` |
| A road duel live | `A road duel is still live.` (`LiveDuels.RoadBlocked`) |
| No deck of yours | `No deck of your own yet` |
| No legal deck for the room | `No legal deck for this room` |
| The picked deck not legal (it changed under the screen) | `{Deck} isn't legal in the {Novice room}.` |
| Too little DP | `Entry is 300 DP; you have 120.` (the brackets' form) |
| Tournament Pack data missing | `The prize packs can't be made in this build: no card data.` |

- **Not enough time today is not a block** (section 11, item 3): the cost line turns `T.Warn` and says so; Enter stays on.
- A failed click (the state moved since the draw) plays `error` and shows the engine's reason in the same line.

### 3.7 Entered this week (read-only)

Enter tab after entry: the room list shows only your room, picked, not clickable; the seats are the saved room; the deck
column shows one row, `{deck}` with `locked until you're out` (Small `T.TextQuiet`) in the state column; the pay table as
3.4; Enter is hidden; the reason line says `One entry a week` in `T.TextDim` (not `T.Bad`: nothing is wrong).

---

## 4. The Rounds tab

### 4.1 Two views

- **Standings** (Saturday's default): standings left, the rounds' tables right.
- **The top four** (Sunday's default, and Saturday once round 3 is decided): the four-seat tree.
- The switch `1620, 104, 240, 48` shows once the cut exists (round 3 decided): label `The top four` in Standings,
  `Saturday's standings` in the tree. Memory only.

### 4.2 Standings (left)

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Caption | `60, 170, 900, 26` | Small, `T.Caption` | `STANDINGS · BEFORE ROUND 1` / `· AFTER ROUND 2` / `· FINAL` |
| Column heads | `60, 198, 900, 24` | Caption, `T.Caption` | `#` at `8, 0, 40`; `DUELIST` at `106`; `DECK` at `416`; `RECORD` at `690, 0, 90` centred; `OPP. WINS` at `790, 0, 96` right |
| Row i (rank order) | `60, 226 + i*52, 900, 48` | you `T.RowSelected`; else `T.RowA` / `T.RowB` | |
| Rank | `8, 0, 26, 48` | Body strong, `T.TextMuted` (you `T.Gold`), right | `1` ... `8` |
| Moved | `36, 2, 18, 44` | Caption, centred | after a round: `▲` `T.Good` (up), `▼` `T.TextDim` (down), nothing (same). Memory: the previous round's ranks |
| Face | `58, 4, 40, 40` | as 3.2 | |
| Name | `106, 0, 300, 48` | Body strong, `T.Text` (you: `You`, `T.Gold`), best fit, then cut | |
| Deck | `416, 0, 264, 48` | Small, `T.TextFaint`, OneLine | |
| Record | `690, 0, 90, 48` | Body strong, `T.Text` (you `T.Gold`), centred | `2-1` |
| Opp. wins | `790, 0, 96, 48` | Small, `T.TextQuiet`, right | `56%` (whole percent, `Math.Round(Omw * 100)`); before round 1 `—` |
| Cut gap (round 3 decided) | rows 5-8 move down 24: `y = 226 + i*52 + 24` | | the top four stand apart |
| Cut line | `60, 445, 780, 2` | `T.Highlight` | in the gap |
| Cut label | `846, 436, 114, 20` | Caption strong, `T.GoldSoft`, right | `TOP FOUR ▲` |
| Rule | `60, 676, 900, 52` | Small, `T.TextSoft`, wraps (2 lines) | "Each round pairs players on the same record, and no one meets the same player twice. Win 2 of 3 and you're in Sunday's top four; the order only sets the seeds." |
| This week | `60, 732, 900, 26` | Small, `T.TextSoft`, OneLine, rich | "This week: entry 300 DP · paid <gold>100 DP</gold> · 2 Tournament Packs" (from round 3 on) |

- **Before round 1** the rows are in seed order (the engine's standings would order eight 0-0s by hash, which reads as
  random). From round 1 on, rank order from `CupStandings()`; rows reorder between rounds and the `▲▼` marks say who moved.
- **OPP. WINS, not "OMW%"** (section 11, item 9): plain words for the same number. Head's tooltip: "How the players you
  met have done: the share of their rounds they won, each counted at no less than 33%. It orders players on the same
  record; still level, a coin decides." Whole percents: two rows may show the same `56%` in different ranks (the next
  tiebreaks split them); the tooltip says so.
- A click on a CPU row: its scouting report.

### 4.3 The rounds' tables (right)

Per round r = 1..3, a block at `1000, y_r, 860, 172`, `y_r = 170, 356, 542`.

| Element | Box (in the block) | Role, colour | Content |
|---|---|---|---|
| Caption | `0, 0, 860, 26` | Small, `T.Caption`; the current round's `T.GoldSoft` | `ROUND 1` / `ROUND 2 · NOW` / `ROUND 3` |
| Table t (0-3) | `0, 28 + t*36, 860, 32` | `T.RowA` / `T.RowB`; your table `T.RowSelected`, with a 2 px `T.Primary` frame while it waits for your duel | |
| Table no. | `10, 0, 64, 32` | Caption, `T.TextDim` | `Table 1` |
| Side A | `80, 0, 330, 32` | Small, OneLine | `● Tink · Gadgets` |
| v | `414, 0, 32, 32` | Caption, `T.TextDim`, centred | `v` |
| Side B | `450, 0, 330, 32` | Small, OneLine | `Ryo · Warriors` |
| Result | `784, 0, 66, 32` | Caption, right | `—` (`T.TextDim`) undecided; `replay` (`T.Warn`) a drawn table being replayed |
| Not paired yet | `0, 28, 860, 32` | Small, `T.TextQuiet` | "Paired when round 2 is done." |

- A side is `{name} · {deck}`; yours `You · {deck}` in `T.Gold`. Winner: `● ` before the name, `T.Text` strong; loser
  `T.TextDim`; undecided both `T.TextFaint`. Longest CPU side `Captain Maris Deepwell · Mermail Atlantean` 295 px at Small
  (box 330); your own deck name can be longer and is cut with "…".
- After your result the round's three CPU tables are revealed one at a time (0.4 s each, `flip` at 0.6, the bracket's
  `Reveal`), then the standings redraw. Reduced motion: all at once.

### 4.4 The situation line, Saturday (Label, `T.TextSoft`, rich)

| State | Line |
|---|---|
| Just entered | "You're in the {Novice room}. Round 1 of 3 · your table: Tink (Gadgets)." |
| Round 1 or 2 to play | "Round 2 of 3 · your table: Tink (Gadgets). Win 2 of 3 and you're in Sunday's top four." |
| Round 3 to play, 2-0 | "Round 3 of 3 · your table: Tink (Gadgets). You're in Sunday's top four either way: this round sets your seed." |
| Round 3 to play, 1-1 | "Round 3 of 3 · your table: Tink (Gadgets). Win this one and you're in Sunday's top four." |
| Round 3 to play, 0-2 | "Round 3 of 3 · your table: Tink (Gadgets). This round decides 5th-7th or 8th." |
| Your table drew | "Round 2 of 3 · your table drew, so it's played again: Tink (Gadgets)." |
| Your duel was left (quit, relaunch) | "<warn>Your round 2 duel was left: it counts as a loss.</warn> Round 3 of 3 · your table: ..." (once) |
| 3-0 | "3-0: into Sunday's top four as seed 1. +100 DP. 3 Tournament Packs at the counter, one for winning every round." |
| 2-1 | "2-1: into Sunday's top four as seed 3. +100 DP. 2 Tournament Packs at the counter." |
| 1-2, all played | "1-2: 5th-7th. +50 DP. 1 Tournament Pack at the counter. The top four plays Sunday." |
| 1-2, not all played | "1-2: 5th-7th. +50 DP. The 5th-8th pack needs all three rounds played. The top four plays Sunday." |
| 0-3, all played | "0-3: 8th. 1 Tournament Pack at the counter. The top four plays Sunday." |
| 0-3, not all played | "0-3: 8th. The 5th-8th pack needs all three rounds played. The top four plays Sunday." |

- `Tink (Gadgets)` is `{name} ({deck})`, the bracket's form. DP and packs are the room's numbers. The line at the round-3
  result is the same that goes to the campaign note (section 7).
- Gus's `weekend:cut` line (Small, speaker `T.GoldSoft`, quote `T.Quote`, `60, 812, 1800, 36`, OneLine) shows after
  round 3 when you made the cut, and on Sunday before your semi.
- **Buttons:** your table waiting: `Duel: Round 2` in the primary slot (Heading, `T.Primary`), `Scout` beside it.
  Nothing of yours waiting: no Duel button.

### 4.5 The top four (the tree)

A layout of its own (`Four`), drawn by `WeekendScreen` with the bracket's slot, connector, plaque and pip looks
(`BracketScreen.cs` 455-618 copied, not called: the bracket screen reads only `Profile.Bracket`).

`Four = { W 300, H 96, Columns { 160, 810, 1460 }, SemiY { 236, 352 } (both semis), FinalY { 240, 400 }, PlaqueY 540,
CaptionY 196, Well 80, TextX 96, NameY 6, NameH 24, DeckY 30, DeckH 20, EloY 50, EloH 18, ChipY 70, ChipH 20, NameSize 18,
DeckSize 14, EloSize 14, ChipSize 14 }` (the Eight layout's slot, three columns).

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Captions | `Columns[c], 196, 300, 30` | Small; semis `T.Caption`, final `T.GoldSoft` | `SEMI-FINAL`, `FINAL · BEST OF 3`, `SEMI-FINAL` |
| Left semi | `160, 236` and `160, 352` | the bracket slot | seeds 1 v 4 |
| Right semi | `1460, 236` and `1460, 352` | | seeds 2 v 3 |
| Final | `810, 240` (left semi's winner), `810, 400` (right's) | | undecided: `T.Well`, "Winner of semi-final 1" / "2" (Small 16, `T.TextQuiet`) |
| Pips | `810, FinalY[k] + 98, 300, 22` | Body, `● ○`: `T.Gold` won, `T.TextDim` not | best of 3 |
| VS | `810, 360, 300, 40` | Heading strong, `T.TextDim` | `VS` |
| Connectors | the bracket's elbows, 3 px, dim `T.Text @ .18`, lit `T.Highlight` along a winner's path | | your path in gold as you win |
| Plaque | `810, 540, 300, 96` | the bracket's plaque | `♛ CHAMPION` over `+250 DP · 4 Tournament Packs` (the champion's totals; worst `+2,700 DP · 4 Tournament Packs` 249 px), then the champion's name, `You!` for you |
| Pay ladder | `720, 650, 480, 140` | Small, `T.TextMuted`, centred, rich, best fit | five rows, yours `▶` and `T.Gold` (below) |

- A slot's third line is `#{cut seed} · {Saturday record}` (`#2 · 2-1`), where the bracket writes Elo. Chips as the
  bracket: `▶ YOUR MATCH` (`T.Primary`), `♛ WON` / `♛ CHAMPION` (`T.Highlight` on `T.OnAccent`), `OUT`, `—`. Your slot
  `T.RowSelected`, your name `You` in `T.Gold`; a lost slot at alpha 0.45. A click on a CPU: scouting.
- Pay ladder rows (totals): "Champion: +250 DP · 4 Tournament Packs · a Card Token" (the token part only while unseen),
  "2nd: +200 DP · 3 Tournament Packs", "3rd-4th: +100 DP · 2 Tournament Packs", "5th-7th: +50 DP · 1 Tournament Pack (all
  three rounds played)", "8th: 1 Tournament Pack (all three rounds played)". Then the This week line of 4.2. Widest
  425 px (box 480).
- **Sunday, not in the cut:** the tree for the board only: four CPUs, no `▶`, no Duel. The situation line: "The top four,
  for the board. You finished 5th-7th on Saturday." The tree is coined at the Saturday-to-Sunday turn (6.5).

### 4.6 The situation line, Sunday

| State | Line |
|---|---|
| Your semi to play | "Your semi-final: #4 Tink (Gadgets), best of one." |
| Your final to play | "Your final, game 2 (best of three, 1-0): #2 Kit (Swordsouls)." |
| Title | "<gold>You won the {Novice room}!</gold> (2-1 in the final) +150 DP more and 2 more Tournament Packs at the counter." + " And your first title here: +1 Card Token." when paid |
| Final lost | "Kit won the {Novice room}, 2-1 in the final. You finished 2nd: +100 DP more, 1 more Tournament Pack at the counter." |
| Semi lost | "Tink beat you in the semi-final. You finished 3rd-4th, paid on Saturday." |
| Sunday skipped (seen later) | "You didn't play Sunday: you keep 3rd-4th." |
| Out of the cut | "The top four, for the board. You finished 5th-7th on Saturday." |

- `Duel: Semi-final`, `Duel: Final, game 2` in the primary slot (the bracket's labels), `Scout` beside.
- Measured: the title line with the token, 916 px at Label (box 1800).

---

## 5. Collect

### 5.1 The button

- Shown on **every tab, any day**, while `Profile.Weekend.Owed` has packs (and only on this screen: the strip shows the
  badge, never a second button).
- **Where:** in the primary slot `760, 950, 400, 76` (Heading, `T.Primary`) when the tab has no other primary action;
  else secondary at `1400, 960, 460, 56` (Label, `T.Button`). So: Rounds with a Duel waiting, and Enter with Enter
  shown, put Collect secondary; Board, and Rounds with nothing to play, put it primary.
- **Label:** `Collect 2 Tournament Packs` / `Collect 1 Tournament Pack`. Worst `Collect 12 Tournament Packs` 265 px at
  Heading (box 384), 204 at Label (box 444).
- **No confirm** (it spends nothing). Click: `Cup.Collect` through `_state.CollectCupPacks()` (opens every owed pack and
  saves), then the opening below. Without card data the button is off with the tooltip "These packs can't be opened in
  this build. They stay at the counter."

### 5.2 Opening them: reuse the shop's pack-opening view

The game's opening view is `ShopScreen`'s (`_opening`). The closest path is **Last call's pack queue**
(`ShopScreen.LastCallPack`, 714-738): it shows a queue of `(PackSet, List<(Pull, bool isNew, Added)>)` one pack at a
time with `Next pack (n left)`, which is exactly what `Cup.Collect` returns. It must run over the cup's screen the way
`OpenRecipePack` runs over the Recipe Book (the shop's own list hidden, its background off, `Done` calls back). The
shop's canvas (14) is already above the cup's (13), so no raise is needed.

That needs one new public method on `ShopScreen` (section 11, item 4), shaped on those two:
`OpenCounterPacks(string subtitle, IReadOnlyList<(PackSet set, List<(Pull pull, bool isNew, Added added)> pulls)> packs, Action done)`.

| Opening element | Content |
|---|---|
| Title (`_openingTitle`) | the pack's set name: `Tournament Pack 7` |
| Subtitle (`_openingUnlocks`) | `Weekend Cup prize · pack 1 of 3` |
| Summary (`_openingSummary`) | `Click a card to flip it.` |
| Card info (`_cardInfo`) | the set's odds (`OddsInfo(set)`) and, on every pack, its last line: "Prize cards sell for nothing: they're for your binder and your decks." |
| Wrapper | `WrapperOf(set)` |
| Buttons | `Next pack (2 left)` while more, then `Done` (`T.Primary` on the last; the prize queue's rule) |
| After Done | back to the cup screen; Collect gone; situation or Gus's line slot: "Collected 3 Tournament Packs." (Small, `T.TextSoft`, for this open only) |

- **Worth 0 DP, said once, plainly:** the sentence above is the game's existing one (`BracketScreen.cs` 746, 951). It
  says it in the opening's info panel; the Enter tab says it once more before the entry is paid (3.4). Nowhere else.
- Packs owed from different weeks or rooms open in owed order, each under its own set's name.
- A 4th identical copy is sold on arrival as everywhere, for 0 DP (refund cap 0): the opening's refund line, if any, reads
  "+0 DP" and needs no special case.

---

## 6. The Board tab

| Element | Box | Role, colour | Content |
|---|---|---|---|
| Caption | `60, 170, 1000, 26` | Small, `T.Caption` | `GUS'S BOARD · YOUR LAST 12 WEEKS` |
| Row i (newest first, at most 12) | `60, 200 + i*52, 1000, 48` | `T.RowA` / `T.RowB`; this week's row `T.RowSelected` | |
| Text | `20, 0, 960, 48` | Body, `T.Text`, OneLine, rich | "Week 12 · Novice room · 2nd · won by Tink" |
| Empty | `60, 200, 1000, 48` | Body, `T.TextSoft` | "Nothing on the board yet. The weeks you enter show here." |

- Week is `Week + 1` (the calendar counts from 0). The placement word in `T.Gold` when `1st`. A title: "Week 12 · Novice
  room · 1st · won by you" ("you" in `T.Gold`). The champion by the cast's name (an id the cast doesn't know: the id).
- Only weeks you entered (`weekendboard` lines). The current week shows from entry ("Week 12 · Novice room · in the
  rounds" / "· in the top four" until settled: the text after the room is the sub line's stage in lower case).
- Twelve rows end at y 820. Worst row `Week 112 · Intermediate room · 3rd-4th · won by Captain Maris Deepwell` 546 px.
- The right half (`1100` to `1860`) stays empty: no streaks, no totals (no fear-of-missing-out; spec finding 16).

---

## 7. The campaign note

### 7.1 Where cup lines go

- The cup's news (`_state.CupNews`, and the round-3 and Sunday results) shows **once**, on the next campaign-screen open
  after the event, in the existing note box (`ShowDayNote`), `T.Gold`, like the day-turn note.
- With a day turn on the same open: the cup line joins the turn's gold paragraph after `SinceLastNote()`'s text, then
  `\n` and Gus's line as today. Measured worst (a two-day gap, the longest pick, a forfeit line): two gold lines and Gus's
  line, 3 lines at 15 in the 1148 px text box (54 px holds 2 lines at 16, 3 at 15 and 14).
- Every line starts `Weekend Cup:`. DP and packs are the room's numbers (Beginner room shown).

### 7.2 Every line

| Event | Note line |
|---|---|
| Round 1 or 2 decided, the campaign screen shown before the next | "Weekend Cup: 1-0 after round 1. Round 2 is next." |
| 3-0 | "Weekend Cup: 3-0. Into Sunday's top four. +100 DP. 3 Tournament Packs at the counter (one for winning every round)." |
| 2-1 | "Weekend Cup: 2-1. Into Sunday's top four. +100 DP. 2 Tournament Packs at the counter." (spec 13.3) |
| 1-2, all played | "Weekend Cup: 1-2: 5th-7th. +50 DP. 1 Tournament Pack at the counter." |
| 1-2, not all played | "Weekend Cup: 1-2: 5th-7th. +50 DP." |
| 0-3, all played | "Weekend Cup: 0-3: 8th. 1 Tournament Pack at the counter." |
| 0-3, not all played | "Weekend Cup: 0-3: 8th." |
| Rounds forfeited at Close up / a turn, out | "Weekend Cup: your unplayed rounds were lost. 1-2: 5th-7th, +50 DP." (spec 13.3) / "... 0-3: 8th." |
| Rounds forfeited, still in the cut | "Weekend Cup: your unplayed rounds were lost. 2-1: into the top four, +100 DP. 2 Tournament Packs at the counter." |
| Sunday skipped (never started) | "Weekend Cup: you didn't play Sunday. You keep 3rd-4th." (spec 13.3) |
| Final left unfinished at Close up / the turn | "Weekend Cup: your unplayed final games were lost. 2nd: +100 DP more, 1 more Tournament Pack at the counter." |
| Semi lost | "Weekend Cup: semi-final lost. You finish 3rd-4th, paid on Saturday." |
| Final lost | "Weekend Cup: final lost 1-2. 2nd: +100 DP more, 1 more Tournament Pack at the counter." |
| Title | "Weekend Cup: you won the Novice room! +150 DP more. 2 more Tournament Packs at the counter." |
| First title | the title line + " Your first title here: +1 Card Token." |
| The cut coined without you (Sunday's turn) | "Weekend Cup: Kit won the Novice room's top four. It's on Gus's board." |
| Packs still owed at the Sunday-to-Monday turn (once a weekend) | "Weekend Cup: 3 Tournament Packs are still at the counter. The Weekend Cup button opens them." |

- Worst line alone: the first title's, 1,011 px at Small: two lines in the 914 px box (cup button and Overtime both
  shown), one line in 1148.
- No line for "you entered" (the screen said it) and none on days with nothing new.

### 7.3 Close up's weekend clauses

- **Saturday, your rounds unplayed** (the rounds hold the day from entry): "The Weekend Cup's rounds are Saturday only.
  Close up anyway? Your unplayed rounds count as losses." (spec 6.7)
- **Sunday, mid-cut:** "The Weekend Cup's top four is Sunday only. Close up anyway? Your unplayed matches count as losses;
  you keep what you've won." (spec 6.7)
- **Order, as the code builds it** (`CampaignScreen.CloseUpClicked` 3008-3011): the holding event's `CloseUpLine`
  **first** (these are that line: each phase's calendar event carries it), then Stage 2's forfeit clauses, then "Gus's
  last call goes with it.", then "Your overtime goes with it." With a forfeit clause the note does not add "Click Sure? to
  close up." (the button reading `Sure?` says it).
- Calendar event names for the two phases: `Weekend Cup` (rounds) and `Weekend Cup top four` (cut), so the existing lines
  read "Weekend Cup is on: the day waits until it's done" (chip tooltip) and "Takes 3: today waits on Weekend Cup".

### 7.4 Fit of the worst Close up note

While a weekend clause shows, the cup holds the day, so Overtime is hidden (`!Holding`) and the strip is "cup button,
no Overtime": note 1238 wide, text box 1148, 54 tall, Small best fit to 14. (Overtime can still have been bought earlier
that day, so its clause can be there.)

| Worst case | Width at Small 16 | Lines at 16 / 15 / 14 | Fits |
|---|---|---|---|
| Sunday: the cut clause + a held daily ("Busy Board is met but needs two more duels today to pay.") + held weeklies at the week's end ("Three Decks Deep, Five Good Days and 3 more are met but need 19 more duels this week to pay.") + last call + overtime | 2,314 | 3 / 2 / 2 | yes, at 15 |
| Saturday: the rounds clause + a held daily + last call + overtime (weeklies are only held at the week's end) | 1,502 | 2 / 2 / 2 | yes, at 16 |
| The Sunday case in the 914 px box (not reachable; checked anyway) | 2,314 | 3 / 3 / 3 | yes, at 15 |

---

## 8. The deck editor and the too-early save

### 8.1 The locked deck's notice (one line)

In the editor's status line (`DeckEditor.cs` 905: `410, 98, 980, 26`, Small, OneLine, cut text whole in its tooltip):

"{deck} is in the Weekend Cup until you're out: it can't be saved over or deleted. Save as new keeps your changes."

- Set when the locked deck is opened in the editor, and again when Save, Rename or Delete is refused for it
  (`WeekendCup.DeckLocked`). Save as new works as today. Measured with `Mekk-Knight Invoked Evolved`: 927 px (box 980);
  a longer name cuts with "…".
- Nothing else in the editor changes: no bar, no lock icon.

### 8.2 The too-early save

The cup not open (the Rookie Cup not cleared): **no button on the strip at all**, no Friday line. On Saturdays only (not
the first day) the chip's tooltip carries "Gus's Weekend Cup opens after you clear the Rookie Cup." The `weekend` scene
introduces the cup on the first Saturday it is open. A too-early save has no division by construction (the Beginner room
opens with the cup), so there is no "no room" state to draw.

---

## 9. Fit table (1920x1080; 1280x720 is the same in layout units)

| Box | Size | Role | Longest real string | Width | When too long |
|---|---|---|---|---|---|
| Strip button label | 180x46 (164 inside) | Label 20 | `Weekend Cup · Semi` | 143 | OneLine to 16, then "…" |
| Packs badge | 74x22 | Caption strong | `99+ PACKS` | 67 | capped at 99+ |
| Header title | 900x90 | Title | `WEEKEND CUP · WEDNESDAY` | 345 | fits |
| Header sub | 980x90 | Body | `Round 2 of 3 · Intermediate room · 1,234,567 DP` class | 615 | fits |
| Room name | 330x30 | Body strong | `Intermediate room` | 148 | OneLine |
| Room fee | 160x30 | Body strong | `3,000 DP` | 70 | fits |
| Room second line | 500x24 | Small | `Ultimate Tournament Pack 2 · pays 4 packs to the winner` | 390 | OneLine |
| Seat name | 200x46 | Body strong | `Commander Alma Sotelo` (circuits and Library) | 196 | best fit to 14 |
| Seat deck | 200x46 | Small | `Dark Magician Chaos Ritual` | 186 | OneLine |
| Deck picker title | 330x36 | Body | your own deck's name (up to 64 characters) | any | OneLine, tooltip |
| Pay row packs | 226x36 | Body | `4 Tournament Packs` | 160 | fits |
| Entry line | 560x30 | Body | `Entry: 3,000 DP (not refunded) · you have 1,234,567 DP` | 416 | fits |
| Cost line | 560x26 | Small | `Takes 3: today has 1 left, so the day ends when it's over` | 375 | OneLine |
| Reason line | 1000x34 | Body | `Gus's Weekend Cup opens after you clear the Rookie Cup.` | 444 | OneLine |
| Standings name | 300x48 | Body strong | `Commander Alma Sotelo` | 196 | best fit, then "…" |
| Standings deck | 264x48 | Small | `Dark Magician Chaos Ritual` | 186 | OneLine |
| Table side | 330x32 | Small | `Captain Maris Deepwell · Mermail Atlantean` | 295 | OneLine (your deck may cut) |
| Tree slot name | 196x24 | Body strong 18 | `Commander Alma Sotelo` | 196 | best fit to 14 |
| Plaque prize | 284x50 | Body | `+2,700 DP · 4 Tournament Packs` | 249 | best fit |
| Pay ladder | 480x140 | Small | `5th-7th: +450 DP · 1 Tournament Pack (all three rounds played)` | 425 | best fit |
| Situation | 1800x56 | Label | the final-lost line | 993 | best fit 14-20 |
| Collect primary | 400x76 | Heading | `Collect 12 Tournament Packs` | 265 | fits |
| Board row | 960x48 | Body | `Week 112 · Intermediate room · 3rd-4th · won by Captain Maris Deepwell` | 546 | OneLine |
| Day note | 1148x54 (914 with Overtime) | Small, best fit 14 | section 7.4 | 2,314 | wraps, 3 lines at 15 |
| Editor status | 980x26 | Small | the locked notice with `Mekk-Knight Invoked Evolved` | 927 | OneLine |

"Late · running long" (the chip's slot line, Caption, cut at its box) is the precedent for every OneLine above.

**At 1280x720.** Nothing moves; every size scales by 0.667, so the floor's 14 draws at 9.3 px. What reaches 14 first:
the Caption labels that sit at 14 by design (column heads, `new face`, `Table 1`, the badge), then the worst Close up note
(15 at 1080, 10 px at 720), then a long seat or slot name (`Commander Alma Sotelo` keeps 18 at 1080 by 4 px; a longer
mod name goes to 14). Nothing goes below the floor: past it, text is cut with "…" and its tooltip has it whole. No
change is needed for 720; a 720 layout is "later" (TYPE-AND-FONTS-SPEC section 0).

**The status line** (`_status`, `40, 1018, w, 50`, Small, no best fit today) loses up to 428 px to the cup button and
Overtime (1432 to 1004). It wraps to two lines in 50 px; any status text over about 1,980 px at Small would overflow at
1004. Give it best fit 14-16 (`resizeTextForBestFit`, min `UiTheme.Floor`) when the cup button lands; at 14 two lines
hold about 2,280 px.

---

## 10. States and screenshots for the test pass (`-weekendcheck`, at 1280x720, 1600x900, 1920x1080, 2560x1440)

| # | State | What the shot must show |
|---|---|---|
| 1 | Saturday, cup open, not entered: the strip | `Weekend Cup` at 1292, the chip at 1486, the status line ending at 1278; with Overtime bought-able in Late: cup at 1058, chip at 1252, nothing overlapping |
| 2 | Friday: the strip | no cup button; the chip tooltip's "Tomorrow: the Weekend Cup at Gus's." (read from the component) |
| 3 | Enter tab, a room picked (Novice room) | the rooms with fees and era sets, eight seats with one `new face`, your deck picked, the pay table with every DP below 450, the entry line, the cost line "Takes 3 of today's 4", `Enter · 450 DP` on |
| 4 | Enter tab, blocked | each reason in the line, Enter off: too little DP, `One entry a week`, a road duel live, no legal deck (the empty state), `Saturdays · in 6 days` on Sunday |
| 5 | Enter tab, cost overflow | Late with 1 left: the cost line in `T.Warn`, Enter on |
| 6 | Just entered | DP down by the fee; Rounds tab; standings in seed order with `—`; round 1's tables; the chip tooltip "Weekend Cup is on: the day waits until it's done" with no duel played (held from entry) |
| 7 | After round 1 (1-0), round 2 (1-1), round 3 (2-1) | the standings reordered with `▲▼`; the situation line for each; after round 3 the cut line, `TOP FOUR ▲`, the This week line, the badge `2 PACKS` on the strip button |
| 8 | 3-0 and 1-2 (both played and with a concession) | the sweep pack line; the "needs all three rounds played" line |
| 9 | The cut, Saturday | the switch `The top four`; the tree with seeds, `#n · record` lines, undecided final |
| 10 | Sunday's bracket | the tree with your path in gold after the semi, the final's pips at 1-0 and 1-1, `Duel: Final, game 3`, the plaque and the pay ladder with `▶` |
| 11 | Sunday out of the cut | the tree for the board, no Duel, the situation line |
| 12 | Prize packs waiting | `Collect 2 Tournament Packs` as primary (Board) and as secondary (Rounds with a Duel); the opening view's subtitle `Weekend Cup prize · pack 1 of 2` and the sell sentence |
| 13 | Close up on Saturday with rounds unplayed | the note with the rounds clause first, then the Stage 2 / last call / overtime clauses when set up; then the next note's forfeit line |
| 14 | Close up on Sunday mid-cut, worst case | the 7.4 worst note at the four sizes, nothing clipped |
| 15 | The Board | three entered weeks, newest first, this week's row selected; and the empty state |
| 16 | The deck editor | the locked deck's status line; Save refused; Save as new works |
| 17 | A too-early save on Saturday | no cup button; the chip tooltip's "opens after you clear the Rookie Cup" |
| 18 | The Midnight Open entered on Saturday Late while in the cup | the strip button and the bracket's entry both shown and working |

Row 1 and 14 need the virtual-mouse clicks D2's rows use; the rest can drive the screen's debug hooks.

---

## 11. Where the spec and the code disagree (the code wins), and other spec gaps

1. **`Duel!`** (13.3) becomes **`Duel: Round 2`**, `Duel: Semi-final`, `Duel: Final, game 2`: the bracket screen's labels
   (`BracketScreen.cs` 405).
2. **Close up's weekend clause comes first, not after Stage 2, Last call and Overtime** (5.3 says "then adds" after
   them). In the code the holding event's `CloseUpLine` is the prompt and the forfeit clauses follow it
   (`CampaignScreen.cs` 3008-3011). Also: `CloseUpPrompt` uses only the **first** holding event's line
   (`GameCalendar.cs` 511). If Locals and the cup both hold the day, only one warning shows; D3 should make the cup's
   phase sort first among holding ids, or append its line.
3. **"Not enough time left today" is not a block.** `CostText` allows an event to start with less time than its cost
   ("Takes 3: today has 1 left, so the day ends when it's over"), and 5.2 says an event "may anyway with 1: overflow".
   Enter stays on; the cost line turns `T.Warn`.
4. **Collect needs a `ShopScreen` method**, and `ShopScreen.cs` is not in E3's file list (11.3) nor a partial class.
   Add `ShopScreen.cs` (one new public method, 5.2) to E3's files, or give it to whoever owns the shop that day.
5. **The strip's layout code sizes the note and the status line to the chip** (`LayDayStrip`, `ShowDayStrip` 2851,
   2870). With the cup button they must end at the leftmost strip element (1.1).
6. **Friday "tooltip only":** `CupShownToday()` excludes Friday, so there is no button to hover. The line goes into the
   chip's tooltip.
7. **The header on other days** (spec: only `· SATURDAY` / `· SUNDAY`): the weekday in capitals.
8. **The cost line on the cup's Enter tab** is drawn by `WeekendScreen` from `CostText`, not by
   `DuelController.EntryDayCost` (it looks for the bracket's canvas, `DuelController.Brackets.cs` 56).
9. **`OMW%` is shown as `OPP. WINS`** with whole percents: plain words, the same number, and no echo of real
   tournament shorthand.

---

## 12. Decisions made here where the spec was silent

1. The cup button never confirms; it only opens the screen.
2. The note and status line end 14 px short of the cup button (not drawn over it).
3. A duel of yours waiting: a 3 px gold underline on the strip button; no pulse, no count.
4. Owed packs: a NEW DAY-style badge `2 PACKS` on the button's top-right corner, capped at `99+`.
5. Labels carry the state: `· 1-0`, `· Semi`, `· Final`; otherwise plain `Weekend Cup`.
6. Too-early saves: no button; a Saturday-only chip tooltip line names the circuit to clear.
7. Entry spends at one click, no "Sure?" (the bracket dialogs' precedent); the tab shows the price twice and every pay.
8. Rooms picked by default: your latest board room if open, else the first.
9. Seats drawn from unbeaten decks show a `new face` tag in place of Elo (Elo moves to its tooltip).
10. Your deck picker lists only your own saved decks; illegal ones stay listed, dimmed, with the reason in a tooltip.
11. The pay table shows totals per place, with `no DP` for a 0.
12. Standings before round 1 are in seed order; afterwards rank order with `▲▼` movement marks.
13. The Rounds tab has two views (standings, the top four) and a switch once the cut exists.
14. A 4-seat tree layout (`Four`) copied from the bracket's 8-seat slot look; its third line is `#seed · record`.
15. A "This week: entry · paid · packs" line on the standings and under the pay ladder.
16. Collect is primary when nothing else is; secondary at `1400, 960` otherwise.
17. The board writes "in the rounds" / "in the top four" for an unsettled current week, and draws nothing on its right.
18. "Prize cards sell for nothing" appears on the Enter tab and in the opening view, once each.
19. Cup news joins the day-turn paragraph; Gus's line still shows (3 lines at 15 fit).
20. A packs-owed reminder note only at the Sunday-to-Monday turn, once a weekend.
21. Calendar event names `Weekend Cup` and `Weekend Cup top four`.
22. The status line gets best fit 14-16 once the cup button can show.

## 13. Not checked

- No Unity run, no build: every width is computed from the font files without kerning, and the symbol glyphs come from
  the fallback font, which was not measured.
- `CupShownToday`, `CupEnterBlocked`, `CupStandings`, `Cup.Room` and `Collect` do not exist yet; their outputs here are
  the spec's (11.3), not code's.
- The longest status-line text in the game today was not searched; section 9's best fit is the guard.
- The room's actual draws (which seats are `new face`) need the engine; the 87 (character, deck) pairs measured are
  every `match:` line in `circuits.txt` and `library.txt`.
- Contrast of the roles was not re-measured: every role used here is already in use for the same job elsewhere.
- The keyboard and pad paths through the tabs and the room list (they follow `Ui.Focusable` as the Album's tabs do).
