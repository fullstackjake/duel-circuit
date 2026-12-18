# Board redesign, stage 1: fixes in every mode (JAK-94), spec, 2026-12-17

Parent: JAK-93 (designs approved by the owner on 2026-12-05; boards 1 and 7 of the design canvas). This stage is the
fixes that are the same in Classic, Clear and Custom. Stages 2 to 10 (JAK-95 to JAK-103) are not started here.

The exact layout, sizes, colours and words are in the UI Designer's note,
`jak94-stage1-design.md` in the shared notes folder
(`~/Library/Application Support/Claude/side-session-notes/local_9e313197-1698-4604-b4e3-b9b8ae42e610/`), sections A to F.
**This spec decides; the note gives the numbers.** Where they differ, this spec wins. Line numbers were read on
2026-12-17 and will drift: the code wins.

## What the player gets

1. Empty zones are neutral grey on both sides (already shipped with JAK-97).
2. One damage number per hit, on the LP plate. A new hit or a new attack clears the old one.
3. The duel log names cards ("Mika's Cyber Dragon attacks your face-down Man-Eater Bug"); zone choices say "leftmost",
   not "Zone 3".
4. The turn ring, the header, the lit plate and the banner change on the same frame.
5. A chain's callouts fade 0.5 s after the chain ends, and always when a new turn starts. Two callouts never draw over
   each other.
6. Watching a duel, the owner tags show a first name up to 8 letters ("SHEPHERD", not "SHEPHE").
7. No trailing dash in the header; speech bubbles sit between the plates and cover no pile; a Field Spell's art no
   longer washes out the zones.
8. The "waiting" line has a dark plate; pile labels use the same plate.

## Parts, owners, order

| Part | Agent | Items | Files it owns (touch nothing else) |
|---|---|---|---|
| E | general-purpose (engine) | 3, and the pure name rule of 6 | `src/Ygo.Engine/Presentation/DuelNarrator.cs`, `src/Ygo.Engine/Interactive/DuelText.cs`, `src/Ygo.Engine/Interactive/PromptPresenter.cs`, `src/Ygo.Engine/BoardState.cs` (one new static), new `src/Ygo.Engine/Presentation/OwnerTags.cs`, new `src/Ygo.Harness/BoardWordsTest.cs`, `src/Ygo.Harness/Program.cs` (one flag) |
| U1 | Unity Architect | 2, 4, 5, 7a | `BoardFx.cs`, `BoardView.cs`, `BoardView.Panel.cs`, `BoardView.Callouts.cs`, `BoardView.Phase.cs`, `AttackArrow.cs`, `DuelController.cs` (the `BoardCheck` hook, the narrator wiring, the one `Render` call in the step), new `DuelController.BoardCheck.Stage1.cs` |
| U2 | Unity Architect, **after U1 has finished** | 6 (the boxes), 7b, 7c, 8, the app row of 3 | `BoardView.cs`, `BoardView.Play.cs`, `BoardView.Callouts.cs` (the "Who" box only), `CardView.cs`, `Playmat.cs`, `Ui.cs` (the `HintPlate` helper), new `DuelController.BoardCheck.Stage1b.cs`, `DuelController.cs` (one hook line) |

E and U1 run side by side (no shared file). U2 starts when U1 is done, because both edit `BoardView.cs` and
`BoardView.Callouts.cs`. `src/Ygo.Engine/AI/**` belongs to another session (`cpu-loop`): nobody here edits it; a Unity
compile error in an AI file is not ours (wait 3 minutes, retry).

All Unity files are under `unity/Assets/Scripts/`.

## Shared interfaces (fixed: build against these)

