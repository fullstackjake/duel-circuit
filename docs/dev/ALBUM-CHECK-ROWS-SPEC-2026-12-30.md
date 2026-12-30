# Album check: three rows that depended on the display (JAK-205, JAK-206, JAK-207)

Check code only. The game plays and draws as before; `AlbumScreen` gets five switches for mutants, off by default.

## What was wrong (measured)

Measured on the Mac mini (Apple M4), 1280x720.

| Row | Cause |
|---|---|
| JAK-205, frame time under Tooled Leather | It timed the gap between frames, which is the display's pace: 4.2 ms at 240 Hz, 16.7 ms with frames held to 60. The work in a whole frame is about 0.6 ms, the cover's share about 0.04 (from drawing it 600 times over). |
| JAK-206, mid-sweep picture | It waited 0.33 s of real time. That is the edge of what can be seen: the weakest card's change is 21 at 280 ms into the sweep, 19 at 300, 3 at 320, 0.83 at 330, 0.15 at 340 and 0.008 at 360. The row wants more than 0.05, so one frame at 60 a second lost it. |
| JAK-207, sweep under the closed cover | It waited 120 frames: 2 s at 60 frames a second, 0.5 s at 240. The cover takes 0.55 s. On the monitor at a real 240 Hz it failed 2 of 5 runs, "still shut after 120 frames". |

## What the rows do now

All in `DuelController.AlbumCheck.Display.cs`.

- **`AlbumCoverCostRow` (JAK-205).** For two seconds the frames are let go as fast as the machine draws them (vSync off, no
  limit), then the old pace comes back. The time between frames is then the work in them, processor and graphics. The budget
  stays 16.6 ms. It is judged by time: 95% of the two seconds must be spent in frames within the budget. Counting frames
  would hide a hitch among thousands of quick frames. Over the budget, the two seconds are measured again, at most twice:
  another program takes the cores for a moment, a slow cover is slow every time. The row prints every try.
- **`SweepHold` (JAK-206).** In the frame the sweep starts, the row looks at every run as the Album made it: one for each
  Rare-or-better card, setting off now plus its stagger, 0.48 s long. Then it holds each at 45% of itself, the band just
  past the middle of its card, by slowing that run's clock a thousand times: a late frame can't move it. It takes the
  picture and lets the sweeps go; they must run out by themselves. Each card must change by more than 10 (it was 0.05; the weakest reads 118).
  Holding each card at the same share of its own sweep, not all at one moment, keeps the row independent of where the
  rares lie (bands set off up to 255 ms apart). The Front's mid-sweep picture had the same fault and uses the same hold.
- **`AlbumUnderCoverRow` (JAK-207).** The cover gets 2 s of its own clock (`AlbumUntil`: at most 0.05 s a frame, as
  `AlbumScreen.MomentNow`), however many frames that is. The row says when it opened, or that it never did. The sweep must
  not run in any frame while the cover is shut (it was looked at once), and must still run three frames after it started.

The Album check's other frame-count waits that stood for a length of time use `AlbumUntil` too: two page turns, the Front's
waiting sweep, a spread's landing and its `stamp`. The samples of the "frame times measured" row are taken by real time.

## Switches

| Switch | What it does |
|---|---|
| `-displayrowsonly` | Only these rows, on their own save |
| `-albumfps <n>` | The whole check at n frames a second (vSync off), whatever the monitor does |
| `-albummutant oldwaits` | The rows as first built: the cost row and the Cards picture fail at 60 frames a second, the closed cover's row at 240 |
| `-albummutant slowcover` | The cover drawn 600 times over: the cost row fails |
| `-albummutant jerkycover` | 40 ms lost four times a second: the cost row fails |
| `-albummutant noarrival` | No arrival sweep: the sweep, picture and closed-cover rows fail |
| `-albummutant latesweep` | The sweep sets off 0.2 s late: the picture rows fail and say when |
| `-albummutant sweepunder` | The sweep doesn't wait for the closed cover: that row fails |
| `-albummutant stuckcover` | The cover never opens: that row fails and says so |

## How to verify

1. `oldwaits` with `-albumfps 60` and `-albumfps 240` shows the faults.
2. `-displayrowsonly`: 20 runs in a row at the display's pace, 20 at 60 and 20 at 240 frames a second.
3. Each mutant 3 times.
4. The full `-albumcheck`: Classic and `-palette ink`, 1280x720 and 1600x900, 0 FAIL.

## Results (2026-12-30, final code, a fresh build, screen unlocked)

An independent test pass ran these; the counts and ranges were taken again from the logs.

