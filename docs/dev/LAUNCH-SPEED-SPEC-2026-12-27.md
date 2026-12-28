# Shorter launch (JAK-198)

2026-12-27. Follow-up to the loading screen (JAK-197, `LOADING-SCREEN-SPEC-2026-12-27.md`).

## What the player gets

The title screen is up in about 2 seconds instead of about 6. Nothing else changes: same title, same board, same
sounds, same saves.

## Measured today (Mac, warm launch, median of 3, from `DuelController.Start`)

| Step | Fresh save | Owner's save and settings |
|---|---|---|
| title shown (the card wall) | 220 ms | 1485 ms |
| board built (two "space" mat textures) | 1575 ms | 1569 ms |
| sounds created (49 effects, menu music) | 769 ms | 770 ms |
| road set up (story backdrops 355, show sounds 120) | 518 ms | 517 ms |
| campaign and save loaded | 353 ms | 428 ms |
| deck editor built | 228 ms | 234 ms |
| first duel set up | 120 ms | 121 ms |
| total to `startup: done` | 4339 ms | 5676 ms |

About 600 ms of engine and scene load come before `Start` and are out of scope.

## Target

Median of 3 warm launches on this Mac, check copy: `startup: done` at or under **2200 ms** with the owner's save and
settings copied in, and at or under **2000 ms** with a fresh `-mods`. No step holds the loading bar for more than
500 ms.

## The one pattern

Every slow piece below is pure computation whose result is not needed during launch. Each uses the pattern
`CardWear` already uses:

- `Prepare()` starts the work on a worker thread (`Task.Run`) and returns at once. Only plain arrays are made on the
  worker; Unity objects (`Texture2D`, `AudioClip`) are made on the main thread.
- `PrepareNow()` waits for the worker and finishes on the main thread. Every reader calls it first, so nothing is
  ever missing, late or different: a reader that arrives early pays the wait once.
- A per-frame `Poll()` (or the existing `Update`) finishes the work when the worker is done, so the wait in
  `PrepareNow()` is normally zero.
- A worker failure is caught, logged once and redone on the main thread in `PrepareNow()`.

Results must be the same as today, bit for bit where that can be checked.

## Parts

### 1. Board mats (`Playmat.cs`): about 1.3 s

`PaintedSpace` paints 1024x384 per side on the main thread. Move the pixel loop to a worker for both sides, started
at the top of launch; `SetPixels`/`Apply` when ready. `Painted(...)` callers go through `PrepareNow()`.

- The pixels must be identical to today's. Before changing anything, record a hash of each side's pixels from the
  current code; the new startup check row compares against it.
- `Mathf.PerlinNoise` off the main thread: prove it (same hash from the worker as from the main thread, 3 runs). If
  it is not safe or not identical, port the noise to C# only if the hash still matches; otherwise keep the painting on
  the main thread but spread it over frames after the title is up, with `PrepareNow()` for early readers.
- Other motifs keep their main-thread path unless they are painted at launch.

### 2. Title wall (`MenuScreens.cs` `TitleScreen`, `CardArt.cs`): about 1.4 s with HD pictures

The wall shows 54 dimmed faces at about 236x344.

- Wall faces never use the HD file: ask for the ordinary picture size.
- The wall opens at once. A face whose picture is in memory or in the disk cache is drawn at once; the others show
  the game's own card-back style placeholder already used for missing pictures and are filled in a few per frame
  after the title is up (existing async path if `CardArt` has one; otherwise a small coroutine on the title screen,
  about 4 ms of work per frame).
- The picks stay random each launch.
- Closing the title or starting a duel stops the filling.

### 3. Sounds (`Sounds.cs`, `ShowSounds`): about 0.75 s + 0.12 s

- `Sfx.Effects` and `Sfx.Music` samples are synthesised on workers started at the top of launch (they are pure C#
  and deterministic). Clips are created on the main thread when the samples are ready.
- `Sounds.Play`, the music start and anything else that reads `_clips` call `PrepareNow()` first. No sound may be
  dropped or delayed past its first use: the menu music still starts with the title.
- `ShowSounds.Register` (the headliners' sting and crowd) runs on first use, not at launch.
- `-mute` must not change which path runs, so muted checks cover it.

### 4. Story backdrops (`StoryBackdrops.cs`, `StoryScreen.cs`): about 0.35 s and about 100 MB

Do not warm every place at launch. Load a place's backdrop (and its luma) the first time a scene needs it, before
the first frame of that scene is drawn, so the text-contrast read is never early. When a scene queue starts, load the
places in that queue up front.

### 5. First free-play duel (`DuelController.cs`): about 0.12 s

Move the first `NewDuel` to after the title is up only if nothing reads that duel before then (attract mode, `-p0`,
`-p1`, `-autoshot`, any `-*check`). If anything does, leave it and say so. Duel results must not change: same recipe,
same seed handling.

### Not in this change

- Deck editor on first open (230 ms, many references to `_editor`): separate ticket if wanted.
- Campaign and save loading: no piece over 70 ms.
- Disk caches for the mats or sounds: not needed if the workers land.
- Windows timing.

## Loading bar

Re-weight the bar's values to the new step times so the rule from JAK-197 still holds (at least 8 moves, each at
least 1% of the bar, never backward) and no step holds it for more than 500 ms.