```csharp
// E. src/Ygo.Engine/Presentation/OwnerTags.cs
namespace Ygo.Engine.Presentation {
    public static class OwnerTags {
        /// A duelist's short tag for small boxes: first name (titles skipped), upper case, at most 8 characters
        /// (longer: 7 + "…"). "" for an empty name. Design note B, rules 1 and 2.
        public static string Short(string name);
    }
}

// E. DuelNarrator: the viewer's own cards may be named even face-down.
public Func<CardRef, uint>? AnyCodeAt { get; set; }   // the code at a place whatever its facing; 0 unknown
public int Viewer { get; set; } = -1;                 // the seat reading the log (0 when you play), -1 watching
// AnyCodeAt is asked ONLY for a place whose Controller == Viewer. Never for another seat.

// E. BoardState: the card at a place asked of the core, whatever its facing (for AnyCodeAt).
public static uint CodeAt(Duel duel, Protocol.CardRef place);

// E. DuelText: zone words as the viewer sees them (design note F).
public static string Zone(CardRef card, int viewer);                  // an empty zone: "your Monster Zone, leftmost"
public static string CardPlace(CardRef card, int viewer, bool withPosition); // a card: "your Monster Zone" (+ ", leftmost")

// For mutant runs (each makes its rows fail; never set outside checks):
public static bool DuelNarrator.DebugOldAttackLines;   // E
public static bool DuelText.DebugZoneNumbers;          // E
public static string BoardView.DebugStage1Mutant = ""; // U1 creates it; U1 and U2 read it. Set by `-boardmutant <name>`.
```

`-boardmutant <name>` (U1 adds the flag beside `-boardcheck`'s parsing; only read on a `-boardcheck` run) sets
`BoardView.DebugStage1Mutant`, and for `oldlog` / `zonenumbers` the two engine switches. Names and the rows that must
fail are in each item below. The check logs `board check: mutant <name>: row <id> must fail`.

Check rows are logged in the `-boardcheck` format: `board check: ok   S1-<id> <what>` / `board check: FAIL S1-<id> ...`.
U1's rows live in `BoardStage1Rows(...)` (`DuelController.BoardCheck.Stage1.cs`), U2's in `BoardStage1bRows(...)`
(`.Stage1b.cs`); `BoardCheck` runs both at its end, after its own rows, on a staged duel of their own (fixed seed,
normal speed where a row measures time: set `Fx.Tempo` back afterwards). Rows that resize the window put it back on
every exit path (DEVELOPING.md "A check that resizes the window"). Rows never write settings.

## Item 1. Zone frames: already built

`Playmat.ZoneNeutral` `#8C96A8` on both sides and the seam (`Playmat.cs:99`, `:218-219`), built with JAK-97. Row:
`-padcheck` 104, mutant `-padmutant goldzones`. Nothing to build. The Evidence Collector reruns row 104 and its mutant
and looks at the bright-mat and dark-mat screenshots. "Keep mat accent colours away from gold" (mat data, the gold
`SpaceYou` accent `#FFC24A` still paints the mat and its motes): not in this stage, see Leftovers.

## Item 2. One damage number per hit, on the LP plate (U1)

Today three numbers can show (design note A "Today"): the big floater at mid-field (`BoardFx.LifePoints`), the plate's
change chip (set by `Render`, which runs before `Fx.Play`, `DuelController.cs:3154-3157`), and the attack arrow's
readout (`BoardView.ShowAttackArrow`, `AttackArrow.cs`).

Build design note A, points 1 to 8, with these decisions:

- The big number is born at the chip's place on the plate and becomes the chip (A1 to A4). Reduced motion: no pop, no
  shrink, no slide (A4).
- The chip is not shown by `Render` while a hit for that player is about to animate (A5). New
  `BoardView.LandHit(int player, DuelEventKind kind, int amount)` shows the chip when the big number ends. Fast-forward
  (`Fx.Tempo <= 0`) and LP changes with no Damage/Cost/Recover event keep today's chip at render.
- **The LP number's roll and the plate's jolt stay where they are (at render).** The design note's decision 2 (start
  them when the number lands) is hit-effect ground: seam for JAK-98.
- Clearing (A6): a new hit on a player destroys that player's big number in flight and hides that chip, same frame;
  any `ShowAttackArrow` (a real attack or a hover preview) clears both plates' numbers.
- The arrow (A7): its readout hides on the frame a big number appears; the chevrons stay until `AttackOver`. The direct
  readout's colour `#FFD24A` becomes white.
