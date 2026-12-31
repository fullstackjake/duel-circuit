# Duel board leftovers (JAK-129, 130, 141, 142, 143), spec, 2026-12-30

Small things left over from the reveal tray and summon form (JAK-119,
[CYBER-JAR-TRAY-SPEC-2026-12-17.md](CYBER-JAR-TRAY-SPEC-2026-12-17.md)) and the Board display modes (JAK-96,
[BOARD-STAGE3-SPEC-2026-12-19.md](BOARD-STAGE3-SPEC-2026-12-19.md)). Code is named by function, not by line: the code wins.

## What the player gets

1. Scapegoat and other cards that make two or more tokens get the one-screen summon form.
2. The form and the tray read better: long names end in "…", the "To hand" tags wait for their card, "Swap" no longer hides
   a ghost's stats, tooltips no longer hide the next column, the zone banner leaves the opponent's plate alone, and the
   pad's hint strip names the form's own buttons.
3. The first-run board chooser has one highlight, one diamond and one readable hint line.
4. The Clear board reads at 1280x720: set card labels, the pile tag, the red turn pill.
5. Developers: `-boarddisplay` refuses what it doesn't understand, and the board check's untested halves have mutants.

## Rules that bind

- **Classic stays as it is.** Parts B and D change nothing a Classic board draws outside the tray, the form and the zone
  banner. S3-0 proves it against a stored dump (part E).
- **No leak.** The form still opens only for monsters the player already knows (`--reveal-test` R15).
- **Drawing only** in the app: the bytes sent to the core are what they were (`--reveal-test` R1, R8; `-revealcheck` F7).
- New colours go in `BoardTheme.cs` or `UiTheme.cs`. LF endings. No card pictures. CPUs untouched.
- **Off limits** (another machine is editing them): `DuelController.cs`, `DuelController.Career.cs`,
  `DuelController.SecretsCheck.cs`, `DuelController.Lessons.cs`, `CampaignScreen*.cs`, `CampaignScenes.cs`,
  `CampaignState*.cs`, `ShopScreen.cs`, the Settings screen, `src/Ygo.Engine/AI/`, `Accomplishments.cs`, `Secrets.cs`,
  `Guests.cs`, `Capsule*.cs`, `personalities/`, `campaign/accomplishments.txt`, `guests.txt`, `shop.txt`, `story.txt`,
  `road.txt`. An item that needs one stops and is reported.

## Part A: tokens get the form (JAK-129). Engine and harness

Files: `src/Ygo.Engine/Interactive/SummonLookahead.cs`, `SummonForm.cs`, `HumanDuelist.cs`; `src/Ygo.Harness/RevealTest.cs`,
`RevealProbe.cs`.

- A token comes from location 0, which `PublicOrigin` refuses. New rule: location 0 is public **only** when the card data says
  the code is a Token (`CardType.Token`). Anything else created from nowhere stays refused.

  ```csharp
  internal static bool PublicOrigin(CardRef from, int player, bool fromOwnTray, bool isToken)
  ```

- A coin or die tossed between two prompts of the run gives no form when the run holds a token: how many tokens come could
  hang on it, and the scratch copy would show the result early.
- Tokens are asked no position, and most land in Defense. The form must not draw them in Attack:

  ```csharp
  /// <summary>Token entries the core asks no position for: the position it lands in (from the scratch copy); 0 = unknown.</summary>
  public uint LandsIn;   // SummonEntry; in Copy() and in SummonLookahead.Fingerprint
  ```

  Only tokens fill it. Other cards keep "Card decides".
- Mutant `notokens` (`HumanDuelist.DebugRevealMutant`): location 0 refused as before. Mutant `anycreated`: location 0 is
  public whatever the card.
- Rows: **R16** Scapegoat from the hand: a form with four entries, codes 73915052 to 73915055, no positions, `LandsIn`
  face-up Defense, four free zones; the plan and click by click give byte-identical `ResponseLog`s; one probe path equals
  the other (`TurnPlanner.VerifyScratch`). Fails under `notokens`. **R15** gains origin cases for location 0 (a token yes,
  a non-token no); the "no" case fails under `anycreated`.
