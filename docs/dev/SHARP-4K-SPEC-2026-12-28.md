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

## As built (2026-12-28)

Built on branch `sharp-4k` from main `aab742d`. The code wins where this section and the parts above differ.

**Part 1.** `DisplayScale.cs` has the spec's interface, plus `Whole(cap)`: the whole-number scale for small textures.
- `Pixels` never goes below 1x. A display smaller than 1920x1080 keeps main's sizes.
- The main thread caches `Current` and `Largest`. Workers read the cached values, because Unity's Screen API works on the
  main thread only.
- `-displaypx` is read on first use. It is honoured in the editor, a dev build, with `-dev` or with any `-...check` flag.
  It logs `display scale: -displaypx WxH (scale X)`.
- Repaint policy: textures are sized from `Largest`. A cached backdrop or mat narrower than what the largest display asks
  for now is painted again on its next use. The old texture is not destroyed.
- This Mac's built-in screen is 3456x2234, so `Largest` is 1.8 here. With no `-displaypx`, normal play on it now paints
  1920x1080 backdrops, 928x348 mats, a 1856x696 space mat and 2x HUD shapes, and the art cap is 3456x1944.

**Part 2.** `DuelController.TexelCheck.cs`, `-texelcheck <folder>`: 17 rows, plus an 18th (the 1080p row) on a display of
at most 1920x1080. Changes from the spec:
- **Painters sized for the display are allowed**, with the reason shown in the log. The spec's own sizes cannot pass a
  flat 1.5x limit: painted backdrops are 2x on screen at both 1080p and 4K, painted mats 3.75x and the space mat 1.88x at
  1080p. So a painted mat or backdrop is allowed when it is `Pixels(its 1080p width)` wide, which is exactly as soft as
  main's at 1080p. At main's size it is not allowed, so the mutants fail.
- **Linear ramps** count as constant along their axis: second differences within 2/255, because bilinear filtering
  magnifies a ramp exactly. This is what clears Settings' 1x16 fade.
- **The slab glass** is measured over its `_StickerRect`, not the whole glass quad. The shader samples the sticker only
  there.
- **Card pictures** also match by the loader's name `art <code>[ <style>]`, which only `CardArt.Files` gives. The title
  drift and the wall keep their pictures in `CardArt`'s private `_wall`, and the only lookup there has side effects.
  This is a name match, not a source match, so it falls short of the spec's rule.
- **Soft textures painted outside this ticket's files** (`BoardFx.Textures.Glow`/`Ring`/`Rays`/`Spiral`/`Arrow`,
  `Icons.Round`) are listed per screen in a note, "soft, painted outside JAK-212's files". They fail only with
  `-texelstrict`.
- **An extra mutant, `oldshapes`** (HudShapes at 1x), so that Part 3.4 has a mutant too.
- **The 1080p hashes** (`MainPaintHashes`, 15 of them):
  - the space mats are the startup check's Mac record from main;
  - the rest were recorded from this branch at k = 1, then checked against main;
  - backdrops and HudShapes: main's own painter code, compiled beside them for one run, gave the same 8 hashes;
  - signature mats: `-matcheck`'s `mats-sheet.png` from main's build and from this one at `-displaypx 1920x1080` are byte
    for byte the same.
- `DuelController.StartupCheck.Launch.cs` compares with the recorded space-mat hashes only at 1024x384. At other sizes it
  compares with a main-thread paint. So on a Retina Mac without `-displaypx 1920x1080`, the `matconst` mutant can't fail.
  With `-displaypx 1920x1080` it fails as before.
- `-matcheck`'s mats sheet assumes 512x192. Run it with `-displaypx 1920x1080` on a big display.

**Part 3.**
1. **Backdrops.**
   - The painters draw through a `Sketch` that scales every coordinate by k. The width is `Pixels(960, 2, 240)`, so k is
     a multiple of 0.25 and the 240x135 brightness map keeps whole cells.
   - The 3x3 `Finish` blur stays in texels, so a 2x painting is the 1x one, sharpened. Shrunk 2x2, it differs from 1x by
     a mean of 0.50 (shop floor), 0.31 (alley) and 0.70 (library) per channel, out of 255.
   - The bus stays 960x540: it comes from `RoadArt.Bus`, and `RoadArt.cs` isn't in this ticket.
2. **Mats.** `MatSize`/`SpaceSize` are `Pixels(512 / 1024, 2, 32)` wide, at 8:3. Stars stay on the 1080p grid. At 1080p
   every mat is byte-identical to main's, and the launch hashes are unchanged.
3. **Owner art cap.** The cap is the largest display, never below 1920x1080. It is not capped at 2x (owner decision 1
   covers painted textures). Art smaller than the cap is never scaled up.
4. **HudShapes.** Made at `Whole(2)` times their size. The sprite's pixels-per-unit is scaled too, not the Image's
   `pixelsPerUnitMultiplier`, because the Images are in `BoardView*.cs`. The drawn size is the same. `SlabTextures` was
   left as it is: at 4K its worst is 1.50x, within the limit.
5. **Hidden layers.** The check counts 0.00 hidden full-screen layers on every screen, before and after. Nothing was
   disabled, and the field art and shade were left alone.

**Numbers** (check Mac, 1280x720 window):

| | Texture2D at start | at end | shown by the 16 screens | backdrop paint (main thread) |
|---|---|---|---|---|
| 4K, before (all four mutants) | 46.6 MB | 827.4 MB | 169.7 MB | 960x540, 204 ms |
| 4K, after | 55.8 MB | 847.6 MB | 209.9 MB | 1920x1080, 766 ms |
| 1440p, after | 43.1 MB | 494.8 MB | 139.2 MB | 1440x810, 441 ms |
| 1080p, after (`-displaypx 1920x1080`, 1920x1080 window) | 36.8 MB | 355.7 MB | 108.0 MB | 960x540, 205 ms |

- At 1080p the painted sizes and pixels are main's (the 1080p row), so painted memory is unchanged there.
- 2x paints off the main thread: 750 to 935 ms per backdrop.
- `-startupcheck` passes on this Mac without `-displaypx`, painting 1920x1080 backdrops at launch. Its two-place scene
  queue still has both backdrops before its first frame, and no limit was changed.

Owner decisions above are unchanged: cap 2x, limit 1.5x, layers reported only.
