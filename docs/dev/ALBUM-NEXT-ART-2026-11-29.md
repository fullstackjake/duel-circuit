# Album next: how it is drawn (technical art, 2026-11-29)

Linear: JAK-40, JAK-41, JAK-42, JAK-43. Design only: no code was changed. Read against `main` after the Album commit.
Inputs: [ALBUM-SPEC](ALBUM-SPEC-2026-11-29.md) "As built", [ALBUM-UI](ALBUM-UI-2026-11-29.md) sections 2, 5.6, 8.1, 9, 12,
[ALBUM-NEXT-FACTS](ALBUM-NEXT-FACTS-2026-11-29.md) (A3, B6, E14), [ALBUM-NEXT-RESEARCH](ALBUM-NEXT-RESEARCH-2026-11-29.md)
topics 2, 4, 7, and the code: `AlbumScreen*.cs`, `CardFoil.cs` + `CardFoil.shader`, `SlabView.cs` + `SlabGlass.shader`,
`SlabTextures.cs`, `Playmat.cs` (era mats), `AlleyMaterials.cs`, `BackdropCanvas.cs`, `PosterView.cs`, `FxSettings.cs`.

**Built on the Game Designer's draft** ([ALBUM-NEXT-DESIGN](ALBUM-NEXT-DESIGN-2026-11-29.md), written beside this page).
Its rules win: the Front tab (bookplate + hero on the left page, 9 showcase pockets on the right), the slab case (the
Champion's shelf of lit stands, then 2x2 case pages), 15 stamps landing on the bookplate with seals on the spine, 7
earned covers + the default + 5 premium, the Road's keyhole pockets with no hints, Gus's sealed back page and the keepsake
slab. Where this page asks for something different, it says so and why. The Economy Designer owns prices; the UI
Designer owns exact layout and words afterwards. Layout constraints are flagged **[UI]**.

Hard rule, for every part: no card pictures, no art files. Everything below is UI shapes, cached procedural textures and
one small UI shader with three modes. No ornament uses any Yu-Gi-Oh! iconography (no eye motifs, no Millennium shapes,
no card-back swirl). Player pictures (`-pics`) still replace plain faces inside pockets, as today.

---

## 0. What exists, and the traps

- **The book is flat colour today.** `BuildBook` (Book.cs:105) fills the 1036x728 book with `AlbumLook.Cover` `#3B2A1F`
  and a 1 px solid stitch. The pages (502x702 at x 6 and 528) cover all but a **6 px rim**, a **20 px foot band** (page
  numbers) and the **20 px spine**. A cover barely shows while browsing (section 1.2).
- **`Ui` has no sprites.** Shapes are flat `Image`s; soft shapes come from `SlabTextures` (9-sliced round rects, hexagon,
  rim ring, band). Tileable materials have a precedent, `AlleyMaterials.Paint(w, h, wrap, (u, v) => Color)`; off-thread
  painting has one too, `BackdropCanvas` + `StoryBackdrops.Warm/Pump` (paint on a worker, upload one a frame).
- **`SlabView.Create` is single-slab:** its own `Material`, a `SlabGlass` `Update`, a `LabelFit` `LateUpdate`. The
  Album's slab pocket uses `Rim`/`RimGlass` (shared sprites, **no label**) and destroys and rebuilds its rim children on
  every rebind (Book.cs:280 `Clear(v.Back); Clear(v.Front)`). Case pages must not copy that.
- **`CardFoil.Glint()`** (CardFoil.cs:625) is a 1.3 s light-path glint inside `Drift`: ignored while the pointer is near,
  visible only on foiled layers. The **prize channel** (`CardFoil.Prizes[cover]`, keyword `_PRIZE`, kinds 0 full, 1
  glint, 2 calm luster) is an added band of light over the whole face, and runs only when `Apply` got a non-zero `cover`.
- **`Prizes` is one static dictionary** shared with the duel (BoardView.cs:1808, BoardFx.cs:167 clear it). Album keys
  need a reserved range, removed on Close.
- **For a copy, `Foils: on` and `Foils: showcase` draw the same finish** (`Apply` uses `Rarities.FinishOf(copy.Rarity)`
  unless Off). Showcase adds nothing on Album pockets.
- **Stamps today:** `Stamp()` (Sets.cs:259) is two 1 px `Stitch` outlines and a Text, `T.BadStrong` at 0.85, turned 8°;
  `AnimateStamp` (Sets.cs:427): scale 1.6 to 1.0 over 0.18 s, a 2 px shake to 0.26 s, `burst` at contact.

---

## 1. Album covers (JAK-41)

### 1.1 One technique: a cover is a data row

A cover is a **stack of shared parts** built by one function from one row. No cover has its own code or picture.

| # | Part | How it is drawn |
|---|---|---|
| 1 | **Board** (the cover material) | `RawImage` of a cached tileable tile (1.3), `uvRect` tiled, vertex colour = the row's base hex, material `AlbumPrint` SURFACE for that kind |
| 2 | **Second material** (quarter or half binding, patch panels) | The same part again: spine strip, corner triangles or patches, its own kind and hex |
| 3 | **Turn-in bevel** | 9-sliced sprite `Bevel(width)`: 1 px light crest top-left, soft dark fall bottom-right. 3 px earned, 6 px padded (premium) |
| 4 | **Wear** (`worn` only) | 9-sliced sprite `EdgeRub`: lighter rub on edges and corners, 5 seeded scuffs; base lightened 25%, alpha 0.35 |
| 5 | **Stitch** | 4 `RawImage`s with a tiled dash (4 px dash, 2 px gap, 1.5 px thread, 1 px hole shadow) in the thread hex; inset 5 px (front), 3 px (open rim) |
| 6 | **Blind emboss** (ornaments, blind titles) | The ornament sprite 3 times: highlight (+1, +1, white 0.10), shadow (-1, -1, black 0.35), then the shape in the base hex darkened 12% |
| 7 | **Foil stamp** (titles, ornaments, rules) | The same sprite or a `Text`, `AlbumPrint` FOIL, vertex colour = the metal's hex, plus a 1 px dark `Shadow` (pressed in) |
| 8 | **Labels and plates** | Spine and title labels (SURFACE), an engraved plate (FOIL) with dark text and a 1 px light offset below |
| 9 | **Corners** | Procedural sprites per style (`cloth`, `cap`, `filigree`, `riveted`); metal ones in FOIL; 30x30 on a front, 22x22 on the open book |
| 10 | **Extras** | `ribbon` (satin strip), `zip` (tiled teeth strip + pull tab), `strap` (leather strip + snap), `quilt` (blind diamond lattice), `bookplate` (pasted parchment plate) |

**One global light.** `AlbumLight` (new, static) sets one global vector `_AlbumLight` once a frame from the pointer or the
pad cursor (the source `CardFoil` reads). Fixed under `CardFoil.FixedLight` (checks stay deterministic). Under Reduced
motion it follows the pointer but never drifts. A global doesn't dirty the canvas: a moving light costs **zero canvas
rebuilds**. Foil and leather sheen move with the pointer; nothing else changes.

**The foil setting reaches covers:** `Foils: off` draws metal flat (no sheen term, colour × 0.9). On and Showcase: sheen,
scaled by the cards' global `_FoilIntensity` (Subtle / Standard / Vivid).

**Premium looks richer, enforced by tier.** The builder raises a premium row to a floor and caps an earned row, so no
earned row outshines a premium one, whatever its data says:

| | Earned and default | Premium (floor) |
|---|---|---|
| Bevel | 3 px | 6 px padded |
| Corners | none, `cloth` or `cap` | metal, at least `cap` |
| Endpaper (inside of the cover) | plain paper in the cover's deep hex | marbled, painted once per cover |
| Ribbon bookmark | never | always, in the row's accent |
| Foil sheen | satin (broad, 0.35) | mirror (tight, 0.8) |
| Spine bands | blind | a foil line on each band |
| Holo metal, marbling, full gold leaf | not allowed | allowed |

Page edges (`gilt`) are allowed on earned rows, because the Game Designer names an earned cover **Gilt Edge**.

### 1.2 Where a cover shows

The Game Designer's list: the frame round the pages, the spine, page edges, corner pieces, and the bookplate's border;
the cover drawer shows "every cover as a small closed album". Never pocket, text or rarity colours.

1. **The open book, always.** What the player sees most:
   - the rim and foot band take the board material and the stitch;
   - the **spine strip** takes the spine material, its bands (short raised bars across the 20 px) and the stamp **pips**
     (section 4.3);
   - **corners**: 22x22 at the book's four outer corners. Safe: a pocket starts at book x 20, y 14; a 22 px triangle
     reaches x + y = 22;
   - **page edges**: 2 px along each page's outer top, bottom and side, inside the page where no pocket sits (pockets
     start 8 px down and 14 px in): paper `#CFC6B0` at 0.25, or gilt;
   - **ribbon** (premium): 10 px wide, from the spine across the foot band, V-cut end at book y 728;
   - **foot mark**: the cover's small foil or blind title centred in the foot band (book x 300 to 736, between the page
     numbers), Caption 14 Condensed, decorative.
   **[UI]** A 6 px rim shows colour, not material: grain needs about 10 px. Growing the book box 4 px outward on each side
   fits (x 36 to 1080, y 244 to 980: the summary line ends at 242, the panel starts at 1100; the scrubber moves down
   4 px). Owner decision 3. Nothing else in the build changes either way.