| Row | At the monitor's 240 Hz | `-albumfps 240` | `-albumfps 60` |
|---|---|---|---|
| Cost (JAK-205): passes; 95% of the time in frames of at most | 20 of 20; 0.60-0.67 ms | 20 of 20; 0.60-0.62 ms | 20 of 20; 0.60-0.62 ms |
| Cards picture (JAK-206): passes; least change, wants 10 | 20 of 20; 117.93-117.96 | 20 of 20; 117.93-117.96 | 20 of 20; 117.93-117.95 |
| Front picture (JAK-206): passes; least change, wants 10 | 20 of 20; 132.20-132.21 | 20 of 20; 132.20-132.21 | 20 of 20; 132.18-132.19 |
| Closed cover (JAK-207): passes; open after | 20 of 20; 0.49-0.55 s | 20 of 20; 0.54-0.55 s | 20 of 20; 0.52-0.53 s |

- The cost was within budget on the first try in every passing run. Five runs beside 12 busy loops (load 9 to 17) read
  0.60-0.61 ms. The loops used the processor only, not the graphics chip.
- Each mutant failed its rows in 3 of 3 runs. `slowcover` read 26-28 ms and `jerkycover` 41.6, on all three tries.
- Full `-albumcheck`: 471 ok, 0 FAIL in Classic and ink, at 1280x720 and 1600x900.
- In the full check the Front picture has no plain card to compare (it prints "most -1.000"), as before this change;
  `-displayrowsonly` has one.
- Not tried: a locked screen or the monitor off, Windows, a busy graphics chip, the mutants in the full check.

## Frame-count waits in other checks (listed, not changed)

These loops give up after a number of frames but wait for something that takes time, so they are shorter at 240 Hz:

| Where | Waits for | At 240 Hz |
|---|---|---|
| `DuelController.EditorCheck.Layout.cs:448` | The change message past half its fade (0.12 s): 60 frames | 0.25 s |
| `DuelController.EditorCheck.Bar.cs:718` | The same: 120 frames | 0.5 s |
| `DuelController.EditorCheck.Layout.cs:401` | The problems list to scroll back: 60 frames | 0.25 s |
| `DuelController.EditorCheck.Layout.cs:752`, `:759` | The bot test to start and to cancel (work on another thread): 120 frames | 0.5 s |
| `DuelController.ImportCheck.cs:395` | A cancelled scan's late result (work on another thread): 30 frames | 0.13 s; too short, it passes without having tested anything |
| `DuelController.PadCheck.Core.cs:560` | A held D-pad to start repeating: 30 frames | 0.13 s; the hold may not repeat yet |
| `DuelController.PadCheck.Reveal.cs:268` | Start must confirm nothing: 20 frames for a plan that shouldn't complete | 0.08 s; too short, it can pass without having tested anything |
| `DuelController.PadCheck.Editor.cs:1419`, `:1424` | The bot test to start and to cancel: 120 frames | 0.5 s |
| `DuelController.PadCheck.Reveal.cs:111`, `:129`, `:132`, `:143`, `:237`, `:246`, `:280`, `:291`, `:300` | The form or the next prompt: 600 to 900 frames | 2.5 to 3.8 s |
| `DuelController.PadCheck.Core.cs:669`, `:683` | The grading reveal: 900 frames | 3.8 s |
| `DuelController.PadCheck.Scenes.cs:90`, `:142` | A scene's buttons: 400 frames | 1.7 s |
| `DuelController.RevealCheck.cs:909` | The next prompt after a confirm: 60 frames | 0.25 s |
| `DuelController.PadCheck.Editor.cs:656`, `:1788` | The marker's slide (0.08 s): 30 frames | 0.13 s; probably sound |
| `DuelController.ResolutionCheck.cs:127`, `:138` | The window to change size: 90 frames | 0.38 s |
| `DuelController.StartupCheck.cs:63` | Launch to finish: 600 frames | 2.5 s |
| `DuelController.FaceAudit.cs:63` | Queued card faces to be drawn: 600 frames | 2.5 s; a budget per frame, so probably sound |
| `DuelController.GradeCheck.cs:52` | A reveal already told to finish: 100 frames | 0.42 s; probably sound |

Not listed: `-padcheck`'s many waits of 10 to 40 frames for a menu, a focus or a redraw (it has a frame-counted `Until` in
`PadCheck.Editor.cs:104`, `PadCheck.Keyboard.cs:26` and `PadCheck.Tour.cs:144`: giving those a time limit would fix them all), and loops that press a key each time round.

## Owner decisions

Each was chosen with its default, so the work could go on.

1. **Keep the art doc's 16.6 ms budget for a cover (recommended), or tighten it?** Kept. It is a loose guard on this
   Mac: a whole frame takes about 0.6 ms, so the frame must get some 27 times dearer to fail, which means a cover nearly
   400 times dearer. The old row had the same budget. The row prints the real cost, so a change shows. A tighter budget
   (say 4 ms; the highest passing reading was 1.4 ms, at 1920x1080) would guard more, and would need numbers from the
   slowest Windows PC we support.
2. **Measure again when over budget, at most twice (recommended), or fail at once?** Measured again: other programs share
   the machine.
3. **Leave the frame-count waits in the other checks as they are (recommended for this change), or fix them too?** Left:
   another session is changing some of those files. The table above is the list.
