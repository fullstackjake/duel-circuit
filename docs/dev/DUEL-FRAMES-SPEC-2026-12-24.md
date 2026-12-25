# Neon duelist frames (JAK-163, 2026-12-24)

The two duel portrait panels get the approved neon frames from the owner's layered prototype (ChatGPT, kept untracked in
`build/jak163-design/`: `plate.js`, `Panel-notes.md`, `Preview.png`, `Duel.png`, `Damage.png`, `Critical.png`). The
playfield, the duel rules and the input layout don't change.

## Art

- `art/duel-frames/red-rear.png`, `red-front.png`, `blue-rear.png`, `blue-front.png`: the four transparent 800 x 800
  PNGs as delivered, byte for byte (no shrink, crop or pad). One canvas and registration: rear and front of a side line
  up when both fill the plate.
- The build copies them to `StreamingAssets/duel-frames/` (`ProjectSetup.CopyData`, as `art/mats/` and `art/logo/`); the
  editor reads `art/duel-frames/`. `DuelFrames.cs` loads each once: 8 bits a channel with alpha (LoadImage gives a PNG ARGB32;
  the project is in Gamma colour space, so the sRGB values draw as they are), mipmapped, bilinear, clamped, never resized.
  The fully transparent pixels (stored black) take their visible neighbours' colour, three pixels deep, before the mips
  are built, so the half-size mip the panels draw doesn't darken the glows' soft edges; the alpha and the files are
  untouched.
- A missing or unreadable file logs an error and its layer draws a plain stand-in instead, never Unity's white texture:
  the rear a dark hull (#03081A) with the side's glowing rim and a dark screen (`plate.js` `shell()`), the front the
  dark foot and foreground and the seam's lens line (`infoPanel()`), kept inside the hull. The words stay readable on it
  (check F-7). A file that exists but won't load is logged as unreadable, not missing.
- The build stops before building anything when `art/duel-frames` lacks any of the four files (or one is empty), so it
  writes nothing at the output path (`ProjectSetup.Build`); the copy step checks again.
- Red is seat 1 (the opponent, at the top), blue seat 0. `plate.js`'s `idx` 0 is red, so its idx isn't the seat.

## Layer tree (each plate, back to front)

Plate roots stay 400 x 400 with the anchors and the developer layout's 0.6 scale from `BoardView.cs` (campaign centres at
1920 x 1080: (200, 245) and (200, 835) from the top left). Coordinates below are `plate.js`'s, top-left local to the
400 x 400 plate; `BoardView.L(x, y)` converts them (centre origin, y up).

| # | Child | What |
|---|---|---|
| 0 | `Plate{p}` | the plate root: a nested `Canvas` (no sorting override, no raycaster). `ActiveGlow`, `Glint` and `LowGlow`, which change every frame, have small canvases of their own, so their changes rebuild only themselves |
| 1 | `FrameRear` | RawImage, the side's rear PNG at 400 x 400, (0, 0); its `Fallback` child when the PNG is missing |
| 2 | `ActiveGlow` | glow at (185, 137), r 151, the side's hot colour, alpha 0.18 + 0.055 sin 3t on the active panel |
| 3 | `PortraitClip` | UiPolygon stencil `Mask` (not drawn), the clip of `plate.js` line 155 |
| 3a | `PortraitClip/Portrait` | the container `SetPortrait()` clears: `Mood` glow, then the portrait, poster or crest, or "?" |
| 4 | `HitGlow` | glow at (205, 153): red with a hit's jolt, teal for 0.36 s after a heal |
| 5 | `Partner` | the tag partner's round badge at (328, 178), 70 across, the name over it on one line, right-aligned to x 394, 190 wide, shrunk to the floor then cut |
| 6 | `FrameFront` | RawImage, the side's front PNG at 400 x 400, (0, 0); its `Fallback` child when the PNG is missing |
| 7 | `Foreground` | an empty rect (16, 204)-(378, 381): the foreground's bounds, for checks and the big hit numbers |
| 8 | `SeamLine`, `Glint`, `FlareTop`, `FlareFoot` | the active seam's bright stroke, the moving glint, two corner sparkles |
| 9 | `LowGlow` | at 1,000 LP or less: a red stroke round the lower left corner and a glow at (97, 300) |
| 10 | `Name`, `TurnTag`, `LPTag`, `LP`, `Change` | the words and the last-change chip |
| 11 | `Segment0`-`Segment7`, `DeckIcon`, `Deck` | the bar and the deck; the icon is `plate.js`'s filled card pair (back card in the side's deep colour turned 0.22 rad left, lit on two edges; front card in its ink turned 0.12 rad right, outlined, a diamond on it) |
| 12 | `TitleRoot`, `Crack` | your title (persistent holder, filled by `PlateTitle`), the defeat crack |