2. **The bookplate's border** (Front tab, left page): the cover's board as a 10 px frame round the bookplate, with its
   corners and its stitch. A second, bigger view of the material on the page the Album opens on each session.
3. **The closed book** (a short opening moment, owner decision 1). The front at full size in the right half of the book
   box: board 518x728 at book x 518, a 44 px spine strip to its left (book x 474) with its bands and pips, a soft shadow
   under both. The left half stays `T.Base`; the panel is empty for the moment.
   - **Swing open:** the page turn's leaf (Book.cs:759-835), reused: the front is a leaf pivoting on the spine; x-scale
     1 to 0 over 0.15 s (ease in) with a shade 0 to 0.45; at the half it shows the **endpaper** over the left page,
     x-scale 0 to 1 over 0.15 s (ease out). The spread (the Front tab's) is bound before the swing, so it is under the
     cover. Hold before the swing 0.25 s. Total 0.55 s. Waiting stamps land on the bookplate after it (section 4.2).
   - **Input never waits:** any key, click or pad button finishes the moment this frame, then acts (the `FinishTurn`
     pattern).
   - **Reduced motion:** no closed book; the Album opens on its pages.
   - Checks (`-albumcheck`) skip the moment unless a step asks for it, so fast runs and existing timings don't change.
4. **The cover drawer** (UI Designer's screen) and the premium buy confirm: the same builder at `Thumb` (built at full
   size, `localScale` 0.4). Earned-not-yet covers: the same thumb drawn as a silhouette (board in `T.Locked`, no foil, no
   corners), so nothing about its look is spoiled but its shape. **[UI]** At Thumb scale the cover's lettering is
   decoration: its name must also be real UI text under it. Cover lettering carries a `Decor` marker so the Album's
   text-rule check skips it.

### 1.3 Materials (cached tiles) and the shader

`AlbumMaterials` (new, like `AlleyMaterials`): tileable tiles, **R height, G cavity, B fibre variation, A 1**, Repeat,
mipmapped, painted on a worker thread (pure math, the `BackdropCanvas` rule: no Unity calls) during campaign load, one
upload a frame. Leather-type tiles 512x512 (repeats show at 256); cloth tiles 256x256.

| Kind | Look | Tile |
|---|---|---|
| `cloth` | Buckram: tight plain weave, faint starch sheen | 256, two sine weaves + fibre noise |
| `linen` | Slub weave, uneven threads | 256, weave + slub streaks |
| `canvas` | Coarse duck | 256, wide weave, deep cavity |
| `leather` | Fine calf grain, soft sheen | 512, two-octave cellular grain |
| `pebble` | Coarse pebble grain | 512, large rounded cells |
| `morocco` | Goatskin, grain stretched one way | 512, cells stretched 1.8x on a diagonal |
| `board` | Archival pressboard: fibre, matte | 256, fibre mottle, no sheen |
| `lacquer` | Piano lacquer: near flat, tiny orange peel | 256, very low height |
| `padded` | Leatherette over foam | 256, soft fine grain (`quilt` adds diamonds) |
| `leaf` | Gold leaf: squares with faint seams and cracks | 256, 4x4 leaf squares, crackle lines |
| `wood` | Shelf boards for the stands (section 3) | 512x128, long grain, a few knots |
| `velvet` | The display mat under the hero and stands | 256, fine nap, sheen at grazing light |
| `marbled` | Endpapers, three inks | 256x364 per cover, domain-warped noise combs, painted once |

**`AlbumPrint.shader`** (new, `unity/Assets/Resources/`): one UI shader with three keyword modes
(`multi_compile_local`), the stencil, `RectMask2D` clip and alpha-clip boilerplate copied from `CardFoil.shader`.
- **SURFACE:** base = vertex colour × lerp(0.78, 1.08, R) × lerp(0.85, 1, G), plus B variation; a second sample at 0.37
  scale, turned 37°, multiplied in to break repeats; a normal from two offset height samples; half-Lambert from
  `_AlbumLight`; sheen per kind (material values: shininess, sheen, velvet). One material per kind on screen.
- **FOIL:** metal = vertex colour; an anisotropic highlight band from the pixel's screen position against `_AlbumLight`;
  faint brushing for brass and silver; keyword `HOLO` adds the card foil's rainbow by angle. One shared material for all
  metals (colour is vertex colour), one for holo.
- **INK:** stamp ink (section 4.1).
Built-in UI `Text` takes a custom material, so foil titles and engraved plates use the same shader. Letter spacing for
titles: a small `BaseMeshEffect`, `Tracking` (about 40 lines), offsets glyph quads; no per-letter Texts.

### 1.4 The row

`campaign/covers.txt`, in blocks like `story.txt`, so each designer writes their own keys (unknown keys ignored):

```
cover: stitched-leather
name: Stitched Leather
tier: earned
look: pebble #4A2323 | spine pebble #2E1414 | thread #C9A04A | metal brass | corners cap | ornament rule | title foil | bands 3
unlock: cards-2000      (Game Designer)
price: -                (Economy Designer; premium only)
```

`look:` tokens: board `kind #hex`; `binding full|quarter|half`; `spine kind #hex`; `thread #hex[@alpha]|none`; `metal
none|brass|silver|gold|copper|gunmetal|holo`; `corners none|cloth|cap|filigree|riveted`; `ornament` one or two of
`rule rule2 frame lattice hexgauge ring rays stars cartouche quilt patch`; `title blind|foil|plate|label #hex`;
`bands n`; `edges paper|gilt|holo`; `endpaper plain #hex|marbled #a #b #c`; `extras worn ribbon #hex zip strap
bookplate`. A colour can be `mat:<id>` to take an era mat's deep / mid / accent from `campaign/mats.txt`.
A new material kind or ornament word is new code (one painter function). A new cover is a new block.

### 1.5 The covers (visual spec)

Names are the Game Designer's working names; Narrative may rename. Hex is exact.

**Default and earned (8)**

| id | Name | Board / spine | Thread | Metal, corners | Ornament, title | Notes |
|---|---|---|---|---|---|---|
| `gus-old` | Gus's Old Album (default) | `leather #3B2A1F` full, spine `#2B2118` | `#B8862B@0.35` | none | blind `rule`, blind "ALBUM" | `worn`. Today's colours plus grain and wear |
| `shop-cloth` | Shop Cloth | `cloth #22304A`, spine `cloth #161F31` | `#8FA3C4@0.5` | `cloth` tips `#161F31` | blind `rule2`, silver foil `#C9D2DE` | A shop ledger |
| `stitched-leather` | Stitched Leather | `pebble #4A2323`, spine `#2E1414` | `#C9A04A`, saddle stitch 2 px | brass `#C9A04A`, `cap` | foil `rule`, foil title | The first real leather; the stitch is its feature |
| `gilt-edge` | Gilt Edge | `linen #23392C`, spine `#15241B` | none | none | blind `lattice` panel, gold foil `#E6C27A` rule | `edges gilt` (satin): the gold shows while browsing |
| `archive-board` | Archive Board | `board #3A3D42`, quarter spine `cloth #26282C` | none | gunmetal `#6E747C`, `cap` | brass label holder `#B8862B` (`plate`) with a typed label | Odile's archive box look |
| `gauge-gilt` | Gauge & Gilt | `leather #2B2118` full | `#A8823A` | gold `#C9A04A`, `cap` | foil `hexgauge` medallion (`SlabTextures.Hexagon`) with "10", foil title | The slab house: umber, gilt, parchment |
| `patchwork` | Patchwork | `cloth` patches in `#4A2323`, `#23392C`, `#22304A`, `#3A2A1E` (the shelf's spine colours), spine `cloth #2B2118` | `#F2E6B8`, every seam | `cloth` tips `#2B2118` | blind title on a parchment patch | Eight spreads stitched together. `patch` = a seeded 3x4 grid of panels |
| `hollis-bookplate` | Hollis's Bookplate | `cloth #2F4F3A` (library buckram), spine `#1E3326` | none | none | a pasted parchment bookplate 180x110 (`bookplate`) with a foil `frame` and "EX LIBRIS" | Hollis's lecture |

**Premium (5, plus 1 optional)**

| id | Name | Binding and materials | Metal, corners | Ornament, title | Extras |
|---|---|---|---|---|---|
| `zip-folio` | Zip Folio | full `padded #1C2233`, `quilt` | gunmetal `#8A9099` zip and pull tab with the house ring | blind quilted diamonds, a raised patch `#2A3246` with the title | zipper round three sides; ribbon `#5FB4FF` |
| `brass-ledger` | Brass-Cornered Ledger | half: spine and corners `leather #3B2A1F`, boards `cloth #6B2A1E` | brass `#C9A04A`, `riveted` (30x30, two rivets) | 4 raised bands with gilt lines, a green title label `#23392C` | gilt edges; marbled `#6B2A1E #23392C #E6C27A`; ribbon `#23392C` |
| `night-lacquer` | Night Lacquer | full `lacquer #0B0B0E` | brass `#C9A04A`, `cap` | engraved brass plate 220x64, brass hinge plates on the spine | mirror sheen: one broad band follows the pointer; ribbon `#C9A04A` |
| `tooled-leather` | Tooled Leather | full `morocco #12352A` | gold `#E6C27A`, `filigree` | foil `frame` with corner fleurons, foil title on a red label `#7A1E1E` | gilt edges; marbled `#12352A #7A1E1E #E6C27A`; ribbon `#7A1E1E` |
| `gold-leaf` | Gold Leaf (the vanity top) | full `leaf`, drawn in FOIL gold `#E6C27A` over `#8A6A2A` | gold `#F6DE8E`, `filigree` | blind-tooled `lattice` and `rays` through the leaf, the title debossed | gilt edges; marbled `#8A6A2A #E6C27A #F3E3B5`; ribbon `#7A1E1E` |
| `quarter-calf` (optional 6th) | Quarter Calf | half: spine and corners `leather #8A5A34`, boards `marbled #23304A #C9A04A #EFE6D2` | gold `#C9A04A`, leather corners | 5 raised bands with gilt lines, gold title on a black label `#141414` | gilt edges; ribbon `#23304A` |

Readability: every title is decoration; contrast still holds (gold `#E6C27A` on `#3B2A1F` is about 8:1). The keepsake,
bookplate and drawer text that matters is ordinary UI text.

### 1.6 Files

New: `campaign/covers.txt`; `src/Ygo.Engine/Campaign/Covers.cs` (parse the blocks into `Cover { Id, Name, Tier, Look }`
plus the designers' keys; a harness test parses every row and rejects unknown `look:` words); in
`unity/Assets/Scripts/`: `AlbumCovers.cs` (`CoverLook.Parse(string)`, `CoverView.Build(RectTransform parent, CoverLook
look, CoverFace face)`, `CoverFace { Front, Spine, OpenFrame, BookplateBorder, Endpaper, Thumb, Silhouette }`),
`AlbumMaterials.cs` (tiles, bevel, rub, stitch dash, corner, ornament, zipper, pool, ink and lock sprites, marbling;
worker paint and upload pump), `AlbumLight.cs`, `Tracking.cs`, `AlbumScreen.Cover.cs` (closed book, swing, pips);
`unity/Assets/Resources/AlbumPrint.shader`. Changed: `AlbumScreen.Book.cs` (`BuildBook` builds its frame with
`CoverView.Build(..., OpenFrame)`, adds page edges), `AlbumScreen.cs` (`AlbumLook.Cover` / `Spine` become `gus-old`'s).
Save lines for worn and owned covers: the Game Designer's spec (the `mat` / `matown` pattern).

### 1.7 Budget and check

| Budget | Limit |
|---|---|
| Textures | 13 tiles ≤ 5 MB GPU; sprites ≤ 1 MB; marbling ≤ 0.4 MB per premium cover; no CPU copies kept |
| Paint time | ≤ 60 ms in all, on the worker during campaign load; main thread ≤ 2 ms per upload frame |
| Elements | ≤ 70 per front, ≤ 40 for the open frame, ≤ 30 per drawer thumb |
| Draw calls | open frame ≤ 8 more than today; closed front ≤ 14 |
| Per frame | 1 `SetGlobalVector`; 0 canvas rebuilds from the light; GPU ≤ 0.1 ms for a full cover at 1080p |
| Opening moment | ≤ 0.55 s, skipped by any input |

**Screenshot check** (`-albumcheck`, new steps, `FixedLight` on):
- `album-covers.png`: every row in `covers.txt` as a drawer thumb, in a grid. Asserts: every row parsed, no unknown word;
  each board's middle has a mean colour within ΔE 8 of its base hex (the row drives the look); each premium has
  foil-bright pixels (luma above the base by 0.25) in its title rect and at its corners; covers with `corners none` have
  none at the corners; no two boards share a mean colour.
- `album-closed-gus-old.png` and `album-closed-tooled-leather.png`: full fronts. Eye check at 100%: grain visible, no
  tile repeat, stitch reads as stitches, title readable, the premium plainly richer.
- `album-open-tooled-leather.png` and `album-open-gilt-edge.png`: the open book. Eye check: corners, edges, ribbon read;
  the pockets still read first.
- `album-cover-swing.png` (`ShotNow` mid-swing); a `-reducedmotion` run has no closed-book frame at all.
- Counts: no `CardFoil` or `SlabGlass` under a cover; element counts within budget; frame p95 over 2 s with the pointer
  moving over a cover ≤ 16.6 ms (reported, as `Build`'s time is today).

---

## 2. The slab case pages (JAK-40)

### 2.1 Shape

The Game Designer sets **4 slabs per page, 2x2, 8 per spread**, after the Champion's shelf page. The brief asked how to
draw 6 per page; the technique below is the same for 4 or 6, and section 2.4 gives the 6-per-page geometry. Owner
decision 2 picks; the recommendation is 4 (the label reads on the slab itself).

**4 per page** (in the page, 502x702): pockets 245x345 at x 4 + 249c, y 4 + 349r. In each, the case 218x318 at
(13.5, 6) and one lip line (Caption 14) at y 328. **[UI]** exact words.

**A new slab size, `Case`**, in `SlabView`: the Reveal shape × 1.185: case 218x318, radius 9, bevel 5; card 170x246
centred 22 px above the case centre; label well 199x39 centred 130 px below; gauge 34x30 with the number at 18 bold;
rows: grade word + glyph at 14 bold, the card's name at 12, "GAUGE & GILT" at 10 (drops first, as on every slab); the
hologram sticker 20x24 (static); no scuffs.

**Rigid page stock:** today's page fill plus, at each pocket's mouth, a **finger notch** (a 24x8 half-disc, `T.Scrim` at
0.35) and a 1 px mouth line. Free space on the last page (Odile's ledger, the Game Designer's) is ordinary UI.

### 2.2 Drawing many slabs cheaply

- **A pool of 12 case pockets** (4 left, 4 right, 4 spare for the turn), the 27-pocket pattern. Built once, rebound,
  never destroyed. A turn rebinds 4 at its start and 4 at its half. (6 per page: 18 in the pool, 6 + 6.)
- **One shared glass material for every slab on the page.** `SlabGlass.shader` unchanged. The material gets the `Case`
  measures once (`Measure`, made reachable as `SlabView.SharedGlass(Size.Case)`, cached) and the light fixed at
  `CardFoil.IdleLight`. No `SlabGlass` component, so no `Update`. The quads don't overlap, so they batch into one draw.
  The sticker rect is the same for every slab of a size, so the shared material carries it.
- **The selected slab gets the live glass:** one pooled `SlabGlass` with its own material moves to the cursor's slab on
  selection (`Init`, then `Follow` that card's `CardFoil`). Its glare follows the pointer; the rest stay at the idle
  light. The house rule for tilt: only the selected face moves.
- **Static label:** parchment, rules, gauge (`SlabTextures.Hexagon`), number, grade and name as plain Images and Texts,
  sized once per bind from the canvas scale (`CardText.LeastFor`); no `LabelFit`. A screen-size change rebinds the page.
- **Faces:** `CardFace.Draw` + `CardFoil.Apply(card, info, copy.Rarity, 0.6f, copy.Look, cover)`, as pockets do: 8 foil
  materials per spread (today's pages have 18). The existing idle-frame prefetch covers the next spread.
- **The keepsake's label** (JAK-42a): one more row, "FROM GUS'S ALBUM", 10 bold in `#6B5226` (the house colour), kept
  above the name; "GAUGE & GILT" drops instead. The same row on the Full and Reveal labels (`SlabView.Rows`).
- **Why not `Rim`/`RimGlass` only** (the Game Designer's performance note): they draw no label well, and the case page's
  point is the label. The shared material gives the full case (wells, bevel, ridge, label, sticker) with the same
  promise: no per-slab material and no per-slab `Update`. If the shared glass misses its budget, the fallback is
  `Rim`/`RimGlass` round the card plus a drawn label band under it (parchment Image, rules, gauge, texts).
- `SlabView.Create` stays for one slab at a time: the hero (section 3.1).

### 2.3 The label at 1280x720

At 720p one layout px is 0.667 screen px. The card floor on a slab is 7 px on screen.

| Text | Layout px | At 720p | Passes |
|---|---|---|---|
| Grade number (gauge) | 18 bold | 12 px | yes |
| Grade word + glyph ("GEM MINT ★") | 14 bold | 9.3 px | yes |
| Card name | 12 | 8 px | yes; cut with "…" past 150 px |
| "GAUGE & GILT" | 10 | 6.7 px | no: drops at 720p (the existing drop rule) |
| Lip line (UI text) | Caption 14 | 9.3 px | yes |

### 2.4 Six per page (if chosen)

3 across, 2 down: pockets 158x343 at x 6 + 164c, y 6 + 348r. A smaller `Shelf` size: case 152x222, card 118x172, label
well 142x28, gauge 28x24 (number 19 bold, 12.7 px at 720p), grade word 11 bold (7.3 px: passes just), **no name on the
slab**. The name, set and grade go on a three-line lip below the case (Small 16 then Caption 14: 10.7 and 9.3 px). 12 per
spread; pool 18.

### 2.5 Files, budget, check

Files: `SlabView.cs` (`Size.Case` (and `Shelf`), `SharedGlass`, `Pocketed(parent, center, size)`, `Bind(slab, copy,
info, set)`, the keepsake row), a new `unity/Assets/Scripts/AlbumScreen.Slabs.cs` (case pages, pool, notches, lips, the
live glass handoff).

| Budget | Limit |
|---|---|
| Glass materials on the spread | ≤ 2 (shared + live) |
| `SlabGlass` updating | ≤ 1 (≤ 2 with the hero on screen); `LabelFit` on case pages: 0 |
| Bind one case pocket | ≤ 0.5 ms warm, ≤ 7 ms cold (CardFace's 6 ms face budget) |
| Half a turn | 4 binds, ≤ 2 ms warm |
| Draw calls | a spread ≤ 20 (≤ 30 during a turn) |
| Frame | p95 ≤ 16.6 ms over 10 turns at 1080p |

**Screenshot check:** `album-case.png` (8 slabs, `FixedLight`) and `album-case-720.png` from a run with
`-screen-width 1280 -screen-height 720`. Asserts: distinct glass materials ≤ 2; active `SlabGlass` ≤ 1; no `LabelFit`
under case pages; each label text × px-per-unit ≥ 7 at 720p, except "GAUGE & GILT" which must have dropped; a turn does
4 + 4 binds; the live glass sits on the cursor's slab after a move; p95 frame time reported. Eye check in the 720 shot:
every grade and name reads. Real data: the owner's 6 slabs (a scratch copy of the save): 4 on stands, 2 in the case.

---

## 3. The front page and the Champion's shelf (JAK-40)

### 3.1 The Front tab, spread 1: bookplate and showcase

The Game Designer's layout: left page the bookplate with the hero, right page the 9 showcase pockets. How it differs
from a normal page:

- **The left page is the endpaper** (the inside of the cover): plain paper in the cover's deep hex, or the premium
  cover's marbling, darkened to 0.55 so text reads. Not page stock: this says "front of the book".
- **The bookplate:** a parchment label (`#EFE6D2`, 1 px `#A8823A` rule inset 4 px) inside the cover's 10 px border
  (section 1.2). Its words and stamp grid are UI text and stamps (section 4).
- **The hero on a stand:** the card at 260x379 (the panel's size, the Game Designer's) on an **acrylic easel**: a back
  plate 272x391 (veil `T.Text` at 0.06, 1 px edge at 0.18, the crest lit top-left), a ledge 280x14 at the card's foot,
  and a contact shadow under it (`SlabTextures.RoundRect`, blur 10, black 0.45). A slab hero uses
  `SlabView.Create(..., Size.Reveal, scale 1.4)`: the one live slab on the page.
- **Light on the hero:** a soft pool sprite (`AlbumMaterials.Pool`, 440x440, `#FFE9C4` at 0.10) behind and above it and
  a vignette on the endpaper (`T.Scrim` at 0.25 toward the edges). Its foil drifts and glints as any card's; with Card
  tilt on and Reduced motion off it tilts while it's the cursor (the house rule).
- **The showcase pockets** are the normal pooled pockets on normal page stock. Their difference is a **velvet floor**
  inside each sleeve (`velvet` in the cover's deep hex, behind the card, 2 px showing round it) and the "Odile's pick"
  tag, a chip in Odile's ink `#5B4A9E` with `T.Text`.
**[UI]** The hero at 260x379 plus the bookplate and up to 15 stamps on a 502x702 page is tight: the stamp grid gets
about 200 px of height. Stamps at 64x40 in rows of 6 fit (3 rows: 15 stamps) if the bookplate's words take one line.

### 3.2 The Champion's shelf: lit stands

The first page of the slab case. Up to 10 stands (4 free, 6 bought), slabs only.
- **Shelf boards:** `wood` tile (SURFACE), `#5A3A22`, 502x18 boards with a 2 px lit front edge and a 6 px shadow below,
  on a `velvet` back wall in the cover's deep hex.
- **A stand:** a clear acrylic block under the slab (base 1.15x the case's width, 16 px tall: veil, lit top edge, a
  darker front face), the slab upright on it at a 0° tilt (flat to the viewer: the label must read).
- **Light:** one pool sprite per stand from above (`#FFE9C4` at 0.12, 1.6x the case's width), so stands read as lit.
  Unbought stands are never drawn (the Game Designer's rule). An empty bought stand: the acrylic block and a dust outline
  of a case (`T.TextDim` at 0.25, dashed).
- **The brass plate** (paid): 0.8x the case's width, 22 tall, FOIL brass, on the stand's front face; its text engraved
  (`#2B2118`, a 1 px light offset below), Caption 14 Strong. The real words also show in the panel.
- **Slabs on stands** use the shared static glass (section 2.2) at the `Case` size or smaller; the selected stand's slab
  gets the live glass.
**[UI]** 10 stands don't fit one page at the `Case` size. At the `Shelf` size (152x222) a page holds 3 boards of 3
(9). Options: 10 at about 0.85 of `Shelf` in rows 4, 3, 3; or the shelf takes both pages of spread 2 (5 + 5) and the
case starts at spread 3. The UI Designer picks; the drawing scales.

**Budget:** Front spread ≤ 10 faces, ≤ 1 live slab, ≤ 30 draw calls; the shelf ≤ 10 faces, ≤ 2 glass materials, 1 live
glass. Built on arrival only. **Check:** `album-front.png` (a card hero), `album-front-slab.png` (a slab hero),
`album-shelf.png` (6 stands, 2 plates) with `FixedLight`. Asserts: one `SlabView.Create` at most on the Front spread;
the hero is the chosen copy's look; plate text equals the panel's plate words; eye check: the hero reads first, plates
read at 720p.

---

## 4. Stamps and the COMPLETE stamp (JAK-41)

### 4.1 The ink look

Ink, not lines: `AlbumPrint` INK on the stamp's border sprite and its Text.
- **Breakup:** alpha × (0.78 + 0.22 × fine noise), and voids where a speckle tile passes 0.88 (alpha down to 0.2). The
  tile (`AlbumMaterials.InkVoids`, 128x128) is sampled in canvas space, so no two stamps share a pattern. Two materials:
  `InkSmall` (voids 4%, no blotch) for stamps under 60 px tall (the shelf's 84x44, the bookplate's 64x40), `InkLarge`
  (voids 12%, one blotch).
- **Uneven press:** a linear fade across the stamp, one side 0.65 of the other, its angle seeded by the stamp's id.
- **Pooling:** a 1 px larger copy of the border at 0.25 under it (ink spreading at the stroke's edge).
- **Shape:** double border (outer 2 px, gap 2, inner 1), corners 3 px, caps Condensed Bold with `Tracking`; the angle
  seeded per stamp between -9° and -3° (today every stamp is 8°), offset ±2 px.
- **Ink by voice:** Gus red `#D9433F` (`T.BadStrong`) at 0.85; Odile violet `#5B4A9E`; Hollis green-black `#2F4F3A`;
  Kit (the Road) blue-black `#1F2E62`. On parchment (the bookplate) every ink keeps at least 4:1.
- **Unearned** (the Game Designer shows them as outlines with their requirement): the border dashed (3 on, 3 off) in
  `T.TextDim` at 0.35, no ink, the words in `T.TextQuiet`. Not INK mode: plain sprites.

### 4.2 The landing

The v1 landing, with a press added:
1. 0 to 0.18 s: scale 1.6 to 1.0 (ease out), alpha 0 to 0.85.
2. 0.18 s: contact. The scale dips to 0.96 for 0.04 s and back (the press); the pooling copy appears (the ink spreads).
3. 0.18 to 0.26 s: the 2 px shake.
The voids stay fixed in canvas space at the stamp's final rect, so as it shrinks the ink seems to settle into the paper.
**Several stamps** (the Game Designer: 0.4 s apart, oldest first, any input finishes them all): starts 0.4 s apart; the
sound plays once per batch at the first contact (the audio brief's rule). **Reduced motion:** all drawn landed (scale 1,
alpha 0.85, pooling on, no shake); the sound still plays once. **Input never waits:** the landing animates a finished
state; keys are read the same frame.

### 4.3 Where stamps show

- **The bookplate** (the Game Designer's home for all 15): a grid of `InkSmall` stamps 64x40, earned in ink with the
  date in Caption 14 under it (UI text), unearned as outlines.
- **The spine's pips** (the Game Designer's "small seal on the spine"): in the open book's 20 px spine, 12 px ink
  roundels, one per earned stamp, stacked from y 24 at step 22 (15 × 22 = 330 px: they fit in the top half), each in its
  voice's ink. In the closed book's 44 px spine, the same pips at 16 px. They say "there's something here"; the bookplate
  says what. **[UI]** No words fit in 20 px.
- **The campaign bar's stamp mark** (C2): a 12 px ink pip in Gus red on the Album button's top-right corner, the same
  sprite. **[UI]** placement.
- **The spread COMPLETE stamp** (themed spreads): `InkLarge`, 200x72, "COMPLETE" Label 20 plus the spread's name Caption
  14, in the curator's ink. **[UI]** It needs a 200x72 spot that hides no pocket's chips: the panel header (as the set
  stamp, Sets.cs:411) or straddling the spine at the spread's foot. The set checklist stamp keeps its place and takes the
  ink.

Files: `AlbumScreen.Sets.cs` (`Stamp`, `AnimateStamp` take the ink and the press), a new `AlbumScreen.Front.cs` (the
bookplate, its stamp grid, the batch landing), `AlbumScreen.Cover.cs` (pips), `AlbumMaterials.cs` (voids),
`AlbumPrint.shader` (INK). Budget: ≤ 2 ink materials in all; a stamp ≤ 8 elements; 15 stamps ≤ 120 elements, built once.
**Check:** `album-stamps-landing.png` (`ShotNow` at 0.1 s into a batch of 3), `album-stamps-landed.png`, and the same
pair under `-reducedmotion` (the first must equal the landed state); `album-spine-pips.png`. Assert: voids exist (alpha
varies inside the border) but every letter's centre line keeps alpha ≥ 0.5 (a text-mask sample), so no word breaks up;
one sound per batch.

---

## 5. The foil sweep on arriving at a spread (JAK-43)

**Use the prize channel, not `Glint()`.** `Glint()` is 1.3 s on a fixed idle path, stops while the pointer is near, and
lights only foil layers (a Rare's is its name). The prize channel adds a band of light over the whole face and is
already per card.

| Item | Spec |
|---|---|
| Which pockets | `copy.Rarity >= Rarity.Rare` (the test that draws the lip's rarity rule). Slab cards too (the glass doesn't sweep). Ghost, sealed, mystery and divider pockets never. Grid mode: none (a scanning view) |
| When | A turn ends (`FinishTurn`), a jump (`DrawSpread`), a tab switch, the Album opening (after the cover swing and any stamps), a filter or sort that redraws different pockets. Not on cursor moves within a spread |
| Held turns | If the next turn starts less than 0.25 s after the last one ended, that spread gets no sweep: fast flipping doesn't strobe |
| Stagger | By column across the spread (left page columns 0-2, right 3-5): 45 ms per column, plus 15 ms per row. Last start 255 ms |
| Duration | 480 ms per card: the band crosses over the first 80%, fades over the last 20%. A spread is done by 735 ms |
| Band | A new `_PrizeKind` 3, "album sweep": normal (1, -0.45), so the band runs about 24° off vertical, moving left to right; Gaussian half-width 0.11 (about 22% of the card's width) |
| Strength | Rare to Shatterfoil 0.18; Ultra to Secret 0.28; Ghost, Quarter Century, Starlight 0.35, the band split 0.015 for red and blue. × `_FoilIntensity` and × `_PrizeColor.a` |
| Tint | `CardFoil.PrizeColor(rarity)` |
| Sound | None (nine Secret Rares must not chime nine times) |
| Foil setting | Off: no sweep (the RarityMark and the lip rule still show). On and Showcase: sweep, the same (a copy's finish is the same in both) |
| Reduced motion | No sweep, not even the calm luster |
| Input | Never waits. The sweep is shader time driven by `CardFoil.Update`; no code path waits on it. A rebind removes its pocket's entry first, so a turn mid-sweep simply drops it |

**The Album's `cover` keys:** each pool object owns a fixed key in a reserved range, `0xA1B00000 | index` (27 pockets,
up to 18 case pockets, 10 stands, 1 hero). `BindPocket` passes it to `CardFoil.Apply`; the arrival code sets
`CardFoil.Prizes[key] = new PrizeRun { Start = now + stagger, Duration = 0.48f, Kind = PrizeKind.Sweep, Color =
PrizeColor(r) }`; `Close` removes every key in the range. Note the range beside `Prizes` so duel code never uses it.

Files: `CardFoil.cs` (`PrizeKind.Sweep`, kind 3), `CardFoil.shader` (one branch more in the `_PRIZE` block: its normal,
width, strength, `_FoilIntensity`), `AlbumScreen.Book.cs` (keys, `Arrive()` after turn, jump, tab and open). Budget: ≤ 18
materials with `_PRIZE` on for 0.74 s; CPU ≤ 0.05 ms a frame; GPU ≤ 0.2 ms at 1080p. **Check:** `album-sweep.png`
(`ShotNow` with the clock set so t = 0.4 for the first column) against the settled spread: pixel difference > 0 in every
Rare-and-up pocket and exactly 0 in Common and Short Print pockets; the same pair with `CardFoil.Override = Off` and with
`-reducedmotion`: difference 0; E pressed during a sweep: `DebugTurning` true that frame; two held-E turns: the middle
spread gets no sweep; after Close no key of the range is left in `Prizes`.

---

## 6. Mystery pockets: the Road and Gus's page (JAK-42)

The Game Designer: "a plain dark pocket with a keyhole", the rank and "?????", nothing else (no name, rarity, hint or
count); a slow reveal the first time you look after the rank is cleared. Gus's back page pocket is sealed the same way.

**The sealed pocket: a locked slip.** It must read apart from a ghost (pencil outline) and a sealed set pocket (dark well):
- Inside the sleeve, a **slip cover**: a card-sized dark sleeve 140x204, `#141418`, round 4, a 1 px `T.Text` 0.10 edge,
  and a faint diagonal sheen band (`SlabTextures.RimBand`, at 0.5) so it reads as an object, not a hole.
- **The lock**, 34x44 in the middle: a brass escutcheon (FOIL brass, a rounded plate with 2 pin dots) with the keyhole
  cut in it (a dark disc and a trapezoid, `#0B0B0E`). Gus's page uses a **wax seal** instead: a 36 px disc `#7A1E1E`
  (SURFACE `lacquer`) with a blind-embossed ring and "G".
- **Words:** "?????" Heading 26 Condensed `T.TextDim` above the lock; the lip "Road Rank 4" Caption 14 (Gus's: the
  pocket has no lip words; his note is page text). No kind edge, no number, no rarity, and **no face or picture
  requested** (the ghost rule, ALBUM-UI 9).

**The reveal** (once per pocket, a `Profile.Seen` key such as `album-road:<rank>`, the Game Designer's):
1. 0 to 0.12 s: the keyhole turns 90° (Gus's: the seal cracks into two halves, each turning ±12° and dropping 6 px).
2. 0.12 to 0.24 s: the escutcheon (or the halves) fades.
3. 0.24 to 0.5 s: the slip slides up out of the pocket's mouth (+60 px, ease in) and fades, uncovering the face.
4. 0.5 s: a slow sweep over the face (prize kind 0, 0.9 s, tinted `PrizeColor`) and the reveal sound (the Audio
   Engineer's; `prize_glint` until it exists, owner decision 4).
Input never waits: any input jumps to the end (face shown, slip gone, sweep dropped). Reduced motion: drawn revealed at
once, the calm luster (prize kind 2, 0.6 s, a still brightening) and the sound. Gus's keepsake arrives in its slab: the
same reveal, the slab's live glass on it (the one live glass on Gus's page).

**The Road spread (42b):** 11 pockets. **[UI]** 11 in an 18-pocket spread leaves 7 bare; a custom 11-stop layout, or 3x3
+ 2. The page stock can carry a faint dashed route (3 px, `T.TextDim` at 0.25, dashes 10 / 8) linking the pockets in
rank order, Kit's road.

Files: `AlbumScreen.Book.cs` (`PocketKind.Mystery`: slip, lock and seal parts built once per pocket object, hidden
otherwise), a new `AlbumScreen.Road.cs` (the reveal), `AlbumMaterials.cs` (escutcheon, keyhole, seal sprites). Budget: 6
extra elements per pocket object (27 × 6, built once); a reveal touches one pocket. **Check:** `album-road-sealed.png`,
`album-gus-sealed.png`, `album-road-reveal.png` (`ShotNow` at 0.3 s), `album-road-revealed.png`; reduced motion has no
frame between sealed and revealed; assert a sealed pocket has no text but "?????" and its rank, and asked for no face.

---

## 7. Flags for the UI Designer (layout constraints)

1. The cover rim: 6 px shows colour, not material; growing the book 4 px outward fits (1.2).
2. The closed book holds the book box for 0.55 s; the panel is empty meanwhile (1.2).
3. Cover lettering is decoration at drawer size; the name needs real text beside it; a `Decor` marker exempts it (1.2).
4. Case pages: 2x2 pockets 245x345 with one lip line (2.1); 6 per page needs a 100 px three-line lip (2.4).
5. The Front's left page: hero 260x379, the bookplate and 15 stamps at 64x40 leave about 200 px for the stamp grid (3.1).
6. 10 stands don't fit one page at `Case` size (3.2).
7. The spine holds pips, not words; the campaign bar's stamp mark needs a corner (4.3).
8. The spread COMPLETE stamp needs a 200x72 spot (4.3).
9. The Road needs an 11-stop layout (6).

## 8. Riskiest part

**Look: the covers.** Procedural leather and cloth can read as noise or carpet, and while browsing only the rim, corners,
spine, foot band and page edges show. The tier floor (ribbon, metal corners, mirror sheen, padding) keeps premium
richer during browsing; the bookplate's border and the closed book are where the material is seen big. Build `gus-old`
and `tooled-leather` first, look at the closed and open shots at 100% and at 720p, and tune the tiles before the other
rows are written.
**Performance: low.** The hottest frame is a case-page half turn (4 binds) or a pocket half turn (9, as today);
prefetch keeps faces warm. The covers' light is a global vector and rebuilds nothing. The one new thing never run
before is the shared static glass material on many slabs: measure it first, and keep the `Rim`/`RimGlass` + drawn
label fallback (2.2) ready.

---

## Owner decisions

1. **When the closed cover shows.** Recommend: the first open of each session (when the Album opens on the Front tab
   anyway) and after a new cover is worn; any input skips it. Alternatives: every open; never (the drawer and the
   bookplate border show the cover).
2. **Slabs per case page.** Recommend 4 (2x2, the Game Designer's): grade and name read on the slab's own label.
   Alternative: 6 (3x2), 12 per spread, the name moved to a lip under each slab.
3. **The cover rim** (with the UI Designer). Recommend growing the book 4 px outward on each side so the material reads.
   Alternative: keep 6 px.
4. **The reveal sound until the Audio Engineer's exists.** Recommend reusing `prize_glint`. Alternative: ship the
   reveal only with its own sound.
