# Keep copies: layout, words and states (UI design, 2026-11-28)

Design pass for [KEEP-COPIES-SPEC-2026-11-28.md](KEEP-COPIES-SPEC-2026-11-28.md) (JAK-38), sections 1, 3, 4 "Part U" and
5. Written from the code on `main` (849ea98, with Part E's `CopyPins.cs` and `Collection.KeyOf` already in the tree):
`DeckEditor.cs` (BuildDetail :764-848, ShowReading :1059-1135, result tiles :3034-3095, Grid :2820-2853, ShowDetail
:3213-3248, FitDetail :3440), `DeckEditor.Versions.cs` (OwnCopiesLine :67-82), `DeckEditor.FindPacks.cs` (:85-125),
`CardDetail.cs` (CopiesText :635-648, PrintingTag :666, FitPrinting :714-760), `GradingDeskScreen.cs` (Build :84-102,
CopiesFor :136-143, CopyRow :157-198, SellDetail :441-473, keys :614-650), `VanScreen.cs` (Build :134-157, ShowSell
:585-618, SellDetail :640-660, SellKeys :777-790), `ShopScreen.cs` (:618, :835-845, :937-948, :1144-1146, :1178-1183,
:1233-1238), `StructureScreen.cs:127`, `DuelController.Alley.cs:507`, `TraderScreen.cs:213, :280, :301`, `ArrowNav.cs`
(KeyConfirm :296-345), `UiTheme.cs`, `Typography.cs`. Design only: no code was changed.

Widths quoted below were measured from the game's own font files (Barlow, Barlow Condensed) at the stated size.

## 0. Conventions

Same as [EDITOR-BUNDLE-UI-2026-11-28.md](EDITOR-BUNDLE-UI-2026-11-28.md) section 0, restated short:

- **Boxes** `Box(x, y, w, h)` from the top-left of the 1920x1080 root, or "in panel" / "in row" (relative to that parent).
- **Type roles:** Caption 14, Small 16, Body 18, Label 20 (buttons), Subhead 22, Heading 26. Nothing new under Small 16
  except small-caps captions, key hints and the existing Caption lines it extends (desk rows' second line, the editor's
  detail block, tile badges), which are Caption 14. Best fit never goes under the role given here.
- **Colours** are UiTheme roles (`T.X`). The Grading Desk still paints hex literals; where a new desk element names a
  role, the hex it equals on Main Street is given once: `T.RowSelected` #2E3A55, `T.Primary` #B8432F, `T.Gold` #FFC940,
  `T.Button` (the desk's #1E2535 tab fill is close; use the role). Secondary text on a `RowSelected` fill is `T.TextMuted`.
- **Buttons:** section 0's states (Normal, Hover, Pressed, Disabled, Primary). **Rows:** `Ui.Clickable(..., HoverStyle.Row)`;
  the keyboard cursor is `ArrowNav.Mark` (gold frame, 2 px, hidden while the mouse is in use); hovering a row moves the
  cursor to it.
- **Glyphs:** only `▼ ▲ ✓ · … ×` and the condition glyphs `Grades.Glyph` already draws. `−` (U+2212) is already used by
  "− Pass".
- **Version** means the spec's version key (`Collection.KeyOf`): rarity, printing (or "printing not recorded"), text and
  condition word; each slab grade is its own version (KeyOf uses the slab label).
- **N** for a card = its slots in the deck's Main + Extra (alternate artworks count as their base card). Side slots never
  take picks.

---

## 1. The copy picker

### 1.1 Where it lives

**Decision: a "Your copies" tab in the reading view, opened from a new "Copies" button in the left column, the key C, or
the tab itself.** The left column has no room for a list (its detail block is 360 x 52 at Caption 14), so it gets only
the button and a one-line state. The reading view's facts box (`30, 570, 1200, 170`) is too short for a list either, so
the per-copy lines move out of it into a tab that takes the card-text area (800 wide, 428 tall). The tab is campaign
only; free play keeps today's reading view.

**How a pick is made: by version, with a − / + count per row.** Copies of one version look and play the same (same
rarity, printing, text, condition word), so "which copies" is really "which versions, and how many of each". One row per
version keeps a 20-copy card to 5-8 rows; a −/+ count works the same with a mouse, keys and a pad. The editor takes the
best copies (by `Collection.Compare`) inside the version for the count picked. Each slab is a row of its own. The total
picked never goes over N. Unpicked slots play the best copies, as today.

### 1.2 The left column

**Row 3 is re-laid out** to fit the Copies button between Find in packs and the Ban Pass pair (all three campaign only,
so free play still shows an empty row 3):

| Element | Today | After | Words |
|---|---|---|---|
| Find in packs | `20, 640, 174, 34` | `20, 640, 136, 34` | "Find in packs" (94 px at Label 20: fits) |
| **Copies** (new) | | `162, 640, 96, 34` | **"Copies"** |
| + Pass / − Pass group | `200, 640, 180, 34`, buttons `0,0,87,34` / `93,0,87,34` | `264, 640, 116, 34`, buttons `0,0,56,34` / `60,0,56,34` | "+ Pass", "− Pass" (47 px: fits 56) |

Copies button states: **hidden** in free play and on a deck that isn't yours (a loaner); **disabled** (section 0 look)
with no card selected (`SetCardButtons` gains it, as Mark starter); **normal** otherwise, also for a card you don't own
(the tab shows its empty state). Tooltip title **"Your copies"**, body **"Your copies of this card, and which ones play
in this deck. (C)"**. Click: opens the reading view on the Your copies tab for `_selected`.

**The detail block** (`_detail`, `20, 500, 360, 52` or `20, 446, 360, 106` without the versions panel; Caption 14 max,
cut by FitDetail). Lines, in this order (FitDetail still cuts from the end):

| # | Line | Words | Colour |
|---|---|---|---|
| 1 | In deck | **"In deck: <b>{inDeck}</b>"** + when picks exist: **" · {p} picked"** + today's draw odds | `T.TextBody`; " · {p} picked" in `T.TextSoft` |
| 2 | Pick warning (only when a pick of this card isn't playing) | one away: **"Picked copy away: playing your next best."**; one gone: **"Picked copy gone: playing your next best."**; several: **"{a} picked copies away: playing your next best."** / **"{g} picked copies gone: …"**; both: **"{a} picked away, {g} gone: playing your next best."** | `T.Warn` |
| 3 | Own line | section 2.2 | as today |
| 4+ | Text note, legality, Not owned | as today | as today |

"Away" = the pinned copy is at the Grading Desk. "Gone" = the pinned id is no longer in the collection (sold at the desk
or the van, staked and lost, on Moth's rail). See spec note 2.

### 1.3 The reading view in the campaign

Panel stays `330, 140, 1260, 800`. Changes:

| Element | Today | After (campaign) | Free play |
|---|---|---|---|
| Tab bar | | `Box(panel, 420, 118, 800, 38)` | none |
| Tab "Card text" | | in bar `0, 0, 150, 38` | |
| Tab "Your copies" | | in bar `156, 0, 200, 38`: **"Your copies  {owned}"** (owned = `Owned`, desk included; 101 px) | |
| Text view | `420, 120, 800, 470` | `420, 162, 800, 428` (ends at 590 as before) | as today |
| Copies view | | same box as the text view, shown instead of it | |
| Facts box | `30, 570, 1200, 170`, per-copy lines, best fit to 14 | same box; no per-copy lines (they're on the tab); best fit floor 16 | as today |
| Key hint (new) | | `Box(panel, 30, 748, 600, 24)`, Caption 14, `T.TextDim`, MiddleLeft | none |

Tabs look like the Grading Desk's: Label 20 `T.Text`; on: fill `T.TabOn` + 3 px `T.Gold` bar at the bottom
(`0, 35, w, 3`); off: fill `T.Button`; hover `UiHover` Button style. A click on a tab switches; **C** switches too.

Which tab opens: a click on the card (CardDetail) or a result opens **Card text** (as today); the Copies button and C
open **Your copies**.

Key hint words: Card text tab **"C your copies · Esc close"**; Your copies tab **"Up/Down choose · Left/Right fewer/more
· C card text · Esc close"** (400 px at 14).

**Facts box, first line** (replaces the "You own" line and the per-copy lines):

| Case | Words |
|---|---|
| own 0 | today's: **"<color=Bad>You don't own it.</color> Get it {where}."** |
| own 1+ | **"You own <b>{n}</b>"** + (v ≥ 2: **" in {v} versions"**) + (desk d > 0: **", {d} at the Grading Desk"**) + "." + (n < 3: **" More {where}."**) + (N > 0: **" This deck plays {N}"** + (p > 0: **", {p} of them picked"**) + ".") |
| a pick isn't playing | a second line in `T.Warn`: the warning words of 1.2 line 2 |

Then legality and printings, as today.

### 1.4 The Your copies tab

All boxes in the copies view (`420, 162, 800, 428` in panel).

| Element | Box | Role / colour | Words |
|---|---|---|---|
| Caption | `0, 0, 520, 30` | Caption 14, `T.Caption`, MiddleLeft | **"PICK WHICH COPIES PLAY"** + `  <color=TextDim>{deck name}</color>` (name as stored, not capitals; cut with "…") |
| Count | `520, 0, 280, 30` | Small 16, MiddleRight | **"{p} of {N} picked"** in `T.TextSoft`; `T.Gold` when p = N; N = 0: **"not in this deck"** in `T.TextDim` |
| Viewport | `0, 34, 800, 352` | `RectMask2D` + `ScrollRect` (vertical, Clamped, sensitivity 40), invisible raycast image | |
| Bottom text | `0, 392, 660, 36` | Small 16, MiddleLeft, one line | the message (1.4.5) when there is one, else the footer (below) |
| Clear picks | `680, 394, 120, 32` | Button | **"Clear picks"**; shown when p > 0 |

Footer words: **"Unpicked slots play your best copies."** (`T.TextMuted`). N = 0: **"Add it to your Main or Extra Deck
to pick which copies play."** (`T.TextSoft`), and when the card is in the Side Deck: **"Side Deck cards play your best
copies."**

#### 1.4.1 List order and groups

1. **Note rows** (1.4.3), when a pick is away or gone.
2. When the card has a collectible original text: a group header per text, **"CURRENT TEXT"** first, then **"ORIGINAL
   TEXT"** (+ **" · until {MonthYear}"** when it has an end), each with its copy count. A card with one text has no
   headers.
3. Inside a group: slab rows first (best slab first), then Raw version rows best first (by their best copy's
   `Compare`).
4. A last group **"AT THE GRADING DESK"** for desk copies, by version.

**Header row:** `Box(list, 0, y, 800, 30)`; text `8, 4, 784, 26`, Small 16, `Typography.Strong`, `T.Gold`, LowerLeft,
+ `  <size=14><color=TextDim>{copies}</color></size>`. Step 32. Not a cursor stop.

#### 1.4.2 Version row

`Box(list, 0, y, 800, 44)`, step 46.

| Part | Box (in row) | Role / colour | Words |
|---|---|---|---|
| Fill | whole row | `T.RowA` / `T.RowB` by index; `T.RowSelected` when its count > 0 | |
| Picked bar | `0, 0, 3, 44` | `T.Gold`, only when its count > 0 | |
| Version | `16, 0, 452, 44` | Body 18, `T.Text`, MiddleLeft, rich text, `Ui.OneLine(_, 16)` | Raw: **"{CardFoil.ColoredName(rarity)} · {printing} · {glyph} {word}"**; slab: **"{ColoredName} · {printing} · {glyph} Grade {n} · {word} slab"** (glyph and slab words in `Grades.Color`). `{printing}` is PrintingTag's set and year ("LOB-EN005 2002", `#A9B4C8` as today) or "printing not recorded" (`T.TextDim`). The text is in the group header, not repeated here |
| Copies | `472, 0, 56, 44` | Small 16, `T.TextMuted`, MiddleRight | **"×{copies}"** (copies of this version) |
| Plays | `536, 0, 92, 44` | Small 16, `T.Good`, MiddleRight | **"plays {k}"**: copies of this version the deck plays now (`Assign` with the pins), picked or best-first; "" when 0 |
| − | `636, 6, 36, 32` | Button, glyph Label 20 | **"−"** |
| Count | `676, 6, 68, 32` | Body 18, `Typography.Counter`, MiddleCenter | **"{picked}"**: `T.TextDim` at 0, `T.Gold` Strong at 1+ |
| + | `748, 6, 36, 32` | Button, glyph Label 20 | **"+"** |

Tooltip on the row (`TipOnHover`, title the version words without markup): **"{copies} cop{y|ies} of this version.
{picked} picked. {k} play in this deck."**

Row states:

| State | Look and behaviour |
|---|---|
| Normal | as above; − disabled at 0; + disabled when picked = copies of the version or p = N |
| Hover | `HoverStyle.Row`; moves the cursor here |
| Keyboard cursor | `ArrowNav.Mark`, border 2 |
| Picked (count ≥ 1) | `RowSelected` fill, gold bar, gold count |
| Doesn't fit this deck (every slot of the card asks for the other text: e.g. 3 original-text entries and this row is current) | Version text `T.TextDim`; − count + hidden; Plays box shows **"not for this deck"** in `T.TextDim`; tooltip **"This deck's {card} play the original text: pick an original copy."** (or "…play the current text: pick a current copy." for the reverse, when the list's text rules make every slot current) |
| N = 0 (card not in Main/Extra) | − count + hidden on every row; Plays empty |
| Desk row (group 4) | Version `T.TextDim`; Plays box **"at the desk"** `T.TextDim`; − count + hidden; when a desk copy is picked: Plays box **"{n} picked"** in `T.Warn` and the − shown (so it can be unpicked) |

#### 1.4.3 Note rows (picks that aren't playing)

`Box(list, 0, y, 800, 44)`, step 50, fill `T.WarnBar`. Text `16, 0, 660, 44`, Small 16, `T.Text`, MiddleLeft.

| Case | Words | Button `690, 6, 96, 32` |
|---|---|---|
| Away (pinned copy at the desk) | **"1 picked copy is at the Grading Desk. Its slot plays your next best until it's back."** / **"{n} picked copies are at the Grading Desk. Their slots play your next best until they're back."** | none |
| Gone (pinned id not in the collection) | **"1 picked copy is gone (sold or staked). Its slot plays your next best."** / **"{n} picked copies are gone (sold or staked). Their slots play your next best."** | **"Clear"**: removes the gone picks (a deck edit, 1.5) |

The gone note row is a cursor stop (Enter = Clear); the away row isn't.

#### 1.4.4 Empty states

- **You own no copy:** in the viewport, `0, 120, 800, 30` Body 18 `T.TextSoft` MiddleCenter **"You don't own a copy
  yet."**; `0, 156, 800, 24` Small 16 `T.TextFaint` MiddleCenter **"Get it {where}."** (WhereToGet's words). Count shows
  "not in this deck" or "0 of {N} picked"; footer as usual.
- **Only desk copies:** the desk group alone, and the footer.

#### 1.4.5 Messages (bottom text, replacing the footer until the next change)

| When | Words | Colour |
|---|---|---|
| + with p = N | **"All {N} slots are picked: take one off first."** | `T.Bad` |
| + (keyboard) on a row that doesn't fit | **"This deck's {card} play the original text: pick an original copy."** | `T.Bad` |
| Clear picks | **"Picks cleared. Every slot plays your best copies."** | `T.TextSoft` |
| Clear (gone) | **"Cleared {n} gone pick{s}."** | `T.TextSoft` |
| A change made | no message: the count, the gold rows and the Plays column already show it | |

### 1.5 What a pick does (rules for Part U)

- **Picks belong to a card, in pick order**, not to a tile. The editor keeps, per base card, the list of picked copy ids
  in the order they were picked; + appends the best not-yet-picked copy of that version (not at the desk), − removes the
  last-picked copy of that version.
- **Writing the pins.** After every change the editor rewrites that card's `#pins` entries: it walks the card's slots
  (Main then Extra, deck order) and gives each picked id, in pick order, the first unpinned slot that can play it by
  Assign's text rule (an original-text slot needs a copy carrying that text; any copy fits a current slot). Original
  copies are placed first, so they get the slots that ask for them. A pick that fits no free slot is not added (its +
  was disabled). See spec note 1.
- **A pick is a deck edit:** the Save dot lights, it joins Undo / Redo with the deck (the note is part of the deck),
  Rename / Save as / Copy carry it. Leaving with unsaved picks asks as any unsaved change does.
- **The deck changes under the picks:** after an add, remove, move to Side, sort or a CARD TEXT switch, the editor
  re-places the card's picks the same way. If the card now has fewer slots than picks, the latest picks drop and the
  status says **"{card}: {k} pick{s} dropped: the deck has {N} now."**
- **Free play, loaners, a partner's lent deck:** no picker (pins are your seat's only).
- **Gone picks stay** in the note until the player clears them (1.4.3) or changes that card's picks; a copy bought back
  from Moth's rail with its id then plays again (to verify: spec note 2).

### 1.6 Deck grid tiles

A small chip in the tile's top-right corner (the limit / problem badge keeps the top-left), campaign only:

| State | Chip `Box(tile, 62 - 20, 2, 18, 18)` | Text |
|---|---|---|
| The slot plays a picked copy | fill `T.Info` | **"✓"** Caption 14, `T.OnAccent` (about 8:1) |
| The slot was picked but plays the next best (away or gone) | fill `T.Warn` | **"!"** Caption 14, `T.OnAccent` |
| No pick | none | |

Which tile: the slot `Assign` put the pinned copy in (✓); for a pin that isn't playing, the slot its `k` names (!).
Results-grid tiles don't change (picks are per deck): their "own 12 · ◆ Near Mint" under-line and the two stack plates
stay as they are.

### 1.7 Keys and controller

| Input | Where | Does |
|---|---|---|
| C | editor, a card selected, no text field, no other overlay | opens the reading view on Your copies; with none selected the status says **"Pick a card first, then press C."** |
| C | reading view (campaign) | switches the tab |
| Up / Down | Your copies tab | cursor to the previous / next version row or gone-note row (headers and away rows skipped); scrolls to keep it in view; starts on the first pickable row |
| Page Up / Page Down, Home / End | Your copies tab | 7 rows; first / last |
| Left / Right | cursor on a version row | − / + |
| Enter | cursor on a version row | + ; at the row's max (or p = N with this row picked) it goes back to 0, so a ×1 row toggles like a tick |
| Enter | gone-note row | Clear |
| Backspace / Delete | cursor on a version row | that row to 0 |
| Wheel | over the viewport | scrolls the list (the wheel guard sees the reading view) |
| Esc | reading view | closes it (as today) |
| Controller | | virtual cursor and A as the mouse; B is Esc (`BackOne`); the D-pad as the arrows where ArrowNav reads it |

Arrow keys must not reach the editor's focus keys while the reading view is open (`FocusInput`'s `blocked` already lists
`_reading`).

---

## 2. Many copies

### 2.1 Reading view

The per-copy lines leave the facts box (1.3); the tab's version rows are the long list, scrolling, so 10, 50 or 200
copies all read the same. The facts line gives the totals.

### 2.2 The left column's own line (OwnCopiesLine)

| Card | Today | After |
|---|---|---|
| One text | "own 3" | **"own {n}"** + (v ≥ 2: **" · {v} versions"**) + (d > 0: **" · {d} at the desk"** in `T.TextDim`) |
| Has an original text | "own 3 · 1 original (MRD-069, 2002) · 2 current" | **"own {n} · {a} original{ until …}{ (prints)} · {b} current"** + (v > text groups shown: **" · {v} versions"**) + desk part. `(prints)` lists the printings only when there are 1 or 2 of them; with 3 or more: **"({k} printings)"** |

Example at 12 copies: "own 12 · 4 original (3 printings) · 8 current · 6 versions" (313 px at 14: one line). `n` stays
`Count` (not at the desk), as today.

### 2.3 CardDetail's copy list (CopiesText, the small box in the stats column)

One line per version (slabs one each, desk copies grouped apart), best first, at most 3 lines:

- Line: today's line **"{glyph} {RarityShort} · {ShortCondition} · {PrintingTag}"** + (copies > 1:
  **"  <color=TextMuted>×{n}</color>"**) + (desk: today's **" (at the desk)"**).
- 3 versions or fewer: all of them.
- More than 3: the first 2, then **"<color=TextDim>and {v - 2} more versions · {total} copies</color>"**.
- FitPrinting: when the box can't hold the lines (the board's narrow detail), it keeps line 1 and the "and … more" line
  (recounted as v - 1) instead of cutting the "more" line off.

`Take(3)` goes.

---

## 3. Sell spares

`Collection.Spares(_state.NeededByDecks, CopyPins.PinnedIds(saved decks))` is computed when the Sell tab is drawn (and
after any sale), never per frame. It ignores the search box and the ticks.

### 3.1 The Sell desk (GradingDeskScreen, Sell tab detail `900, 168, 980, 822`)

| Element | Box (in detail) | Role / colour | Words |
|---|---|---|---|
| Caption | `500, 694, 450, 20` | Caption 14, `T.Caption` | **"OR SELL EVERY SPARE AT ONCE"** |
| Sell spares | `500, 720, 450, 70` | `Ui.BoxButton`, Subhead 22, fill `T.Button`, label `T.Text` | **"Sell {n} spare{s} · +{dp:N0} DP"** (239 px at 22) |
| Sub line | `500, 796, 450, 20` | Caption 14, `T.TextDim` | n > 0: **"See the whole list before anything sells."**; n = 0: **"You hold only playsets and best versions."** |

Beside today's ticked-copies Sell button (`30, 720, 440, 70`, Primary), which stays as it is; the red stays on the ticked
sale, the spares button opens a confirm with its own Primary.

States: **normal**; **hover / pressed** as section 0; **disabled** at n = 0: label **"No spares to sell"**, section 0's
disabled look, tooltip **"Every copy you own is in a playset, a deck, a pick, or is the best of its version."** Click or
**S** (no text field): opens the confirm (3.3). S at n = 0: Odile says **"No spares to sell."** and the error sound.

### 3.2 Moth's van (Sell tab detail `900, 180, 980, 810`)

Same three elements at `500, 674`, `500, 700, 450, 70` and `500, 776` (beside the van's Sell button at `30, 700, 440,
70`), in the van's roles (`T.Button`, `T.Caption`, `T.TextDim`). Same confirm, same words; the sale goes through the
van's Sell path (same price), and the status line is Moth's (3.4). Recommended: yes, it fits (owner decision 6).

### 3.3 The confirm

A modal in the screen's overlay slot (the desk's `_overlay`, so its Update stops reading the list; the van's equivalent).

| Element | Box | Role / colour | Words |
|---|---|---|---|
| Scrim | full screen | `T.Scrim.WithAlpha(0.7f)`; click = Cancel | |
| Panel | `360, 120, 1200, 840` | `T.Panel`; top edge `0, 0, 1200, 4` `T.Gold` (KeyConfirm's look) | |
| Caption | in panel `40, 24, 600, 20` | Caption 14, `T.Caption` | **"SELL SPARES"** |
| Question | `40, 46, 1120, 40` | Heading 26, `Typography.Strong`, `T.Text` | **"Sell {n} spare copies for {dp:N0} DP?"** (n = 1: "Sell 1 spare copy for {dp} DP?") |
| What you keep | `40, 92, 1120, 48` | Small 16, `T.TextSoft`, UpperLeft, wraps to 2 lines | **"You keep your best 3 of each card text, the best copy of every other version, every slab and gift, every copy your decks need or you picked, and copies at the Grading Desk."** |
| Divider | `40, 150, 1120, 1` | `T.Divider` | |
| List caption | `40, 160, 700, 22` | Caption 14, `T.Caption` | **"WHAT SELLS · {cards} CARD{S}"** |
| Column captions | `740, 160, 380, 22` | Caption 14, `T.Caption`, MiddleRight | **"SELLS · KEEPS · PAYS"** |
| Viewport | `40, 188, 1120, 520` | `RectMask2D`, `ScrollRect` (vertical, Clamped, 40) | |
| Total | `40, 724, 620, 40` | Heading 26, `T.Gold`, `Typography.Counter` | **"You get {dp:N0} DP"** |
| DP after | `40, 766, 620, 24` | Small 16, `T.TextSoft` | **"DP after: {Dp + dp:N0}"** |
| Sell | `680, 728, 240, 60` | Button, **Primary** | **"Sell {n}  (Enter)"** |
| Cancel | `930, 728, 230, 60` | Button | **"Cancel  (Esc)"** |
| Key hint | `40, 806, 1120, 22` | Caption 14, `T.TextDim` | **"Up/Down scroll · Enter sell · Esc cancel"** |

**List rows, grouped by card**, cards by the DP they pay (most first), then name:

- **Card row** `Box(list, 0, y, 1120, 36)`, step 38, fill `T.RowB`: name `16, 0, 680, 36` Body 18 Strong `T.Text`
  `Ui.OneLine(_, 16)`; sells `700, 0, 110, 36` Small 16 `T.Text` MiddleRight **"{s}"**; keeps `820, 0, 110, 36` Small 16
  `T.TextMuted` MiddleRight **"{k}"**; pays `940, 0, 164, 36` Small 16 `T.Gold` MiddleRight **"{dp:N0} DP"**.
- **Version rows** under it, `Box(list, 0, y, 1120, 30)`, step 30, no fill: version words (1.4.2's, plus the text when
  the card has two: **" · original text"** / **" · current text"**) `40, 0, 650, 30` Small 16 `T.TextBody`; sells
  **"×{n}"**; keeps empty; pays **"{dp:N0} DP"** Small 16 `T.Gold`.
- 8 px gap after each card's last row.
- Over about 300 rows, build only the rows in view (Part U's choice of how).

Keys: Enter = Sell, Esc = Cancel, Up / Down scroll one row (30), Page Up / Page Down a viewport, Home / End, wheel
scrolls. Controller: A on the buttons, B = Cancel.

### 3.4 After it

`SellDesk.SellSpares` sells, saves, `Sounds.Play("dp", 0.7f)`, the modal closes, ticks of sold copies drop, the list and
the spares button redraw.

| Where | Status line |
|---|---|
| Desk (Odile) | **"{sold} spare{s}, {got:N0} DP. Every deck still has its cards."** |
| Desk, some refused at the last moment (got < shown) | + **" ({skipped} weren't for sale after all.)"** |
| Van (Moth) | today's `Say("van:sell")` line + **"  <color=Gold>+{got:N0} DP</color> · {sold} spare{s}"** |

---

## 4. Long copy lists on the Sell desk and the van

Applies to the desk's Grade and Sell tabs (one `CopiesFor`) and the van's Sell tab (`Copies`).

### 4.1 Order: grouped by card

Cards by their best copy's value (most first), then name; inside a card, copies by value, then id. The valuable copies
stay at the top as today, and a card's copies sit together.

### 4.2 Rows (same 820 x 64 rows, 10 a page, step 70)

| Part | Change |
|---|---|
| Name (first row of a card on this page) | Body 18 `T.Text` + `  <size=16><color=TextMuted>{c} copies</color></size>` (c = that card's copies in the list) |
| Name (later rows of the same card on the page) | the same name in `T.TextMuted`, no count |
| Group line | 1 px `T.Divider` at the top of each first row except the page's first (`0, -4, 820, 1` in row) |
| Second line (Caption 14, today rarity · condition) | + printing: **" · {PrintingTag}"**; + on the Sell tab: **" · <color=Good>spare</color>"** when the copy is in Spares, or **" · <color=Warn>picked in {deck}</color>"** (+ **" +{k}"** for more decks) when a deck pins it |

Ticking a picked copy on the Sell tab is allowed (a pick is a preference); the speaker's line says **"That one's picked
in {deck}. Sell it and the deck plays your next best."** (desk: Odile; van: Moth, in `Speak("", …)`).

### 4.3 Filter chips (Sell tabs only)

| Element | Desk | Van | Look |
|---|---|---|---|
| Search box | `40, 168, 560, 44` on the Sell tab (820 on Grade) | `40, 178, 560, 44` on Sell | as today |
| Chip group | `610, 168, 250, 44` | `610, 178, 250, 44` | |
| "All copies" | in group `0, 0, 122, 44` | same | on: fill `T.TabOn` + 3 px `T.Gold` bottom bar; off: `T.Button`; Label 20 |
| "Spares only" | in group `128, 0, 122, 44` | same | same (82 px label) |

**F** (no text field) switches the chip. Default: All copies. Spares only lists exactly what Sell spares would sell, so a
player can tick part of it.

### 4.4 Page label and paging

Page label: **"{copies} copies of {cards} cards · page {p} of {P}"**; Spares only: **"{copies} spares of {cards} cards ·
page {p} of {P}"**. Keys add Page Up / Page Down (a page) and Home / End (first / last copy) to today's arrows.

Empty Spares only list: in the list box, `0, 260, 820, 30` Body 18 `T.TextSoft` MiddleCenter **"No spares to sell."**;
`0, 296, 820, 24` Small 16 `T.TextFaint` MiddleCenter **"Every copy is in a playset, a deck, a pick, or is the best of
its version."**

### 4.5 The SELLING list in the detail

Today it shows 12 lines and drops the rest without a word. With more than 12 ticked: 11 lines, then a 12th line **"and
{m} more cop{y|ies} · {dp:N0} DP"** in `T.TextMuted`.

---

## 5. Reworded texts

Roles, colours and boxes stay as they are unless the row says so.

| # | Where | Today | New |
|---|---|---|---|
| 1 | Shop footer, ShopScreen.cs:618 (Caption 14 `T.TextFaint`, `30, 840, 920, 36`) | "The best card is always last. You keep up to 3 of a card: extra copies turn into DP (a rarer one replaces your least rare copy)." | **"The best card is always last. You keep every version of a card (rarity, printing, text, condition); only a 4th identical copy turns into DP."** (813 px: one line) |
| 2 | "Opened the other packs", ShopScreen.cs:841-843 | "…: {cards} cards, {news} new, {sold} extra copies sold for {refund} DP" | **"…: {cards} cards, {news} new"** + (v > 0: **", {v} new version{s}"**) + (sold > 0: **", {sold} identical extra cop{y\|ies} sold for {refund} DP"**) |
| 3 | Box summary, ShopScreen.cs:943-948 | "… · {news} new · {kept} copies kept · {u} upgrades · {sold} extra copies sold for {refund} DP (at most half the box's price)" | **"{n} cards · {news} new"** + (v > 0: **" · {v} new version{s}"**) + **" · {kept} copies kept"** + (sold > 0: **" · {sold} identical extra cop{y\|ies} sold for {refund} DP"** + the cap note as today). The upgrades part goes |
| 4 | Pack summary, ShopScreen.cs:1233-1237 | "… · {sold} extra copies sold for {refund} DP (at most half the pack's price)" | **"… · best pull: …"** + (v > 0: **" · {v} new version{s}"**) + (sold > 0: **" · {sold} identical extra cop{y\|ies} sold for {refund} DP"** + cap note) |
| 5 | Tile badges, ShopScreen.cs:1144-1146 | NEW (#E8433F) · "+N DP" / "4TH COPY" (#B8860B) for any copy not kept · "UPGRADE" (#2E8B57) for a swap | **NEW** unchanged (a card you had none of). **"+{dp} DP"** (#B8860B) for a 4th identical copy sold for DP; **"4TH COPY"** (#B8860B) for a 4th identical copy that pays nothing (Prize and contraband packs). **"NEW VERSION"** (#2E8B57, the old UPGRADE green) for a kept copy of a card you owned, in a version you held none of. "UPGRADE" goes. Box width 96 (the long-tag width): "NEW VERSION" is 88 px at Caption 14 Strong |
| 6 | Pack card info panel (ShowCardInfo), for a NEW VERSION card | | a line **"A new version of a card you own: yours to keep."** in `T.Good` under the condition line; for a sold one **"A 4th identical copy: sold for {dp} DP."** in `T.TextMuted` (or **"…: not kept."** at 0 DP) |
| 7 | Structure deck bought, StructureScreen.cs:127 | "Bought {deck}! {kept} cards added to your collection; it's in your campaign decks now." | **"Bought {deck}! {kept} cards added to your collection"** + (sold > 0: **"; {sold} identical extra cop{y\|ies} sold for {refund} DP"**) + **". It's in your campaign decks now."** (sold = deck cards - kept; refund = price - DP actually spent) |
| 8 | Alley result, DuelController.Alley.cs:507 | " (a 4th copy: you keep your best three)" | **" (a 4th identical copy: you keep your three)"** (Ante.cs:492's words) |
| 9 | Single-copy shops' refusal (used market, special orders, Moth's shelf, the rail: GradeEconomy.cs:258/303, MothsVan.cs:249, Ante.cs:539; Part E) | "You have 3 copies worth more already." | **"You have 3 of this exact copy."** Shown where the refusal shows today (detail line / disabled Buy tooltip), no layout change |
| 10 | Trader detail, TraderScreen.cs:280 | "You own {n} of 3" (reads "You own 5 of 3" now) | n < 3: **"You own {n} of the 3 a deck can play"**; n ≥ 3: **"You own {n}: enough for a deck, so the Trader won't trade more"** |
| 11 | Trader list line, TraderScreen.cs:213 (the blocked part from Leveling.cs:102, Part E) | "· you already have 3" | **"· enough for a deck"** (`T.Bad` as today). The success line at :301 ("You now own {n}") is fine |
| 12 | Find in packs note, DeckEditor.FindPacks.cs:96 and :119 (shown at own ≥ 3) | "A 4th copy is kept only if it's better; the extra sells back for up to half the pack's price." | **"You keep every new version. A copy identical to 3 you have sells back for up to half the pack's price."** (679 px at Small 16: one line) |
| 13 | Gifts, CardUnlocks.cs:433 (Part E) | "(a 4th copy: you keep your three)" | **"(a 4th identical copy: you keep your three)"** |

"New version" (rows 2-6) needs to be known at the moment the copy is taken; a box's pulls are all taken before its
reveal, so the UI can't work it out afterwards (spec note 3).

---

## 6. Overlay order and key gates

Leave dialog → name dialog → shop confirm / opening → name menu / ban list menu → Find in packs panel → question bar →
**reading view (with its Your copies tab)** → deck list → test hand → More panel → Back. C joins `Shortcuts`' gate (off
under any overlay but the reading view, and while a text field has the keyboard). On the desk and the van the Sell
spares confirm sits with the existing overlays (reveal, special order), above `KeyConfirm`; S and F are read only when
no overlay and no text field is up.

---

## 7. Spec notes (where I think the spec should change)

1. **Pins keyed by slot position are fragile.** Part E's `#pins` maps (code, k-th slot) to an id, and Assign takes the pin
   only when the copy fits that slot's text. A sort, a remove or a CARD TEXT switch moves which slot is k, and a picked
   original-text copy pinned to a current slot (or the other way) silently doesn't play. The design works around it (1.5:
   the editor treats picks as a per-card list and rewrites pins into fitting slots after every deck change). Simpler and
   safer: read `k` as **pick order** and let `Assign` place each card's pinned copies into the first slots they fit
   (original copies first). Same note format, same interface, no editor bookkeeping. Recommended for Part E.
2. **"Pinned copy sold" is too narrow.** A pinned copy also leaves by a lost stake (Orvel) and sits on Moth's rail; the
   words here say **"gone (sold or staked)"**. If a rail buy-back returns the same `CardCopy` (same id), a gone pick plays
   again, so gone picks are kept until the player clears them. Part E should confirm the id survives the rail.
3. **`Added` needs a "new version" flag** (true when the kept copy's version was held by no copy before it was taken).
   The badge, summaries and info line can't compute it after a box (all pulls are taken first) or a Prize reveal.
4. **The Trader's "You own X of 3"** reads "You own 5 of 3" once copies pass 3; reworded (5 #10-11). Not in the spec's
   list.
5. **Find in packs' 4th-copy note** (DeckEditor.FindPacks.cs:119) states the old rule; reworded (5 #12). Not in the
   spec's list.
6. **Wording drift:** Ante.cs:492 already says "a 4th identical copy: you keep your three"; the alley result
   (DuelController.Alley.cs:507) and CardUnlocks.cs:433 still say "a 4th copy". All three should match.
7. **The brief's confirm sentence** ("copies your decks use or you picked") leaves out copies at the Grading Desk, which
   Spares also keeps; the confirm names them.
8. **The Sell desk's SELLING list** drops every tick past 12 without a word; it gets an "and N more" line (4.5).
9. **The Grade tab** shares `CopiesFor` with Sell, so it gets the card grouping too (no chips there). Say if Grade should
   stay sorted by value alone.
10. **Loaners and partners:** the spec says pins are your seat's only but not what the editor shows on a loaner; the
    picker is hidden there.
11. **Performance:** `Spares` and the Plays column (`Assign`) run on redraw, never per frame; the confirm builds only the
    rows in view past about 300.

---

## 8. Owner decisions (defaults chosen; say if any should change)

1. **The picker is a "Your copies" tab in the reading view**, opened by a new **Copies** button (row 3: Find in packs
   136 wide, Copies 96, Ban Passes 116), the key **C**, or the tab. Recommended. Alternative: the list stays in the facts
   box with a tick per line (no room past about 6 copies).
2. **Pick by version with a − / + count**, the best copies of that version taken. Recommended. Alternative: one tick per
   copy (longer lists, same result in play).
3. **Picks are a per-card list in pick order**, placed by the editor into slots they fit, and ideally by `Assign` (spec
   note 1). Recommended.
4. **A pick is a deck edit** (Save dot, Undo, saved with the deck). Recommended.
5. **Deck tiles get a corner chip:** blue ✓ for a slot playing its pick, amber ! for a pick that isn't playing.
   Recommended. Alternative: no tile mark, the detail line only.
6. **"Away" and "gone (sold or staked)"** in place of "sold"; gone picks stay until cleared. Recommended.
7. **Sell spares on both the Sell desk and Moth's van**, through a confirm that lists every copy it sells, grouped by
   card. Recommended.
8. **Desk and van lists grouped by card**, with a "Spares only" chip and "spare" / "picked in …" tags. Recommended.
9. **"NEW VERSION" badge** in the old UPGRADE green; "UPGRADE" retired; "4TH COPY" only for a 0-DP identical copy.
   Recommended.
10. **Trader:** "You own {n} of the 3 a deck can play" / "You own {n}: enough for a deck, so the Trader won't trade
    more". Recommended.