The animated layers' names hold "Glow" or "Glint", so `DebugDump` leaves them out (a still board dumps the same). Persistent art (1, 2, 4-12) is the plate's own; only 3a is rebuilt by `SetPortrait()`. Every decoration has
`raycastTarget = false` and the plate's CanvasGroup blocks no raycasts, as before. The superseded pane, edge, inner line,
shards, glow, shade, name tab and LP tag box are gone; the pulse and jolt code that tinted the old edge's Outline now
drives `HitGlow`, `LowGlow` and the LP number's beat.

## The portrait

- Clip: (15, 0), (364, 0), (364, 246), (345, 231), (16, 207), listed from the (345, 231) kink so `UiPolygon`'s fan fills
  the shape exactly. The portrait rises over the rear's top rim and ends behind the divider.
- Crop, one rule for the whole roster and every face: 350 wide, the picture's own aspect, hung from 4 below the plate's
  top, centred at x 195 on your plate (`PlaceFace`, `FaceTopFor`). The prototype's four hand-tuned crops average x 195,
  width 347, top 4.5; portraits are trimmed to the figure (owner rule), so the head is at the top for everyone. `plate.js`
  mirrors the red (opponent's) plate about the whole canvas (`translate(400, 0); scale(-1, 1)`), so their crops centre
  at about 202 to 212: the opponent's face is mirrored and centred at 400 - 195 = 205. Reactions swap the texture in the
  same rect. The hurt shake and smug lean move it from that home, not from (0, 4).
- Your poster (0.85) centres at (192, 158); the crest at (194, 150); no portrait: "?".

## Text (Barlow, converted)

| Word | Design | Unity (plate, centre origin) | Face, size |
|---|---|---|---|
| Name | baseline (36, 263) | left -164, baseline -63 | Barlow Condensed Bold 34 (Title), leaning 0.06; room 164 when active (to the badge at x 204), else 291 (the design's); the largest size that fits its room with every glyph, leaned, 1 unit under the foreground's slanted top edge (24, 215)-(339, 242); at the floor, cut with "…" until it clears the edge |
| Turn badge | (204-360, 242-268), text centre (285, 262) | rect centre (82, -55), 156 x 26, shaded left to right from the side's light to its lens; words centred at (74, -62), 104 wide (right of the badge's slant), clear of the right chamfer | Condensed Bold 20 (Label), "YOUR TURN", "THEIR TURN", "RYO'S TURN" |
| LP tag | (38, 309); low (35, 308) | left -162 / -165, baseline -109 / -108 | Condensed Bold 26 "LP" in the side's light; 22 "! LOW" in #FF625E; grey at 0 |
| LP number | (81, 318); low (90, 318) | left -119 / -110, baseline -118 | Condensed Bold 57 (hero), gradient, leaning 0.065 |
| Change chip | in place of the arrows | left = number's end + 6 (its plain digits), centre y -100, its right end at x 365 at most | Condensed Bold 24, the reason's icon |
| Bar | first segment (39, 326), pitch 39 | segment i centred (-146 + 39 i, -132.5) | 36 x 13, slant 6 |
| Deck | baseline (72, 364), icon (51, 357) | left -128, baseline -164 | Barlow SemiBold 18 (Body), room 232 |
| Title | over the divider's left end | left -170, bottom 6 | gold Caption 14, cut at 220 |

A middle-aligned line's baseline sits 0.4 x its size below its box's middle (`BaselineDrop`); `SitOn` keeps a word on its
baseline when the floor changes its size. Check F-4 logs the drawn glyphs' left and bottom against these points.

**The developer layout's floor:** at 0.6 every word but the LP number is raised to `ceil(14 / 0.6)` = 24 plate units, so
it draws at the type floor (14 at 1080). The play layout keeps the design's sizes (floor 14).

## Effects in uGUI

- **Digit gradient:** `UiGradient`, a `BaseMeshEffect` multiplying each vertex by a top-to-bottom gradient: the side's
  lens to its light (blue #D9FFFF to #75EFFF, red #FFE0BB to #FF9294); low #FFE6CD to #FF5F73; 0 LP grey. Rich-text
  colours (the roll's red and green) keep their colour. The same effect shades the bar's segments (a light top) and,
  across (`Horizontal`), the turn badge.
- **Glint:** `plate.js`'s `flare()` at r = 75, tilted along the seam: a soft light of radius 0.47 r in the side's light
  at 0.6 (the board's glow texture), a four-point star drawn as polygons (a 2 r streak 3 high, 0.29 r spikes 4 wide) in
  #FFF9F0 at 0.67, and a white core 0.86 r long. It is off (not drawn or moved) on the other panel. It runs left to right, moved each frame from (15, 198) to (346, 227): position `(0.39 + t / 3.45) mod 1`, alpha `0.85 sin(pi u)`,
  so it fades in and out at the ends. Active panel only. Reduced motion: held at 0.39, alpha 0.66. Inside the plate, no
  camera bloom. The glint and the two corner flares draw additively (`YgoCampaign/UiAdditive` in Resources, `Blend
  SrcAlpha One`, stencil-aware), as the design's `'lighter'`; without the shader they blend normally (a warning).
- **Low LP glow:** strokes (rotated Images) along (24, 321)-(24, 351)-(44, 371)-(94, 371), a soft copy under them and a
  glow at (97, 300); alpha `0.6 + 0.38 cos 4t`, steady 0.7 in Reduced motion. With the "! LOW" tag, red stripes from a
  quarter. The bar is the side's colour at half or more (4,000 of 8,000 still healthy, as `plate.js`), amber below
  half, red at a quarter or less.
- **Defeat:** at 0 LP the portrait is drawn grey: `UiSaturation.For(0)` (`YgoCampaign/UiSaturation` in Resources, UI
  alpha blending, stencil-aware so the clip's mask still applies) drains its colour, and a neutral tint of 0.55 dims it.
  Without the shader (a warning) it is tinted (0.42, 0.42, 0.46) as before. `UiSaturation` shares one material per
  saturation; JAK-23's shatter can use it.
- **Turn badge words:** shrunk to the floor; then a partner's name is shortened with "…" so "'S TURN" stays whole
  ("COMMANDER ALM…'S TURN"); other words are cut at the end.
- **Reused:** the reactions and expressions, the LP roll, the delayed white trail, the jolt (shake), the big hit number
  settling into the chip, the bubbles. Reduced motion now also stops the mood flash, the hurt shake, the smug lean, the
  LP number's beat and swell, the plate's shake, the active light's breathing, the low glow's pulse and the hit and heal
  flashes (`PanelCalm`); every state still shows by words, stripes, the glow and the badge.
- Not built: the prototype's rising particles (decoration only; see Owner decisions).

## Checks

- **New `-boardcheck` rows** (`DuelController.BoardCheck.Frames.cs`, after stage 3's), each with a `-boardmutant` that
  must fail it:
  - F-1 the layer order (`frameorder`); the portrait's clip masks it (`nomask`), the opponent's is mirrored and yours
    not (`nomirror`), its art's aspect kept (`squash`), centred at x 195 on yours and 205 on theirs (`facecentre`).
  - F-2 the four textures at 800 x 800, bilinear, clamped, mipmapped, with alpha, red on seat 1 and blue on seat 0
    (hard-coded), drawn 400 x 400 with no raycast, the picture shown and no fallback (`smallframes`).
  - F-3a the glint along the active seam only (`glintboth`); F-3b the glint still in Reduced motion (`glintcalm`);
    F-3c in Reduced motion, after a hit to 800, a heal and two moods, the active light, low glow, hit and heal flashes,
    LP beat and swell, plate shake, mood flash, face shake and lean all hold still (`calmmoves`).
  - F-4 every word drawn (glyphs, not an empty box) and inside the foreground's dark face, glyphs measured leaned, at
    1920 x 1080, 1280 x 720 and 1280 x 800, both layouts, with a chip, "! LOW", "Commander Alma Sotelo" on the active
    and the idle plate, a long deck name; your title and the partner "Hangar Chief Bea" each on one line inside the
    plate (`textout`, `nameslope`, `partnerwrap`).
  - F-5 every word at 14 or more in the developer layout with a title, a partner and a chip up (`devfloor`).
  - F-6 the comparison shots `board-frames-{duel,damage,critical,defeat}-<w>x<h>.png`, each on disk and not blank.
  - F-7 with the PNGs hidden, both layers' pictures off and their fallbacks on, the foreground dark (median brightness
    0.3 or less on a grid) and every word drawn; shot `board-frames-fallback-1920x1080.png` (`whiteframes`: the old
    white quad).
  - F-8a the LP digits' gradient on, in each state's colours (`nogradient`); F-8b each plate has its own canvas and no
    canvas in a plate overrides sorting (`oversort`); F-8c the plates at 1 in the play layout and 0.6 in the developer
    layout (`devscale`).
  - F-9 at 0 LP the portrait's saturation, read from the screen on its face (plate.js x 135-210, y 40-140, pixels
    brighter than 0.12): median under 0.05, against over 0.15 at 8,000 and at most a quarter of it; shot
    `board-frames-defeat-grey-1920x1080.png` (`colourdefeat`: the old dark tint).
  - Also: F-3a's glint travel is signed, left to right (`glintreverse`); F-4's badge with your partner on duty keeps
    "'S TURN" whole (`badgecut`); F-6's damage shot is staged as `Damage.png` ("You" on duty, "YOUR TURN").
- **Changed:** `DebugTrayObstacles()`'s `plate{p}` is the whole plate root (the drawn frame, 400 x 400 scaled), named
  explicitly; it was `_plates[p]`, the portrait's old 300 x 320 window, which is now the 400 x 400 portrait container.
  `DebugPlateRects().pane` is now the foreground's bounds and `.nameTab` the name's box (S1-2b, S1-6d,
  S1-7b read them); the stage 2 banner rows (S2-3) avoid the whole plate (`DebugFrameRect`); `HitY` -100 and `BarTop`
  -126 for the new LP row (S1-2b, S1-2f); `LifePointBar` divides by the segment's whole span and returns the bar's
  logical colour; `-layoutcheck`'s panel row reads "! LOW".
- `-portraitcheck`, `-matcheck` and `-tagcheck` read no panel geometry: their shots show the new frames.

## Owner decisions

1. **Particles:** recommend leaving the prototype's rising sparkles out. They loop all duel long beside the cards (the
   UX note's rule 8: nothing loops loudly), and the glint already marks the active side. Default: not built.
   Decided (owner, 2026-12-24): left out.
2. **Healthy bar colour on the opponent's (red) panel:** recommend keeping the light coral #FF9AA2 (with a lighter top),
   so a red bar there still only means danger. The prototype used its edge red. Default: coral.
3. **Turn badge words:** recommend upper case as drawn ("YOUR TURN", "THEIR TURN", "RYO'S TURN"); the low tag likewise
   "! LOW". Default: upper case.
4. **One crop for everyone:** recommend the 350-wide, top-hung rule over per-character offsets, so new portraits need no
   code. A character whose head sits low in their picture would show more chest; fix that in the picture (trim). Default:
   the rule.
5. **Developer layout sizes:** recommend raising the small words to the floor there (24 plate units) rather than
   excluding the developer board from the type floor. Default: raised.
6. **"K.O." text at 0 LP** (prototype): recommend leaving it out; the grey portrait, crack and grey LP tag already say it,
   and the chip shows the last hit where "K.O." would sit. Default: not built.
   Decided (owner, 2026-12-24): left out.
