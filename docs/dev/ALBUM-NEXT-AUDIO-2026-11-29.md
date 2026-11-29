# The Album's sounds: page turn and stamp (JAK-43, JAK-41), 2026-11-29

Game Audio Engineer design. No repo code was changed. The recipes below were prototyped in a scratch console project
(a copy of `Sfx.cs`, `Sfx.Prize.cs`, `Sfx.Tuning.cs` and the harness's `Loudness.cs`) and measured there. Nobody has
heard them: every number is measured, every word about how they sound is intent.

Read with: `ALBUM-NEXT-FACTS-2026-11-29.md` E13, `ALBUM-NEXT-RESEARCH-2026-11-29.md` topic 7, `BINDER-DESIGN-2026-11-29.md`
section 5.

## 0. What gets built (short)

- **Engine:** one optional parameter on `Sfx.Noise` (`int seed = 1234`), a new file `src/Ygo.Engine/Audio/Sfx.Album.cs`
  (a `Band` helper and three recipes), and six new lines in `Sfx.Effects`: `pageturn`, `pageturn_2`, `pageturn_3`,
  `pageturn_fast`, `pageturn_fast_2`, `stamp`.
- **Harness:** six rows in `fixtures/audio-baseline.txt`; new family rules in `AudioCheck.CheckFamilies`; a spectral
  centroid helper in `Loudness.cs`; one row 8 warning.
- **Unity:** `AlbumScreen.Book.cs` gets `TurnSound(int dir)` beside `Flip()`; `AlbumScreen.Sets.cs` plays `stamp` under
  the existing `burst`; `DuelController.AlbumCheck.cs` gets sound-log assertions.
- **Not touched:** `Sounds.cs`, `OutputLimiter.cs`, `Limiter.cs`. No new mixer group, no new dip, no new tuning root.

## 1. How sound works here (what the recipe must fit)

- Every effect is a `Func<float[]>` in `Sfx.Effects` (mono, 44.1 kHz), built once at startup into one clip
  (`Sounds.Build`, Sounds.cs:207). A clip never changes after that. So per-play variation can only come from
  (a) several clips, (b) the call's volume and pitch, (c) Sounds' own pitch jitter (x0.97 to x1.03 for untuned
  effects, seeded `0x50D5`).
- `Sounds.PlayNow` (Sounds.cs:296) drops the same name within 50 ms. The same name again within 0.6 s plays at
  `max(0.4, 0.8^n)` of its volume (the repeat fade). Both are per name. The design leans on this fade on purpose.
- `ui: true` sends a sound through the Interface volume (default 0.65) x Master; otherwise Effects (default 0.8).
- `Noise` is a one-pole low-pass on white noise with a gliding cutoff and a fixed seed (1234). `Swish` is `Noise` with
  a 40 % attack. There is no band-pass yet.
- **Trap:** `Env` squares `1 - x`, so past `attack + decay` it rises again. `Noise` renders `seconds` of samples, so
  every `Noise` call must have `attack + decay >= seconds`. Every call below keeps `attack + decay == seconds`.
- **Trap:** `Normalize` fades the first and last 5 ms. A transient inside the first 5 ms loses its peak. The stamp
  starts 6 ms in for that reason.
- Today the Album's page turn is `Sounds.Play("flip", 0.6f, 0.85f, ui: true)` with a 0.12 s debounce
  (Book.cs:713-718). Heard level: momentary max -27.24 LUFS, centroid 4,254 Hz, 106 ms.
- The turn animation is 0.2 s: the leaf is edge-on at 0.1 s and lands at 0.2 s (Book.cs `AdvanceTurn`). A held
  E / Q / PageDown / PageUp / RB / LB turns at once, again after 0.3 s, then every 0.2 s (5 a second; Keys.cs:182-192).
  The wheel can go faster.

## 2. `pageturn`: the recipe

### 2.1 The engine change

In `Sfx.cs`, `Noise` gets a last optional parameter. Nothing else in `Sfx.cs` changes, so all 43 existing effects stay
sample-identical (default seed 1234):

```csharp
private static float[] Noise(double seconds, double c0, double c1, double attack, double decay, double volume, bool crackle = false, int seed = 1234)
{
    var rng = new Random(seed);
    // ... the rest unchanged
```

New file `src/Ygo.Engine/Audio/Sfx.Album.cs` (netstandard2.1, C# 9; Unity makes its `.meta` on import, commit it):

```csharp
using System;

namespace Ygo.Engine.Audio
{
    /// <summary>
    /// The Album's sounds (docs/dev/ALBUM-NEXT-AUDIO-2026-11-29.md): a pocket page turning, in three variants and two
    /// short ones for flipping through, and a rubber stamp. Paper and plastic, so not tuned to the music.
    /// </summary>
    public static partial class Sfx
    {
        /// <summary>Noise between two one-pole low-passes from the same seed: a soft band from lo to hi (6 dB/oct each side).</summary>
        private static float[] Band(double seconds, double lo0, double lo1, double hi0, double hi1, double attack, double decay,
            double volume, int seed, bool crackle = false) =>
            Mix(Noise(seconds, hi0, hi1, attack, decay, volume, crackle, seed), Noise(seconds, lo0, lo1, attack, decay, -volume, crackle, seed));

        // Per variant: length scale, band scale, seed, peak (the peaks even out the variants' loudness to 0.3 LU).
        private static readonly double[] TurnLength = { 1.00, 0.92, 1.08 };
        private static readonly double[] TurnBand = { 1.00, 1.06, 0.95 };
        private static readonly int[] TurnSeed = { 311, 523, 797 };
        private static readonly double[] TurnPeak = { 0.35, 0.31, 0.34 };
        private static readonly double[] FastPeak = { 0.22, 0.18 };

        /// <summary>A pocket page turning: the sleeve lifts (a crackle), the sheet swings (a band of air rising), it lands (a soft flap and a tick).</summary>
        private static float[] PageTurn(int v)
        {
            double k = TurnLength[v], b = TurnBand[v];
            int seed = TurnSeed[v];
            double swing = 0.24 * k, landAt = 0.012 + swing * 0.80;
            var lift = Noise(0.04, 5000 * b, 3000 * b, 0.002, 0.038, 0.10, true, seed + 1);
            var air = Delay(Band(swing, 300 * b, 700 * b, 1100 * b, 3000 * b, swing * 0.4, swing * 0.6, 0.55, seed), 0.012);
            var land = Delay(Mix(Thud(0.07, 120, 0.30), Band(0.04, 600 * b, 500 * b, 2600 * b, 1800 * b, 0.002, 0.038, 0.5, seed + 2)), landAt);
            var tick = Delay(Band(0.022, 3000 * b, 3000 * b, 7000, 6000, 0.001, 0.021, 0.10, seed + 3), landAt + 0.012);
            return Normalize(Mix(lift, air, land, tick), TurnPeak[v]);
        }

        /// <summary>A turn while flipping through: only the swing, short; no landing.</summary>
        private static float[] PageTurnFast(int v)
        {
            double b = TurnBand[v];
            int seed = TurnSeed[v] + 100;
            var lift = Noise(0.025, 5000 * b, 3500 * b, 0.002, 0.023, 0.07, true, seed + 1);
            var air = Delay(Band(0.10, 400 * b, 800 * b, 1500 * b, 3400 * b, 0.035, 0.065, 0.5, seed), 0.006);
            var tick = Delay(Band(0.018, 3000 * b, 3000 * b, 7000, 6000, 0.001, 0.017, 0.06, seed + 3), 0.085);
            return Normalize(Mix(lift, air, tick), FastPeak[v]);
        }

        /// <summary>A rubber stamp: the rubber pats the paper, the wooden block knocks, the book takes the weight, the ink lets go.</summary>
        private static float[] Stamp()
        {
            var pat = Band(0.035, 300, 250, 3000, 2000, 0.003, 0.032, 0.7, 41);
            var body = Thud(0.16, 95, 0.7);
            var block = Mix(Tone(440, 400, 0.066, Wave.Triangle, 0.001, 0.065, 0.75, 2000), Tone(1150, 1100, 0.039, Wave.Sine, 0.001, 0.038, 0.30));
            var release = Delay(Band(0.05, 1500, 1800, 5000, 6000, 0.01, 0.04, 0.07, 43), 0.07);
            return Normalize(Delay(Mix(pat, body, block, release), 0.006), 0.80);
        }
    }
}
```

In `Sfx.Effects`, at the end (after `draw_game`), so `--write-baseline` puts the rows at the end too:

```csharp
            // The Album (Sfx.Album.cs): a page turning (three variants), two short ones for flipping through, a stamp.
            ["pageturn"] = () => PageTurn(0),
            ["pageturn_2"] = () => PageTurn(1),
            ["pageturn_3"] = () => PageTurn(2),
            ["pageturn_fast"] = () => PageTurnFast(0),
            ["pageturn_fast_2"] = () => PageTurnFast(1),
            ["stamp"] = Stamp,
```

None of the six goes in `TunedRoots` (noise and a knock, not notes), so each takes Sounds' x0.97-1.03 jitter.

### 2.2 The layers (variant 0; variants scale times by 0.92 / 1.08 and bands by 1.06 / 0.95)

| Layer | What it is | Source | Band | Starts | Envelope | Level |
|---|---|---|---|---|---|---|
| lift | the sleeve unsticking | `Noise`, crackle, seed+1 | low-pass 5.0 -> 3.0 kHz | 0 ms | 2 ms up, 38 ms down | 0.10 |
| air | the sheet swinging | `Band`, seed | 300-1,100 Hz rising to 700-3,000 Hz | 12 ms | 96 ms up (40 %), 144 ms down | 0.55 |
| land | the sheet settling | `Thud` 300 -> 120 Hz + `Band`, seed+2 | 600-2,600 Hz falling to 500-1,800 Hz | 204 ms | 2 ms up, 38 ms (band) / 70 ms (thud) down | 0.30 / 0.50 |
| tick | the edge touching | `Band`, seed+3 | 3-7 kHz falling to 3-6 kHz | 216 ms | 1 ms up, 21 ms down | 0.10 |

- The air peaks at 108 ms, when the leaf is edge-on (fastest). The landing is at 204 ms (189 / 219 ms for the
  variants), when the leaf lands at 0.2 s. A backward turn plays at pitch 0.94: landing at 217 ms.
- Darker than `flip` on purpose (centroid 3.1 kHz against 5.4 kHz): a heavy pocket page, not a card's snap.
- The fast variant is only lift, a 100 ms air band (1.5-3.4 kHz top) and a quieter tick at 85 ms. No thud: a held
  key must not knock five times a second.

### 2.3 Level

- The clip is baked so the call is `volume 1`. Momentary max -26.3 to -26.6 LUFS: about 0.7-0.9 LU over today's heard
  page turn (-27.24), about 4 LU under `flip`'s clip, 5 LU under `move`. It's longer and darker, so it should read as fuller,
  not louder. Peak 0.31-0.35.
- The fast clips: -32.0 LUFS, 5.6 LU under a full turn.
- Through Interface (`ui: true`), as today. With default volumes (Interface 0.65, Music 0.5) a single turn lands about
  -30 LUFS momentary against the menu loop at about -27 LUFS integrated: the same place `click` and today's page turn
  sit.

### 2.4 The call: one turn, fast turns, very fast turns

In `AlbumScreen.Book.cs`, beside `Flip()`:

```csharp
private static readonly string[] TurnNames = { "pageturn", "pageturn_2", "pageturn_3" };
private static readonly string[] FastNames = { "pageturn_fast", "pageturn_fast_2" };
private readonly System.Random _turnRng = new System.Random(0xA1B0); // its own generator, never UnityEngine.Random
private float _lastTurnSound = -10;
private int _turnVariant = -1, _fastVariant;

/// <summary>A spread turning in pages mode (animated or not): a full turn when the last was 0.45 s ago or more, a short
/// one while flipping through, nothing when faster than about 8 a second.</summary>
private void TurnSound(int dir)
{
    float now = Time.unscaledTime, gap = now - _lastTurnSound;
    if (gap < 0.12f) return;
    _lastTurnSound = now;
    float pitch = dir < 0 ? 0.94f : 1f;
    if (gap >= 0.45f)
    {
        _turnVariant = (_turnVariant + 1 + _turnRng.Next(2)) % 3; // never the same variant twice running
        Sounds.Play(TurnNames[_turnVariant], 1f, pitch, ui: true);
    }
    else
    {
        _fastVariant ^= 1;
        Sounds.Play(FastNames[_fastVariant], 1f, pitch, ui: true);
    }
}
```

What it does, measured on a simulated timeline with Sounds' 50 ms gate and repeat fade (pitch jitter left out):

| Input | What plays | Loudest 400 ms | After the first second |
|---|---|---|---|
| One press | one full variant | -26.4 LUFS | — |
| Held E (0, 0.3, then every 0.2 s) | full, then fast alternating; the repeat fade takes them 1, 1, 0.8, 0.8, 0.64 ... down to 0.4 by 2.3 s | -25.3 (the first full turn overlapping the first fast) | -32.9 (6.5 LU under one turn) |
| Wheel at 8 a second | full, then fast; the same fade | -24.5 | -34.2 (7.8 LU under) |
| Faster than every 0.12 s | every other one is skipped | — | — |

The same full sound every time (no policy) measured -31.5 after the first second held and kept a thud on every turn.
The policy is about 1.4 LU quieter and has no thud: a riffle, not a machine gun. Full variants rotate, so a single
turn's name repeats only every third turn (1.35 s or more) and never meets the repeat fade.

Deterministic: the clips are fixed by their seeds; `_turnRng` and Sounds' `_jitter` are seeded, so the same inputs give
the same log.

### 2.5 Call sites

- `StartTurn` (Book.cs:767): `Flip()` becomes `TurnSound(dir)`.
- `MoveCursor`'s instant branch (Book.cs:738): `if (_grid) Flip(); else TurnSound(page >= _shown ? 1 : -1);`. That covers
  reduced motion, jumps of more than one spread (the scrubber) and view changes in pages mode.
- Unchanged, still `Flip()`: grid pages (a flat grid is not a book), `ToggleLayout` (Cards.cs:271), the sets shelf's
  pages and its themes toggle (Sets.cs:57, :158). They stay the light "switch" sound.
- Out of scope, noted: `StoryScreen.cs:151` plays `flip` for story pages; it could use `TurnSound`'s idea later.

## 3. Stamps, spreads and covers (JAK-41)

### 3.1 Decision: one new sound, `stamp`, under the existing chimes

None of the existing sounds is a stamp. `burst` is the Ultra Rare pull (2 s, a bright swish, shimmer and chord; music
dips to 0.6). `rare` is the Super Rare pull and story rewards. `place` is a card on the field; `set` is a tap. A stamp
landing is a physical event, and the eye sees it land, so it needs a thump at that frame. The chime says what it
means. So: `stamp` for the landing, the existing chime for the reward.

The recipe is in 2.1. What it is: a short rubber pat (300-3,000 Hz band, 35 ms), a wooden-block knock (440 -> 400 Hz
triangle through a 2 kHz low-pass, plus a faint 1.1 kHz partial), the book's weight (`Thud` 238 -> 95 Hz, 160 ms) and a
faint ink release at 76 ms. 168 ms, peak 0.80 at 11 ms, momentary max -22.81 LUFS (2 LU under `place`, 9.6 LU under
`burst`). Through Effects (no `ui:`), as `burst` is today.

### 3.2 Where each moment goes

| Moment | Sounds | Timing |
|---|---|---|
| A set's COMPLETE stamp lands (shipped, Sets.cs:440) | `stamp`, then `burst` | `stamp` at the landing frame (t = 0.18 s); `Sounds.PlayLater(0.06f, "burst")` |
| A themed spread completes (JAK-41) | same as a set | same |
| A milestone stamp lands on the spine (JAK-41) | `stamp`, then `rare` at 0.7 | `rare` 0.08 s after |
| Several stamps land on one open | `stamp` for each, 0.4 s apart; the chime only after the first | the repeat fade makes later stamps 0.8, 0.64 ... |
| A cover is earned | it arrives with its milestone or spread: no extra sound | — |
| A cover is chosen in a picker | `click`, as every button | — |

Measured layering: `stamp` + `burst` (+0.05 s) peaks 0.90 (burst's own peak), momentary max -12.88 against burst alone
-13.25; the first 60 ms go from 0.39 to 0.80, so the landing is heard before the sweep. `stamp` + `rare`@0.7: -17.27
against -17.88 alone. Nothing new reaches the limiter's 0.89.

The change at Sets.cs:440 is two lines: `Sounds.Play("stamp"); Sounds.PlayLater(0.06f, "burst");`.

## 4. How to verify without hearing

Nobody listens. The checks below catch a broken, missing, too loud, too bright or mistimed sound.

### 4.1 Old sounds untouched

Before any change, write every effect with the current harness: `dotnet <harness>/Ygo.Harness.dll --sfx-wav
<scratch>/before`. After the change, `--sfx-wav <scratch>/after`. The 43 old WAVs must be byte-identical (`cmp`). That
proves the seed parameter changed nothing.

### 4.2 `--audio-check`

- **Row 1** covers the six new effects without new code: no NaN, peak <= 0.96, ends under 0.01, 0.01-3.0 s, identical
  on two renders.
- **Row 2.** First run `--audio-check` before writing anything: the only FAILs must be the six "isn't in the baseline"
  lines. Then add these six rows (by hand, or `--write-baseline` and then `git diff` must show exactly these six added
  lines and nothing else changed):

```
pageturn -26.58 0.2760 0.350
pageturn_2 -26.36 0.2606 0.310
pageturn_3 -26.30 0.2913 0.340
pageturn_fast -32.08 0.1060 0.220
pageturn_fast_2 -31.99 0.1060 0.180
stamp -22.81 0.1680 0.800
```

  These are the prototype's numbers. The prototype's meter reproduces the existing baseline (`flip` -22.42, `draw`
  -19.99, `place` -20.86), so a faithful build should match them to the second decimal. A difference over 0.05 LU means
  the recipe was copied wrong.

- **Row 3: new family rules** in `CheckFamilies`, same style (`m` is the momentary max; measured values in brackets):

| Rule | Measured | Catches |
|---|---|---|
| `pageturn`, `_2`, `_3` each -28.0 .. -25.0 | -26.58, -26.36, -26.30 | a page turn as loud as a duel sound, or lost |
| the three within 1.0 LU of each other | 0.28 | one variant much louder (a crackle setting the peak) |
| every `pageturn*` (not fast) <= `flip` - 3 | -26.30 <= -25.42 | the turn louder than the card flip |
| `pageturn_fast`, `_2` <= the quietest full turn - 4 | -31.99 <= -30.58 | flipping through as loud as a turn |
| the two fast ones within 1.0 LU | 0.09 | |
| `stamp` within `place` +-3 | -22.81 vs -20.86 | |
| `stamp` <= `rare` - 6 and <= `burst` - 6 | -22.81 vs -14.79 / -13.25 | the thump covering the reward |

- **Row 3b: shape rules** (new, same row). They need two small helpers in `Loudness.cs`:
  `Centroid(float[] s, int rate)` = sum of `Goertzel(s, 0, s.Length, f, rate) * f` over the sum of the powers, for
  `f = 25, 50, ... 16000` Hz; and the index of the sample peak.

| Rule | Measured | Catches |
|---|---|---|
| full turns: centroid 2,500-3,800 Hz | 3,067 / 3,295 / 3,094 | a missing low-pass (white noise is about 8-11 kHz), a `Band` sign error |
| full turns: centroid <= `flip`'s - 1,500 Hz | flip 5,389 | the turn as bright as the flip |
| fast turns: centroid 3,000-4,500 Hz | 3,708 / 3,841 | |
| `stamp`: centroid 120-400 Hz | 219 | the thud missing (the knock alone is about 500-700) |
| full turns: length 0.25-0.31 s; peak at 0.17-0.24 s | 0.261-0.291 s; 194-222 ms | the landing missing or off the animation (the peak moves to the air, about 0.1 s) |
| fast turns: length <= 0.13 s; peak in the first 0.06 s | 0.106 s; 37-41 ms | |
| `stamp`: length <= 0.20 s; peak in the first 0.02 s | 0.168 s; 11 ms | a slow stamp |
| variants differ: `pageturn`, `_2`, `_3` pairwise not sample-identical; same for the two fast ones | differ | a seed not passed through to `Noise` |

- **Row 8 (warn only):** `stamp` through a 4th-order 400 Hz high-pass (`HighPass` twice) within 8 LU of full: measured
  -29.12 against -22.81 (6.3 LU; `place` loses 7.7). It warns if a laptop speaker would lose the stamp.

Other numbers, for reference (not rules): RMS -26.1 to -26.5 dBFS (full), -28.7 (fast), -18.5 (stamp); crest 16.0-17.3
dB, 13.8-15.6, 16.5; share of power above 5 kHz 18-22 % (full), 23-26 % (fast), 0.3 % (stamp); `flip` 44.6 %.

### 4.3 The app check (`-albumcheck`, run with `-mute`)

`Sounds.Log` records each play (name, group, volume after the group, pitch, played or why not), muted or not. Add to
`DuelController.AlbumCheck.cs`, with `Sounds.ClearLog()` before each step and a pause of 0.6 s or more before the first:

1. One E press: exactly one played entry, its name one of `pageturn`, `pageturn_2`, `pageturn_3`, group Interface,
   pitch 0.97-1.03. No `flip` in the log.
2. One Q press: one full turn, pitch 0.912-0.968 (0.94 x jitter).
3. A new held-E step (beside the existing one at AlbumCheck.cs:364-377), held 2.0 s: the first entry a full turn,
   every later one `pageturn_fast` or `pageturn_fast_2`, no two entries closer than 0.12 s, and the last fast entry's
   volume <= 0.55 x the first fast entry's (expected 0.41-0.51 x, from the repeat fade).
4. Ten turns 0.5 s apart: never the same full name twice running.
5. `ToggleLayout` and a sets-shelf page: `flip` logged, no `pageturn*`.
6. Reduced motion on, one E press: a full turn logged, and `DebugTurning` false (the swap was instant).
7. The completed-set stamp step (:574-585): `stamp` then `burst`, 0.05-0.10 s apart, once each; opened again: neither.
   With reduced motion: both, once.
8. Report `Sounds.OutputMuted` is true before the first step. If it isn't, the check stops: nothing may sound.

Each assertion must fail if the feature is broken: (1) fails while the old `flip` call is still there, (3) fails with
no fast path, (4) fails if the rng is not used, (7) fails without the stamp line.

## 5. Reduced motion and `-mute`

- **Reduced motion changes no sound.** It removes motion, not information. The turn is an instant swap; the same
  `TurnSound` plays (the feel table's "no sound change"). The stamp is drawn landed; `stamp` and its chime play at the
  moment it appears (the shipped code already plays `burst` at once under reduced motion). The held-turn policy is
  the same, since the key repeat is the same 0.2 s.
- **`-mute`** sets `Sounds.OutputMuted`; `OutputLimiter` clears the whole mix after metering (OutputLimiter.cs:143).
  Every voice goes through the one listener, so the new sounds are silent too, as long as they go through
  `Sounds.Play` / `PlayLater`. Rule for the builder: no `AudioSource`, `PlayClipAtPoint` or `PlayOneShot` in the
  Album.
- **Agents never play sound.** App checks run with `-mute`. `--audio-check` and `--sfx-wav` render in memory and write
  files; they touch no audio device. Never open the WAVs in a player (`afplay`, `open`, QuickTime).

## 6. What nobody can verify without ears

- Whether `pageturn` sounds like a pocket page and not like wind or tape. The layers are physical guesses.
- Whether the 0.94 backward pitch is noticeable or just odd.
- Whether the held riffle at 6.5 LU under one turn is audible over the menu music, or too faint. The knob is
  `FastPeak` (and the 0.4 floor is Sounds' own).
- Whether three variants plus jitter is enough that turns don't sound copied; whether the lift crackle reads as
  plastic or as a click.
- Whether `stamp` reads as rubber and wood or as a dull drum hit; whether it is too boomy on headphones (95 % of its
  power is under 300 Hz, so laptop speakers mostly hear the knock).
- Whether `stamp` before `burst` feels like one event or two.
- How it all sits at 48 kHz output in Unity (resampled; the check renders at 44.1 kHz).

The owner should listen once: turn one page each way, hold E for two seconds, and finish a set.

## 7. Prototype files (scratch, not in the repo)

`/private/tmp/claude-501/-Users-jeykjoseph-Games/4e3d2e53-7be3-4fae-aee3-c2bceb1ee7e6/scratchpad/audio/proto/`
(`Sfx.Album.cs`, `Program.cs`, the copied sources) and `.../scratchpad/audio/wav/` (each sound, the held and wheel
streams, the stamp layerings), measurements in `.../scratchpad/audio/measure.txt`. A reboot may clear them.

## Owner decisions

1. **The completed-set stamp: add the `stamp` thump under the shipped `burst`.** Recommended: the stamp lands with a
   sound at its landing frame. Alternative: leave the set stamp as `burst` alone and use `stamp` only on the spine.
   Not decided; built as recommended unless told otherwise.
2. **Grid pages and the sets shelf keep `flip`.** Recommended: only the book's spreads get `pageturn`. Alternative:
   every page change in the Album uses `TurnSound`. Not decided; built as recommended.