- `nodrop` is listed as failing R2 only but also fails R12. The mutant table takes a set of rows, and `nodrop` names both.
- R8 still passes with the same four hashes.

## Part B: the form and the tray (JAK-130, and JAK-129's app row). App

Files: `BoardView.Tray.cs`, `BoardView.Pad.cs`, `PromptDialogs.cs`, `TermHelp.cs`, `DuelController.RevealCheck.cs`,
`DuelController.PadCheck.Reveal.cs`.

| # | Fix |
|---|---|
| B1 | A column whose entry has `Positions == 0` and `LandsIn != 0` says "Attack" or "Defense" (its tooltip: "This card's effect decides the position."), and its ghost is drawn in `LandsIn`. With `LandsIn` 0: "Card decides", as now |
| B2 | Names in the tray and in the form's columns: two lines at most, cut at the end with "…" when longer. Never under `UiTheme.Floor` |
| B3 | A predicted tag shows only once its card has settled in its slot (`SettleAt`) |
| B4 | The "Swap" word sits in the middle of the ghost, clear of its name and its ATK/DEF line |
| B5 | A tooltip opened from the form never covers another column's switch or chip, or the Confirm button. `TipOnHover` gets an optional rect to stay clear of (the form's panel): the tip goes above it. Other users of `TipOnHover` are unchanged |
| B6 | The plain zone banner is as wide as its words need (at most 800) and never overlaps the opponent's plate at 1280x720, 1280x800 and 1920x1080 |
| B7 | The pad's hint strip has a "form" context, first three never dropped: A choose, X confirm, B back, D-pad move, Y read, hold LT check field (labels from `ControllerBindings`). B's word is "cancel move" while a monster is being moved |

Rows and mutants (`-revealcheck`, `-padcheck -padrows reveal`):

- **F10** Scapegoat from the hand, played through the form: one form, four columns that say Defense, ghosts sideways, no plain
  zone prompt, and four tokens on the board in the chosen zones. Fails under `notokens`. Shots at the three sizes.
- Each of B2 to B7 is asserted by a row (a new one, or a part of one that exists) with its own mutant that brings the old
  look back. P1 asserts the strip's words instead of only logging them.
- F3 takes `reveal-form-5` before any move is pending. New shots: a plain "summon N of M" form, Soul Charge and Morphing
  Jar #2.
