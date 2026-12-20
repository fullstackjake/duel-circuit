# Board redesign, stage 3: Board display modes and the first-run chooser (JAK-96), spec, 2026-12-19

Parent: JAK-93 (designs approved by the owner on 2026-12-05; board 7 of the design canvas, "Display modes: Classic,
Clear, Custom", and the header pill of board 3). Stages 1, 2 and 4 are pushed. The owner's principle: readability
features are the player's choice, never forced. Classic, the board as it is now, is the default.

The exact layout, sizes, colours and words are in the UI Designer's note, `jak96-stage3-design.md` in the shared notes
folder (`~/Library/Application Support/Claude/side-session-notes/local_9e313197-1698-4604-b4e3-b9b8ae42e610/`).
**This spec decides; the note gives the numbers.** Where they differ, this spec wins. Code is named by function, not by
line: the code wins.

## What the player gets

1. Settings has a "Board display" entry with three modes: **Classic** (the board as it is today), **Clear** (bigger
   text and labels where things are hard to read) and **Custom** (each feature its own switch).
2. Six switches now, a seventh later (see Owner decisions 1 and 2):

   | Switch | Choices | Classic | Clear | Built here |
   |---|---|---|---|---|
   | Card stats (Level, ATK, DEF) | Small / Large | Small | Large | yes |
   | Label size (piles, prompts, log) | Standard / Large | Standard | Large | yes |
   | Action tags ("Can play", "Target") | Off / On | Off | On | yes (on `PlayableTabs`) |
   | Turn header (turn, player, phase) | Off / On | Off | On | yes (stage 2's pill) |
   | Set card labels (your own) | Off / On | Off | On | yes |
   | Hit effects | Bold / Gentle | Bold | Bold | yes, as far as today's effects go |
   | Duel log | On request / Always open | On request | On request | no: with the drawer, JAK-100 |

3. The first time a duel of your own starts, a chooser shows Classic and Clear side by side, each with a small live
   board made of the game's own plain card faces, one button under each, and a line that points to Custom. Shown once.
4. Nothing changes for a player who never opens the setting: old settings and old saves start on Classic.

## Rules that bind

- **Classic leaves the board as it is.** With every switch at its Classic value, nothing this stage adds is built into
  the board: no new object, no changed size, colour or place. Row S3-0 and the test pass's picture compare prove it.
- **Drawing only.** Nothing here sends, delays, reorders or drops anything that goes to the core, and nothing changes
  `BoardFx`'s holds: the same duel with the same answers plays to the same end in every mode (`-replaycheck`, row
  S3-9). The chooser opens before the duel is created or with the duel's step not yet started; it never opens during a
  prompt.
- **Old saves must load.** The choice lives in the settings (`PlayerPrefs`), never in a save. No save format changes.
- **No card pictures.** The chooser's boards are drawn from plain card faces (`CardFace.PlainOnly`) even when the
  player has pictures installed. Rows make their own flat-colour or filler files.
- Checks never see the chooser unless they ask for it: on a check run (`DuelController.IsCheckRun`) it is not shown
  and the choice is not written, except by the rows below and with `-chooser`.
- Rows never write settings: they use `BoardDisplay.Override` and an in-memory store, and put both back on every exit
  path.

## Shared interfaces (fixed: build against these)

Stubs for all of this are in the tree before the builders start (they compile and do nothing).

```csharp
// BoardDisplay.cs (new; part A owns it)
namespace YgoCampaign.Game {
    public enum BoardMode { Classic = 0, Clear = 1, Custom = 2 }

    /// The Board display setting: a mode and, in Custom, one value per switch. Classic and Clear are fixed sets of
    /// values; Custom reads the saved switches. Everything the board draws asks the properties below, never the mode.
    public static class BoardDisplay {
        public struct Switches {
            public bool LargeStats, LargeLabels, ActionTags, TurnHeader, SetLabels, GentleHits;
            public static Switches Classic { get; }   // all false
            public static Switches Clear { get; }     // LargeStats, LargeLabels, ActionTags, TurnHeader, SetLabels true; GentleHits false
        }

        // What the board draws by (Override ?? the mode's set ?? the saved Custom switches).
        public static bool LargeStats { get; }
        public static bool LargeLabels { get; }
        public static bool ActionTags { get; }
        public static bool TurnHeader { get; }
        public static bool SetLabels { get; }
        public static bool GentleHits { get; }    // true also whenever FxSettings.ReducedMotion
        public static Switches Current { get; }   // the six above (GentleHits without Reduced motion folded in)

        // The saved setting.
        public static BoardMode Mode { get; set; }             // set: saves, raises Changed
        public static Switches Custom { get; set; }            // the saved Custom switches; set: saves, raises Changed
        /// Mode becomes Custom, starting from what was showing (so Classic -> Custom changes nothing on the board).
        public static void MakeCustom();
        public static bool Chosen { get; }                     // the chooser has been answered (or dismissed)
        public static void Choose(BoardMode mode);             // Mode = mode, Chosen = true
        public static event System.Action? Changed;            // the board redraws on it

        // Checks and previews.
        public static Switches? Override;                      // one run or one row: wins over the saved setting
        /// Draws as `s` until disposed (the chooser's two little boards). Nests; puts back what was there.
        public static System.IDisposable As(Switches s);
        /// Where the setting is kept. PlayerPrefs by default; rows swap in a dictionary to stage old settings.
        public interface IStore { bool Has(string key); int Get(string key, int fallback); void Set(string key, int value); }
        public static IStore Store { get; set; }
        public static Switches? Parse(string arg);              // "classic", "clear", "custom:slahcg"
        public static string Describe();                       // "Classic", "Clear", "Custom (stats Large, labels Standard, ...)"
    }
}

// FxSettings.cs (part A): PlayableTabs keeps its name and its key, and is the Action tags switch.
public static bool PlayableTabs { get; set; }  // get => PlayableTabsOverride ?? BoardDisplay.ActionTags; set => Custom's ActionTags
// FxSettings.Shake / Flashes are NOT changed. Part C reads BoardDisplay.GentleHits where a hit shakes or flashes.

// CardView.cs (part B)
/// The word on the action tag of the cards being built now: "CAN PLAY" (default) or "TARGET". BoardView sets it
/// around its card building; CardView reads it when a highlighted card gets its tag.
public static string ActionWord = "CAN PLAY";
/// While true, every face CardView builds is a plain card (CardFace.PlainOnly), whatever pictures are installed.
public static bool PlainFaces;
/// For checks: the Large stat plate of this card, or null (Small, not a monster, face-down, off the field rule).
public (Rect screen, string text, int fontSize, Rect nameBar, Rect art, Rect textBox)? DebugStatPlate { get; }
/// For checks: the action tag's word ("" none), and your own set card's label ("" none) with its screen rect.
public string DebugActionTag { get; }
public (string text, Rect screen, int fontSize)? DebugSetLabel { get; }

// BoardView (part C)
/// For checks: the turn header pill (null when off or not built): words, colour, screen rect, alpha.
public (string text, Color fill, Rect screen, float alpha)? DebugHeaderPill { get; }
/// For checks: every board label that follows Label size: its name, font size and screen rect.
public IReadOnlyList<(string name, int fontSize, Rect screen, string text)> DebugLabels { get; }
/// For checks: one line per drawn thing on the board (path, rect in canvas units, text, font size, colours), sorted.
/// Two boards that look the same give the same dump. Moving parts (motes, pulses) are left out.
public string DebugDump();

// BoardChooser.cs (new; part A)
public sealed class BoardChooser : MonoBehaviour {
    /// Opens the chooser over `canvas`; `done` runs once with the mode picked (Classic when it is dismissed).
    public static BoardChooser Open(RectTransform canvas, System.Action<BoardMode> done);
    public static bool IsOpen { get; }
    public (Rect classic, Rect clear, Rect classicButton, Rect clearButton, int focus, string title, string customLine)? DebugLayout { get; }
    public void DebugPick(BoardMode mode);
}

// DuelController (part A)
// `-boarddisplay classic|clear|custom:<letters>` sets BoardDisplay.Override for the run (letters of the switches that
// are on: s stats, l labels, a action tags, h header, c set card labels, g gentle hits; "custom:" alone is all off).
// `-chooser` lets the chooser show on a check run. `-boardmutant` names of this stage: BoardStage3MutantNames.
```

Settings keys (all `PlayerPrefs` ints): `boardMode` (0, 1, 2), `boardChosen` (0, 1), `boardLargeStats`,
`boardLargeLabels`, `playableTabs` (the existing key: Custom's Action tags), `boardTurnHeader`, `boardSetLabels`,
`boardGentleHits`. `boardLogOpen` is reserved for JAK-100 and not read.

**Old settings.** No `boardMode` key: the mode is Classic, `Chosen` false. One exception, so nobody's board changes:
no `boardMode` key and `playableTabs` is 1 (the player turned the ▶ tabs on before this stage): the mode reads as
Custom with Action tags on and everything else off, which is their board as it is. Nothing is written until the
player picks something.

## Part A. The setting, the Settings screen, the chooser (Unity Architect)

Files: `BoardDisplay.cs`, `FxSettings.cs`, `MenuScreens.cs` (the rows), new `BoardChooser.cs`, `DuelController.cs`
(the flags, the chooser's hook, the mutant lookup; the three `BoardStage3?Rows` call lines are already there),
`DuelController.BoardCheck.Stage3a.cs` (rows S3-1, S3-7, S3-8, S3-9). Touch nothing else. If the duel's gear menu
(`BoardView.Play.cs`, part C's) should get a "Board display" row, tell the architect; do not edit it.

**Settings (design note A).** Under DUEL PRESENTATION, a row "Board display" whose value steps Classic, Clear, Custom.
In Custom the six switch rows show under it, indented as the note says; in Classic and Clear they are not there.
Stepping to Custom calls `MakeCustom()` the first time (the switches start from what was showing); after that Custom
keeps its own saved switches. The old "Playable card tabs" row goes: it is Custom's "Action tags". Pad, keys and
mouse step the rows as every Settings row does (`_padRows`, `_rowSteps`).

**The chooser (design note E).** `BoardChooser.Open` on the board's canvas, modal (a scrim, focus trapped), two cards
side by side: a live little board each (four or five plain-face cards built by `CardView` inside
`BoardDisplay.As(Switches.Classic)` and `As(Switches.Clear)` with `CardView.PlainFaces` true: a monster in Attack
Position, one in Defense Position, a set card of yours, a playable card with its tag in Clear), the mode's name, two
lines of what it is, a button. Under both, the line that points to Custom. Mouse: click a button. Keys: Left/Right
move, Enter or Space picks, Esc picks Classic. Pad: stick or D-pad moves, A picks, B picks Classic. Focus starts on
Classic (the default; the note may argue for no default focus). Reduced motion: no entrance motion.

**When it opens.** Once, the first time a duel with a human seat is about to start, in any mode of play (Free Duel,
campaign, the first duel of a new game, Alley, Road, Cup, puzzles, lessons that you play): before the board's first
prompt, with the duel's step not started. Not for a watched duel, a replay, or a check run without `-chooser`. Picking
calls `BoardDisplay.Choose`, the board redraws, the duel starts. `Chosen` is written then, so a crash before a pick
shows it again. Find every place a human duel starts and put the hook in one shared spot; say in the report which
entry points you proved.

**Launch log.** One line at start: `board display: <Describe()>, chooser <pending|done>` (the test pass reads it for
the old-settings runs).

## Part B. On the cards (Unity Architect)

Files: `CardView.cs`, `CardText.cs` if the fit needs it, `DuelController.BoardCheck.Stage3b.cs` (rows S3-2, S3-4,
S3-6). Touch nothing else.

**Card stats, Large (design note B; owner decision of 2026-12-05).** For a face-up monster on the field with
`BoardDisplay.LargeStats`: Level (Rank, or Link rating, for those cards), ATK and DEF in **one plate on the card's
bottom edge, a little wider than the card, over the card's own text box only**. It never covers the name bar or the
artwork, on a pictured face and on a plain one, in Attack and in Defense Position (sideways), for the opponent's
turned cards (the plate reads upright), at 1280x720, 1280x800 and 1920x1080, in the play layout and the developer
layout. Stat changes keep their colours and arrows (`StatLine`'s rich text). A Link monster has no DEF. The Small
strip is not drawn when the plate is. Hand cards, piles, the pile viewer, pickers and the deck editor keep Small:
Large is the field's.

Where a card is too small for the note's size, the plate's text shrinks to the card floor and drops parts in the
order the note gives; it grows no higher than the text box. Small is today's strip, untouched, same code path.

**Set card labels (design note D).** Today your own face-down cards wear a small name tag (`Peek`, 10). That stays as
it is with the switch off. On: the label the note draws (the name larger, and the kind: "Trap", "Spell", "Monster"),
inside the card, clear of the "set this turn" tag and the SET tag. Only cards the viewer may see: `reveal`, as today.
The opponent's set cards never get one.

**Action tags (design note C).** With `FxSettings.PlayableTabs` (= `BoardDisplay.ActionTags`): the tag above a
highlighted card carries `CardView.ActionWord` as a word, in the note's colours ("CAN PLAY" on gold, "TARGET" on
white), in place of the ▶ glyph. Piles too. Off: no tag, as today's default.

**Plain faces on request:** `CardView.PlainFaces`.

## Part C. On the board (Unity Architect)

Files: `BoardView*.cs`, `PromptPanel.cs` (the decision panel's detail and status rows), `BoardFx.cs` (the hit's shake
and flash only), `Ui.cs` / `UiTheme.cs` if a helper is needed, `Playmat.cs` if a label lives there, `DuelController.BoardCheck.Stage3c.cs` (rows S3-0, S3-3, S3-5, S3-6b, S3-10).
Touch nothing else, and not `CardView.cs`: pile labels are drawn there, so part B applies Label size to them through
the helper below.

**Label size (design note F).** One helper, in `BoardDisplay.cs`'s neighbour or `UiTheme` (part C adds it, part B
calls it): `public static int BoardView.LabelSize(TextRole role)`: the role's size, or the note's Large size when
`BoardDisplay.LargeLabels` (the stub returns the role's size). It applies to the note's list: the pile labels, the
prompt's detail and status text, the waiting line, the log, the hints. Each such text is listed by `DebugLabels`.
Large must fit: no label leaves its plate, covers a card, or is cut where Standard was whole, at the three sizes.
"Card text size" keeps working on what it already scales and multiplies nothing twice.

**Turn header (design note G; board 3's pill).** With `BoardDisplay.TurnHeader`, in the play layout: a pill, "Turn 6 ·
Mika's turn · Main Phase 1" ("Your turn" for you; the note gives every case, replays and the Alley's "Turn 34 / 40"
included), blue on your turn (the near seat's when watching), red on theirs, where the note puts it. It reads the
**shown** turn state (stage 1), so it changes on the frame the ring changes, and it pulses with the ring
(`PulseTurnRing`; Reduced motion: no growth). It covers no zone, hand, plate, pile, the ring, the title or the corner
buttons. Off: not built. The developer layout keeps its header line and gets no pill.

**Hit effects: Gentle.** Where a hit shakes the board or flashes the screen (`BoardFx`'s damage and final blow), it
does so only when `!BoardDisplay.GentleHits`. Nothing else of a hit changes, and no time: the holds are the same in
Bold and Gentle. JAK-98 gives both settings their full design.

**Action word.** `BoardView` sets `CardView.ActionWord` to "TARGET" while the prompt on screen asks the viewer to pick
cards (a card or target selection), "CAN PLAY" otherwise, around its card building, and puts it back.

**Redraw.** `BoardDisplay.Changed` redraws the board (the Settings screen can be opened during a duel).

## What the design note changed (accepted; the rows below are read with these)

1. **A Defense Position card's plate sits under the card**, upright, rising 6 units into its bottom long edge, which is
   frame margin on every face. A sideways card's text box is a 23 x 80 upright strip and no one-line plate fits it. For
   this case S3-2a reads: the plate intersects no name, art or attribute rect and overlaps the card's screen box by no
   more than 6.5 units.
2. **The opponent's pictured cards wear the plate at the top of the screen**: a picture is not turned back as a plain
   face is, so its text box, and its own bottom edge, are up there. The words read upright. Plain faces: at the bottom.
3. **Pile labels may touch the neighbouring pile's border**: Large by no more than 1.0 unit, Standard by today's 3.5
   (it does so today). S3-3a uses these figures. A plate's own padding: `HintPlateFollower.Padding` (stubbed in).
4. **The waiting line's Large is 18**; the log takes the larger of 18 and its Card text size, never the product.
5. **Pile action tags sit inside the pile's top**; a hand of 12 or more may hide a tag's last letters under the next
   card (accepted).
6. **The pill is at most 372 wide**: it shrinks from 20 to 16, then cuts the name with "…".
7. **Sizes on the type scale**: tags 14 (board 1 drew 13), the pill 20 (board 3 drew 19). A Link monster reads
   `LINK-2`, as the small strip does. The plate's text is 17 at most.
8. Your own set cards never wear the SET strip today, so "clear of the SET tag" has nothing to clear.

## Check rows

Logged in the `-boardcheck` format (`board check: ok   S3-<id> <what>` / `board check: FAIL S3-<id> ...`), run by
`BoardCheck` after stage 2's, on staged boards of their own with the check's duel paused, as stages 1 and 2 do.
Geometry rows run at 1920x1080, 1280x800 and 1280x720 and put the window back on every exit path. Each row sets
`BoardDisplay.Override` for itself and puts it back, so **every S3 row runs the same on a `-boarddisplay classic` and
a `-boarddisplay clear` run**; stage 1's and stage 2's rows must pass on both too.

| Row | Part | Asserts | Mutant that fails it |
|---|---|---|---|
| S3-0 | C | Classic is the board as it was: with `Switches.Classic`, a staged board (monsters in both positions on both sides, your set cards, a Trap set this turn, piles, a prompt with a playable card) holds none of this stage's objects (no stat plate, word tag, set label, pill), every `DebugLabels` size equals its role's, and `DebugDump()` is the same string before and after a round trip through Clear and back; in the play layout and the developer layout | `leakclassic` (Classic draws the pill and Large labels) |
| S3-1a | A | The table: `Switches.Classic` and `Switches.Clear` are the ticket's values; Mode Classic, Clear and Custom each give the right six through the properties; `Changed` fires once per set | `cleartable` (Clear leaves Card stats Small) |
| S3-1b | A | Round trip on an in-memory store: every mode and every one of the 64 Custom sets written, read back by a fresh read, equal; Custom's switches survive a trip to Classic and back; `MakeCustom()` from Classic and from Clear changes nothing that is drawn | `losecustom` (Custom's switches are not saved) |
| S3-1c | A | Old settings: an empty store reads Classic, not chosen; a store with only `playableTabs` 1 reads Custom with only Action tags on, not chosen; a store with every older key of `FxSettings` set and no board key reads Classic; none of these reads writes a key | `oldclear` (no key reads as Clear) |
| S3-1d | A | The Settings screen: the row steps Classic, Clear, Custom and back by click, by keys and by the pad; the six switch rows are there only in Custom; each steps its switch and the board's property follows; the old "Playable card tabs" row is gone; the text rule holds at the three sizes | `norows` (Custom shows no switch rows) |
| S3-2a | B | The Large plate, at the three sizes, both layouts, pictured (a flat-colour test picture the check makes) and plain faces, Attack and Defense Position, both seats: one plate; inside the card's text box top and bottom; its rect intersects neither the name bar nor the art; no wider than the note's overhang; the Small strip absent; text at least the card floor on screen; the opponent's reads upright | `plateonart` (the plate sits at mid-card) |
| S3-2b | B | Its words: Level, Rank and Link rating by card kind; ATK and DEF; no DEF on a Link monster; a raised ATK and a lowered DEF keep `StatLine`'s colours and arrows; "?" stats | `platenolevel` (the Level part is dropped) |
| S3-2c | B | Small is today's: with Large off the strip's rect, text, font and size equal those of the same card built with the stage's code switched off (`DebugStage1Mutant` unset, values captured from constants in the row: 0.18 of the face, 11, the three `Choices`); hand cards, piles and the pile viewer show Small with Large on | `largeeverywhere` (hand cards get the plate) |
| S3-3a | C | Label size: with Large every `DebugLabels` entry has the note's size, with Standard its role's; at the three sizes each label is inside its plate, inside the screen, and intersects no card, zone label or other label; a 40-character waiting line and a long prompt status stay whole or are cut with "…" as Standard cuts | `smalllabels` (Large is ignored) |
| S3-3b | C | "Card text size" at Larger with Label size Large: no size is multiplied twice (each equals the note's table) | `doublescale` |
| S3-4 | B | Action tags: on, a highlighted hand card, field card and pile carry a tag reading `ActionWord` ("CAN PLAY", then "TARGET"), in the note's colours at 4.5:1 or better, inside the screen, one line; off, none; `-noplaytabs` still turns them off | `glyphtag` (the old ▶ tab) |
| S3-5a | C | The pill, at the three sizes: on, in the play layout, its words equal the note's table case by case (you, the opponent, a partner, watching, a replay, the Alley's count, no phase yet); blue and red by the turn shown; white at 4.5:1 or better; it intersects no zone, hand card, plate, pile, the ring, the title or a corner button; off, or in the developer layout, null | `nopill` |
| S3-5b | C | The pill moves with the ring: over stage 1's staged batch (a move, `NewTurn`, a `Phase`), on every frame its turn, player and phase equal the ring's; it pulses when the ring does and holds scale 1 in Reduced motion | `pillearly` (the pill reads the board, not the shown turn) |
| S3-6 | B | Set card labels: on, your own set Spell, Trap and monster carry the note's label (name and kind), inside the card, clear of the "set this turn" tag; the opponent's set cards and a watched hidden seat's carry none and `DebugSetLabel` is null for them; off, today's `Peek` tag is there with its rect and size (0 to 0.24 of the face, 10) | `labelleak` (the opponent's set cards get a label) |
| S3-6b | C | Action word: with a card selection prompt staged, highlighted cards read "TARGET"; with an idle command, "CAN PLAY"; after the render `CardView.ActionWord` is back to its default | `alwaysplay` |
| S3-7a | A | The chooser's layout at the three sizes: two boards side by side, the same size, each with its button under it, the title and the Custom line as the note words them; everything inside the screen; the text rule; every face in it is a plain face (`CardFace.IsPlain`) with pictures installed; the Clear board shows a plate and a tag, the Classic board neither | `picturechooser` (the boards use installed pictures) |
| S3-7b | A | The chooser by mouse, by keys and by the pad, each from a fresh in-memory store: a click on each button; Left/Right then Enter; Esc; stick or D-pad then A; B. Each ends with the mode it should, `Chosen` true, the chooser closed, `done` called once | `deadpad` (the pad does nothing in the chooser) |
| S3-7c | A | Shown once: not chosen, a staged human duel start opens it; chosen, a second start does not; a watched duel and a replay never open it; with it open the duel has not stepped (no prompt answered, `ResponseLog` empty) | `everyduel` (it opens at every duel) |
| S3-8 | A | Old settings start on Classic and see the chooser once: from the store of S3-1c, a staged start opens the chooser; picking Classic leaves `DebugDump()` as it was before the chooser opened | `oldclear` |
| S3-9 | A | Drawing only: one recorded duel (the check's own, fixed seed, scripted answers) played in Classic, in Clear and with Gentle hits gives the same `ResponseLog`, winner and turn count, and `fx.BannerHeld` plus the batch lengths' sum equal within a frame's rounding | `gentlefast` (Gentle shortens a hit's hold) |
| S3-10 | C | Gentle hits: a staged 3000 direct hit and a final blow: Bold shakes and flashes as today; Gentle and Reduced motion neither; the damage number, the chip and the hold are the same in all three | `gentleshake` (Gentle still shakes) |

Shots, saved by the rows at rest on a bright mat and a dark one, at 1280x720, 1280x800 and 1920x1080:
`board-s3-classic-<w>x<h>.png`, `board-s3-clear-<w>x<h>.png` (the same staged board in each),
`board-s3-plate-<w>x<h>.png` (a close field with both positions and both seats), `board-s3-pill-blue-...`,
`board-s3-pill-red-...`, `board-s3-labels-...`, `board-s3-setlabels-...`, `board-s3-tags-...`,
`board-s3-chooser-<w>x<h>.png`, `board-s3-settings-custom-<w>x<h>.png`. Rows use flat-colour test pictures they make
themselves; no card picture is made or copied by a row.

Each part lists, for every mutant, **every** row it fails (stage 1's and 2's included), found by running it.

## Verify

- Builders: check copies in `build/qa-board3-a`, `-b`, `-c` (never `build/unity`), under the lock
  (`build/.unity-lock`: `mkdir`, an `owner` file, one build or run per lock, `sleep 100` before re-taking, every wait
  loop capped): `-boardcheck <folder> -mute -mods <fresh absolute folder> -pics <the owner's images> -logFile
  <absolute>`, once with `-boarddisplay classic` and once with `-boarddisplay clear`; then each of the part's mutants.
  Confirm the window appeared. A row that fails with the mouse moved or the screen locked is rerun before code is
  blamed.
- Evidence Collector, fresh build in `build/qa-board3-ev`: `-boardcheck` and `-layoutcheck` in Classic and in Clear;
  every stage 3 mutant and every stage 1 and 2 mutant, each failing only its listed rows; `-controlscheck`,
  `-padcheck`, `-replaycheck`, `-tagcheck`; the chooser by mouse, keys and pad on a real launch (`-chooser`); an old
  settings file (a copy of the owner's preferences imported into the check build's own domain, never the reverse) and
  the owner's save from a copy; **Classic against the last build**: the same checks' shots from `build/qa-board2-ev`
  (stage 2's final code) and from this build in Classic, compared pixel for pixel where nothing moves, each difference
  explained or reported. Every screenshot opened. Its report goes in `build/qa-board3-ev/REPORT.md`.

## Changed while building (2026-12-19; the code and its mutant lists win over the table above)

- **S1-8a (stage 1 row) edited.** A Large pile label's plate grows by (8, 0), not (8, 3): the pile above it is 1 unit
  away. The row expects (8, 0) only for pile labels with Large labels on; in Classic it checks what it always did.
- **New rows.** S3-0b: changing the setting through `BoardDisplay` redraws a running board by itself (mutant
  `noredraw`). S3-2d: the tray's form ghost cards never wear the Large plate (mutant `ghostplate`). S3-9 has a second
  pass with a human seat answered by seeded picks.
- **New mutants.** `pausethrough` (pad Start and Terms reach the duel under the chooser; fails S3-7b), `tabsclassic`
  (old "Playable card tabs" on is read as Classic; fails S3-1c, S3-8).
- **Mutants that fail more than their own row** (all listed in the code): `glyphtag` also fails S3-6b and S3-7a;
  `leakclassic` S3-0, S3-0b, S3-3a, S3-5a; `cleartable` and `losecustom` also S3-0b; `everyduel` also S3-8 and S3-9.
- **`-chooser [folder]`** answers into an in-memory copy of the settings and is ignored with `-boardcheck`.
- **Tag width** is measured (words + 12), not fixed at 62 and 52.
- **Waiting line at Large** sits 3 units lower so its plate clears the Chain chip.
- **S3-3a** checks labels against cards, other labels, the chip and neighbouring piles, not against empty zone frames
  (Classic's Extra label already sits 4 px into one).
- **Gentle hits** stops the damage and final-blow shake and flash only; attack-strike and summon shakes stay.
- **Set labels on the chooser's little cards** are under the 14 floor (kind 12, name 10 to 11 at 1080); the text rule
  treats them as card text.
- **S3-0 compares Classic with itself**, so "Classic is unchanged" rests on the test pass's pixel compare against the
  stage 2 build.

## Seams left for later stages

- JAK-98 (hit effects): `BoardDisplay.GentleHits` is the switch; Gentle here is only "no shake, no screen flash on a
  hit". The flash caps, the final blow and Reduced motion's remaining flashes are JAK-98's.
- JAK-100 (log drawer): the "Duel log: On request / Always open" switch and its Custom row, key `boardLogOpen`. The
  drawer's text follows `BoardView.LabelSize`.
- JAK-99, JAK-101, JAK-102: untouched.

## Owner decisions (defaults taken; recommendation first)

1. **"Duel log: Always open" waits for the drawer (JAK-100)** (taken). Today's log panel is drawn over the card detail
   and the decision list in the play layout, so a log that is always open would hide the card you are reading and the
   choices you are making. Custom shows six switches until the drawer exists. Offered: add the row now, opening
   today's panel at the start of each duel.
2. **"Hit effects: Gentle" does what the game can do today: no board shake and no screen flash on a hit** (taken; it
   is what Reduced motion already does for those two). JAK-98 designs the rest of Bold and Gentle. Offered: leave the
   row out until JAK-98.
3. **Classic keeps today's small name tag on your own set cards** (taken). The ticket's table says "Set card labels:
   Off" for Classic, but the board today already names your set cards in small print, and Classic is "the board as it
   is now". On gives the larger label with the card's kind. Offered: Off removes the name tag altogether.
4. **A player who had "Playable card tabs" on starts in Custom with Action tags on** (taken: their board stays as it
   is; the ticket's "existing settings start on Classic" would have switched their tabs off). They still see the
   chooser once. Offered: everyone starts on Classic.
5. **Action tags are words now ("CAN PLAY", "TARGET"), not the ▶ glyph** (taken: the ticket's name for the switch and
   board 1). A player who had the ▶ tabs on gets words instead. Offered: keep ▶ beside the word.
6. **The chooser shows live little boards, not saved screenshots** (taken: built from the game's plain card faces at
   run time, so they always match the build and no picture file is added). Offered: PNGs made by a check and shipped
   in `art/`.
7. **Esc, B or a click outside picks Classic and counts as answered** (taken: the default, and the chooser must never
   trap a player). Changed by decision 13: a dismissal keeps the current mode, which is Classic for a fresh player. Settings stays the way back. Offered: dismissing shows it again at the next duel.
8. **Large stats are the field's only** (taken). Hand cards, piles, the pile viewer, pickers and the deck editor keep
   the small strip: they are read through the card detail. Offered: the hand too.
9. **The pill is the play layout's only** (taken: the developer layout has its header line). Offered: both.
11. **A Defense Position monster's plate hangs under the card** (taken; see "What the design note changed" 1). It
    covers no name, art or text box, but it is not "over the text box": there is no room for one there. Offered: no
    plate on sideways cards (they keep the small strip); or a two-line plate in the upright strip.
12. **The opponent's pictured cards carry the plate at the top of the screen**, on their own bottom edge (taken).
    Offered: always at the bottom of the screen, which would cover their art.
10. **The old "Playable card tabs" row leaves Settings** (taken: it is Custom's "Action tags" now; one switch, one
    place). `-noplaytabs` keeps working. Offered: keep both rows.

13. **Decided (owner, 2026-12-20): dismissing keeps the mode the player has.** Built: `BoardDisplay.KeepAsIs()`, the
    hint reads "keep the board as it is", S3-8 has three cases, mutant `dismissclassic`. As found: an old player with "Playable card tabs" on who dismisses the chooser.** Recommended:
    Esc, B or a click outside keeps the mode they already have (Custom with Action tags on) instead of picking
    Classic, so their board stays as it was; only the "Use Classic" button turns the tags off. Built before the decision: any
    dismissal picks Classic and their tags go off (their Custom switches stay saved). This contradicts the spirit of
    decision 4 and is a few lines in `BoardChooser.cs` plus row S3-8.
