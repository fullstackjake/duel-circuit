# Sharp at 4K (JAK-212)

Part of JAK-211 (display). Code only, no new art. Written 2026-12-28 from a code survey and a Technical Artist design.

## What the player gets

On a 3840x2160 screen, nothing the game paints itself is blurred. Backdrops and mats painted in code, small shapes and
slab textures are made at the screen's resolution. Owner backdrop art is no longer shrunk below the screen's size.

The art files (picture mats 2000x750, backdrop files 1920x1080) stay at about 2x on such a screen: soft, not broken.
New art is deferred (JAK-211, decided by the owner 2026-12-28).

## Where it stands

- One 1920x1080 layout, scaled by the canvas. A 3840x2160 screen is an exact 2x. Text is dynamic TTF and stays sharp.
- `CardFace.PixelWidth` (`CardFace.cs:439-461`), `Portraits.MaxPixels` (`Portraits.cs:82-101`) and the title wall already
  size to the screen. `CardFace.DebugScale` lets a check pretend.
- Painted story backdrops are 960x540 (`StoryBackdrops.cs:27`): 4x at 4K. Owner art is capped at 1920x1080 (`:31`).
- Painted mats are 512x192 per half (`Playmat.cs:327`), the space mat 1024x384 (`Playmat.cs:371`).
- `HudShapes` textures are 48 and 64 px (`HudShapes.cs:105`, `:125`); slab textures 88 to 116 px (`SlabTextures.cs`).
- No check has run on a real 4K screen, and the check Mac cannot open a 3840x2160 window (1920x1080 points is larger
  than its visible area).

## Part 1: the screen's scale, in one place

New file `unity/Assets/Scripts/DisplayScale.cs`:

```csharp
public static class DisplayScale
{
    /// Screen pixels per layout unit: min(Screen.width / 1920, Screen.height / 1080), or the pretend display's.
    public static float Current { get; }
    /// The same over every connected display (the largest), for textures made once and kept. Never below Current.
    public static float Largest { get; }
    /// Set by -displaypx WxH: every reader then sizes as if the display were W x H pixels. Null clears it.
    internal static (int w, int h)? Debug { get; set; }
    /// A texture size for `units` layout units: units * min(Largest, cap), rounded up to a multiple of `step`.
    public static int Pixels(float units, float cap = 2f, int step = 4);
}
```

- `CardFace.DebugScale` stays and wins for card faces when set; otherwise `CardFace` reads `DisplayScale.Current`.
  `Portraits.MaxPixels` reads `DisplayScale.Largest`. Behaviour without `-displaypx` must not change.
- `-displaypx WxH` is read at startup, before anything is painted (the launch worker paints the first mats early: see
  `Playmat.Launch` and `LaunchWorker.cs`). It needs a check build like the other debug flags.

## Part 2: the check, built first

New file `unity/Assets/Scripts/DuelController.TexelCheck.cs`, flag `-texelcheck <folder>`, added to the `checks` array in
`DuelController.cs`. It runs in an ordinary window (1280x720) with `-displaypx 3840x2160`.

- It visits: the title, Settings, the campaign map, a story scene on a painted backdrop and on a backdrop file, the shop,
  the Recipe Book, the deck editor, a duel on a painted mat, on the space mat and on a picture mat, a card detail view,
  the Grading Desk and a slab. Reuse the navigation helpers the other checks have (`-themecheck` visits most of these).
- On each screen, for every active, visible `RawImage` and `Image` with a texture: drawn pixels at the pretend display
  (the rect's size in layout units x `DisplayScale.Current`, with `uvRect`, `Image.Type.Sliced`/`Tiled` borders and
  `pixelsPerUnitMultiplier` taken into account) over source texels. The ratio is the larger of the two axes.
- Skipped: 1x1 and solid-colour textures, `Texture2D.whiteTexture`, gradients that are constant along the stretched axis
  (say how you decide), and render textures sized by the screen.
- One row per screen: "no texture above 1.5x", listing the worst five with name, drawn size, source size and ratio.
- An allow-list in the check, each entry with a reason: picture mats and backdrop files (art, deferred), EDOPro-size
  player card pictures. A texture is matched by where it comes from, not by name pattern alone.