## Startup log

Keep the finer lines the measurement added where they are cheap (`StartupLog.Split`/`Detail`): `CardPack.Load`, mat
painting, sounds, save read, backdrops, alley show, `NewDuel`, wall drawn with its decode detail, editor search and
build. Drop the rest. Add one line per worker: when it started, when it finished, and how long launch waited on it
(normally 0 ms).

## Verification

- `-startupcheck`: all current rows pass, plus new rows, each with a mutant that fails only its own row:
  - mat pixels equal the recorded hashes, both sides (mutant: change one constant in the painter);
  - mats are not painted on the main thread during launch (mutant: paint synchronously);
  - a duel started before the mat worker finishes still has finished mats (mutant: skip `PrepareNow`);
  - every effect and music clip exists after `PrepareNow`, with the same sample count and sample hash as synthesised
    on the main thread (mutant: drop one clip);
  - a `Sounds.Play` before the worker finishes plays (mutant: skip `PrepareNow`);
  - the wall decodes no HD file with `hd_pics` set, and every face is filled within 3 s (mutants: allow HD; stop the
    fill);
  - no story backdrop is loaded at launch, and the first scene has its backdrop and luma on its first frame (mutants:
    warm at launch; skip the load).
- Timing: 3 warm launches each, fresh and owner's copy, against the targets above. Timing is reported, not a check
  row (it would flake on a busy machine).
- Unchanged elsewhere: `-menucheck` (title shots), `-boardcheck` HE-/FB- rows, `-matcheck`, `-themecheck`,
  `-soundcheck` (one unmuted run is the owner's to hear; say so), `-campaigncheck`, `-roadcheck`, `-alleycheck`,
  `-padcheck`, `-rescheck`, `-replaycheck`.
- Harness: `--texts-check`, `--campaign-test`, `--deckbuilding-test`.

## As built (differences from the plan above)

- The show sounds are made on the sound worker at launch, not on first use: the menu check and `HasEffect` read them.
- The first free-play duel stays where it was: `-p0`, `-p1`, `-autoshot` and the checks read it as launch ends.
- A wall face not yet loaded shows the plain card face; the game has no other placeholder. A card whose only picture
  is in an HD folder still shows it.
- The `-themecheck` row "backdrops loaded or painted before any story played" expected every place warmed at launch.
  It now checks that no art file is loaded before a story plays and that every place has art that loads or a painted
  fallback.
- A place whose art file fails to decode is painted on the main thread at its first scene.
- The recorded mat hashes are per platform. Where none is recorded the row compares the worker's pixels with a
  main-thread paint and logs the hashes.

JAK-199 (2026-12-27), three leftovers:

- An HD-only wall picture no longer holds a frame. It is made in steps: the file read on a worker, `LoadImage` on the main
  thread (at most one a frame), shrunk, mipmapped and sharpened on a worker, uploaded on the main thread; at most 4 at once. A
  worker's failure is logged once and that picture made on the main thread. Measured on an M4 Mac mini, wall of 54 HD-only cards
  (813x1185 JPEGs): the longest main-thread wall work in a frame went from 26 ms (`wallsync`) to 9-13 ms, the longest whole
  frame from 43 to about 18 ms, the time to full from 1.8-2.1 to 0.94 s. With real HD pictures, 15 launches: full in
  0.90-1.01 s (before, 1.44-1.84 s), wall work 6-14 ms, longest whole frame 22-34 ms. One launch of an earlier build had a
  single 908 ms frame (its wall work peaked at 13.5 ms); not explained, and not seen again.
- What it costs: these pictures are not put in the disk cache (compressing is main-thread work), so an HD-only face starts plain
  at each launch unless another view cached it. They are uncompressed while the title is open (54 of them: about 29 MB at
  1080p, 115 MB at 4K, by arithmetic; before, about 14 MB). They are made for the size the face is drawn at: a window enlarged
  on the title draws them softer until the title is next opened. `LoadImage` can't be split: a file far bigger than 813x1185
  can still pass 20 ms (a 4000x5800 one took about 165 ms).
- `-startupcheck` has a row for it (mutants `wallsync`, `wallworkerthrow`). It judges the time spent on wall pictures, not the
  whole frame, so owner decision 4 (no timing row) holds for launch times but not for this one: JAK-199 asked for it.
- `nowallfill` now fails the launch half of its row too: the check reads the launch's fill before its key press closes the
  title, and a fresh `-mods` gets flat-colour filler pictures (deleted when the game quits) so there is something to fill.

## Owner decisions

Chosen defaults; work has started on them.

1. **Wall faces fill in after the title is up.** Recommended and chosen: faces not yet in the cache show the plain
   placeholder for a moment and fill in over the first half second or so. The alternative is to keep the wall
   complete on its first frame and pay about 0.2 s (ordinary pictures) at launch.
2. **Wall faces never use HD pictures.** Chosen: they are dimmed and small, so HD is not visible there.
3. **Deck editor stays built at launch.** Chosen: 230 ms is not worth the risk in this change.
4. **No timing check row.** Chosen: timings are reported in the docs and the ticket; a row would fail on a busy
   machine.