- T4 prints the limit it enforces (its allowance included).
- The "jump with a tray open" row is named for what it does (it clears the queue; it isn't a replay jump), or does a real one
  if the replay controls can be driven from the check.
- Never tested before, now rows or staged tries: a window resize with a form open and a move pending; Confirm clicked twice
  (one plan, no second answer); a click during the fan; quitting to the menu with a form open, then a new duel (no form, tray
  or plan left over); Settings opened over the form if it can be done without the off-limits files; the pad rows at 1280x800
  and 1920x1080.
- A look at a 20-card tray: a shot, and whether every card can still be hovered.

## Part C: the first-run chooser (JAK-141). App

Files: `BoardChooser.cs`, `PadFocus.cs`, `ControllerSupport.cs`, `BoardView.cs` (the key guard's mutant only),
`DuelController.BoardCheck.Stage3a.cs`.

| # | Fix |
|---|---|
| C1 | One diamond: while the chooser is open the board's own pad frame and marker are not drawn above it |
| C2 | One highlight: "Use Classic" and "Use Clear" look the same at rest (same fill, edge and text colour), and so do the two option cards. The focus frame alone says which is chosen |
| C3 | One hint line: while the chooser is open the pad's strip at the bottom isn't shown; the chooser's own line has the words |
| C4 | The chooser's hint line is `TextRole.Body`, and at least 10 px high on screen at 1280x720 |
| C5 | Esc, pad B and a click outside close only the chooser: a board overlay open under it stays open. A row for each, and a mutant for each of the three guards (`escthrough`, `clickthrough`, and Esc doing nothing `deadesc`) |
| C6 | The window resized with the chooser open: still centred, still inside the screen, focus kept |

## Part D: Clear at 1280x720 (JAK-142). App

Files: `CardView.cs`, `BoardView.Display.cs`, `BoardTheme.cs`, `BoardView.cs` (D5: the hand loop tells `CardView` its spacing),
`DuelController.BoardCheck.Stage3b.cs`.

| # | Fix |
|---|---|
| D1 | Set card labels: kind and name both 14 on the canvas and never smaller (9.3 px at 1280x720, was 7 to 8); the name takes two lines, then "…"; a word too wide for the plate is cut, not shrunk |
| D2 | The label's three kind colours at least 4.5:1 on the plate as drawn over any card back, measured by the row |
| D3 | A pile's CAN PLAY tag doesn't cover the top card's name bar, its count or its caption |
| D4 | The red turn pill stands apart from a dark red mat: its edge at least 3:1 against the mat around it, white words at least 4.5:1 on its fill. The blue pill gets the same treatment |
| D5 | Hand tags on a hand of 12 or more: look at it. A tag that hides another card's tag or name is fixed; otherwise a row that holds it |

Classic draws none of these.

The ticket's last bullet (the pad's hint strip over the version line on Settings) is the Settings screen: off limits, reported.

## Part E: the board check (JAK-143)

Files: `BoardDisplay.cs`, `DuelController.BoardCheck.Stage3a.cs`, `Stage3b.cs`, `Stage3c.cs`, `tools/classic_board_baseline.txt`,
the check lists in `CLAUDE.md` and `docs/DEVELOPING.md`.

- **E1** `BoardDisplay.Parse` accepts exactly `classic`, `clear`, `custom` and `custom:<letters>` with letters out of
  `slahcg`, each at most once (spaces around and capitals are fine). Anything else is null, and logs one line that names the
  value and the valid forms. A row checks good and bad values.
- **E2** Mutants for the halves nothing covers: S3-7b's Esc and click (C5), S3-6 with labels off, S3-2c's Small unchanged,
  S3-7a's text sizes, S3-9's human pass.
- **E3** S3-0 compares Classic with a stored dump: text and geometry only (paths, rects, colours, words), no pictures. It is
  taken from the board code at `d95299e`, before anything here changed it. The row finds
  `tools/classic_board_baseline.txt` by walking up from the app; `-boardbaseline write` rewrites it; a build with no
  repository around it says "no baseline here" and compares only with itself, as before. Mutant `classicdrift` moves one
  Classic label.
- **E4** `CLAUDE.md` and `docs/DEVELOPING.md` list `BoardDisplay.cs`, `BoardChooser.cs` and `CardView.cs` among the files
  that need `-boardcheck`, and the new rows and mutants.

## How to verify

`--reveal-test` and each `--mutant`; `--board-words-test`; `-revealcheck` and each new `-revealmutant`; `-padcheck -padrows
reveal` and each new `-padmutant`; `-boardcheck` in full, plain and with `-boarddisplay clear`, and each `-boardmutant` of the
rows touched; `python3 tools/check_color_literals.py`; `--campaign-test`, `--deckbuilding-test`, `--texts-check`. Screenshots
looked at by a person or an agent at 1280x720, 1280x800 and 1920x1080.

## As built (2026-12-30)

Where the code differs from the parts above, or says more:

- **Part A.** The coin-and-die rule grew. A run that holds a token is played on to the end of its chain link, and it gives no
  form if anything is rolled, drawn, milled or revealed after its first prompt (`SummonLookahead.PlayOn`, `Rolls`). Without
  that the form could tell the result early. It can refuse a form that would have been safe; the player then gets the plain
  prompts. New row R17, mutants `tokentoss`, `tokenstop`, `tokenmill`.
- **Known limits.** A Lua script that asks for a plain random number sends no message, so the rule can't see it. A card
  that summons from your open tray, then reveals the opponent's Deck and goes on differently for what it shows, would tell
  that early (one more monster, or where your other cards go); no real card is known to. Cyber Jar gets the plain prompts
  while Convulsion of Nature is on the field: each new top card lies open.
- **Every run, not only tokens (2026-12-31, the owner's go-ahead).** The rule above first covered runs with a token. Two
  monsters from the Graveyard and then a coin had the same leak, so it now covers every run, and also a card shown, moved or
  turned up from a place the player can't see (the opponent's hand, Set cards). What the player already knows doesn't count:
  a card of an open reveal, or their own cards shown to the opponent (the X-Krawlers). A shuffle shows nothing by itself.
  When every monster is from your own open tray, what the opponent's Deck shows doesn't count, or Cyber Jar would lose the
  form. Mutant `gravetoss` (R17) looks only at token runs, as before.
- **Part B.** While a move is pending no part of the form shows a tooltip: the zones are under it. The pad's strip names
  "check field" by the button `ControllerBindings` gives. The "jump with a tray open" row is named for what it does; the
  replay controls can't be driven from the check. Rows F15, F18, F19 and T6 have no mutant of their own.
- **Part C.** The board's pad frame, marker and hint strip are away while the chooser is open, and come back after.
  The review added: a pointer the pad has hidden neither lights a button nor takes the focus, and the A that picks never
  reaches the board as a click, whichever script runs first (row S3-7g).
- **Part D.** A word too wide for a set label breaks with a hyphen before the name is cut with "…". The name is wrapped by
  its drawn width: at 1920x1022 letters are drawn a little wider than the layout says, and a name took a third line. From 20
  cards in a hand the short tags overlap again by a unit or so.
- **Part E.** S3-0 compares with the stored board only in a real 1920x1080 window on the Classic palette. It sees place, colour
  and words, not a change inside a baked sprite. `custom:` with no letters is refused.

**Left, and why**

- The pad's hint strip over the version line on Settings (JAK-142): the Settings screen was off limits.
- The comment above `-boarddisplay` in `DuelController.cs` doesn't list plain `custom`: off limits.
- `-boarddisplay` as the last word on the command line, with no value: ignored without a line. `Arg()` in `DuelController.cs`
  returns null before `Parse` sees it: off limits.
- A tray wider than the form (Morphing Jar #2: six cards, three columns) sticks out on both sides of it. The panel's layout
  wasn't part of this work.
- From about 16 cards the ends of a hand's arc run off the bottom of the screen, and at 18 the outer PLAY tags with them. The
  hand's arc is Classic's too, so it wasn't changed.
- S3-9's pass with you playing still ends early in the duel; a longer scripted duel would see more of the decision list.
- Decisions 1 to 5 below: left out on purpose.

## Owner decisions

The build follows the recommendation (listed first) until the owner says otherwise.

1. **Trays of 11 cards and more.** Keep them squeezed into one row, each card a hover away. *Or* scroll arrows. Recommended:
   keep. The tray leaves by itself, so arrows would ask for a click against the clock.
2. **The fan's face-down phase, and unmoved cards flying back to the Deck.** Leave out. *Or* build both. Recommended: leave
   out. They lengthen every reveal and say nothing new.
3. **The form's cap of five columns.** Keep. A duelist has five Main Monster Zones, so more than five candidates is only the
   "N of M" case, which keeps its selection window. *Or* a second row.
4. **The form in tag duels.** Not in this change. Recommended: a ticket of its own, since the scratch copy, the seats and the
   checks all assume two players.
5. **Core messages 38 (Deck top turned over) and 42 (Extra Deck top shown).** No tray. Two cards use the first and one the
   second, and the first is a lasting state, not a reveal.
6. **What a token's column says.** The position it will land in ("Defense"). *Or* "Card decides", as other cards.
7. **The chooser's two buttons.** Both in the quiet style. *Or* both blue. Recommended: quiet, so nothing competes with the
   focus frame, and neither mode is pushed.
8. **S3-0's baseline.** Today's Classic board (`d95299e`), not a rebuild of the board before stage 3, which had no dump to
   compare with. It guards from here on.
9. **A bad `-boarddisplay`.** Refused with a logged line; the run goes on in the saved mode. *Or* the game quits. Quitting
   needs `DuelController.cs`.
10. **Tags on a crowded hand.** Where a tag is wider than the room between two cards, it takes a shorter word (CAN PLAY → PLAY,
    TARGET → PICK), only on those cards' hand and only in Clear or Custom. *Or* leave them overlapping, or drop the tag (the gold
    border still marks the card).