- Reported, not enforced at first: total texture memory of what was seen, and full-screen-equivalent layers per screen
  (sum of drawn area of enabled graphics with alpha above 0 or any raycast-blocking, over the screen's area).
- One row: with `-displaypx` unset, every painted texture has the size it has on main (so 1080p players pay nothing).
- Mutants, as `-texelmutant <name>`: `oldbackdrop` (960x540 again), `oldmat` (512x192 again), `artcap` (owner art capped
  at 1920x1080 again). Each must fail the rows of its screens and no others.

Run the check before Part 3 and keep its output: it is the list of what to fix, and the report's "before".

## Part 3: the fixes

1. **Painted backdrops** (`StoryBackdrops*.cs`). Size from `DisplayScale.Pixels(960, cap: 2)` x the same for 540: 960x540
   at 1080p as today, 1920x1080 at 4K. The painters must give the same picture at any size (they take pixel
   coordinates today: make them work in layout units). The brightness map stays 240x135 and must give the same values
   within a small tolerance, because checks read it. Watch the worker's time: about 4x the pixels at 4K.
2. **Painted mats** (`Playmat.cs`). Same rule for the 512x192 halves and the 1024x384 space mat. The launch worker's
   space mats and the hashes in `DuelController.StartupCheck.Launch.cs` follow: at 1080p the hashes must not change.
3. **Owner backdrop art** (`StoryBackdrops.cs:31`). The cap becomes the largest display's pixel size, never below
   1920x1080. Art smaller than the cap is never scaled up at load.
4. **Small code-made textures** (`HudShapes.cs`, `SlabTextures.cs`, and any other the check lists): make them at
   size x ceil(scale), with `pixelsPerUnitMultiplier` so they draw the same size. Only those the check shows above 1.5x.
5. **Hidden full-screen layers.** Where the check's layer count shows a full-screen graphic at alpha 0 that is still
   drawn, disable it instead (mat field art and shade are suspects). Give before and after counts. Skip any that an
   animation fades in, unless enabling it at the fade's start is a one-line change.

Leave alone: the 768 px card cap, portraits, duel frames, logo, map, fonts, `WindowSize.cs` (JAK-213), colours (JAK-214).

## Verify

- `-texelcheck` with `-displaypx 3840x2160`: 0 FAIL. Each mutant fails its own rows only.
- `-texelcheck` with `-displaypx 2560x1440` and with no `-displaypx`: 0 FAIL.
- `-startupcheck` (timing and hashes), `-themecheck`, `-boardcheck -boardrows "S1-,FB-"`, `-matcheck`, `-plaincheck`,
  `-portraitcheck`: no new failures against main at 1280x720 and 1920x1080.
- Screenshots of a painted backdrop and a painted mat at 1920x1080 before and after: the same picture.
- One run with the Mac at its native full screen (3024x1964), screenshots looked at.
- Reported: memory before and after at 1080p (unchanged) and at the pretend 4K; worker time for the first backdrops.

Not covered: a real 3840x2160 screen, Windows, any display above 4K (the cap is 2x).

## Owner decisions

1. **The cap is 2x.** A 5K or 6K screen gets 4K-size painted textures (slightly soft) rather than 9x the memory.
   Recommended and built so; say if it should follow the screen with no cap.
2. **The 1.5x limit.** A texture may be drawn up to 1.5x its size before the check fails. Recommended; 1.0 would force
   new art for every picture mat.
3. **Layers are reported, not enforced**, until the numbers are known. Then a limit goes in (the design proposed 6).

## As built (2026-12-28, after the review's fix round)

Built on branch `sharp-4k` from main `aab742d` (first round committed as `ddc7e85`). The code wins where this section and
the parts above differ.

**Part 1.** `DisplayScale.cs` has the spec's interface, plus `Whole(cap)`: the whole-number scale for small textures.
- `Pixels` never goes below 1x, so a display at or under 1920x1080 keeps main's sizes.
- The main thread caches `Current` and `Largest`. Workers read the cached values, because Unity's screen can only be asked
  on the main thread.
- `-displaypx` is honoured in the editor, a dev build, with `-dev` or with any `-...check` flag.
- `-texelmutant pixels1x` makes `Pixels` give the 1x size on every display.
- This Mac's screen is 3456x2234, so `Largest` is 1.8 here. Normal play on it paints:
  - 1920x1080 backdrops;
  - 928x348 mats and an 1856x696 space mat;
  - HUD shapes at 2x.
  - The art cap is 3456x1944.

**Bigger display joins (repaint policy).** Sizes follow `Largest`.
- **Backdrop.** A painted backdrop narrower than the display now wants is repainted bigger on a worker, and the old one is
  shown meanwhile: asking for it takes 0.4 ms instead of a 770 ms main-thread paint. `Pump` swaps the new one in. The old
  texture goes on a retired list.
- **`Sweep`.** It runs from `Pump`, at most once a second and only while the list isn't empty. It destroys a retired
  texture once no RawImage, shown or hidden, refers to it. The cache no longer hands it out, so nothing can draw it again
  and nothing is destroyed while drawn.
- **Mats** are first painted at main's 1080p size wherever they are asked for (launch, a duel's set-up), then grown to
  the size `Largest` asks for on a thread of their own (`Playmat.StartGrow`). The grown pixels go into the same texture
  (`Texture2D.Reinitialize`) from `Update` (`PumpGrowth`), so every board showing the mat gets them and nothing is left
  behind. Nothing waits for the bigger paint: a board shows the 1080p mat for a moment first.
