# The Album, next tickets: layout, words and states (UI design, 2026-11-29)

Linear: **JAK-40** (Front tab, Champion's shelf, slab case), **JAK-41** (stamps, covers, spreads), **JAK-42** (Gus's
page and keepsake, the Road page), **JAK-43** (search tags, the editor's "Open in Album"). Design only: no code was
changed. Same format, grid, text roles and key tables as [ALBUM-UI](ALBUM-UI-2026-11-29.md) (its section 12 addendum
included). Rules come from [ALBUM-NEXT-DESIGN](ALBUM-NEXT-DESIGN-2026-11-29.md); words from
[ALBUM-NEXT-LINES](ALBUM-NEXT-LINES-2026-11-29.md); drawing from [ALBUM-NEXT-ART](ALBUM-NEXT-ART-2026-11-29.md) (its
"[UI]" flags are answered in section 18); sounds from [ALBUM-NEXT-AUDIO](ALBUM-NEXT-AUDIO-2026-11-29.md); money from
[ALBUM-NEXT-ECONOMY](ALBUM-NEXT-ECONOMY-2026-11-29.md) where the owner kept it. Code read (read-only): `AlbumScreen*.cs`,
`CardDetail.cs`, `SlabView.cs`, `CampaignScreen.cs` (Locker, header), `DeckEditor.cs` / `.Copies.cs` / `.FindPacks.cs` /
`.Keys.cs`, `DuelController.cs` (screen lists).

**Owner decisions of 2026-11-29 built on here** (they win over the design docs):
- The Champion's shelf is **all free**: hero + 9 showcase pockets, all 10 stands, brass plates (fixed list), the slab case
  (4 slabs a page, 2x2). No stand, plate or case purchase screen exists. The Album's only DP sink is the **5 premium
  covers**, bought in the cover drawer with a confirm that shows price and DP.
- Gus's keepsake goal: Gus's first ten booster sets complete. Search tags start with `#`. Spreads fill by themselves.
- The Road's 11 cards are **keepsakes** too. Keepsakes never go to the Grading Desk.
- The front-page hero on the duel plate is later (not here). Sounds as the audio doc designs them.
- Defaults kept: the closed cover shows on the first open of each session and after wearing a new cover; the book grows
  4 px on each side; `spreads-6` replaces `spreads-8`; the Narrative's cover names; showcase and stand copies are skipped
  by Sell spares and Orvel's picker, and a single sale warns once.

Widths marked "measured" were measured from the game's own font files at the stated role (the v1 method; my measurer
reproduces v1's numbers, e.g. "THE ALBUM" 136, "Open in Album" 100, "Related cards (12)" 127).

---

## 0. Conventions

As ALBUM-UI section 0, unchanged:
- **Boxes** `x, y, w, h` in **layout px of the 1920x1080 root** (the code's `CanvasScaler` reference; the v1 doc uses the
  same). At a 1280x720 window everything scales by 0.667: Caption 14 reads 9.3 px, Small 16 10.7 px. Every box here is
  checked at 720p (section 17).
- **Type roles**: Caption 14, Small 16, Body 18, Label 20, Subhead 22, Heading 26, Title 34. Floor 14 (Caption) for
  chips, lips, key hints, stamp words and plates; 16 for everything else. Slab labels follow SlabView's own 7 px on-screen
  card rule (ART 2.3). Cover lettering is decoration (`Decor` marker, ART 1.2): every cover name also shows as real text.
- **New fixed colours** (`AlbumLook`, beside v1's): `OdileInk #5B4A9E`, `GusInk #D9433F` (`T.BadStrong`), `HollisInk
  #2F4F3A`, `KitInk #1F2E62`, `Wood #5A3A22`, `House #6B5226` (SlabView's brown), `Endpaper` (the worn cover's deep hex,
  or its marbling, at 0.55).
- **Stop** = a keyboard / pad cursor stop. `ArrowNav.Mark` (2 px gold) is the cursor everywhere, as v1.
- **New pocket kinds** (stops unless said): Hero, Stamp, CoverButton, Stand, CaseWell, BackPocket, SetRow, NoteCard,
  Mystery. Dust stands, empty case wells and bare sleeves are never stops.

---

## 1. The frame: what changes

### 1.1 Tabs (row 1, y 104)

| Element | Box | Words |
|---|---|---|
| Front (new, first) | `40, 104, 200, 48` | **"Front"**; with stamps waiting to land (met while the Album was open): **"Front <color=Good>({n})</color>"** (61 measured) |
| Cards | `248, 104, 200, 48` | as v1 |
| Sets | `456, 104, 200, 48` | as v1; `({n})` counts fresh set stamps **and** fresh spread stamps |
| Appraisal | `664, 104, 200, 48` | as v1 |

Tab, Shift+Tab, LT/RT cycle **four** tabs (mod 4). The New chip (`1640, 108`) stays a Cards-tab chip.

**Which tab opens.** The first open of each app session opens on **Front** (JAK-43 rule). Later opens: where you were.
"Open in Album" from the shop opens that set's checklist; from the deck editor, that card on Cards (section 11). Either
link skips the closed cover and Front-first; waiting stamps then land the next time Front shows.

### 1.2 The book grows 4 px on each side (ART flag 1)

| Element | Was (in zone) | Now (in zone; absolute) |
|---|---|---|
| Book | `0, 0, 1036, 728` | `-4, -4, 1044, 736`; absolute `36, 244, 1044, 736` |
| Left page | book `6, 6, 502, 702` | book `10, 10, 502, 702` (same absolute place) |
| Spine | book `508, 0, 20, 728` | book `512, 0, 20, 736` |
| Right page / leaf | book `528, 6, 502, 702` | book `532, 10, 502, 702` |
| Page numbers | book `14, 709` / `816, 709` | book `18, 714, 200, 18` / `826, 714, 200, 18` (foot band 24 tall) |
| Scrubber | zone `0, 734, 1036, 28` (absolute y 982) | **unchanged**: the book now ends at 980, a 2 px gap. ART asked to move it 4 px down: not needed, and it would touch the status line (1012) |

Pages, pockets and the pool keep every v1 measure. Rim 10 px, foot band 24 px. Summary line ends at 242, book starts
244; book ends at x 1080, panel starts 1100. Grid mode and the Sets shelf keep their v1 boxes.

### 1.3 Toolbar (row 2, y 164) on the Front tab

No search, sort, filters, Every copy or Pages/Grid (Front is a fixed book). Section jump chips, toggle-chip look (v1
section 0), the chip of the spread on show is "on":

| Chip | Box | Words | Jumps to |
|---|---|---|---|
| 1 | `40, 164, 150, 44` | **"Front page"** (76 measured) | spread 1 |
| 2 | `194, 164, 190, 44` | **"Champion's shelf"** (120) | the shelf spread |
| 3 (only with case pages) | `388, 164, 140, 44` | **"Slab case"** (68) | the first case page |
| 4 | `532, 164, 140, 44` (or `388` with no case) | **"Gus's page"** (76) | Gus's page |

A chip jump is a jump: no leaf, one `pageturn` (audio doc 2.5's instant branch).

### 1.4 Summary line (y 214) on Front

| Spread on show | Left `40, 214, 730, 28` (Small 16 `T.TextMuted`, numbers `T.Text`) | Right `776, 214, 300, 28` |
|---|---|---|
| Front page, none placed yet | **"The front page · Odile's picks"** (`front.header-picks`; 196 measured) | **"Pages {p}-{p+1} of {P}"** |
| Front page, some placed | **"The front page · {k} yours · {10-k} Odile's picks"** (392 at long values) | same |
| Front page, all placed | **"The front page · all 10 yours"** | same |
| Shelf | **"The Champion's shelf · {n} slabs on stands"** + (picks) **" · {p} Odile's picks"** (274) | same |
| Case | **"The slab case · slabs {a}-{b} of {total}"** (212) | same |
| Gus's page | **"Gus's page · Gus's first ten: {n} of 10 sets complete"** (332); after: **"Gus's page"** | same |
| Closed cover | empty | empty |

Panel caption (`1100, 214`, v1 "IN THIS POCKET") by selection: **"THE HERO"**, **"THIS STAMP"** (76), **"ON THIS STAND"** (96),
**"IN THE CASE"**, **"GUS'S POCKET"** (90), **"THIS COVER"** (74), **"PLACING"** (56) in place mode; otherwise v1's.

### 1.5 Status line and hints

v1 boxes. Front-tab key hints in section 15.3. A message still stays until the next action. **Queue:** when one open has
several once-only messages, they show one per action, in this order: vanished-copy note, stamp landing line, first-visit
tip, Odile's picks line. A once-only key (`Seen`) is set only when its line has shown.

---

## 2. Front tab, spread 1: bookplate, hero, showcase (JAK-40, JAK-41a)

### 2.1 The Front tab's pages

Pages in order, two to a spread (left, right):

1. **Bookplate and hero** (left; the endpaper, not page stock).
2. **Showcase**: 9 pockets (right).
3. **Shelf A**: stands 1-5 (left). Always drawn.
4. **Shelf B**: stands 6-10 (right). Only with 6 or more slabs.
5. **Case pages**: 4 slabs each, as many as the slabs past the first 10 need (0 for most players).
6. **Gus's page** (JAK-42a; JAK-40 draws it sealed, G1).
7. **Inside back cover**: only when Gus's page lands on a left page. The worn cover's endpaper and its foot mark (decor),
   no stops. It is the cover, not a page, so no blank page is drawn.

Examples: 0-5 slabs `[bookplate | showcase] [shelf A | Gus]`; 6-10 slabs (the owner's save has 6)
`[bookplate | showcase] [shelf A | shelf B] [Gus | back cover]`; 11-14 slabs `... [case 1 | Gus]`.

Odile's ledger is **not a page**: it is the docked panel's header on shelf and case spreads (section 5). See section 18
note 4 and Owner decision 1.

**Turning**: as v1 2.4 (leaf, 0.2 s, never blocks input, `pageturn` per the audio doc). Arrows here move by position
(`ArrowNav.Step` over each stop's centre, threshold 12), not by the 3x3 grid; Right off the right page's rightmost stops
turns forward, Left off the left page's leftmost turns back. Home / End: first / last spread.

### 2.2 Left page: hero on its easel (page box, 502 x 702)

| Element | Box (in page) | Look |
|---|---|---|
| Endpaper | `0, 0, 502, 702` | `AlbumLook.Endpaper`; vignette `T.Scrim` 0.25 to the edges |
| Light pool | `31, -10, 440, 440` | `#FFE9C4` at 0.10 (ART 3.1) |
| Easel back plate | `115, 12, 272, 391` | veil `T.Text` 0.06, 1 px edge 0.18, crest lit top-left |
| **Hero** (stop) | `121, 18, 260, 379` | Standard with text, the copy's look (`CardFoil.Apply`, wear). Slab: `SlabView.Create(..., Reveal, scale 1.4)` centred in the same box (the only live slab on the spread). Tilts only while it is the cursor (Card tilt on, Reduced motion off) |
| Ledge | `111, 397, 280, 14` | acrylic ledge |
| Contact shadow | `121, 405, 260, 16` | `RoundRect`, blur 10, black 0.45 |
| Hero chips | in card `6, 6, …, 18` | v1 chips: **"ODILE'S PICK"** (80 measured; fill `OdileInk`, `T.Text`), **"NEW"**, **"AT DESK"**; at most 2 then "+" |

### 2.3 Left page: the bookplate

| Element | Box (in page) | Look | Words |
|---|---|---|---|
| Border | `12, 426, 478, 266` | the worn cover's board as a 10 px frame, its corners and stitch (ART 1.2) | |
| Parchment | `22, 436, 458, 246` | `#EFE6D2`, 1 px `#A8823A` rule inset 4 | |
| Owner (in parchment) | `14, 8, 316, 26` | Body 18 Strong, `AlbumLook.Umber`, best fit to 16 then "…" | **`bookplate.owner`** "This album belongs to {you}"; the game has no player name: **"This album belongs to you"** (204 measured). Owner decision 2 |
| Cover button (stop) | `342, 8, 102, 36` | Button, Label 20 | **`bookplate.cover-button`** "Cover" (41). Opens the drawer (section 7) |
| Cover line | `14, 36, 316, 20` | Small 16 `AlbumLook.House` | **`bookplate.cover`** "Cover: {cover name}" (212 at "Brass-Cornered Ledger") |
| Stamp cell (stop) | `17 + 72c, 60 + 60r, 64, 58` (c 0..5, r 0..2) | 15 cells: rows of 6, 6, 3, in the stamp table's order (LINES 2.2) | below |
| Stamp | in cell `0, 0, 64, 42` | earned: `InkSmall`, double border (outer 2, gap 2, inner 1), caps Condensed Bold 14, 2 lines, in its voice's ink; not yet: dashed border (3 on, 3 off) `House` at 0.5, words `House` (5.7:1 on parchment) | the LINES "Ink" words, split on the space: "500 / CARDS", "EVERY / RARITY" (each line at most 54 px; widest "SPREADS" 45 measured). `spreads-6`: **"SIX / SPREADS"** |
| Caption | in cell `0, 42, 64, 16` | Caption 14 centred: earned `Umber`, not yet `House` | earned: month and year, **"Nov 2026"** (58); not yet, a count stamp under 1,000: **"{n}/{step}"** ("431/500" 50); 1,000 and up: the count alone, **"3,999"** ("3,999/4,000" measures 75 > 64); not yet, a one-off stamp (first set, first slab…): no caption |

The LINES requirement and dated lines ("500 cards · 431 of 500", "100 cards · 29 November 2026") **do not fit** under a
64 px stamp. They show in the panel when the stamp is the cursor (8.4) and as its hover tooltip. `gus-last-page` has a
cell (its ink "GUS'S / TEN" once earned); while unearned its cell shows the dashed outline with no words or caption, and
the panel points to Gus's page (no requirement line, design 2.2).

States: hover lift 2 px and `T.HoverEdge`; cursor `ArrowNav.Mark` round the cell.

### 2.4 Right page: the showcase

The v1 page: 9 pooled pockets at v1 `PocketAt`, v1 lips and chips. Differences:

| Part | Box (in sleeve) | Look |
|---|---|---|
| Velvet floor | `3, 3, 144, 208` | `velvet` in the cover's deep hex, behind the card (2 px shows round it) |
| Odile's pick chip | v1 chip slot `6, 6` | **"ODILE'S PICK"** (`front.tag-pick` in v1's caps chip style; 80 + 12 pad = 92; with "NEW" 135, fits the 138 strip) |
| Lip right | `27, 211, 118, 15` | as Cards' default sort: **"×{n} · {v} versions"** |

Slots: 0 is the hero, 1-9 the showcase pockets (row by row). Odile's picks fill every slot you haven't filled
(`AlbumIndex.Top`, skipping copies and cards already on the page).

### 2.5 Place mode (F3)

Entered by **"Put on front page"** (key A) from any owned-card panel, or by **Move** on the Front tab.

| Element | Box / look | Words |
|---|---|---|
| Spread | jumps to spread 1 (no leaf, one `pageturn`) | |
| Targets | the hero and the 9 pockets: 2 px dashed `T.Gold` 0.8 outline, 2 px outside the sleeve (the easel's back plate for the hero) | |
| The rest | bookplate dimmed: `T.Scrim` 0.35 over `12, 426, 478, 266`; stamps and Cover are not stops | |
| Cursor | the first slot that isn't yours (hero first), else the slot the copy already sits in | |
| Panel | caption **"PLACING"**; the copy being placed, its normal card panel; the display row (8.1) holds only **"Cancel"** `0, 0, 120, 40` | |
| Status | pinned for the whole mode, Small 16 | **`front.place-hint`** "Pick a pocket for {card}. Enter puts it there. Esc goes back." (532 measured at "Blue-Eyes White Dragon") |

Enter / A / a click on a target: the copy goes there (it replaces what was there; if the copy was already in another slot,
the two swap). Sound `click`. Status **"{card} is on your front page."** (317; new words). Then you return to where place
mode started (the Cards pocket, the checklist, the case well), with the pocket's panel now saying "On your front page".
From the Front tab's Move, you stay on Front. Esc / B / Cancel: nothing changes, back to where you were. Q / E and the
section chips do nothing in place mode. Reduced motion: no difference (nothing animates).

### 2.6 Front-page panel actions (F4)

The docked panel shows the slot's copy as an owned card (v1 4.1). Its display row (8.1):

| Selected | Buttons (in display row) |
|---|---|
| Your copy, not the hero | **"Make hero"** `0, 0, 130, 40` · **"Move"** `138, 0, 100, 40` · **"Take off"** `246, 0, 120, 40` |
| Your hero | **"Move"** `0, 0, 100, 40` · **"Take off"** `108, 0, 120, 40` |
| Odile's pick | **"Make hero"** `0, 0, 130, 40` · **"Move"** `138, 0, 100, 40` (either makes it yours) |
| Odile's pick hero | **"Move"** `0, 0, 100, 40` |

(`front.make-hero` / `front.move` / `front.take-off`; Label 20: 73 / 36 / 59 measured.)

- **Make hero** (H): swaps with slot 0; the copy is yours at slot 0; a hero that was yours takes this slot, a hero that was
  Odile's goes back to her picks.
- **Move** (M): place mode with this copy.
- **Take off** (Delete or Backspace): the slot is Odile's again. If the copy is among her top picks it stays on show,
  tagged ODILE'S PICK. Status **"{card} goes back to Odile's picks."** (351; new words).

### 2.7 Stamps landing (F5)

On an open that goes to Front with stamps waiting: (1) story scenes first (13.1), (2) the closed cover and its swing if
due (2.9), (3) each waiting stamp lands on its cell, oldest first, starts 0.4 s apart (ART 4.2: scale 1.6 to 1.0, press,
shake), (4) the cursor ends on the last stamp landed, so the panel shows it, (5) the status shows the last one's line:
**"{Speaker}: {line}"** + (more) **" +{n} more stamps"** (`album.more-stamps`; 1: **" +1 more stamp"**). The longest case
measured 797 px (Odile's master-1 line + "+14 more stamps"): fits the 1840 status line.

Sounds (audio doc 3.2): `stamp` at each contact (the repeat fade makes later ones quieter), `rare` at 0.7 volume 0.08 s
after the **first** stamp only. Any input finishes all landings at once (drawn landed), then acts. Reduced motion: drawn
landed; the sounds still play, once each, as above.

If `gus-last-page` landed: after the landings (or the first input), the book jumps to Gus's page and its reveal plays
(6.3).

### 2.8 Spine pips

In the open book's 20 px spine on every tab in pages mode: 12 px ink roundels, one per earned stamp, in its voice's ink,
at spine `4, 24 + 22i, 12, 12` (ART 4.3). No words. Hover over the spine: tooltip **"{k} stamps"** (new; title "Album
stamps"). Not stops. Grid mode has no book, so no pips.

### 2.9 The closed cover (owner default)

Shows on the **first open of each app session** and **right after wearing a different cover** (7.3). Not under Reduced
motion, not on the shop or editor links, not in checks unless a step asks.

| Element | Box (in the book box) | Look |
|---|---|---|
| Left half | `0, 0, 478, 736` | nothing: `T.Base` shows |
| Spine strip | `478, 0, 44, 736` | the cover's spine, bands, pips at 16 px |
| Front board | `522, 0, 522, 736` | `CoverView.Build(..., Front)`, soft shadow under both |
| Panel | `1100, 248, 780, 728` | plain `T.Panel`, no contents |
| Summary, panel caption, status | | empty |

Timing (ART 1.2): hold 0.25 s, the front swings on the spine as the page-turn leaf (0.15 s to edge-on, the endpaper shows,
0.15 s over the left page), total 0.55 s. Sound: one full `pageturn` at the swing's start (not designed by the audio doc;
section 18 note 9). Any key, click or pad button finishes it this frame, then acts.

---

## 3. Front tab: the Champion's shelf (JAK-40)

### 3.1 How many stands are drawn

All 10 stands are free and always yours; Odile's picks fill every stand you haven't filled (the best slab not already on
a stand), so a stand is empty only when you own fewer slabs than stands. Drawn: **max(5, min(10, slabs))** stands. Shelf A
always shows 5 (dust outlines where no slab: the 0-slab state, S5); shelf B shows only stands that hold a slab, so it never
shows dust.

### 3.2 A shelf page (page box, 502 x 702)

Stands use SlabView's `Shelf` size (case 152 x 222; ART 2.4).

| Element | Box (in page) | Look |
|---|---|---|
| Back wall | `0, 0, 502, 702` | `velvet` in the cover's deep hex |
| Row 0 cases | y 28; x by how many in the row: 3 → `11`, `175`, `339`; 2 → `93`, `257`; 1 → `175` | slab at `Shelf` size, flat to the viewer, shared static glass (ART 2.2); the cursor's slab gets the live glass |
| Row 1 cases | y 372; x as row 0 | |
| Light pool (per stand) | `caseX - 46, caseY - 40, 244, 244` | `#FFE9C4` at 0.12 |
| Stand base | `caseX - 4, caseY + 222, 160, 40` | clear acrylic: veil, lit top edge, darker front face |
| Board | row 0 `8, 290, 486, 18`; row 1 `8, 634, 486, 18` (only under a row that holds a stand) | `Wood`, 2 px lit front edge, 6 px shadow below |
| Stand order | shelf A: row 0 stands 1-3, row 1 stands 4-5; shelf B: row 0 stands 6-8, row 1 stands 9-10 | a partial row is centred |

Cursor box: case + base (`caseX, caseY, 152, 262`).

**What a stand's base shows** (one of):

| Stand | Base contents (in base) | Words |
|---|---|---|
| Your slab, plated | plate `5, 3, 150, 34`: FOIL brass, two lines Caption 14 Strong `#2B2118` with a 1 px light offset below, at `6, 1, 138, 16` and `6, 17, 138, 16` | line 1 the card name (cut "…"); line 2 by plate kind (3.3) |
| Your slab, no plate | `5, 12, 150, 16` Caption 14 `T.TextSoft` centred | the card name, cut "…" |
| Odile's pick | chip `34, 3, 92, 18` fill `OdileInk`, Caption 14 Strong `T.Text`; name under it `5, 21, 150, 16` Caption 14 `T.TextSoft` | **"ODILE'S PICK"**, then the name |
| Dust (no slab) | dashed outline of the case `152 x 222` in `T.TextDim` 0.25 above an empty base; not a stop | none |

On the case, v1 chips at `6, 6`: **"AT DESK"** (`T.WarnBar` / `T.Warn`) with the slab at alpha 0.55; **"NEW"**.

### 3.3 Plates (fixed list, free)

A plate is engraved for a **copy** and travels with it (design 1.4). Plate kinds, as the plate's second line:

| Kind | Line 2 on the plate | Menu row text (Small 16) |
|---|---|---|
| Name | (line 1 only, the name on up to 2 lines) | **"{card}"** |
| Grade | **"Grade {g} · {Word}"** (82 measured at "Grade 9 · Mint") | **"{card} · Grade {g} · {Word}"** |
| Printing (only when the copy has one) | **"{set code} · {year}"** (113 at "MRD-EN069 · 2002") | **"{card} · {set code} · {year}"** |
| Date placed | **"Placed {Mon} {yyyy}"** ("Placed Sep 2026" 102): the month is cut to three letters on the plate, because "Placed September 2026" measures 147 > 138 | **"{card} · Placed {Month} {yyyy}"** |
| No plate | (base shows the name plainly) | **"No plate"** (new words) |

The panel always shows the full plate words in its Where line: **"Plate: {line 1} · {line 2}"** (381 at the long case,
fits 460).

### 3.4 Choose plate menu

Opened by **"Choose plate"** (N) on a stand's panel. The v1 sort-menu look:

| Part | Box (in panel) | Look | Words |
|---|---|---|---|
| Menu | `20, 330, 740, 288` | fill `T.PanelDeep`, `Outline` `T.Focus`; a click-catcher closes it | |
| Caption | `16, 10, 300, 22` (in menu) | Caption 14 `T.Caption` | **"PLATE"** |
| Hint | `416, 10, 308, 22` | Caption 14 `T.TextDim` MiddleRight | **"Up/Down choose · Enter choose · Esc close"** |
| Rows | `8, 40 + 48i, 724, 44` (i 0..4) | line `12, 2, 700, 22` Small 16 `T.Text`; preview `12, 24, 700, 18` Caption 14 `T.TextMuted` showing the plate's two lines as they will read; current row `T.RowSelected` + 3 px `T.Gold` left bar | 3.3's rows |

Enter or a click: the plate is set (free, instant; a stand that was Odile's pick becomes yours). Sound `click`. Status
**`album-buy:plate`** (Odile): "Brass. It'll outlast the label, the slab, and very likely me." (kept as the line after
choosing a plate, not after a buy; not shown for "No plate").

### 3.5 Stand panel actions

Panel = ledger header (5) + the slab's card panel shifted down 96. Display row:

| Selected | Buttons |
|---|---|
| Your slab | **"Move"** `0, 0, 100, 40` · **"Take off"** `108, 0, 120, 40` · **"Choose plate"** `236, 0, 150, 40` (91 measured) |
| Odile's pick | **"Move"** `0, 0, 100, 40` · **"Choose plate"** `108, 0, 150, 40` |

- **Move** (M): place mode for stands: the shelf spread, the drawn stands outlined (as 2.5), Enter swaps.
- **Take off** (Delete / Backspace): the stand is Odile's again. With 10 slabs or fewer every slab is on a stand, so the
  slab usually stays, tagged; status **"{card} goes back to Odile's picks."**
- First stand the player fills: status **`album-tip:stand-first`** (Odile) "Your pick over mine. Good. It's your shelf,
  not my ledger." Otherwise **"{card} is on the shelf."** (new words).

---

## 4. Front tab: the slab case pages (JAK-40)

Every slab not on a stand, in Odile's order (grade high to low, then value, then set number). 4 per page, 2x2 (ART 2.1),
page stock with finger notches.

| Element | Box (in page) | Look | Words |
|---|---|---|---|
| Well (stop) | `4 + 249c, 4 + 349r, 245, 345` | rigid pocket; finger notch `110, 0, 24, 8` (`T.Scrim` 0.35) and a 1 px mouth line | |
| Case | in well `13, 6, 218, 318` | SlabView `Case` size (label, gauge, sticker), shared static glass; the cursor's slab gets the live glass | the label (SlabView's) |
| Lip | in well `13, 326, 218, 17` | left Caption 14 in `Grades.Color`; right Caption 14 `T.Gold` MiddleRight | left **"{glyph} Grade {g}"**; right **"{worth:N0} DP"** |
| Chips | on the case `6, 6` | v1 chips | **"AT DESK"** (slab alpha 0.55), **"NEW"** |
| Empty well | the last page's unused wells | notch and mouth only; not a stop | |

Panel: ledger header + the slab's card panel. Display row: **"Put on a stand"** `0, 0, 150, 40` (D) · **"Put on front
page"** `158, 0, 170, 40` (A).

---

## 5. Odile's ledger: the panel header on shelf and case spreads

`Box(panel, 0, 0, 780, 96)`, fill `T.PanelDeep` (the set header's place and size). The selected slab's panel follows
below it at top 96 (v1 5.3's rule: versions list 122 tall, 74 with the display row).

| Part | Box (in header) | Look | Words |
|---|---|---|---|
| Caption | `20, 8, 400, 20` | Caption 14 `T.Caption` | **"ODILE'S LEDGER"** (from LINES 7.2's heading) |
| Line 1 | `20, 30, 560, 26` | Body 18 `T.Text` | **"{n} slabs · Best grade: {Word}"** (LINES "Best grade: {grade word}") |
| Line 2 | `20, 58, 560, 22` | Small 16 `T.TextMuted` | **"The case's worth: {dp} DP (Odile's estimate)"** + (desk) **" · At the desk: {n} · back in {k} duels"** (536 measured at 123,456 DP: fits 560) |
| Grade bars | `600, 10, 160, 76` | 10 bars, grades 1 to 10 left to right, 12 wide at step 16, area y 10-58; fill `T.Meter`, the best grade `T.Gold`; labels "1" at `600, 60` and "10" right-aligned at `744, 60` Caption 14 `T.TextDim` | each bar's tooltip **"Grade {g} · {n}"** (LINES 7.2) |
| No slabs | line 1 / line 2, bars hidden | | **"No slabs yet."** / **"Send a card to the Grading Desk and it comes back in a slab, graded."** (466 measured) |

With 0 slabs the shelf has no stop, so nothing is selected. Below the header, centred Small 16 `T.TextSoft` at `20, 340,
740, 48` (2 lines), the body shows Odile's line **`album-tip:case-empty`** "No slabs yet. The stands keep. When
something's worth casing, you'll know." It is also the status line, each visit while you have 0.

---

## 6. Gus's page and the keepsake (JAK-42a)

### 6.1 Layout (page box, 502 x 702, page stock)

| Element | Box (in page) | Look | Words |
|---|---|---|---|
| Note | `24, 20, 454, 56` | Body 18 `T.TextBody`, 2 lines (726 measured → 2 lines) | LINES 5.1: "My first ten sets, every common. Finish them and this pocket's yours. Don't ask me what's in it." |
| Signature | `24, 78, 454, 20` | Caption 14 `T.GoldSoft` MiddleRight | **"— Gus"** (new) |
| Back pocket (stop) | `128, 108, 245, 345` | a case well (section 4) | |
| Sealed slip | in pocket `13, 6, 218, 318` | ART 6: dark slip `#141418`, sheen band, Gus's wax seal (36 px, `#7A1E1E`, "G") | **"?????"** Heading 26 `T.TextDim` above the seal (54 measured) |
| Progress | `24, 470, 454, 24` | Small 16 Strong `T.Text`; complete `T.Good` | LINES: **"Gus's first ten: {n} of 10 sets complete"** (255) |
| Bar | `24, 498, 454, 8` | spine bar look | |
| Set rows (stops when open) | `24 + 232c, 516 + 32r, 222, 30` (c 0..1, r 0..4) | `HoverStyle.Row`; name `0, 0, 150, 30` Small 16 `T.Text` cut "…"; count `150, 0, 72, 30` Small 16 MiddleRight | **"{owned}/{total}"**, or **"✓"** `T.Good`; a set the shop hasn't opened: the whole row **"a set for later"** `T.TextDim`, not a stop (LINES 5.1) |

Enter / A / click on a set row: the Sets tab with that set's checklist open at its first missing pocket (Esc goes back to
the shelf, as v1).

### 6.2 States

| State | Pocket | Note area | Panel (pocket selected) |
|---|---|---|---|
| G1 sealed | sealed slip, "?????" | the note | face box: the slip at panel size; name **"?????"** Subhead 22 `T.TextMuted`; one line Small 16 `T.TextSoft` "Gus's first ten: {n} of 10 sets complete"; no actions |
| G2 the scene | the `album-gus-card` scene plays before the Album opens (LINES 5.2) | | |
| G3 the keepsake | the slab at `Case` size; its label adds **"FROM GUS'S ALBUM"** (`slab.keepsake-label`, ART 2.2) | the note is replaced by **"Gus's first ten · {date}"** Small 16 Strong (LINES' stamp line; LINES has no "after" note: section 16) | owned-card panel; Where line **`panel.keepsake`** "A keepsake from Gus. It can't be sold, staked, traded or graded." (433 measured, fits 460) in `T.LibraryGold`; worth line ends **" · Keepsake · sells for 0"** (`appraisal.keepsake`) |
| Card data missing | slip stays; under "?????" Small 16 `T.TextSoft`: **"Gus will find it."** | the note | as G1 + that line |

### 6.3 The reveal

ART 6's seal reveal (the seal cracks, the slip slides up, a 0.9 s sweep), once (`Seen` key), the first time Gus's page
shows after the stamp. Sound: `prize_glint` (ART owner decision 4; the audio doc has no reveal sound). Reduced motion:
drawn revealed, the calm luster, the sound. Any input jumps to the end.

---

## 7. The cover drawer (JAK-41a)

### 7.1 The drawer

Opened by the bookplate's **Cover** button, C, or pad X on the Front tab. It replaces the book (as the Sets shelf does),
in the book's box `36, 244, 1044, 736`. The panel shows the selected cover.

| Element | Box (in drawer) | Look | Words |
|---|---|---|---|
| Fill | `0, 0, 1044, 736` | `T.PanelDeep`, 1 px `T.Focus` outline | |
| Caption | `24, 14, 500, 22` | Caption 14 `T.Caption` | **"COVERS"** |
| Hint | `520, 14, 500, 22` | Caption 14 `T.TextDim` MiddleRight | **"Enter wear · Esc close"** |
| Section A | `24, 48, 500, 22` | Caption 14 `T.Caption` | **"EARNED"** (Gus's Old Album first, then the 7 in stamp order) |
| Row A tiles (stops) | `24 + 124i, 76, 116, 214` (i 0..7) | tile below | |
| Section B (only once `LibraryOpen`) | `24, 310, 500, 22` | Caption 14 `T.Caption` | **"GUS'S STOCK"** (81) |
| Row B tiles | `24 + 124i, 338, 116, 214` (i 0..4) | in price order (LINES 3.1) | |

Before the Library opens, premium covers are **not listed** (design 2.3); row B and its caption are absent.

**Tile** (116 x 214):

| Part | Box (in tile) | Look | Words |
|---|---|---|---|
| Spine | `1, 0, 9, 146` | `CoverView.Build(..., Thumb)` at scale 0.2 | |
| Front | `10, 0, 104, 146` | same | |
| Name | `0, 152, 116, 40` | Small 16 `T.Text` centred, 2 lines | cover name ("Brass-Cornered / Ledger": 163 on one line, so 2 lines) |
| Status | `0, 194, 116, 18` | Caption 14 centred | worn **"Wearing"** `T.Gold` (LINES); owned: none; earned not yet **"Not yet"** `T.TextDim` (new); premium unbought **"For sale"** `T.TextMuted` (new) |

Tile states: worn: 2 px `T.Gold` frame round spine + front; earned not yet: silhouette (board `T.Locked`, no foil, no
corners; ART 1.2), never colour alone (the "Not yet" word); hover: lift 4 px; cursor `ArrowNav.Mark`.

### 7.2 Cover panel (panel 780 x 728, while the drawer is open)

| Part | Box (in panel) | Look | Words |
|---|---|---|---|
| Spine | `20, 20, 33, 546` | the closed book at scale 0.75 (silhouette for not yet) | |
| Front | `53, 20, 389, 546` | same | |
| Caption | `462, 20, 298, 20` | Caption 14 `T.Caption` | **"EARNED"**, **"GUS'S STOCK"**, default **"ALWAYS YOURS"** (new) |
| Name | `462, 44, 298, 64` | Heading 26 `T.Text`, 2 lines | name ("Brass-Cornered Ledger" 214 measured: 1 line) |
| Drawer line | `462, 112, 298, 72` | Small 16 `T.TextSoft`, wraps (longest 494 measured → 2 lines) | LINES 3.1 drawer line |
| Status | `462, 188, 298, 48` | Small 16 `T.TextMuted`, up to 2 lines | earned not yet: **"Earned at 500 cards · {n} of 500"**, **"Earned at 2,000 cards · {n} of 2,000"**, **"Earned with 10 sets complete · {n} of 10"**, **"Earned with every rarity of one set"**, **"Earned with a Gem Mint slab"**, **"Earned with 6 spreads · {n} of 6"**, **"Earned by finishing Hollis's Lecture · {f} of 8"** (all ≤ 288 measured: 1 line) |
| Button | `462, 244, 200, 44` | Label 20 | owned **"Wear"** Primary (LINES); worn **"Wearing"** disabled; premium unbought **"Buy…"** Primary (new); not yet: none |

### 7.3 Wear, buy, the confirm (F7)

- **Wear** (Enter / A / click): free, instant. Sound `click` (audio doc 3.2). The drawer closes and, when the cover
  changed, the closed cover of the new one shows and swings open (2.9) onto spread 1.
- **Buy…** opens the confirm, a modal over the whole Album:

| Part | Box | Look | Words |
|---|---|---|---|
| Scrim | `0, 0, 1920, 1080` | `T.Scrim` 0.6; a click on it is "Not now" | |
| Dialog | `560, 390, 800, 300` | `T.PanelDeep`, `Outline` `T.Focus` | |
| Title | in dialog `32, 24, 736, 34` | Heading 26 `T.Text` | **"{cover}"** |
| Text | `32, 70, 736, 80` | Body 18 `T.TextBody`, wraps | **`confirm.cover`** "Buy the {cover} cover for {price} DP? You have {dp} DP. You'll wear it at once. This can't be sold back." (924 measured → 2 lines) |
| Short | `32, 156, 736, 24` | Small 16 `T.Bad` | (short of DP only) **`confirm.short`** "You need {short} more DP." |
| Buy | `32, 220, 240, 48` | Primary, Label 20; disabled when short | **`confirm.yes`** "Buy · {price} DP" (106) |
| Not now | `284, 220, 160, 48` | Button | **`confirm.no`** "Not now" |
| Hint | `460, 232, 308, 24` | Caption 14 `T.TextDim` MiddleRight | **"Enter buy · Esc not now"** (new) |

Default focus: Buy when you have the DP, else Not now. Buy spends through `Profile.Spend("album.cover", price)`, saves at
once, wears the cover. Sound `token` (the Locker's buy sound; the audio doc doesn't name one), `error` if it fails. Status
**"Bought the {cover} cover for {price} DP. You're wearing it."** (506 measured; the Locker's "Bought the … mat" pattern,
new words). Then the closed cover shows (2.9). This confirm is the only DP shown anywhere in the Album.

---

## 8. The docked panel: what's new

### 8.1 The display row (new buttons)

A second action row above v1's, on every owned-card panel: `Box(panel, 20, 624, 740, 40)`. The versions list shortens to
end at 614 (170 tall without a header: 4 rows; 74 with a 96 header: 2 rows, scrolling as v1). v1's actions row stays at
`20, 672`.

| Context | Buttons (in row) | Right part `338, 0, 402, 40` |
|---|---|---|
| Owned card (Cards, Appraisal, set / theme / spread checklists, the keepsakes) | **"Put on front page"** `0, 0, 170, 40` (A; 123 measured) · **"Put on a stand"** `178, 0, 150, 40` (D; 101), shown only when the **shown copy** is a slab | state, else hint |
| Front-page slot | 2.6 | state |
| Stand | 3.5 | state |
| Case well | 4 | state |
| Place mode | **"Cancel"** `0, 0, 120, 40` | none |

State (Small 16 `T.Info`, MiddleRight): **`panel.on-front`** "On your front page" (127) · **`panel.on-shelf`** "On the
shelf" (82) · **`panel.on-shelf-plate`** "On the shelf, with a plate" (169) · both: **"On your front page and the shelf"**
(220; new combined form). Not on show: hint Caption 14 `T.TextDim` **"A front page · D stand"** (131; "A front page" when
no stand button). Every button joins `_panelRows` (D-pad reach, v1 4.1).

### 8.2 Lines added to the card panel

| Where | Box (in panel) | Words |
|---|---|---|
| Where line (v1 `300, top + 276, 460, 22`) | keepsake first, then desk, then plate, then picked | Gus's keepsake: `panel.keepsake` `T.LibraryGold`; a Road keepsake: **"A Road keepsake. It can't be sold, staked, traded or graded."** (proposal: LINES has none, and its "A keepsake from the road…" form measures 465 > 460); a plated stand copy: **"Plate: {line 1} · {line 2}"** `T.GoldSoft` |
| Worth line | v1 | keepsake: **" · Keepsake · sells for 0"** replaces " · sells for …" |

### 8.3 Spread-pocket panels

As v1 5.5 (ghost) with the spread header (9.4). Name box: the slot's rule words (9.3). Line under the type line (Small 16
`T.TextDim`): **"Nothing you own fits yet."** (171) or **"What fits is already in another pocket here."** (296) (new).
Card slots keep WHERE TO GET IT and Find in packs / wishlist.

### 8.4 Stamp panel

| Part | Box (in panel) | Look | Words |
|---|---|---|---|
| Swatch | `20, 20, 260, 180` | parchment `#EFE6D2` | |
| Stamp | in swatch `30, 30, 200, 120` | `InkLarge`, its voice's ink (outline when not yet) | the ink words on one line |
| Name | `300, 20, 460, 34` | Heading 26 `T.Text` | the dated line's first part, e.g. **"500 cards"**, **"First set complete"** |
| Line | `300, 60, 460, 22` | Small 16 `T.TextSoft` | earned: LINES "Earned (dated)", **"500 cards · 29 November 2026"** (205 at the long date); not yet: LINES "Not yet", **"500 cards · 431 of 500"** |
| Voice | `300, 90, 460, 66` | Small 16 `T.TextBody`, wraps 3 lines | earned only: **"{Speaker}: {landing line}"** (LINES 2.1); not yet: none |
| Reward | `300, 162, 460, 22` | Small 16 `T.GoldSoft` | stamps that pay a cover: **"Comes with the {cover} cover."** (320; new) |

No actions. `gus-last-page` not yet: name **"Gus's page"**, line **"Turn to Gus's page."** (new).

---

## 9. Sets tab: spreads and the Road (JAK-41b, JAK-42b)

**Decision: spreads are a third shelf on the Sets tab** (design 2.4), not a fifth tab: they are "what you're hunting", like
sets and themes, and a fifth tab would crowd LT/RT. Each shelf keeps its own page and cursor.

### 9.1 Shelf toolbar (replaces v1 12.8's row)

| Element | Box | Words |
|---|---|---|
| Sets | `40, 164, 110, 44` toggle chip | **"Sets"** |
| Themes | `154, 164, 120, 44` | **"Themes"** |
| Spreads (new) | `278, 164, 120, 44` | **"Spreads"** (58 measured) |
| Search | `410, 164, 360, 44` | Sets and Themes as v1; hidden on Spreads |
| Sort | `782, 164, 250, 44` | Sets and Themes as v1; hidden on Spreads (one fixed order) |
| Incomplete only | `1044, 164, 170, 44` | Sets and Themes |
| Started only | `1222, 164, 150, 44` | Sets and Themes |

`shelf.spreads` "Sets · Themes · Spreads" is the three chips. T (no text field) cycles Sets → Themes → Spreads (Shift+T
back); pad X does the same.

### 9.2 The Spreads shelf

v1 5.1's bays and spine size (900 x 60, 22 per shelf page; 8-10 spines fit one page). Order: open spreads in file order,
the Road after them, then one sealed spine.

Summary line: **"Spreads finished: {d} of {open}"** + (sealed n > 0) **" · +{n} more later"** (`spine.more-later`; 263).

**Spread spine** (a card-stock folder, so it never looks like a set's leather or a theme's cloth):

| Part | Box (in spine) | Look | Words |
|---|---|---|---|
| Stock | spine | fill `T.Quote` `#F2E6B8` at 0.92; 1 px `T.Brass` 0.6 edge; a 3 px tab in the curator's ink at the top-left `0, 0, 120, 3` | |
| Plaque | `14, 10, 96, 40` | fill the curator's ink, Caption 14 Strong `T.Text` centred | the curator's short name: **"Gus"**, **"Ryo"**, **"Vera"**, **"Hollis"**, **"Odile"**, **"Kit"** |
| Title | `124, 6, 460, 28` | Body 18 `T.OnAccent` (best fit to 16, then "…") | the spread's title |
| Second line | `124, 34, 460, 22` | Caption 14 `T.OnAccent` 0.75 | **"{Curator} · {slots} pockets"** + (finished) **" · Finished {date}"** (`spine.finished`; 314 at the long case) |
| Count | `596, 6, 200, 24` | Small 16 `T.OnAccent`, MiddleRight | **`spread.count`** "{filled} of {slots}"; finished **"{slots} of {slots} ✓"** `T.Good` |
| Bar | `596, 38, 200, 8` | track `#00000020`, fill `T.Meter` / `T.Good` | |
| Stamp | `808, 8, 84, 44` | `InkSmall` in the curator's ink, rotated (ART 4.1) | **"COMPLETE"** |
| Fresh | as v1 5.1 | NEW chip until the finished stamp has landed on its page | **"NEW"** |

**Sealed spine** (one, whatever the number sealed): v1's sealed look (`T.Locked`, no plaque words), name **`spine.sealed`**
"A spread for later" (119), no second line, seal band **"SEALED"**. Not a stop; Enter on it is not possible.

**The Road spine** (42b; absent until the Road opens, R1): fill `KitInk`; a 2 px dashed `T.Text` 0.25 route along it;
plaque **"RR"** `T.Text`; title **"The Road"** `T.Text`; second line Caption 14 `T.TextMuted` **"Kit · 11 pockets"** (100);
count **"{revealed} of 11"**; stamp in Kit's ink when all 11 are revealed.

First visit to the Spreads shelf: status **`album-tip:spreads`** (Gus).

### 9.3 A spread's two pages

The 5.3 frame: book left, panel right with the spread header (9.4), toolbar **"< All spreads"** `40, 164, 140, 44` (91
measured), All / Missing only / Owned only and Pages / Grid as a set open.

**Left page:** the note card in row 0, then slots in rows 1-2. **Right page:** slots in rows 0-2. Slots split **left =
min(6, floor(n / 2)), right = the rest** (8 → 4 | 4, 9 → 4 | 5, 10 → 5 | 5, 11 → 5 | 6, 12 → 6 | 6), filled row by row, a
partial row centred (column x = `14 + 162 (c + (3 - k) / 2)` for k pockets in the row). Unused sleeves are bare (v1
"Empty").

**Note card** (stop) `14, 8, 474, 226` in the left page:

| Part | Box (in card) | Look | Words |
|---|---|---|---|
| Stock | card | `T.Quote` parchment, 1 px `T.Brass` 0.6 edge, a tab `0, 0, 76, 18` in the curator's ink | |
| Curator | `16, 12, 300, 18` | Caption 14 Strong `T.OnAccent` 0.7 | **"{CURATOR}"** |
| Title | `16, 32, 442, 34` | Heading 26 `T.OnAccent` | the title |
| Note | `16, 70, 442, 72` | Body 18 `T.OnAccent`, up to 3 lines | the spread's `note:` (longest, Kit's, 730 measured → 2 lines) |
| Count | `16, 180, 220, 26` | Small 16 `T.OnAccent` | **"{filled} of {slots}"**; finished **`spine.finished`** "Finished {date}" (192) |
| Bar | `16, 208, 200, 6` | `T.Meter` on `#00000020` | |
| Stamp spot | `250, 140, 200, 72` | ART 4.3's spread COMPLETE stamp: `InkLarge`, the curator's ink, rotated | **"COMPLETE"** Label 20 + the title Caption 14 |

The stamp lands on the note card (the curator stamps their own note), so it hides no pocket's chips (ART flag 8).

**Slot pockets:**

| State | Look | Words |
|---|---|---|
| Filled | v1 2.2 owned pocket, the matched copy's look | lip right **"×{n}"** |
| Empty, rule slot | v1 ghost sleeve (`T.Well`, pencil outline), no kind edge | rule words (below) in the name box `14, 46, 124, 100` Small 16 `T.TextMuted`, 5 lines; lip **"Missing"** |
| Empty, `card:` slot (on sale or owned once) | v1 ghost (number, name, rarity, where to get it) | lip **"Missing"** + ☆ / ★ |
| Sealed `card:` slot | v1 12.8 sealed ghost | **`pocket.sealed`** "Not in the shop yet"; lip **"Sealed"** |
| `sig:` rival not met | sealed ghost, number box **"?"** | **`pocket.unmet`** "A rival you haven't met" (154) |
| `sig:` met, card hidden | sealed ghost | **`pocket.sig`** "{rival}'s signature card" (190 at a 10-letter name: wraps to 2 lines in 124) |

**Rule words** (new; the engine composes them, " · " between parts in this order: rarity or slab, type, set or years):
`rarity:<w>` **"Any {W} rarity"** (e.g. "Any Secret rarity"); `rarity:<w>+` **"{Rarity} or rarer"**; `slab:10` **"A Gem
Mint slab"**; `slab:<g>` **"A Grade {g} slab"**; `slab:<g>+` **"A slab, Grade {g} or better"**; `race:` / `type:` /
`attr:` **"{Race}"** / **"{Type}"** / **"{ATTRIBUTE}"**; `set:<p>` **"From {set name}"**; `printed:a-b` **"First printed
{a}-{b}"**; `starter` **"From your starter deck"**. Example "Ultra Rare or rarer · Dragon" (184). The longest likely,
"A Common · From Legend of Blue Eyes White Dragon" (362), takes 3-4 lines of the 124 box: fits.

### 9.4 Spread header (panel, 96)

As v1 5.3's set header: Name Heading 26 (title); meta Small 16 **"{Curator} · {slots} pockets"** + (finished) **" ·
Finished {date}"**; count Subhead 22 **"{filled} of {slots}"** and bar. No stamp here (it is on the note card).
NoteCard selected: the panel body shows the curator's note in Body 18 at `20, 116, 740, 72`, then the slots as a list
(Small 16, rows 30 step 32): **"{n}. {rule words or card name}"** + **" ✓"** `T.Good` when filled.

### 9.5 Spread states

| State | What shows |
|---|---|
| P1 shelf | open spines, finished spines (stamp, date), the Road, one sealed spine, summary "+{n} more later" |
| P3 just finished | the next time the spread opens: the stamp lands on the note card (ART 4.2), sounds `stamp` then `burst` 0.06 s later (audio doc 3.2); status **`spread-done:<id>`** "{Curator}: {done line}" (longest measured 502: Hollis); the shelf's NEW chip becomes the stamp. The first counted spread's scene plays at the next Album open (LINES 4.3) |
| P4 finished, then a card sold | stamp and "Finished {date}" stay; that pocket shows its empty state; count **"{filled} of {slots}"** again (the stamp says it was finished) |
| P5 First Pages, first visit | NEW chip on its spine; opening it lands its stamp; status **`album-tip:first-pages`** (Gus) |

### 9.6 The Road page (JAK-42b, after JAK-26)

The spread rules above with n = 11 (left 5: ranks 0-4; right 6: ranks 5-10). Kit's note card on the left page. A 3 px
dashed `T.TextDim` 0.25 route on the page stock links the pockets in rank order (ART 6).

| State | Pocket | Panel |
|---|---|---|
| R1 | the spine doesn't exist | |
| R2 sealed (Mystery) | ART's locked slip, **"?????"** Heading 26 `T.TextDim` above the lock; lip **"Road Rank {n}"** Caption 14 (81 at 10). No face is requested | face box: the slip; name **`road.sealed`** "Road Rank {n} · ?????" Subhead 22 `T.TextMuted` (138 measured); no actions |
| R3 revealed | the first time the spread shows after a clear: ART 6's keyhole reveal, staggered 0.3 s per pocket, sound `prize_glint`; then the keepsake's face; lip **"Road Rank {n}"** + **"×{n}"** | owned-card panel, the Road keepsake line (8.2). First reveal ever: status **`album-tip:road-first`** (Kit) |
| R4 copy gone | only by a mod or a save edit (keepsakes can't be sold, staked or traded): ghost with the name, **`road.gone`** "{card} · Gone" | ghost panel |

`road.sold` and `road.not-own` are not used: the owner made Road cards keepsakes (section 18 note 10). Reduced motion:
revealed at once, calm luster, the sound.

---

## 10. Search tags (JAK-43)

### 10.1 The box

| Element | Box | Words |
|---|---|---|
| Search (Cards tab) | v1 `40, 164, 400, 44` | placeholder **"Search: name, code or #tag (dragon, MRD, #slab)"** (337 measured). v1's longer form with "#tag" added measures 391 and overflows the box's 380 text area |
| Tag chips | first in v1's active chips row `1032, 168, 380, 36`, before filter chips; the 3-then-"+k" rule counts both | fill `T.Well`, 1 px `T.Info` edge, Small 16 `T.Info`: **"#slab ×"**, **"-#slab ×"**. A click removes that word from the box and requeries. Not counted in "Filters (n)". Not stops (as v1's chips) |

### 10.2 The hint (how the box was read)

In the summary line's left box `40, 214, 730, 28`, Small 16. While the box has a tag, the line drops its " · {Sort},
{order}" part (the sort shows in the toolbar) so the reading fits.

| Case | Words | Colour |
|---|---|---|
| K1 tags read | **"Showing {shown} of {cards} cards · Reading: {tags} · name '{text}'"** (LINES 7.4 "Reading: …"; 697 measured at a long query: fits 730; longer is cut "…") | tags `T.Info`, rest `T.TextMuted` |
| K2 unknown tag | **"Unknown tag #{word}. Did you mean #{nearest}?"** (LINES; 290) | `T.Warn` |
| K3 `#missing` alone | **"Add a set code: #missing MRD"** (LINES; 209) | `T.Warn` |
| `#missing` + other tags | **"#missing opens a set's checklist. Other tags are ignored there."** (LINES; 430) | `T.Warn` |
| `#missing CODE`, typed | **"Enter opens {set name} on Missing only."** (new; 437 at the longest set name) | `T.TextSoft` |
| `#missing` + unknown code | **"No open set has the code {CODE}."** (new; 215) | `T.Warn` |

K4: Enter on `#missing MRD` (box focused) opens the Sets tab, that set's checklist, **Missing only**, at its first missing
pocket; the box text is kept for when you come back to Cards. The typing key hint becomes **"Enter go to the first match ·
# starts a tag · Esc stop typing"** (357).

---

## 11. The deck editor's "Open in Album" (JAK-43)

**Where:** the editor's reading view, on its tab bar's free right end (the bar is `420, 118, 800, 38` in the 1260 x 800
panel at `330, 140`; its tabs end at 356). Not in the left column's third row: x 264-380 there belongs to the Ban Pass pair
when a card is limited.

| Element | Box | Look | Words |
|---|---|---|---|
| Button | in the tab bar `620, 0, 180, 38` (absolute `1370, 258, 180, 38`) | Button, Label 20 | **"Open in Album"** (100 measured) |
| Tooltip | `TipOnHover`, title **"Open in Album"** | | **"This card's pocket in your Album. (A)"** (247; new) |
| Disabled (you own 0) | button disabled | tooltip body | **"You don't own a copy yet."** (the editor's own words) |

Shown only where the reading view has its tab bar: campaign, your own collection, not a loaner (`PicksOffered`).

**Key A** in the editor (no text field, no other overlay but the reading view): the Album on the reading view's card, else
the selected card. None: editor status **"Pick a card first, then press A."** (206; mirrors P's line).

**The Album opened from the editor:** over the editor (overlay 15 over 10), on **Cards**, search and filters cleared, sort
kept, the cursor on that card's pocket (copy mode: its first copy), focus on the pages. No closed cover, no Front-first
(1.1). The header's Back button reads **"Back to deck"** `1720, 22, 160, 46` (92 measured). Every Album feature works.
**Return:** Esc at the top level, B, or Back to deck closes the Album; the editor shows exactly as left (reading view and
its tab, cursor, scroll). If a Find in packs buy changed the collection, the editor refreshes its search, deck and reading
view (as after its own buy). Pad: the button is reached with the virtual mouse; no pad button.

---

## 12. Other screens (placement only)

| State | Where | Words |
|---|---|---|
| C2 stamp mark | campaign header Album button: an ink pip in-button `104, 4, 12, 12`, `GusInk` | tooltip **`bar.stamp-mark`** "A stamp waits" (87) |
| C3 results row | the duel results' unlock rows | **`results.stamp`** / **`results.stamps`** (230) |
| C4 status clause | appended to the shop, desk, Trader, van and Recipe Book status lines | **`status.stamp-clause`** / **`status.stamps-clause`** (188) |
| Sell desk / van, one copy on show | the sale confirm's second line | **`sell.on-front`**, **`sell.on-shelf`**, **`sell.on-shelf-plate`**; asked once, the sale still works |
| Sell spares | its summary | **`sell.spares-kept`** "Kept {n} on your front page or shelf." |
| Orvel's picker | skips shown copies and keepsakes; a shown copy chosen another way: **`orvel.on-front`** / **`orvel.on-shelf`**; a keepsake: **`orvel.keepsake`** | |
| Keepsake refusals | Sell desk **`sell.keepsake`** (Road: **`sell.keepsake-road`**); Grading Desk **`desk.keepsake`** + **`desk.keepsake-ui`**; van **`van:sell-refused:keepsake`**; trade **`trade.keepsake`** | the Road needs its own desk line (section 16) |

---

## 13. Every state

### 13.1 Opening order

1. Scenes before the Album (`PlayStory`, one batch): `album-gift` (first open ever), `albumcovers` (first open after
   `LibraryOpen`), up to 2 `albumcover:<id>`, `albumstamp:gus-last-page`, `firstspread:<id>`.
2. Front-first (first open this session, or a stamp waits), unless a shop or editor link.
3. Closed cover (2.9) if due. 4. Stamps land (2.7). 5. Gus's reveal (6.3) if due. 6. The status queue (1.5).

### 13.2 States by screen

| Screen | Empty | Partly filled | Full | Missing copy | Sealed / spoiler | First visit | Reduced motion | Foil Off |
|---|---|---|---|---|---|---|---|---|
| Front spread 1 | fewer than 10 cards (test saves): bare sleeves, no text (F9) | F2: yours and ODILE'S PICK tags | F1 all picks (summary "Odile's picks"); all yours | F8: slot cleared at open, pick fills it, status `note.left-front` (+ `note.more`) | none possible (owned copies only) | Gus `album-tip:front`; then Odile `album-tip:picks` each open until the first card is placed | no tilt, no lift, stamps drawn landed | plain finishes (RarityMark and lip rule still show); no arrival sweep |
| Bookplate stamps | all 15 outlined with progress | earned ink + outlines | 15 inked | stamps never un-earn | `gus-last-page` shows no requirement | | landed at once, sounds still | ink unaffected |
| Shelf | S5: 5 dust stands, ledger "No slabs yet.", Odile `album-tip:case-empty` | stands with picks and yours | 10 stands (shelf B full) | stand cleared, `note.left-shelf` (+ `note.plate-gone`) | none | Odile `album-tip:case` (first visit with 1+ slabs) | no lift; instant moves | slab cards plain; glass stays |
| Case pages | no pages (≤ 10 slabs) | last page with 1-3 wells | 4 a page | a slab leaves: no note (the case is automatic) | none | | instant | as shelf |
| Gus's page | | G1 progress | G3 keepsake | card data missing: "Gus will find it." | the reward is "?????"; unopened sets "a set for later" | | reveal drawn done | no sweep in the reveal |
| Cover drawer | | some earned | all owned | worn cover not owned (bad save): falls back to Gus's Old Album | premium hidden before `LibraryOpen`; not-yet as silhouettes | | no closed cover after Wear | metal flat (×0.9) |
| Confirm | | | | | | enough DP: Buy focused | short: Buy disabled, "You need … more DP.", Not now focused | | |
| Spreads shelf | file missing or bad: the Spreads chip is hidden | open, finished, sealed spine | all finished | | sealed spreads unnamed | Gus `album-tip:spreads` | instant shelf turns | |
| Spread page | | P2 | P3 stamp | P4 stamp stays, pocket empty | P2 sealed / unmet / hidden-sig pockets | P5 First Pages | stamp drawn landed, sounds still | |
| Road page | R1 absent | R2 + R3 | 11 revealed, stamp | R4 "Gone" | R2 slips: rank and "?????" only | Kit `album-tip:road-first` | reveal instant, calm luster | no reveal sweep |
| Cards search | K3 | K1 | | | | | | |
| Editor link | 0 owned: disabled | | | | | | | |

---

## 14. Motion and sound

| Moment | What happens | Sound | Reduced motion |
|---|---|---|---|
| Front spreads turn | v1 2.4 leaf | `TurnSound(dir)` (audio doc 2.4: full / fast variants) | instant, sound |
| Section chip jump, place mode jump | instant | one `TurnSound` (instant branch) | same |
| Closed cover | 2.9 | one full `pageturn` at the swing (flag) | not shown |
| Stamp landing (bookplate) | ART 4.2, 0.4 s apart | `stamp` each; `rare` 0.7 once, 0.08 s after the first | drawn landed; same sounds |
| Spread / set COMPLETE | ART 4.2 on the note card / set header | `stamp`, `burst` 0.06 s later | drawn landed; same |
| Place, Make hero, Move, Take off, plate chosen, Wear | instant | `click` | |
| Seating a slab on a stand | instant | `click` (no "seat" sound is designed: flag) | |
| Cover bought | | `token`; `error` on a refusal | |
| Gus's reveal, Road reveal | ART 6 | `prize_glint` (flag) | revealed, calm luster, sound |
| Arrival foil sweep (ART 5) | Rare-and-up pockets, pages mode only | none | none |
| Drawer, Spreads shelf pages | instant | `flip` (audio doc 2.5) | |

Nothing waits on an animation: every key finishes what is running this frame, then acts (`FinishTurn` pattern). All
sounds go through `Sounds.Play` (muted by `-mute`).

---

## 15. Keys and pad

### 15.1 Keyboard and mouse (new columns beside v1 8.2 / 12.9)

Letter keys act only with no text field focused, as v1. Free letters used: **A, D, H, M, N** (A is free in both the Album
and the editor, facts B7 / E16), plus Delete / Backspace; **C** is reused on the Front tab only (Cards' C stays Every copy).

| Input | Front pages | Place mode | Cover drawer | Confirm | Plate menu |
|---|---|---|---|---|---|
| Arrows | move by position; off a page's outer edge turns | between the targets | between tiles | Left/Right between buttons | Up/Down rows |
| Q / E, PageUp / PageDown, wheel | turn the spread | nothing | nothing | nothing | nothing |
| Home / End | first / last spread | first / last target | first / last tile | | first / last row |
| Enter | panel focus (hero, slots, stands, wells); Cover button: the drawer; set row: its checklist; stamp: its panel (no focus) | put it here | Wear / Buy… | press | choose |
| Esc | close the Album (v1) | cancel | close the drawer | Not now | close the menu |
| A | Put on front page (case well, stand, keepsake) | | | | |
| D | Put on a stand (case well; a showcase slab) | | | | |
| H | Make hero | | | | |
| M | Move | | | | |
| Delete / Backspace | Take off | | | | |
| N | Choose plate (a stand) | | | | |
| C | the cover drawer | | close the drawer | | |
| Tab / Shift+Tab | tabs (4) | nothing | closes the drawer, then tabs | nothing | nothing |
| Click | select (second click: panel focus) | put it there | select; double-click: Wear / Buy… | press | choose |

Cards tab, set / theme / spread checklists, Appraisal detail, pocket panel: **A** Put on front page, **D** Put on a stand
(shown copy a slab). Sets shelf: **T / Shift+T** cycle Sets, Themes, Spreads. Search box: `#` starts a tag; Enter on
`#missing CODE` opens that checklist. Editor: **A** Open in Album.

**Esc order** (top first): cover confirm → cover drawer → plate menu → place mode → Find in packs → sort menu → filters →
text field → Related view → panel focus → an open set or spread → the Album. Running animations (closed cover, landings,
reveals, turns) finish first on any input.

### 15.2 Controller

| Button | Front pages | Place mode | Drawer | Confirm | Plate menu |
|---|---|---|---|---|---|
| D-pad | as arrows | between targets | between tiles | between buttons | rows |
| A | as Enter | put it here | Wear / Buy… | press | choose |
| B | as Esc | cancel | close | Not now | close |
| LB / RB | turn the spread | nothing | nothing | nothing | nothing |
| LT / RT | tabs (4) | nothing | close, then tabs | nothing | nothing |
| X | the cover drawer (pages focus); panel focus: wishlist (v1) | nothing | close | nothing | nothing |
| Y | nothing on Front | nothing | nothing | nothing | nothing |
| View | nothing on Front (no grid) | | | | |

The display-row buttons (Put on front page, Make hero, Choose plate…) are `_panelRows`: D-pad down to them in panel focus,
A presses. Sets shelf: X cycles the three shelves.

Pad legends (`ControllerSupport.Legend`, `ControllerBindings` names):
- Front pages: **"LB/RB turn · LT/RT tab · A look closer · B back · X covers"**
- Place mode: **"D-pad pick a pocket · A put it here · B cancel"**
- Drawer: **"D-pad move · A wear or buy · B close"**
- Confirm: **"D-pad choose · A press · B not now"**
- Plate menu: **"D-pad choose · A choose · B close"**

### 15.3 Key hint words (Caption 14 `T.TextDim`, `40, 1048, 1840, 24`; all measured, all fit)

| Where | Words |
|---|---|
| Front, spread 1 | **"Arrows move · Q/E turn · Enter look closer · H make hero · M move · Del take off · C covers · Tab tabs · Esc back"** (663) |
| Front, shelf | **"Arrows move · Q/E turn · Enter look closer · M move · Del take off · N choose plate · Tab tabs · Esc back"** (616) |
| Front, case | **"Arrows move · Q/E turn · Enter look closer · A front page · D stand · Tab tabs · Esc back"** (521) |
| Front, Gus's page | **"Arrows move · Q/E turn · Enter open the set · Tab tabs · Esc back"** (390) |
| Place mode | **"Arrows pick a pocket · Enter put it here · Esc go back"** (321) |
| Drawer | **"Arrows move · Enter wear or buy · Esc close the drawer"** (336) |
| Confirm | **"Left/Right choose · Enter press · Esc not now"** (277) |
| Plate menu | **"Up/Down choose · Enter choose · Esc close"** |
| Cards pages | v1's line + **" · A front page · D stand"** before " · / search" (1,060) |
| Pocket panel | v1 12.9's line + **" · A front page · D stand"** before " · Esc back…" (906) |
| Sets shelf | **"Arrows move · Q/E turn · Enter open · T sets, themes or spreads · S sort · / search · Tab tabs · Esc back"** (617) |

### 15.4 DuelController lists

Every new state lives inside `AlbumScreen` (Front tab, place mode, drawer, confirm, plate menu, closed cover, landings,
reveals), so **`_album.IsOpen` already covers** `KeysElsewhere` (DuelController.cs:145), the duel-resume gate (:2500) and
`UpdateMusic` (:2443). What each list must do:

| List / hook | Change |
|---|---|
| `_controller.Page` (:587) | already Album-first; `ControllerPage` must: finish running animations; do nothing in place mode, drawer, confirm or plate menu; turn Front spreads |
| `ControllerBack` (:6288) | already Album-first with `!_storyScreen.IsOpen`; `Back()` follows 15.1's Esc order |
| `_controller.North` (Y, :591) | `ControllerView`: nothing on Front (or closes the drawer if open) |
| `_controller.Terms` (View, :599) | `ControllerLayout`: nothing on Front, drawer, confirm |
| LT / RT, X (read in AlbumScreen) | tab cycle mod 4; X opens the drawer on Front pages, cycles shelves on the Sets shelf |
| `_album.Closed` (:323) | new `_albumFromEditor`: do nothing on close (the editor is still open under it); refresh the editor if the collection changed |
| Editor input while the Album is over it | the editor must ignore keys and pad events while `_album.IsOpen` (its `Shortcuts` and focus keys read the keyboard themselves); `Page/North/Terms/Back` already branch Album-first |
| `OpenAlbum` (:870) | plays 13.1's scene batch first (new triggers `albumcover:`, `albumcovers`, `albumstamp:`, `firstspread:`), then opens |
| New `OpenAlbumOnCard(uint code)` | from the editor's A / button; `_album.Open(code)` |
| `CampaignScreen.AlbumStampWaiting` (new, like `AlbumNew`) | draws the C2 mark |
| Results rows, shop / desk / Trader / van / Recipe Book status | C3, C4 |
| `ControllerSupport.Legend` | 15.2's legends |

---

## 16. Where each LINES text shows

Role, box width (the text area), measured width, fit. Status lines are Small 16 in the 1840 status line (every LINES
status line measured under 800: all fit).

| LINES id | Where | Role | Max width | Measured | Fits |
|---|---|---|---|---|---|
| `album-tip:front`, `album-tip:picks`, `album-tip:case`, `album-tip:case-empty`, `album-tip:stand-first`, `album-tip:spreads`, `album-tip:first-pages`, `album-tip:road-first` | status | Small 16 | 1840 | ≤ 722 | yes |
| `album-buy:plate` | status, after choosing a plate | Small 16 | 1840 | | yes |
| `album-buy:stand`, `album-buy:case-page` | **unused** (all free) | | | | |
| `bookplate.owner` | 2.3 | Body 18 Strong | 316 | 204 ("you") | yes; no `{you}` source: Owner decision 2 |
| `bookplate.cover` | 2.3 | Small 16 | 316 | 212 | yes |
| `bookplate.cover-button` | 2.3 | Label 20 | 86 | 41 | yes |
| `front.header-picks` | summary line | Small 16 | 730 | 196 | yes |
| `front.tag-pick` | chips (caps), stand base chip | Caption 14 Strong | 126 / 80 | 80 | yes (caps, as v1 chips) |
| `front.place-hint` | status, pinned | Small 16 | 1840 | 532 | yes |
| `front.make-hero` / `.move` / `.take-off` | display row | Label 20 | 106 / 76 / 96 | 73 / 36 / 59 | yes |
| `panel.put-front` | display row | Label 20 | 146 | 123 | yes |
| `panel.on-front` / `on-shelf` / `on-shelf-plate` | display row right | Small 16 | 402 | 127 / 82 / 169 | yes |
| `case.at-desk` | panel Where line (v1 desk line); on stands and wells only the "AT DESK" chip | Small 16 | 460 | 169 (Caption) | yes; the full line doesn't fit a 152 stand: chip instead |
| `case.add-stand`, `case.engrave` | **unused** (all stands free; "Choose plate" is the owner's word) | | | | |
| `confirm.stand`, `confirm.case-page`, `confirm.plate`, `confirm.plate-again` | **unused** | | | | |
| `confirm.cover` | confirm text | Body 18 | 736 × 2 lines | 924 | yes (2 lines) |
| `confirm.short` | confirm | Small 16 | 736 | 171 | yes |
| `confirm.yes` / `confirm.no` | confirm buttons | Label 20 | 216 / 136 | 106 / 58 | yes |
| `note.left-front`, `note.left-shelf`, `note.plate-gone`, `note.more` | status | Small 16 | 1840 | 605 combined | yes |
| `note.left-case`, `sell.in-case`, `orvel.on-front-ask` | **unused** (case is automatic; Orvel's picker skips) | | | | |
| `sell.*`, `orvel.*`, `trade.*`, `desk.*`, `van:*` | other screens (section 12) | their own | | | not laid out here |
| Stamp landing lines 9-23 | status + " +{n} more stamps" | Small 16 | 1840 | ≤ 797 | yes |
| Stamp "Ink" words | stamp cells | Condensed Bold 14, 2 lines | 54 per line | ≤ 45 per line | yes, split on the space |
| Stamp "Earned (dated)" | stamp panel line | Small 16 | 460 | 205 | yes; **does not fit under the 64 px stamp** (caption shows "Nov 2026") |
| Stamp "Not yet" | stamp panel line, tooltip | Small 16 | 460 | ≤ 160 | yes; **does not fit under the stamp** (caption shows "{n}/{step}", or the count alone for steps of 1,000 and up) |
| `results.stamp(s)`, `status.stamp(s)-clause`, `bar.stamp-mark` | section 12 | | | ≤ 230 | yes |
| `album.more-stamps` | status suffix | Small 16 | | | yes |
| Cover names | drawer tile name (2 lines), panel name, confirm title | Small 16 / Heading 26 | 116 × 2 / 298 / 736 | 163 / 214 | yes (tile on 2 lines) |
| Drawer lines | cover panel | Small 16 | 298 × 2 | ≤ 494 | yes |
| Drawer "Wear" / "Wearing" | panel button, tile status | Label 20 / Caption 14 | 184 / 116 | 37 / 51 | yes |
| "Earned at 500 cards · {n} of 500" | cover panel status | Small 16 | 298 × 2 | 257 | yes |
| Pre-Library premium line | **unused** (premium hidden before the Library) | | | | |
| Cover scenes, `album-covers`, first-spread scenes, `album-gus-card` | story screen | | | | not here |
| Spread `note:` | note card | Body 18 | 442 × 3 | ≤ 730 | yes (2 lines) |
| Spread `done:` | status | Small 16 | 1840 | ≤ 502 | yes |
| `shelf.spreads` | toolbar chips | Label 20 | | | yes |
| `spine.sealed` / `spine.more-later` / `spine.finished` | spine / summary | Body 18 / Small 16 / Caption 14 | 460 / 730 / 460 | 119 / 263 / 314 | yes |
| `pocket.sealed` / `pocket.unmet` / `pocket.sig` | slot name box | Small 16 | 124 × 3 | 129 / 154 / 190 | yes (wrap) |
| `spread.count` | note card, spine | Small 16 | 220 / 200 | 49 | yes |
| Gus's page note | 6.1 | Body 18 | 454 × 2 | 726 | yes |
| "Gus's first ten: {n} of 10 sets complete" | 6.1 | Small 16 Strong | 454 | 255 | yes |
| "a set for later" | set row | Small 16 | 222 | 92 | yes |
| "?????" | Gus's slip, Road slips | Heading 26 | 124 | 54 | yes |
| "Gus will find it." | Gus's slip | Small 16 | 218 | | yes |
| `slab.keepsake-label` | slab label | SlabView row | | 122 (Caption) | SlabView's fit |
| `panel.keepsake` | Where line | Small 16 | 460 | 433 | yes |
| `appraisal.keepsake` | worth line, Appraisal | Small 16 | | 145 | yes |
| `sell.keepsake-road` | Sell desk | | | | other screen |
| Road keepsake panel line | Where line | Small 16 | 460 | 465 ("A keepsake from the road. It can't be sold, staked, traded or graded.") | **no**: LINES has no such line; the proposed "A Road keepsake. …" fits |
| `road.sealed` | Road panel name | Subhead 22 | 460 | 138 (Small) | yes |
| `road.gone` | Road ghost | Small 16 | 124 × 3 | 213 | yes (wrap) |
| `road.sold`, `road.not-own`, `road.cleared-old` | **unused** (keepsakes) | | | | |
| Ledger heading and rows (LINES 7.2) | panel header | Caption 14 / Body 18 / Small 16 | 400 / 560 / 560 | 101 / 253 / 536 | yes |
| "No slabs yet." / grading line | ledger | Body 18 / Small 16 | 560 | 466 | yes |
| Search hints (LINES 7.4) | summary line | Small 16 | 730 | ≤ 697 | yes (long queries cut "…") |

**Overflow and gap flags** (for the Narrative Designer):
1. `bookplate.owner`'s `{you}` has no source: the game calls the player "You". Owner decision 2.
2. Stamp requirement and dated lines don't fit under a 64 px stamp; under it: "Nov 2026" or the count. The 4-digit count
   "3,999/4,000" (75) is wider than 64: show **"3,999"** alone for steps of 1,000 and up.
3. The design's plate text "Placed November 2026" fits the 138 plate line only for short months: plates abbreviate the
   month ("Placed Sep 2026"); the panel keeps the full month.
4. Missing words, written here as proposals (all marked "new"): combined "On your front page and the shelf"; "Gus's first
   ten · {date}" after the keepsake (LINES has no "after" note for Gus's page); a Road keepsake panel line; a Road
   keepsake Grading Desk refusal (owner: keepsakes never go to the desk; LINES has only Gus's); place / take-off / stand
   / bought-cover status lines; "No plate"; drawer statuses "Not yet" and "For sale"; "ALWAYS YOURS"; "Buy…"; section
   names and panel captions; spread rule words and "Nothing you own fits yet."; "Comes with the {cover} cover."; "— Gus";
   "Back to deck"; the editor's tooltip and A line; the `#missing CODE` hints.
5. `spreads-6` changes LINES texts: stamp line 22 ("Six spreads. …", LINES' own fix), the ink "SIX SPREADS", the
   requirement "6 spreads finished · {n} of 6", Patchwork's drawer line "Earned with 6 spreads.", the Patchwork scene's
   "Eight spreads".

---

## 17. `-albumcheck`: screenshots and what each must show

Run as the house rules say: `-mute`, a fresh absolute `-mods` folder per run, high speed except the animation shots (taken
with `ShotNow` at fixed times), `FixedLight` on. One run at the default size and one with `-screen-width 1280
-screen-height 720`. Each step must fail without its feature.

| # | Shot | Save / action | Must show (asserts) |
|---|---|---|---|
| 1 | `album-closed.png`, `album-swing.png` | first open of a session | the closed cover (front 522 x 736, spine 44), then mid-swing; a `-reducedmotion` run has no closed frame |
| 2 | `album-front-picks.png` | fresh save | Front tab first; hero + 9 pockets all ODILE'S PICK; summary "The front page · Odile's picks"; 15 stamp cells (outlines with counts); "Cover: Gus's Old Album"; 10 faces exactly; one `SlabView.Create` at most |
| 3 | `album-place.png` | Cards pocket, press A | Front spread 1; 10 dashed targets; cursor on the first pick slot; status = the place hint naming the card; panel caption PLACING; Enter places it and returns to Cards with "On your front page" in the display row |
| 4 | `album-front-mixed.png`, `album-front-actions.png` | 3 placed | tags only on picks; summary counts; Make hero / Move / Take off on a placed pocket; Take off keeps a top copy tagged ODILE'S PICK |
| 5 | `album-front-slab-hero.png` | a slab made hero | the slab hero in its case; still one live slab |
| 6 | `album-stamps-landing.png`, `album-stamps-landed.png` | 3 waiting stamps | mid-landing at 0.1 s; landed with the last line and "+2 more stamps"; sound log: `stamp` ×3, `rare` once; reduced motion: first shot equals the landed one |
| 7 | `album-stamp-panel.png` | cursor on an earned and an unearned stamp | the dated line / the "Not yet" line; caption "Nov 2026" / count |
| 8 | `album-drawer.png`, `album-drawer-library.png` | before / after `LibraryOpen` | 8 tiles and no GUS'S STOCK row / 13 tiles; Wearing frame; Not yet silhouettes; For sale; cover panel at 0.75 |
| 9 | `album-confirm.png`, `album-confirm-short.png` | Buy… with enough / too little DP | price and current DP in the text; short line and disabled Buy; a buy lowers DP by exactly the price through `album.cover`, wears it, and the closed cover shows; Wear and Not now change no DP |
| 10 | `album-shelf-6.png` | 6 slabs (the owner's count) | shelf A 5 stands, shelf B 1 stand centred, no dust on B; ledger header "6 slabs · Best grade: …"; Gus's page then the inside back cover; ≤ 2 glass materials, 1 live glass |
| 11 | `album-shelf-0.png` | 0 slabs | 5 dust stands, "No slabs yet." and the grading line, Odile's empty-case line; no buy button anywhere |
| 12 | `album-plate-menu.png`, `album-plate.png` | Choose plate | 5 rows (printing row absent for a copy with no printing); chosen plate's 2 lines on the base; panel "Plate: …"; DP unchanged |
| 13 | `album-case.png`, `album-case-720.png` | 14 slabs | case page with 4 wells, lips "Grade {g}" and worth; at 720p every label text ≥ 7 px on screen, "GAUGE & GILT" dropped |
| 14 | `album-vanished.png` | a showcased copy and a plated stand copy sold before open | status note naming both, "The plate for … went with it."; picks fill the slots |
| 15 | `album-gus-sealed.png`, `album-gus-keepsake.png` | fresh / ten sets done | "?????", progress, ten rows with "a set for later"; after the scene: the slab with FROM GUS'S ALBUM, the keepsake line, no sell price |
| 16 | `album-spreads-shelf.png` | Sets tab, Spreads | three shelf chips; First Pages NEW; one sealed spine "A spread for later"; summary "+{n} more later"; no search or sort |
| 17 | `album-spread-first-pages.png` | open First Pages | stamp landing on the note card; Gus's first-pages line; sound log `stamp` then `burst` |
| 18 | `album-spread-sealed.png` | Rivals' Signatures early | "A rival you haven't met", "{rival}'s signature card", "Not in the shop yet"; no hidden card's name anywhere on screen or in the panel |
| 19 | `album-spread-sold.png` | finished spread, a card sold | stamp and "Finished {date}" stay; the pocket shows its rule words |
| 20 | `album-road-sealed.png`, `album-road-reveal.png`, `album-road-revealed.png` (42b) | Road open, rank 4 cleared | sealed pockets show only rank and "?????" and requested no face; mid-reveal at 0.3 s; revealed keepsake |
| 21 | `album-tags.png` | search `#slab #secret dragon` | tag chips; the "Reading:" hint; pocket count equals the Slabs + Secret filter result on the same save |
| 22 | `album-tags-unknown.png`, `album-tags-missing.png` | `#shiny`; `#missing`; `#missing MRD` + Enter | the nearest-tag hint; "Add a set code"; Enter opens MRD on Missing only with a count equal to the shop row's missing count |
| 23 | `album-display-row.png` | a stand slab's panel on Cards | Put on front page, Put on a stand, "On the shelf, with a plate" |
| 24 | `editor-open-in-album.png`, `album-from-editor.png`, `editor-after-album.png` | editor reading view; A | the button; the Album on Cards with that card selected and "Back to deck"; Esc returns to the editor with the reading view and its tab unchanged; 0 owned: disabled with its tooltip |
| 25 | `campaign-stamp-mark.png` | a stamp met in the shop | the pip on the Album button; the shop status clause; tooltip "A stamp waits" |
| 26 | foil Off run | Front, case | plain finishes, no arrival sweep, flat cover metal |
| 27 | 720p run | shots 2, 8, 10, 13, 15, 16 | every UI text ≥ 14 layout px (9.3 on screen); nothing cut but the stated "…" cases |
| 28 | text rule, FaceAudit no-pictures run | all tabs | the text rule passes; ghost, sealed, mystery and dust pockets request no face |
| 29 | DP | the whole check | DP and the ledger change only at a confirmed cover buy |

Reruns: v1 `-albumcheck` steps (4 tabs now), `-editorcheck`, `-campaigncheck`, `-shopcheck`, `-layoutcheck`,
`-themecheck`, `-focuscheck`.

---

## 18. Notes against the design docs (where I differ, and conflicts found)

1. **Boxes are 1920x1080 layout px**, not 1280x720 px: the code's canvas reference and the v1 doc use 1920x1080. The 720p
   reading is checked per box (section 0, check 27).
2. **Stands 5 + 5 over spread 2** at the `Shelf` size (ART flag 6), drawn as max(5, min(10, slabs)). ART's 4-per-page
   Case-size option would need three pages for 10 stands.
3. **Case lip**: ART asks for one lip line; it shows "Grade {g}" and worth (Odile's order).
4. **Odile's ledger in the panel header**, not on the case's last page (design 1.4). A page-borne ledger needs a
   page-parity rule to keep "no empty page" true (a 1-slab last case page, Gus's page side); the panel header is always
   visible while you browse slabs. Gus's page closes the tab; the inside back cover fills an odd page. Owner decision 1.
5. **Spread COMPLETE stamp on the note card** (ART flag 8 offered the panel header or the spine's foot).
6. **Stamp sounds:** ART 4.2 and the design (section 6) say one sound per batch; the audio doc plays `stamp` per stamp and
   the chime once. The owner said the audio doc wins: built that way.
7. **Cover ids and looks:** the Narrative renamed four covers (Green Baize, Waxed Canvas, Frosted Acrylic, Library
   Buckram; owner kept them). ART's look rows still describe the old ones: "Stitched Leather" (pebble leather) must become
   canvas, "Gauge & Gilt" must become a frosted-acrylic look (no acrylic material exists in ART 1.3), and `shop-cloth`,
   `stitched-leather`, `gauge-gilt`, `hollis-bookplate` ids must be renamed. Premium order also differs: ART lists zip,
   brass, night, tooled, gold; LINES maps prices zip 2,500, brass 4,000, tooled 5,500, night 7,500, gold 10,000; the
   economy page uses other names. The drawer follows LINES' price order.
8. **Economy page vs the owner:** its 5 free front pockets, 6-slab free case page, paid case pages, typed 28-character
   plates "belonging to the slot", and `albumcase` / `albumplate <slot> <text>` save lines are all superseded (10 slots, 4
   a page free, fixed-list plates on the copy). Its pre-Library premium line ("Gus keeps his good covers for champions")
   conflicts with the design's "not listed": built as the design.
9. **Sounds not designed by the audio doc:** the closed cover's swing (one `pageturn` here), the stand "seat" (`click`
   here), the Road and Gus reveals (`prize_glint`, ART's interim). The design asked for a seat clunk and a reveal sound.
10. **Road cards are keepsakes** (owner): the design's R4 "Sold" and "Not the Road's own copy" states and LINES'
    `road.sold`, `road.not-own`, `road.cleared-old` become unreachable; only "Gone" stays, for mods and edited saves. The
    economy page's decision 4 (a raw keepsake may be graded) is overruled: keepsakes never go to the desk, so the Road
    needs its own desk refusal line.
11. **Front page lip** shows Cards' default key ("×{n} · {v} versions"), since the Front tab has no sort.
12. **Take off** makes a slot Odile's again rather than empty (pillar 5: no empty slot while you own 10+ cards); a top
    copy then stays on show, tagged. The design didn't say what Take off shows.
13. **Place mode returns** to where it started after a placement (design: only Esc's return was stated), so curating
    from the Cards tab is one key per card.
14. **The scrubber doesn't move** with the book's growth (ART 1.2 said 4 px down).
15. **Search placeholder** shortened ("Search: name, code or #tag (dragon, MRD, #slab)"): v1's with "#tag" added overflows.
16. **Editor link in the reading view**, not the left column's third row (facts E16's free x 258-380 holds the Ban Pass
    pair for limited cards).
17. **LINES `front.place-hint` "under the pages"**: placed in the status line (the only line under the pages).
18. **Design 2.2's bookplate requirement lines** don't fit under the stamps (section 16 flag 2).

---

## Owner decisions

1. **Where Odile's ledger lives.**
   a) **In the docked panel's header on shelf and case spreads (recommended):** always in view while browsing slabs, and
   the pages need no parity rule; Gus's page closes the Front tab, with the inside back cover beside it when it lands on a
   left page.
   b) On the case's last page (the design): needs a rule that moves it between half and full pages to avoid blank pages.
2. **The bookplate's name.** The game has no player name (duels call you "You").
   a) **"This album belongs to you", no name box (recommended);** the Narrative may reword it.
   b) Ask for a name on the first Front visit (typed text: needs the all-ages check the plates avoided).