- Shake, flash, final blow, sounds: unchanged.

For checks: `BoardView.DebugLpNumbers(int p)` (kind, text, screen rect, alpha, scale; alpha > 0.01 only) and
`AttackArrow.ReadoutShown`.

Rows (design note A "Checks"):

| Row | Asserts | Mutant that fails it |
|---|---|---|
| S1-2a | Sampled every frame over a staged direct attack (2700), a battle (300) and a second direct attack 0.3 s after the first lands, normal speed: at most one LP number per plate on every frame; no frame with a number and the arrow readout together; first big text "−2700", the chip "−2700" after it | `twonumbers` (chip at render and the old floater path) |
| S1-2b | Geometry at 1920x1080 and 1280x720 with "−10000": the big number inside the plate's pane, clear of the LP number, the name tab and the turn tag, on screen | `midfield` (start at `PlayerSide`) |
| S1-2c | A second hit 0.2 s after the first: from its first frame exactly one number, the second's. A new arrow with a chip up: no number that frame | `keepold` |
| S1-2d | Reduced motion: scale 1 and a still position on every sampled frame. Fast-forward: no big number, the chip at render | `motion` |

Shots: `board-s1-hit-<w>x<h>.png` (the big number on the plate), `board-s1-chip-<w>x<h>.png`.

## Item 3. The log names cards (E, and one app row by U2)

**Attack lines** (`DuelNarrator.cs`, `Msg.Attack`): design note F "Templates", all six cases and the 90-character rule.
The attacker's and target's codes come from `CodeAt` (public); for a place controlled by `Viewer`, from `AnyCodeAt`.
With `Viewer < 0` (watching) nothing says "your" and no face-down card is named. The hidden seat's face-down cards are
never named (test this: it is the leak this change could cause). If `CodeAt` does not yet reflect the board at
`Msg.Attack`, fix that inside the narrator's inputs, not by guessing.