- **Backdrop regrows** run on a thread of their own (`LaunchWorker.Start`), not the thread pool, so busy pool threads
  can't hold them back. Warm, still painting places at the old size, can no longer replace a regrow's bigger painting in
  the waiting list (`Offer` keeps the wider one).
- **The 8 to 10 s regrows were the check's clock.** A trace showed the worker done and the new backdrop uploaded about
  0.95 s after the ask every time. The growth row added up `Time.unscaledDeltaTime`, which here arrives a frame late, so
  the previous row's single long frame (its 2x test paints, about 7 s in a big window) was counted as waiting. The row now
  times with a stopwatch from the ask and allows 4 s.
- **At launch on a 4K machine, before Warm finishes,** a scene asking for a place the worker hasn't painted yet paints it
  on the spot: 770 ms on the main thread at 1920x1080, against 205 ms at 960x540 on main. JAK-198's scene queues preload
  their places, and the startup check's two-place queue still has both before its first frame.

**Launch cost (found by the independent tester, fixed after the fix round).** The first two rounds painted the launch's
two space mats at the display's size: 1856x696 on this Mac. The workers then finished at about 2460 ms instead of about
750 ms, and the first duel's set-up waited for them: launch took about 2700 ms against main's 1810 to 1850 ms ("launch
waited 934 ms"). With `-displaypx 1920x1080` it was back to 1822 ms. Now the launch workers paint main's 1024x384, the
board shows those, and the bigger mat is grown on a worker afterwards (above). A new startup row fails if the launch
waited more than 20 ms for the mat workers (main: 0 ms); `-startupmutant bigmats` (the launch paints the display's size
again) fails it. Launch-path numbers before and after are in the report of that round.

**Not claimed for mats.** At 4K painted attribute mats are still drawn at 3.75x and the space mat at 1.88x. That is
allowed (as soft as main is at 1080p), but "nothing the game paints is blurred" is not claimed for mats.

**Part 2.** `DuelController.TexelCheck.cs`, `-texelcheck <folder>`: 18 rows, or 19 with the 1080p row.
- **Drawn size** is the rect's edges in the root canvas's own layout units, times `Current`. Nothing goes through screen
  pixels.
- **The limit** is 1.5x with 0.2% slack, so exactly 1.50x passes on every window shape. Full screen at 3456x2234 with
  `-displaypx 3840x2160` passes, where it failed "1 over" before.
- **Without `-displaypx`** the window must draw at the painters' scale: the largest display's, capped at 2x, within 1%.
  Any other window gets one FAIL row ("this run can measure the display: NO ...") and the run ends. Full screen on the
  largest display passes this rule.
- **Required pair:** `-displaypx 3840x2160` in any window, and `-displaypx 1920x1080` in a 1920x1080 window. The done line
  ends "the 1080p row ran" or "the 1080p row was skipped: run again ...".
- **Painted mats and backdrops are allowed soft** under arithmetic the check does itself, not through `DisplayScale.Pixels`:
  - the texture must be at least its 1080p width times the display's scale (capped at 2x);
  - its ratio must be at most that rect's 1080p ratio times 1.05 (times s/2 above the cap).
  - The spec's own sizes can't meet a flat 1.5x: painted backdrops are 2x on screen at both 1080p and 4K, mats 3.75x and
    the space mat 1.88x at 1080p.
- **Linear ramps.** An axis counts as constant only for a true straight-line ramp over the whole axis: every texel within
  2.5/255 of the line between its row's or column's ends. Against the earlier rule (small second differences), only one
  texture is now measured that wasn't: `SlabTextures`' shadow, at 1.50x. It is within the limit, so it is unchanged. No new
  soft texture from other files appeared.
- **The slab glass** is measured over its `_StickerRect`.
- **Card pictures on the wall and the title drift** still match by the loader's name `art <code>[ <style>]`, which only
  `CardArt.Files` gives. This is a name match, not the source match the spec asks for. It was left as it is: the only
  lookup in `CardArt.Wall` has side effects.
- **Painted outside this ticket's files.** `BoardFx.Textures` (`Glow`/`Ring`/`Rays`/`Spiral`/`Arrow`) and `Icons.Round`
  are listed per screen in a note, and fail only with `-texelstrict`. At 4K: logo glow 23.7x, ActiveGlow 4.72x,
  phase-button halo 2.97x and ring 2.13x, circuit rim 2.17x.
- **Mutants:** `oldbackdrop`, `oldmat`, `artcap`, `oldshapes`, `pixels1x`.
- **Last row, a bigger display joining.** `-displaypx` switches from 1920x1080 to 3840x2160 and the row checks:
  - the backdrop is regrown on a worker, the old one shown meanwhile, kept while drawn and destroyed after;
  - the backdrop's new painting arrives within 4 s (it was a 15 s wait before);
  - a mat asked for gives its old texture at once and grows in that texture on a worker.
- **The 1080p hashes** (`MainPaintHashes`, 15):
  - the space mats are the startup check's Mac record;
  - backdrops and HudShapes were checked once against main's own painter code, compiled beside them: the same hashes;
  - signature mats: `-matcheck`'s `mats-sheet.png` is byte for byte main's, checked again after this round.
- **The backdrop paint time** the check reports is its own paint, timed on the main thread. `DebugLastPaintMs` is now
  per thread.
- **`DuelController.StartupCheck.Launch.cs`:**
  - the launch mats are compared with a main-thread paint at their size;
  - on every display, a 1024x384 paint is also compared with `SpaceMatHashes`;
  - so `-startupmutant matconst` fails on this Mac with no `-displaypx`.
- `-matcheck`'s sheet assumes 512x192: run it with `-displaypx 1920x1080` on a big display.

**Part 3.**
1. **Backdrops.**
   - The painters draw through a `Sketch` that scales every coordinate by k, with k a multiple of 0.25 (width
     `Pixels(960, 2, 240)`), so the 240x135 brightness map keeps whole cells.
   - A 2x painting shrunk 2x2 differs from 1x by a mean of 0.31 to 0.70 per channel, out of 255.
   - The bus stays 960x540: it comes from `RoadArt.Bus`, outside this ticket.
2. **Mats.**
   - `Pixels(512 / 1024, 2, 32)` wide, at 8:3.
   - Each star is a whole `round(k)` pixel square from its 1080p cell's rounded start, so at k = 1.8125 the stars are even
     2x2 squares, where they were a mix of 1x2 and 2x1. At k = 1 and k = 2 they are byte-identical to before.
   - At 1080p every mat is main's, byte for byte.
3. **Owner art cap.** The largest display's size, clamped to between 1920x1080 and 3840x2160 (the 2x cap). A 6K display
   gets 4K-size art, about 33 MB a place. Art is never scaled up.
4. **HudShapes.** Made at `Whole(2)` times their size, with the sprite's pixels-per-unit scaled. The Images live in
   `BoardView*.cs`, so their `pixelsPerUnitMultiplier` couldn't be used. `SlabTextures` is unchanged: its worst is 1.50x.
5. **Hidden layers.** The check counts 0.00 on every screen, so nothing was disabled.

**Numbers** (check Mac):
- **Memory, first round** (Texture2D at start / end / shown by the screens):
  - 4K before, all mutants: 46.6 / 827.4 / 169.7 MB;
  - 4K after: 55.8 / 847.6 / 209.9 MB;
  - 1440p: 43.1 / 494.8 / 139.2 MB;
  - 1080p: 36.8 / 355.7 / 108.0 MB.
  - At 1080p the painted pixels are main's.
- **Backdrop paint on the main thread:** 205 ms at 960x540 and 772 ms at 1920x1080. A 2x paint takes 750 to 935 ms.

Owner decisions above are unchanged: cap 2x, limit 1.5x, layers reported only.
