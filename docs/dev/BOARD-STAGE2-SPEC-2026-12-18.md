# Board redesign, stage 2: turn flow (JAK-95), spec, 2026-12-18

Parent: JAK-93 (designs approved by the owner on 2026-12-05; board 3 of the design canvas, "Turn flow: banners and the
phase display"). Stage 1 (JAK-94, `BOARD-STAGE1-SPEC-2026-12-17.md`) is pushed. Stages 3 to 10 are not started here.

The exact layout, sizes, colours, words and timing curves are in the UI Designer's note, `jak95-stage2-design.md` in the
shared notes folder
(`~/Library/Application Support/Claude/side-session-notes/local_9e313197-1698-4604-b4e3-b9b8ae42e610/`).
**This spec decides; the note gives the numbers.** Where they differ, this spec wins. Code is named by function, not by
line: the code wins.

## What the player gets

1. A turn plays two full banners at most: the turn change and the Battle Phase. Today it can play five.
2. Banners are in the turn player's colour: blue on your turn (the near seat's when watching), red on theirs. The turn
   banner names the player and the turn number.
3. Standby, Main Phase 2 and End get a short pulse on the turn ring instead of a banner, and only when something
   happens in them. A phase that passes with nothing in it changes the ring's word and nothing else.
4. Banners run on the centre line, 56 high, and cover no row of zones.
5. A banner is gone before the next thing starts.
6. Reduced motion: banners appear and leave in place, with no sweep; the ring's pulse does not grow.

About 1.8 s of banner in a turn with a Battle Phase (down from up to 4.5 s), plus 0.3 s for each of the three small
phases that has something in it.

## Rules that bind

- **Drawing only.** Nothing here sends, delays, reorders or drops anything that goes to the core. `BoardFx` only ever
  makes the step wait longer or shorter through `Hold` (as today), and the duel's answers do not depend on that wait.
  A recorded replay plays to the same end (`-replaycheck`).