**Zone words** (`DuelText.Zone`, `PromptPresenter.cs:341` and `:452`): design note F "Zone words". Columns are counted
as the viewer sees them (the opponent's reversed). A card's label gets its position only when another choice in the
same list would read the same. Prompt answers are indexes, not labels, so replays and `ResponseLog`s are unaffected:
prove it (a recorded replay still plays to the same result). Check that nothing in `src/` or `unity/` matches on the old
label strings (grep "Monster Zone", "Zone {", "from zone") and say what you found; `src/Ygo.Engine/AI/**` is read-only
for you: if an AI file depends on a label, stop and report.

U1 wires `Viewer` and `AnyCodeAt` where the narrator is made (`DuelController.cs` ~2360 and ~2902): `Viewer` = 0 when
you play, else -1; `AnyCodeAt = place => BoardState.CodeAt(duel, place)`.

Rows:

| Row | Where | Asserts | Mutant |
|---|---|---|---|
| W1 | harness `--board-words-test` | The six attack templates on staged duels (real core, fixed decks): face-up into face-up both ways, into an unknown face-down card, into the viewer's own face-down card (named), direct both ways, watching (no "your"), an unknown attacker; a 63-character card name pair obeys the 90-character rule | `DuelNarrator.DebugOldAttackLines` |
| W2 | same | With the viewer at seat 0, an attack into seat 1's face-down monster never contains its name; with `Viewer` -1 no face-down card is named for either seat | (remove the Controller == Viewer guard) |
| W3 | same | Zone words: seq 0..4 give the five words in order for your zones, reversed for the opponent's; both Extra Monster Zones; Field Zone; no label over every zone contains a digit; two same-named cards in one list get different labels, one alone gets none | `DuelText.DebugZoneNumbers` |
| W4 | same | `OwnerTags.Short` over every `personalities/*.profile` name: length <= 8, no tag is a title word, tags pairwise distinct; the six examples of design note B | (cut at 6) |
| W5 | same | A replay recorded before this change (use an existing fixture or record one with the old build of the harness: say which) plays to the same winner and turn count | none |
| S1-3 | `-boardcheck` (U2) | Over the check's whole duel no log line and no choice label matches `[Zz]one \d` | `oldlog`, `zonenumbers` |

`--texts-check`, `--campaign-test` and the harness tests that read narrator lines (`LessonTest`, `HumanTurnTest`,
`ReplayAnalyzer` and the others that construct a `DuelNarrator`) must still pass: run them and report.

## Item 4. Indicators change together (U1)

Cause: `Render` writes the ring (`UpdatePhaseButton`, `_phaseLabel`), the header (`_header`) and the lit plate
(`SetActivePanel`, the "Your turn" tag) from the board at once; the banners (`BoardFx.TurnBanner`, `PhaseBanner`) play
later in the same batch at their time `at`.

Design: `BoardView` keeps the **shown** turn state `(turn, turnPlayer, phase)`. The ring's turn and phase words, its
colour, the header line and the lit plate read the shown state, never the board.

- `Render(BoardState board, bool deferTurnDisplay = false)`. Only the duel step (`DuelController.cs:3154`) passes
  `true`. Every other `Render` call syncs the shown state from the board at once (replay jumps, settings redraws,
  staged checks).
- With `deferTurnDisplay` and `Fx.Tempo > 0`, `Render` leaves the shown state alone. `BoardFx.Play` then schedules, for
  each `NewTurn` and `Phase` event at its time `at` (the banner's start), `_board.ShowTurnState(...)` (`NewTurn`: turn
  + 1, the event's player, phase 0; `Phase`: the event's phase), and after its loop a sync from the board at the time of
  the last such event (at once when the batch has none). So the shown state always ends equal to the board.
- Phases with no banner (Draw, Main Phase 1, the battle steps) change the ring at their own time in the batch.
- Fast-forward (`Tempo <= 0`), a new duel, `Turn == 0`: sync at once.
- "The frame the banner enters" = the banner's first animated frame (its `Animate` start), not the frame its object is
  created.
- Not moved: the "turn" sound (`DuelController.cs:3156`), the `_waiting` words, the phase bar's `canAdvance` (it reads
  the prompt). Seam for JAK-95 (banners, the turn header pill).

For checks: `BoardView.DebugTurnDisplay` (ring turn text, ring phase text, header text, lit plate) and
`BoardFx.DebugBanner` (text and alpha of the banner showing, "" none).

| Row | Asserts | Mutant |
|---|---|---|
| S1-4a | A staged batch at normal speed (a 0.6 s move, then `NewTurn`, then `Phase` Standby): on every frame the ring's turn, the header's turn and player and the lit plate agree; the ring never shows the next turn before the turn banner's first frame, and shows it on that frame; while "STANDBY PHASE" is visible the ring and header say Standby | `earlyring` (Render writes from the board) |
| S1-4b | After the batch, and after a fast-forwarded batch, the shown state equals the board | `nosync` |
| S1-4c | A non-step `Render` (a replay jump) shows the board's turn on that frame | none |

## Item 5. Old news clears (U1)

`BoardView.Callouts.cs`: a callout lives `CalloutLife` 3 s from its birth, whatever the chain does.

- `ChainEnd` at its time in the batch: every callout's `Until = min(Until, now + 0.5)`.
- `NewTurn` at its time: every callout's `Until = min(Until, now)` (the 0.35 s fade starts then).
- Fast-forward: callouts go at once on either.
- No two callouts whose alpha is above 0.05 may overlap on any frame. A callout that is fading out and would share its
  slot with a newer one is removed at once.
- The chain panel and the link badges are unchanged (`ClearChain`). The chain lane is JAK-100's.

| Row | Asserts | Mutant |
|---|---|---|
| S1-5a | Normal speed: a callout born at t0, `ChainEnd` at t0 + 0.3: its alpha is 0 (or it is gone) by t0 + 0.3 + 0.5 + 0.35 + one frame, and it is still fully shown at t0 + 0.3 + 0.4 | `stalecallout` |
| S1-5b | A callout, then `NewTurn`: fading from that frame, gone within 0.35 s + one frame; never visible on a frame where the ring shows the new turn's Draw Phase 0.4 s in | `stalecallout` |
| S1-5c | Three callouts in a chain, then a fourth as the first fades: on every frame no two visible callout rects intersect | `overdraw` |

## Item 6. Owner tags up to 8 letters (E the rule, U2 the boxes)

`BoardView.OwnerTag` (`BoardView.cs:31`) returns YOU / OPP when you play (unchanged), else
`OwnerTags.Short(_names[controller])`. Boxes, face and fit: design note B "Boxes" (Barlow Condensed SemiBold, Caption,
`Ui.OneLine` to the floor; RECENT band text box 54x19; drawer column 56 wide; the callout and chain-row boxes keep
their size).

| Row | Asserts | Mutant |
|---|---|---|
| S1-6 | A CPU-vs-CPU duel with a duelist whose first name has 8 letters (Shepherd Wren): the RECENT band text is "SHEPHERD", one line, font size at least the floor, inside its band at 1280x720 and 1920x1080; the drawer tag the same | `sixletters` |

Shot: `board-s1-recent-<w>x<h>.png`.

## Item 7. Small text slips

**7a. The header's trailing dash (U1).** Build the parts and join the non-empty ones with `"  -  "` (design note E
"Header", the six states). Row S1-7a: for each state `_header.text` equals the table and matches `^[^ -].*[^ -]$`.
Mutant `dash`.

**7b. Speech bubbles (U2).** Design note C: both bubbles in the gap between the two plates, 360x86 in the play layout
(`380 * scale - 20` wide), tail toward their own plate, at most 3 lines, best fit to the floor then "…"; no scale pop
in Reduced motion. Row S1-7b: at 1920x1080, 1280x720 and 1280x800, both layouts, both seats, a 60-character line: the
bubble inside the field, no wider than the plate's pane, intersecting no plate pane, no pile or pile label, no hand
card, not the header, not the other bubble; at most 3 lines; font at least the floor. Mutant `oldbubble`. Shots:
`board-s1-bubbles-<w>x<h>.png`.

**7c. Field Spell backdrop (U2).** Design note E: art alpha 0.30 at colour 0.70, a black `FieldShade` over it at
`0.40 * fieldAlpha / 0.30`; Reduced motion jumps to the target. `Playmat.DebugFieldSpell(p)` for the row. Row S1-7c:
with a flat white test picture (made by the check, never a card picture) the values settle at 0.30, 0.70 and 0.40
(each within 0.01); gone with the Field Spell; the contrast rule of the note's table on the colours read back. Mutant
`brightfield`. Shots on a bright mat and a dark one: `board-s1-fieldspell-<mat>-<w>x<h>.png`.

## Item 8. Dark plates under hints (U2)

Design note D: one helper `Ui.HintPlate(Text)` (`#0A0E16` alpha 0.85, padding 8 and 3, hugging the text, inactive when
the text is empty, no raycast), used by `_waiting` (`BoardView.cs:912`) and the pile labels (`CardView.Pile`, which
already had a plate on every mat: it moves to the shared recipe). The designer found no other plateless hint under the
Chain chip (owner decision 6).

| Row | Asserts | Mutant |
|---|---|---|
| S1-8a | `_waiting` and each pile label: text shown means plate active with the recipe's colour and containing the text's rect grown by (8, 3); empty text means plate inactive | `noplate` |
| S1-8b | Contrast of each text colour over the plate over the brightest mat block `#BDB190` and the dark block `#61130E`: at least 4.5 | `noplate` |

Shots: `board-s1-hints-<mat>-<w>x<h>.png` on a bright mat (`vera`) and a dark one (`infernity`), 1280x720 and
1920x1080.

## Verify

- E: `dotnet build src/Ygo.Harness -c Release -o build/bin/board1-e` then `--board-words-test`, `--texts-check`,
  `--campaign-test`, and the narrator-reading tests named above.