- `Fx.Tempo` scales every time below. `Tempo <= 0` (fast-forward, the skip of the opponent's turn): no banner, no
  pulse, nothing armed.
- `Fx.Clear()` (a replay jump, a skip's end, a new duel): banners gone that frame (as stage 1), nothing armed.
- Stage 1's turn display stays as built: the ring's words, the header and the lit plate still move on at each turn and
  phase event's time in the batch, through the same `TurnStep` actions. Stage 2 changes what is drawn beside them.

## One part, one builder

One Unity Architect builds it all: the files overlap and the change is small.

Files it owns (all under `unity/Assets/Scripts/`; touch nothing else):
`BoardFx.cs`, `BoardView.Phase.cs`, `BoardView.cs` (the ring's pulse, the prompt hook), `BoardView.Play.cs` (item 6
only), `DuelController.cs` (the `-boardmutant` lookup, one hook line for the new rows, the `FxShots` kinds),
`DuelController.BoardCheck.Stage1.cs` (rows S1-4a and S1-4d re-pointed, see "Stage 1 rows"), new
`DuelController.BoardCheck.Stage2.cs`. If another check file asserts an old banner's text or the "phase" sound's count
(`grep -n "STANDBY PHASE\|END PHASE\|MAIN PHASE 2\|\"phase\"" unity/Assets/Scripts`), fix that assertion and say so.

Another session (`duel-snapshot`, JAK-122) edits `src/Ygo.Engine`, `src/Ygo.Harness`, `patches/ygopro-core` and
`tools/build_core.sh` in this checkout at the same time. Nobody here edits those. A Unity compile error in an engine
file is not ours: wait 3 minutes and retry.

## Interfaces (fixed)

```csharp
// BoardFx.cs
public const float TurnBannerSeconds = 1.1f, BattleBannerSeconds = 0.7f, PhasePulseSeconds = 0.3f; // each x Tempo

/// The newest turn or Battle banner as drawn: its words, bar colour, rect in screen pixels, x offset from its resting
/// place, alpha. Null when none is up. (DebugBanner and DebugBanners stay as they are.)
public (string text, Color bar, Rect screen, float offsetX, float alpha)? DebugBannerDrawn { get; }

/// The phase whose pulse waits for something to happen in it (Standby, Main2 or End); 0 when none.
public ushort DebugPulseArmed { get; }

/// Seconds the banners and pulses have held the duel since the last Clear (what they added to a batch's length).
public float BannerHeld { get; }
/// How many turn banners, Battle banners and pulses have played since the last Clear.
public (int turn, int battle, int pulse) BannerCounts { get; }

/// A decision of the viewer's is on screen in the armed phase: its pulse plays now and holds nothing.
internal void PhaseActivity();

// BoardView (BoardView.cs or BoardView.Phase.cs)
/// The turn ring (and the header line where it is shown) pulses for `seconds`. `calm`: Reduced motion, no growth.
public void PulseTurnRing(float seconds, bool calm);
/// For checks: whether a pulse is playing, the ring's scale and the pulse's strength 0..1 now.
public (bool on, float scale, float glow) DebugRingPulse { get; }

// Mutants: `-boardmutant <name>` keeps setting BoardView.DebugStage1Mutant (one switch for both stages).
// Stage 2's names live in BoardStage2MutantNames (DuelController.BoardCheck.Stage2.cs); BoardStage1Mutants looks in
// both lists before it says a name is unknown.
```

`Started` kinds for `-fxshots`: the turn banner raises `"turn"` (as today) and `"turn-blue"` or `"turn-red"`; the
Battle banner raises `"phase"` (as today) and `"battle-blue"` or `"battle-red"`. `FxShots` adds the four new kinds to
`wanted` with the turn banner's delay.

## Item 1. Two banners a turn

`BoardFx.PhaseBanner`: only `Phase.BattleStart` draws a banner. Standby, Main Phase 2 and End go to item 3. Draw, Main
Phase 1 and the battle steps are unchanged (their `onEnter` at their own time).

`BoardFx.Sweep` (or its replacement) takes the banner's length: `TurnBannerSeconds * Tempo` for the turn,
`BattleBannerSeconds * Tempo` for Battle. **It returns its whole length** (today 0.85 of it), so the batch holds until
the banner is gone and nothing starts under a banner that is still leaving. The banner's object is destroyed at its
end as today; `DropBanners` and `NewTurnShown` stay.

The "phase" sound plays with the Battle banner (0.8, as today) and with a pulse that plays (0.5); a phase that passes
with nothing in it is silent. The "turn" sound (`DuelController`'s step) is not moved.

## Item 2. Colour and words

The bar's colour is the turn player's: the blue for `e.Player == (HumanSeat >= 0 ? HumanSeat : 0)`, the red for the
other seat. The Battle banner uses the colour of the turn shown when it enters (`BoardView.DebugShownTurn.player`).
Exact colours: the design note (white words at 4.5:1 or better on both).

Words (the design note gives the exact strings and the fit rule for long names):

| Case | Turn banner | Battle banner |
|---|---|---|
| You play, your turn | `YOUR TURN · TURN 7` | `BATTLE` |
| You play, their turn | `{NAME}'S TURN · TURN 6`, the opponent's name as the plate shows it | `BATTLE` |
| Tag duel, your partner's turn | `{PARTNER}'S TURN · TURN 9`, in blue | `BATTLE` |
| Watching (no human seat) | `{NAME}'S TURN · TURN 6`, near seat blue, far seat red | `BATTLE` |
| An alley duel past the turn counter's start | the turn part reads as `TurnText` does ("TURN 34 / 40") | |

The turn number is the turn the banner announces (the one `ShowNextTurn` shows on the frame it enters), so the banner,
the ring and the header say the same number on every frame (row S2-2 asserts it with stage 1's `DebugTurnDisplay`).

## Item 3. The ring's pulse, only when something happens

Each phase message is its own batch (`Visibility.IsVisible` counts `Msg.NewPhase`), so "nothing happened in that
phase" is only known when the next message comes. So the pulse is **armed**, then played or dropped:

- A `Phase` event for Standby, Main Phase 2 or End, at its time in the batch: the ring's word changes (stage 1,
  unchanged) and the pulse is armed for that phase. Arming holds nothing.
- The next event in play order, in the same batch or a later one:
  - `Phase` or `NewTurn`: the armed pulse is dropped. Nothing happened in that phase.
  - `Move`, `Draw`, a summon, `Activate`, `Reveal`, `Attack`, `Damage`, `Cost`, `Recover`, `Negate`, `ShuffleSet`,
    `ShuffleDeck`: the pulse plays at that event's time and the event starts `PhasePulseSeconds * Tempo` later
    (the pulse holds the batch that long).
  - `ChainEnd`, `AttackOver` and anything else: neither plays nor drops it.
- `PhaseActivity()`: called by `BoardView` on the frame a decision of the viewer's is first drawn (a chance to chain in
  their Standby Phase, your own Main Phase 2, your End Phase discard). The armed pulse plays now and holds nothing: the
  player is already free to answer.
- `Tempo <= 0` or `Clear()`: disarmed, no pulse.

The pulse itself (`BoardView.PulseTurnRing`): the ring and its halo brighten and the ring grows a little, then settle,
over the given time; the header line (`_header`, shown outside the play layout) brightens with it. Curve and amounts:
the design note. Reduced motion: scale stays 1, the brightness steps up and back with no growth. The ring's colour
rule in `UpdatePhaseButton` (bright when a click changes phase, blue yours, red theirs) is not changed: the pulse is
drawn over it and leaves it as it was.

## Item 4. The centre line

The banner is 56 high (canvas units at the 1920x1080 reference) and sits on the line between the two fields. It
intersects no Monster Zone or Spell & Trap Zone row of either side, no hand, no LP plate and not the turn ring, in the
play layout and the developer layout, at 1920x1080, 1280x800 and 1280x720. The design note's rect: 912 x 56 at the
field's centre (0, 0), the same for both banners and both layouts.

**The one crossing it cannot avoid:** the two Extra Monster Zones are built on every mat on the centre line (at
x -128 and 128, y -60 to 60), and no 56-high band between the Monster Zone rows misses them. The banner crosses both
for its 1.1 s or 0.7 s, covering the middle 56 of a card there. It holds the duel while it is up, so nothing moves
under it. The bar wipes in and out in place (a mask, design note D); only the words slide, so nothing is ever drawn
outside the rect at rest.

## Item 5. Reduced motion

`FxSettings.ReducedMotion`: the banner is drawn at its resting place for its whole length (`offsetX` 0 on every
frame); it may fade in and out (the note gives the times) but never slides. Its length and its hold are the same as
with motion on. The pulse: item 3.

## Item 6. The play layout's title is not gold

Stage 1's leftover: the play layout's title (`BoardView.Play.cs`, `_headerTitle`, `#FFC940`) is gold, and gold now
means "you can act" (JAK-93 owner decision 1). It takes the neutral colour the design note gives (readable over the
brightest and the darkest mat with its dark edge). The alley's bar (`AlleyBar`, `T.Text`) is unchanged. If a check
reads `DebugBar`'s title colour as gold, re-point it and say so.

## Check rows

Logged in the `-boardcheck` format (`board check: ok   S2-<id> <what>` / `board check: FAIL S2-<id> ...`), in
`BoardStage2Rows(string folder, Action<string, bool> report)` (`DuelController.BoardCheck.Stage2.cs`), run by
`BoardCheck` after `BoardStage1bRows`, on staged boards of their own with the check's duel paused, as stage 1's rows
do (`StageBoard`, `Begin`, `Render(board, deferTurnDisplay: true)` then `fx.Play(batch)`). Rows that measure time run
at `Tempo` 1 and put the tempo, Reduced motion and the window back on every exit path. Rows never write settings.

"A scripted turn" below is these batches, one `Play` each, waiting for `fx.Busy` to end between them: `NewTurn(1)`;
`Phase Draw` + a `Draw`; `Phase Standby`; `Phase Main1`; a `Move` hand to Monster Zone; `Phase BattleStart`; an
`Attack` + `Damage` + `AttackOver`; `Phase Main2`; `Phase End`; `NewTurn(0)`.

| Row | Asserts | Mutant that fails it |
|---|---|---|
| S2-1a | Over the scripted turn at Tempo 1, sampled every frame: the only banner texts ever seen are the turn banner's and `BATTLE`; `BannerCounts` grew by (2, 1, 0) (the two turn banners, one Battle, no pulse: all three small phases were empty); `BannerHeld` grew by 2 x 1.1 + 0.7 within 0.05 | `fivebanners` (Standby, Main 2 and End sweep a banner again) |
| S2-1b | The turn banner is drawn for 1.1 s and the Battle banner for 0.7 s (each within two frames), at Tempo 1 and at Tempo 0.5 (0.55 s and 0.35 s); on the first frame `fx.Busy` is false after each, no banner is drawn | `longbanner` (0.9 s for both, the batch waits 0.85 of it) |
| S2-2a | Colour: a turn banner and a Battle banner for seat 0 have the blue bar, for seat 1 the red, when you play and when watching (`HiddenSeat` -1); white on each is 4.5:1 or better | `allred` (today's colours) |
| S2-2b | Words: the table of item 2, case by case, the tag row with a staged partner name; a 24-letter name is one line inside the bar; on every frame a turn banner is up, its turn number equals the ring's and the header's | `oldwords` (`YOUR TURN` / `OPPONENT'S TURN`, no number) |
| S2-3 | Geometry at 1920x1080, 1280x800 and 1280x720, both layouts, turn and Battle banner at rest: 56 high in canvas units; its screen rect (the note's, within 1 px) intersects no Monster Zone or Spell & Trap row of either side, no hand card, no plate, not the ring; inside the field; its overlap with each Extra Monster Zone is no more than 56 high; sampled every frame of a banner with motion on, nothing of it is drawn outside the rect at rest | `oldlane` (86 high at y 60) |
| S2-4a | A pulse plays when something happens: `Phase Standby`, then a batch with a `Move`: armed after the first (`DebugPulseArmed` Standby, no pulse on any frame while waiting 0.5 s), then `DebugRingPulse.on` for 0.3 s within two frames, the `Move` starts no earlier than the pulse's end, `BannerCounts.pulse` +1, the ring says Standby throughout. The same with `PhaseActivity()` in place of the `Move`: the pulse plays and `BannerHeld` does not grow | `nopulse` |
| S2-4b | No pulse for an empty phase: `Phase Standby` then `Phase Main1`; `Phase Main2` then `Phase End`; `Phase End` then `NewTurn`: `DebugRingPulse.on` false on every frame, `DebugPulseArmed` 0 after each, `BannerCounts.pulse` unchanged, and the ring's word still changed each time | `alwayspulse` (the pulse plays as the phase begins) |
| S2-5 | Reduced motion: over a turn banner and a Battle banner `DebugBannerDrawn.offsetX` is 0 on every frame and the banner is up for its full length; over a pulse the ring's scale is 1 on every frame and `glow` is above 0 on some | `sweepcalm` |
| S2-6 | Nothing when nothing animates: a batch `NewTurn` + `Phase BattleStart` at Tempo 0 leaves no banner on any frame, `BannerCounts` and `BannerHeld` unchanged, the shown turn equal to the board's; `Phase Standby` at Tempo 1 then `fx.Clear()`: `DebugPulseArmed` 0 and a later `Move` plays no pulse; `Clear()` with a banner up: none drawn that frame | `ffbanner` (banners and arming ignore Tempo and Clear) |
| S2-7 | The play layout's title colour is the note's, not `#FFC940`, and its contrast over the brightest mat block `#BDB190` and the dark block `#61130E` (with its edge) meets the note's figure; the alley bar's title unchanged | `goldtitle` |

Shots, saved by the rows at rest on a bright mat and a dark one, at 1280x720 and 1920x1080:
`board-s2-turn-blue-<w>x<h>.png`, `board-s2-turn-red-...`, `board-s2-battle-blue-...`, `board-s2-battle-red-...`,
`board-s2-pulse-...`, `board-s2-calm-turn-...` (Reduced motion). No card pictures are made or copied by a row.

## Stage 1 rows

Two stage 1 rows lean on banners this stage removes. Re-point them, keeping what they guard and the mutants that fail
them:

- **S1-4a** counts frames of `STANDBY PHASE` to prove the ring and header say the phase while its banner shows. Use a
  `Phase BattleStart` batch and the `BATTLE` banner instead (the ring says Battle and the header "Battle Phase" on
  every frame the banner is up), and keep the rest. `earlyring`, `endphase` and `dash` must still fail it.
- **S1-4d** stages an `END PHASE` banner still sweeping out as the new turn shows. There is no such banner now and a
  banner holds its whole length, so stage the same collision the way it can still happen: a `BATTLE` banner entered,
  then a new turn shown before it ends (the row calls the display as a jump or a second `Play` does). `oldbanner` must
  still fail it.

Every other stage 1 row passes untouched, and every stage 1 mutant still fails the rows `docs/DEVELOPING.md` lists for
it. Where a stage 2 change makes a stage 1 mutant fail one more row, or stop failing one, say so in the report: it is
either a bug or a line for the docs.

## Verify

- Builder: a check copy in `build/qa-board2-u` (never `build/unity`), under the lock (`build/.unity-lock`, one build or
  run per lock, `sleep 100` before re-taking, every wait loop capped): `-boardcheck <folder> -mute -mods <fresh
  absolute folder> -pics <the owner's images> -logFile <absolute>`; then each stage 2 mutant, and the stage 1 mutants
  `endphase`, `nosync`, `oldbanner`, `jumpend`, `latchend`, `earlyring`, `dash`. Confirm the window appeared. A row
  that fails with the mouse moved or the screen locked is rerun before code is blamed.
- Evidence Collector, fresh build in `build/qa-board2-ev`: `-boardcheck`; every stage 2 mutant and every stage 1
  mutant, each failing only its documented rows; `-layoutcheck`, `-controlscheck`, `-padcheck`, `-replaycheck`,
  `-tagcheck`, `-soundcheck`, `-fxshots`; a watched CPU-vs-CPU duel at normal speed (`-watchshots`); a skip of the
  opponent's turn and a replay jump; at 1280x720, 1280x800 and 1920x1080, fast speed, and Reduced motion. Every
  screenshot opened.

## Seams left for later stages

- JAK-96 (display modes): the turn header pill of board 3 ("Turn 6 · Opponent's turn · Main Phase 1", blue or red) is
  the "Turn header" switch there. Stage 2 leaves the header line as stage 1 left it and pulses it where it shows.
  Nothing here is a setting.
- JAK-98 (hit effects), JAK-99 (activations, chains and long turns): spotlight, cut-in and chain timing untouched.
- JAK-102 (reactions and cut-ins): untouched.

## Owner decisions (defaults taken; recommendation first)

1. **The turn header pill waits for JAK-96** (taken). Board 3 draws it, but JAK-96 makes it a switch that is off in
   Classic, and the play layout has no header line today. Here the ring pulses always and the existing header line
   pulses where it shows. Offered: build the pill now, always on.
2. **A pulse plays only when something happens in its phase, and it is decided when the next message comes** (taken:
   each phase is its own step, so the phase's start cannot know). The ring's word always changes at once. Offered:
   always pulse (three more 0.3 s holds every turn).
3. **A pulse holds the duel 0.3 s before the thing that happens; a pulse for your own decision holds nothing** (taken).
   Offered: pulses never hold (the effect in the Standby Phase starts under the pulse).
4. **A banner holds its whole length** (taken: the ticket's complaint is banners still leaving when the next phase has
   begun). 1.1 s and 0.7 s are the whole time on screen and the whole wait. Offered: keep waiting 0.85 of it.
5. **The turn banner names the opponent** ("MIKA'S TURN · TURN 6") **and says "YOUR TURN · TURN 7" for you** (taken:
   the ticket asks for the player's name). Offered: "OPPONENT'S TURN · TURN 6" as the board draws it.
6. **The Battle banner reads "BATTLE"**, as board 3 draws it (taken). Offered: "BATTLE PHASE" as today.
7. **An empty phase makes no sound; a pulse plays the phase sound quietly** (taken; nobody hears it in checks).
   Offered: the phase sound on every phase as today.
8. **Reduced motion: banners fade in place, the same length** (taken). Offered: shorter banners in Reduced motion.
9. **The play layout's title leaves gold for a neutral colour** (taken; stage 1 left it to this ticket). Offered: leave
   it gold until JAK-96.
10. **The banner crosses the two Extra Monster Zones** (taken: they sit on the centre line on every mat, and the
    ticket's "covering no row" holds for every Monster Zone and Spell & Trap row, the hands, the plates and the ring).
    A card in an Extra Monster Zone has its middle covered for 1.1 s or 0.7 s while nothing moves. Offered: a narrow
    banner left of them (the words do not fit: 245 to 572 needed, 260 to 361 free); or the banner under the cards (the
    words then run under a card).
11. **The Battle banner is as wide as the turn banner** (taken: one rect; "shorter" on board 3 is read as its 0.7 s).
    Offered: a narrower Battle bar (about 520).
12. **No time floor at fast speeds** (taken: `Fx.Tempo` scales the banners as the ticket says, so at 16 events a
    second the turn banner is up about a quarter of a second). Offered: never under 0.45 s.