- U1, U2: build a check copy of the game into `build/qa-board1-<name>` (never `build/unity`), under the shared lock
  (`build/.unity-lock`, one build or run per lock, `sleep 100` before re-taking), then `-boardcheck <folder> -mute
  -mods <fresh absolute folder> -pics <the real images> -logFile <absolute>`; confirm the window appeared on screen.
  A row that fails with the mouse moved or the screen locked is rerun before code is blamed.
- Evidence Collector, fresh build: `-boardcheck`, `-layoutcheck`, `-padcheck`, `-controlscheck`; shots at 1280x720,
  1280x800 and 1920x1080 on a bright mat and a dark one, every one looked at; every mutant run once; a real duel
  watched at normal speed (`-watchshots`) for items 2, 4 and 5; an old save and old replays loaded.

## Seams left for later stages

- JAK-95 (banners, the header pill): the header keeps its line; banners keep their words and colours; the turn sound is
  not moved.
- JAK-96 (display modes): nothing here is a setting.
- JAK-98 (hit effects): the LP roll and jolt still start at render; shake, flash and final blow untouched; the big
  number's pop is the only new motion.
- JAK-100 (log drawer, chain lane): the log's place and size are untouched; only its words changed. The chain panel is
  untouched.

## Leftovers to file

- Mat accents near gold (`SpaceYou` `#FFC24A`, LIGHT, DIVINE, EARTH, signature mats): the frames are neutral, the mat's
  own tint and motes are not. Data and palette work.
- The play layout's gold title (`BoardView.Play.cs:62`, `#FFC940`): JAK-95's.
- Callout and chain-row tags still cut 20 of 113 names (decision 4).

## Owner decisions (defaults taken; recommendation first)

1. **The damage number is born on the plate and becomes the chip** (taken). Offered: a big number only, no chip after.
2. **The LP roll and jolt stay at render in this stage** (taken; JAK-98 moves them with the hit effects). Offered: move
   them to the moment the number lands now (the designer's recommendation: the three then tell one moment).
   **Decided (owner, 2026-12-18): leave it for JAK-98.**
3. **Any attack arrow, hover previews included, clears the numbers; the arrow's readout hides when a number appears;
   the direct readout is white, not `#FFD24A`** (taken). Offered: only a real attack clears; keep the colour.
   **Decided (owner, 2026-12-18): keep the arrow's damage preview as built.**
4. **Tags are first names with titles skipped** (Captain, Professor, Sir and the rest of design note B's list), up to
   8 letters, longer cut to 7 and "…" (taken). Callout and chain-row boxes keep their size, so 20 of 113 names are cut
   there. Offered: a `tag:` line per profile; or widen those two boxes by 10 px.
   **Decided (owner, 2026-12-18): widen those two boxes by 10 px before the stage closes (JAK-127).**
5. **Speech bubbles go between the two plates**, 360 wide, tails to their own plate (taken: the top plate has no room
   above it, so "above the plate" works for one seat only). Offered: the bottom seat's above its plate, the top seat's
   beside its plate.
6. **"Hints under the Chain chip" is read as the waiting line**, the only text there without a plate (taken). Pile
   labels already had a plate on every mat; they move to the shared recipe. Say if another text was meant.
7. **Field Spell art at 0.30 alpha, 0.70 grey, with a 0.40 black shade** (taken). Offered: 0.30 alone (zone frames drop
   to 1.89:1 on a dark mat under bright art).
8. **A callout fades 0.5 s after its chain ends, as the ticket says**, even when that is under the 3 s it had (taken).
   A lone quick effect's text is on screen for less time than today; the card is a hover away and the log has the line.
   Offered: a floor of 1.5 s from its birth. **Decided (owner, 2026-12-18): 0.5 s, no floor.**
9. **Zone words: leftmost, 2nd from left, middle, 2nd from right, rightmost, as you see them**; a card's label gets
   its position only when two choices would read the same (taken). Offered: always the position; ordinals only.
10. **Log lines: "Mika's Cyber Dragon attacks your face-down Man-Eater Bug"** (taken). Your own face-down card is
    named to you only; the opponent's never.
