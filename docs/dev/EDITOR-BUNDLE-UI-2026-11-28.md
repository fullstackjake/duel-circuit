# Deck editor bundle: layout, words and states (UI design, 2026-11-28)

Design pass for [EDITOR-BUNDLE-SPEC-2026-11-28.md](EDITOR-BUNDLE-SPEC-2026-11-28.md) (JAK-35, JAK-37), part U. It was
written from the code on `main` (bd9bced): `DeckEditor.cs` (BuildToolbar :838-880, BuildDetail :752-836, ShowReading
:1044-1135, AskHowToSave :1920-1943), `DeckEditor.Leave.cs` (the leave dialog, :25-100), `ShopScreen.cs` (DrawSet
:408-438, RowLine :447-470, AskToBuy :1481-1487), `ArrowNav.cs` (KeyConfirm, Mark), `Ui.cs` and `UiTheme.cs`.
Design only: no code was changed.

## 0. Conventions used on this page

- **Boxes** are `Box(x, y, w, h)` from the top-left: on the 1920x1080 root unless the row says "in panel" (then relative
  to that panel's top-left, as `Box(panel, ...)` does).
- **Type roles** (UiTheme.Size): Caption 14, Small 16, Body 18, Label 20 (buttons, Barlow Condensed SemiBold), Subhead
  22, Heading 26. **Floor:** nothing new goes under Small 16 except small-caps captions and key hints, which are Caption
  14 (the role the type spec allows them). Best fit never goes under the role it is given here: `resizeTextMinSize = 16`
  for Small-and-up text, 14 only for Caption.
- **Colours** are UiTheme roles (`T.X`). Contrast was checked on Main Street against the row it sits on: secondary text on
  a `RowSelected` fill uses `TextMuted` (6.8:1), never `TextDim` (3.7:1, fails at 16).
- **Buttons** are the editor's `Button(...)` helper (fill `T.Button`, label Label 20 in `T.Text`, best fit to 14,
  `UiHover` attached). Their states, everywhere below unless a row says otherwise:

  | State | Look |
  |---|---|
  | Normal | Fill `T.Button`, label `T.Text` |
  | Hover | `UiHover` Button style: fill `Lerp(T.Button, T.Text, HoverMix)`, 1 px `T.HoverEdge` inner edge |
  | Pressed | Fill `Lerp(rest, T.Base, PressMix)`, drawn at `PressScale` |
  | Disabled | `interactable = false` (ColorTint `T.Disabled` takes the fill to about `T.ButtonOff`), label `T.Text.WithAlpha(0.4f)` (as `SetCardButtons` does) |
  | Primary | Fill `T.Primary`, label `T.OnAccent` as in the leave dialog's Save; hover uses `AccentHoverMix` |

- **Rows** (list rows) take `Ui.Clickable(row, ..., style: HoverStyle.Row)`: hover is the faint lightening and the 2 px
  left bar. **The keyboard cursor** on a row is `ArrowNav.Mark(ref marker, list, row, 2)`: the house gold frame, 2 px,
  hidden while the mouse is in use (KeyFrame). Hovering a row moves the cursor to it (as the shop's `_keys.Point`).
- **Glyphs:** only ones the type spec's fallback covers: `▼ ▲ ✓ · … ×`. Not `▾` (not in the covered list).
- **Cmd / Ctrl:** "Cmd" on macOS, "Ctrl" elsewhere, as the help line already picks (`DeckEditor.cs:1002`). Written
  `{cmd}` below.

---

## 1. The ban list menu

### 1.1 The label becomes a select box

Today `_banLabel` is plain text at `1080, 58, 278, 34` between `<` (1048) and `>` (1360). It becomes a clickable box in
the same place; the arrows don't move.

| Element | Box | Role / colour | Notes |
|---|---|---|---|
| Select box (the click target) | `1080, 58, 278, 34` | Fill `T.Well` (the input fields' fill: it reads as a field you open) | `Ui.Clickable(..., OpenBanMenu, style: HoverStyle.Button)` |
| Label text | `1090, 58, 238, 34` (in root) | Small 16, `T.TextBody`, MiddleLeft | Same rich text as today ("Ban list: TCG March 2011  (format until Mar 2012)" with the grey part at 14 in `T.TextDim`); `Ui.OneLine(_, 14)` keeps cutting with "…" as today. Width was 278, now 238 |
| Arrow glyph | `1330, 58, 24, 34` | Caption 14, `T.TextSoft`, MiddleCenter | `▼` closed, `▲` while the menu is open; `raycastTarget = false` |

States: **normal** as above; **hover** `UiHover` Button style on the Well fill; **open** (menu showing) 1 px outline
`T.Focus` round the box and the `▲` glyph; no disabled state (the arrows work in every opening, so does the menu).

Tooltip (`TipOnHover`, title "Ban list"): the label's full text when it is cut (as today), then always a last line
**"Click or press L to pick a list."**

Reword the free-play amber note (`DeckEditor.cs:2694`): "No ban list picked (No limits): only deck size and 3 copies are
checked. **Click Ban list above or press L to pick one.**"

### 1.2 The menu

A dropdown under the select box, right edge lined up with the `>` arrow.

| Element | Box | Role / colour | Notes |
|---|---|---|---|
| Click catcher | full screen `0, 0, 1920, 1080` | `T.Scrim.WithAlpha(0.001f)` (invisible, takes clicks) | A click on it closes the menu, no change. No dim: it's a dropdown, not a dialog |
| Panel | `950, 96, 440, H` | Fill `T.PanelDeep`; `Outline` `T.Focus` (the reading view's edge) | `H = min(44 + listHeight + 8, 900)`, so it ends at y 996 at most |
| Caption | in panel `16, 10, 220, 22` | Caption 14, `T.Caption`, MiddleLeft | **"BAN LISTS"** + `  {count}` in `T.TextDim` (count = rows that are lists) |
| Key hint | in panel `236, 10, 188, 22` | Caption 14, `T.TextDim`, MiddleRight | **"Enter pick · Esc close"** |
| Viewport | in panel `8, 40, 424, H - 48` | `RectMask2D`, `ScrollRect` (vertical, Clamped, sensitivity 40) | Invisible raycast image as in the deck browser |
| List content | width 424 | | Rows and headers stacked, laid out below |

**Order and groups** (top to bottom). Group headers are rows of their own; they can't be picked.

| # | Group header | Rows (in order) | Second text on each row |
|---|---|---|---|
| 1 | (none) | **No limits** (`Banlist.None`) | "size and copies only" |
| 2 | **THIS EVENT** (only when the opening brought a format-only list: `_formatOnly` not empty) | That list | "cards out by {Format.Pool}" when `Format.Pool` is set, else "" |
| 3 | **LATEST LISTS** | Lists named `yyyy.m Word` other than GOAT (from `vendor/LFLists`: 2026.10 TCG, OCG, Traditional, Worlds), and any mod list not caught below, in load order | TCG: "in play now"; OCG: "Japan and Asia"; Traditional: "no bans, only limits"; Worlds: "World Championship"; anything else: `DeckRules.MonthYear(Date)` or "" |
| 4 | **CLASSIC FORMATS** | Lists whose name has the word GOAT (2005.4 GOAT) | "fan format, 2005" |
| 5 | **TCG HISTORY** | Lists named `TCG <Month> <Year>`, **newest first** (by `Date`, then name) | "until {MonthYear(FormatEnd)}"; the newest: "in play now" |

Why this order: the list a player most often wants is the newest one or the one their deck is from; newest-first puts
today's lists on the first screen and the 2004-2008 lists a few PageDowns away, and one row per list (no year headers)
keeps 41 history rows to about 2 screens. The names already carry the month and year; the second text adds what the
name doesn't say (how long that format lasted, what the list is for).

**Header row:** `Box(list, 0, y, 424, 32)`; text `Box(header, 12, 8, 400, 22)`, Small 16, `Typography.Strong`,
`T.Gold`, LowerLeft, + `  <size=14><color=TextDim>{n}</color></size>` (the deck browser's folder heading). Step 34.
The first header has 8 px more above it (a gap under "No limits").

**List row:** `Box(list, 0, y, 424, 38)`, step 40 (2 px gap of panel showing between rows).

| Part | Box (in row) | Role / colour |
|---|---|---|
| Fill | whole row | `T.RowB`; the current list `T.RowSelected` |
| Current mark | `10, 0, 20, 38` | Small 16, `T.Good`, MiddleCenter: **"✓"** on the current list only |
| Name | `34, 0, 216, 38` | Body 18, `T.Text`, MiddleLeft, `Ui.OneLine(_, 16)` (a long mod list's name ends in "…", tooltip has it whole) |
| Second text | `254, 0, 160, 38` | Small 16, `T.TextMuted`, MiddleRight, `Ui.OneLine(_, 16)` |

Row states:

| State | Look |
|---|---|
| Normal | `RowB`, name `T.Text`, second `T.TextMuted` |
| Hover | `HoverStyle.Row` (lightening, 2 px left bar); moves the keyboard cursor here |
| Keyboard cursor | `ArrowNav.Mark` gold frame, border 2 |
| Current (the list in use) | `RowSelected` fill and the ✓ (it can also carry the cursor) |
| Pressed | Picks at once (no pressed look needed) |

**Opening:** the content is scrolled so the current row sits in the middle of the viewport (or as near as the ends
allow); the cursor starts on the current row.

**Keys** (all only while the menu is open; it takes the keys, `_keysTakenFrame`):

| Key / input | Does |
|---|---|
| Up / Down | Cursor one row up / down, skipping headers; stops at the ends (no wrap); scrolls to keep the cursor in view |
| Page Up / Page Down | Cursor 10 rows up / down (clamped) |
| Home / End | First / last row |
| Enter (or keypad Enter) | Picks the cursor's list, closes |
| Esc, L | Closes, no change |
| Mouse click on a row | Picks it, closes |
| Wheel | Scrolls the list (not the card text: the wheel guard sees the menu) |
| Click outside | Closes, no change |
| Controller | The virtual cursor and A click as with the mouse; B is Esc (via `BackOne`) |

**L** opens the menu from anywhere in the editor when no text field has the keyboard and no other overlay is open (it is
one of the overlays listed in spec section 2). Picking the list that's already current just closes.

**After a pick:** the label shows the new list (as the arrows do), the status line says **"Ban list: {name}."**, and in
free play the Save dot follows the spec's rule (dirty only when it differs from the list the deck opened under).

**Arrows:** `<` and `>` step through **the menu's order** (`>` = the next row down, `<` = the next row up, wrapping at
the ends, headers skipped), so the arrows and the menu never disagree. Today they step through load order (No limits,
2026.10 TCG, 2005.4 GOAT, 2026.10 OCG, ..., TCG April 2004 ... TCG October 2026), which a menu would expose as a jumble.
See "Spec notes" 1.

```
 [<][ Ban list: TCG March 2011  (format until Mar 2012)   ▲ ][>]
      ┌──────────────────────────────────────────────┐ x 950..1390, y 96
      │ BAN LISTS 47                Enter pick · Esc close
      │ ✓ No limits                 size and copies only │  RowSelected when current
      │ LATEST LISTS 4                                   │  gold header
      │   2026.10 TCG                        in play now │
      │   2026.10 OCG                     Japan and Asia │
      │   2026.10 Traditional       no bans, only limits │
      │   2026.10 Worlds              World Championship │
      │ CLASSIC FORMATS 1                                │
      │   2005.4 GOAT                   fan format, 2005 │
      │ TCG HISTORY 41                                   │
      │   TCG October 2026                   in play now │
      │   TCG September 2026              until Oct 2026 │
      │   ...                                            │
```

---

## 2. Where Save as… and Rename… live

Row 1 of the toolbar (y 10) is full from 410 to 1390: name field 410-660, Save 668-738, New 744-808, Delete 814-894,
Decks... 904-994, Copy 1000-1066, label field 1072-1264, Back 1270-1390. Two more buttons (about 90 px each) don't fit
without moving five others, and the spec keeps Copy as it is.

**Decision: a small "▼" menu on the end of the name field.** Rename and Save as are both about the deck's name, so they
open from the name. Nothing else on the row moves.

| Element | Box | Role / colour | Notes |
|---|---|---|---|
| Name field | `410, 10, 216, 40` (was 250 wide) | As today (Body 18, `FitName` shrinks to the floor) | 34 px narrower. `FitName` reads the rect, so it adapts |
| Name menu button | `628, 10, 32, 40` | Fill `T.Button`; glyph Small 16, `T.Text`: **"▼"** (▲ while open) | Button states as in section 0. Tooltip title "Deck name", body **"Save as… ({cmd}+Shift+S) or Rename… (F2)"** |
| Menu click catcher | full screen | `T.Scrim.WithAlpha(0.001f)` | Click closes |
| Menu panel | `410, 54, 300, 88` | Fill `T.PanelDeep`, `Outline` `T.Focus` | Over the Undo / Redo row and the status line while open |
| Item "Save as…" | in panel `4, 4, 292, 40` | Row fill `T.RowB`; text `14, 0, 170, 40` Body 18 `T.Text`; hint `184, 0, 98, 40` Caption 14 `T.TextMuted`, MiddleRight: **"{cmd}+Shift+S"** | Opens the name dialog in Save as mode |
| Item "Rename…" | in panel `4, 44, 292, 40` | Same; hint **"F2"** | Opens the name dialog in Rename mode |

Item states: normal; hover `HoverStyle.Row` (moves the cursor); keyboard cursor `ArrowNav.Mark` border 2; **disabled**
(Rename only): text `T.Text.WithAlpha(0.4f)`, hint hidden, no hover, click does nothing, tooltip says why:

- built-in deck: **"Built-in decks can't be renamed. Save as… makes your own copy."**
- a campaign deck opened outside the campaign: **"Rename campaign decks from the campaign."** (see Spec notes 4)

Menu keys: Up / Down, Enter (runs the cursor's item), Esc (closes). Opened by click on ▼ only.

**Shortcuts** (Shortcuts, `DeckEditor.Keys.cs`): **{cmd}+Shift+S** opens Save as… (test it before `{cmd}+S`, which today
matches first); **F2** opens Rename… (does nothing when Rename is disabled, and the status says the tooltip's reason).
Both are off while an overlay is open, as `{cmd}+S` is.

---

## 3. The name dialog (Save as… and Rename…)

Copies the leave dialog's look (`DeckEditor.Leave.cs:60-90`): full-screen scrim, centred `T.PanelDeep` panel, title in
Subhead Strong, right-aligned buttons with the accent on the action.

| Element | Box | Role / colour |
|---|---|---|
| Scrim | full screen | `T.Scrim.WithAlpha(0.7f)`; click = Cancel |
| Panel | `680, 410, 560, 260` (centred: `(1920-560)/2`, `(1080-260)/2`) | `T.PanelDeep` |
| Title | in panel `28, 24, 504, 34` | Subhead 22, `Typography.Strong`, `T.Text`, best fit 16-22 |
| Body line | in panel `28, 62, 504, 24` | Small 16, `T.TextSoft`, MiddleLeft |
| Input | in panel `28, 96, 504, 44` | `Ui.Input`, Body 18, fill `T.Well`; `characterLimit = 64` (SafeName's cap) |
| Message line | in panel `28, 146, 504, 24` | Small 16, MiddleLeft: errors in `T.Bad`, the name preview in `T.TextMuted`; empty otherwise |
| Buttons | in panel y `192`, h 40, right-aligned at x 532, 10 px apart | See below |

Words:

| | Save as… | Rename… |
|---|---|---|
| Title | **"Save as a new deck"** | **"Rename {name}"** |
| Body | **"{name} stays as it was saved. Name the new deck:"**; for a deck never saved: **"Name this deck:"** | **"Its cards stay the same. New name:"** |
| Placeholder | **"new deck name"** (AskHowToSave's) | **"deck name"** (the toolbar field's) |
| Starts with | AskHowToSave's suggestion ("{name} (new)", then "(2)", "(3)"...), all selected | The current name, all selected |
| Buttons (right to left) | **Cancel** (110) · **Save** (110, Primary) · campaign only: **Save & play it** (150) | **Cancel** (110) · **Rename** (120, Primary) |

Button boxes (in panel): Cancel `422, 192, 110, 40`; Save `302, 192, 110, 40`; Save & play it `142, 192, 150, 40`;
Rename `292, 192, 120, 40`.

Checks while typing (each keystroke), shown in the message line; the Primary button is **disabled** while one of the
first three holds:

| Case | Message (`T.Bad`) |
|---|---|
| Empty, or `SafeName` leaves nothing | **"Type a name with letters or numbers."** |
| `Clash(typed)` names another deck (ignoring case) | **"There's already a deck called {existing}."** (the existing deck's name as stored) |
| Rename to the same name | **"That's already its name."** |
| `SafeName(typed) != typed.Trim()` (and none of the above) | `T.TextMuted`: **"It will be saved as {safe}."** (button stays on) |

Rename of the same deck with only its capitals changed ("my deck" → "My Deck") is not a clash: `Clash` returns the deck
itself. The engineer handles the case-only move on macOS (Part E's `Rename`).

Keys: the input has the keyboard on open. **Enter** = the Primary button when it's enabled (nothing when disabled; the
message line already says why). **Esc** = Cancel. The focus keys, shortcuts and wheel are off under it (spec section 2's
gates); its input joins `DebugTextFields`.

After it:

| Result | Status line (`SetStatus`) |
|---|---|
| Save as | SaveAsNew's existing messages |
| Rename, saved deck | **"Renamed {old} to {new}."**; in the campaign when it's the campaign deck: **"Renamed {old} to {new}. It's still your campaign deck."** |
| Rename, never-saved deck | **"This deck is now called {new}. Save to keep it."** (sets the name only) |

The toolbar name field shows the new name at once (`ShowName`).

---

## 4. The question bar after editing the name and pressing Save

Same place and look as AskHowToSave: `Box(_root, 406, 92, 998, 40)`, fill `T.NoticeBar`, over the status line. It uses
the same `_savePrompt` slot, so Esc / `BackOne`, `CloseSavePrompt`, the leave dialog's "Choose how to save, then leave."
and the overlay gate all treat it like that bar.

| Element | Box (in bar) | Role / colour | Words |
|---|---|---|---|
| Question | `10, 0, 628, 40` | Small 16, `T.Text`, rich text, `Ui.OneLine(_, 16)` | **"Rename <b>{old}</b> to <b>{new}</b>, or save it as a new deck?"** Each name cut to fit with "…" first (the sentence stays whole); tooltip "Save" with the full sentence when cut |
| Rename | `648, 5, 100, 30` | Button, **Primary** | **"Rename"** |
| Save as new | `758, 5, 130, 30` | Button | **"Save as new"** |
| Cancel | `898, 5, 90, 30` | Button | **"Cancel"** |

Status line while it's open (under the bar, so in its tooltip only; as AskHowToSave does): **"Rename keeps one deck
under the new name. Save as new keeps {old} as it was and saves these cards as {new}."**

Keys: **Enter** = Rename (the Primary). **Esc** = Cancel. The bar must take the keys: `FocusInput`'s `blocked`
(`DeckEditor.Focus.cs:323`) doesn't list `_savePrompt` today, so Enter under AskHowToSave's bar can still reach the
focus keys (see Spec notes 7).

| Answer | Does | Status |
|---|---|---|
| Rename | Renames the file, then saves the cards under the new name (no second "replaces most" question) | "Renamed {old} to {new}." (+ " It's still your campaign deck." when it is) |
| Save as new | `SaveAsNew(new, play: false)` | Its existing messages |
| Cancel | Nothing saved; the name field keeps what was typed | (status cleared) |

A typed name that `Clash`es with **another** deck never shows the bar: the status says **"There's already a deck called
{existing}: pick another name."** in `T.Bad` and nothing is written (spec rule).

---

## 5. Find in packs

### 5.1 The buttons

**Reading view** (panel `330, 140, 1260, 800`): the action row at y 740 becomes, left to right:

| Button | Box (in panel) | Words | Shown |
|---|---|---|---|
| Find in packs | `650, 740, 140, 40` | **"Find in packs"** | Campaign only (hidden in free play) |
| Add to deck | `800, 740, 140, 40` | as today | always |
| Related cards | `950, 740, 140, 40` | as today | always |
| Close | `1100, 740, 130, 40` | as today | always |

It acts on the reading view's card (`info`), not `_selected`. The reading view stays open under the Find panel; closing
the panel returns to it.

**Left column: a third card-action row.** The column is full, so one row is added under the two card-action rows and
the deck-wide blocks below move down 38 px. The test result box gives the room (150 tall today, about 72 used by its
four lines).

| Element | Today | After |
|---|---|---|
| Add / To Side / Remove one | y 556 | unchanged |
| Mark starter / Related / ☆ Favorite | y 598 | unchanged |
| **Find in packs** | (new) | `20, 640, 174, 34`, **"Find in packs"**, campaign only |
| + Pass / − Pass group | `196, 642, 184, 28` (beside OPENING HAND) | group `200, 640, 180, 34`; buttons in it `0, 0, 87, 34` and `93, 0, 87, 34`; shown as today (campaign, a card the list limits) |
| OPENING HAND caption | `20, 646, 360, 24` | `20, 684, 360, 24` |
| Odds | `20, 672, 360, 92` | `20, 710, 360, 92` |
| TEST AGAINST A BOT caption | `20, 776, 360, 24` | `20, 814, 360, 24` |
| Opponent row (`<` label `>`) | y 804 | y 842 |
| Opponent deck row | y 840 | y 878 |
| Play 100 games / Cancel | y 878 | y 916 |
| Test result | `20, 920, 360, 150` | `20, 958, 360, 112` |

Why this and not a squeeze: the two rows above are already at their minimum widths (Label 20 labels like "Mark starter"
and "Remove one" would drop under the floor at four per row), and Ban Passes are an action on the selected card, so they
belong with the card buttons rather than beside the deck-wide OPENING HAND caption. Free play has no Find in packs and no
Passes, so row 3 is empty there: one layout for both modes (no relayout at Open), and the 38 px gap reads as the break
between card actions and deck-wide blocks.

Left-column button states: **hidden** in free play; **disabled** (section 0's look) with no card selected, as Mark starter
is (`SetCardButtons` gains it); **normal** otherwise, also for a card that's in no pack (the panel shows the empty state).
Tooltip title "Find in packs", body **"The packs on sale with this card, and your odds of pulling it. (P)"**.

**Key P:** opens the panel for the selected card; with none: status **"Pick a card first, then press P."** Not while a
text field has the keyboard; off under other overlays except the reading view (P there opens it for the read card).
P or Esc closes the panel.

### 5.2 The panel

A modal over the editor (and over the reading view when opened from it), sized to its list like the deck browser:
width 1000 at x 460, height `H = clamp(listTop + listHeight + 104, 440, 960)`, centred: `y = (1080 - H) / 2`.

| Element | Box (in panel) | Role / colour | Words |
|---|---|---|---|
| Scrim | full screen | `T.Scrim.WithAlpha(0.75f)` (the reading view's); click = Close | |
| Panel | `460, y, 1000, H` | `T.PanelDeep`, `Outline` `T.Focus` | |
| Caption | `28, 22, 600, 20` | Caption 14, `T.Caption` | **"FIND IN PACKS"** |
| Card name | `28, 42, 640, 40` | Heading 26, `Typography.Strong`, `T.Text`, `Ui.OneLine(_, 16)` | The card's name |
| DP caption | `680, 22, 292, 20` | Caption 14, `T.Caption`, MiddleRight | **"DUEL POINTS"** |
| DP balance | `680, 42, 292, 40` | Heading 26, `T.Gold`, `Typography.Counter`, MiddleRight | **"{Dp:N0} DP"**; refreshed after each buy |
| Own line | `28, 92, 944, 26` | Body 18, `T.TextSoft`, rich text | own 0: **"<color=Bad>You don't own it yet.</color>"**; own 1-2: **"You own <b>{n}</b>."**; own 3: **"You own <b>3</b>."** |
| 4th-copy note (own ≥ 3 only) | box `28, 124, 944, 44`, fill `T.Inset`; text `14, 0, 916, 44` in it | Small 16, `T.TextSoft`, MiddleLeft, wraps to 2 lines | **"A 4th copy is kept only if it's better; the extra sells back for up to half the pack's price."** |
| Divider | `28, listTop - 8, 944, 1` | `T.Divider` | |
| Viewport | `20, listTop, 960, H - listTop - 104` | `RectMask2D`, `ScrollRect` (vertical, Clamped, sensitivity 40) | `listTop` = 176 with the note, 132 without |
| Message line | `28, H - 96, 944, 24` | Small 16, MiddleCenter, `T.TextSoft` (errors `T.Bad`, a pull `T.Good`) | See 5.4 |
| Key hint | `28, H - 54, 380, 22` | Caption 14, `T.TextDim`, MiddleLeft | **"Up/Down choose · Enter buy · Esc close"** |
| Close | `445, H - 64, 110, 44` | Button | **"Close"** |

List content: rows are `Box(list, 10, y, 940, h)`.

**Section headers** (the deck browser's): `Box(list, 10, y, 940, 32)`, text `4, 6, 900, 26`, Small 16 Strong `T.Gold`,
+ count in `T.TextDim` at 14. Step 36. **"ON SALE NOW  {n}"** before the on-sale rows; **"NOT ON SALE YET  {n}"** before
the locked and later rows. A section with no rows has no header.

**On-sale row.** Height `h = 48 + 24 × k` (k = rarities the card comes at in the pack, 1-3: 72, 96, 120). Step `h + 4`.

| Part | Box (in row) | Role / colour | Words |
|---|---|---|---|
| Fill | whole row | `T.RowA` / `T.RowB` by index (the shop's) | |
| Name line | `16, 8, 590, 28` | Body 18, `T.Text`, MiddleLeft, rich text, `Ui.OneLine(_, 16)` | **"{set name}"** + `  <size=16><color=TextMuted>{tag}</color></size>`: real booster **"{code} · {year}"** ("LOB · 2002"); house pack **"House Pack"**; import **"<color=Import>OCG import</color>"** (the shop's words) |
| Odds lines (one per rarity, rarest first) | `16, 38 + 24 × i, 590, 22` | Small 16, `T.TextBody`, rich text | **"{CardFoil.ColoredName(rarity)} · {CardOdds.Text}"**, e.g. "Ultra Rare · 1 in 54 packs", "Common · about 1.3 a pack" |
| Price | `620, 0, 150, h` | Body 18, `T.Gold`, `Typography.Counter`, MiddleRight | **"{Price:N0} DP"**; `T.Bad` when you can't afford it |
| Buy | `790, (h - 40) / 2, 130, 40` | Button | **"Buy"** |

Buy states: **normal** `T.Button`; **on the cursor's row** Primary (`T.Primary`, label `T.OnAccent`: it shows what Enter
buys; one red button at a time); **hover** as section 0 (hovering the row moves the cursor, so the hovered Buy is the red
one); **disabled** when `Dp < Price`: section 0's disabled look, price in `T.Bad`, tooltip **"Not enough DP: this pack
costs {price} DP, you have {dp}."**

**Greyed row** (Locked, Later). Same height rule and boxes, no price, no Buy:

| Part | Look |
|---|---|
| Fill | `T.RowA` / `T.RowB` by index |
| Name line | `T.TextDim` (the shop's locked rows); tag `T.TextDim` |
| Odds lines | `T.TextDim`, rarity names plain (not coloured) |
| Where the price and Buy go | `Box(row, 600, 0, 320, h)`, Small 16, MiddleRight: Locked **"<color=Warn>Arrives at level {OpensAtLevel}</color>"**; Later **"On sale from {OnSaleFrom}"** in `T.TextDim` |
| On the keyboard cursor | text moves up to `T.TextQuiet` so it keeps 4.5:1 under the gold frame's row |

**Empty state** (no on-sale rows): in place of the ON SALE NOW section, `Box(list, 10, y, 940, 96)`:

- `0, 18, 940, 30`, Body 18, `T.TextSoft`, MiddleCenter: **"No pack on sale has this card."**
- `0, 52, 940, 24`, Small 16, `T.TextFaint`, MiddleCenter: **"New packs arrive as you level up. The Card Trader may have it too."**

Then the NOT ON SALE YET section if it has rows. With no rows at all the panel is the 440 minimum.

```
┌─ x 460, 1000 wide ───────────────────────────────────────────────────────────┐
│ FIND IN PACKS                                                    DUEL POINTS │
│ Dark Magician                                                       1,250 DP │
│ You own 3.                                                                   │
│ ┌ A 4th copy is kept only if it's better; the extra sells back for up to ... ┐
│ ─────────────────────────────────────────────────────────────────────────── │
│ ON SALE NOW 2                                                                │
│ ▌Legend of Blue Eyes White Dragon  LOB · 2002            150 DP   [  Buy  ]  │
│ ▌  Ultra Rare · 1 in 54 packs                                                │
│ ▌Gus's Spellcasters  House Pack                          120 DP   [  Buy  ]  │
│ ▌  Super Rare · 1 in 9 packs                                                 │
│ ▌  Common · 1 in 3 packs                                                     │
│ NOT ON SALE YET 1                                                            │
│ ▌Dark Legends  DLG1 · 2009                              On sale from 2009    │
│ ▌  Ultra Rare · 1 in 12 packs                                                │
│                                                                              │
│                       You pulled Dark Magician! You own 3 now.               │
│ Up/Down choose · Enter buy · Esc close        [ Close ]                      │
└──────────────────────────────────────────────────────────────────────────────┘
```
(Names and numbers in the sketch are placeholders.)

### 5.3 Keys and pointer

| Input | Does |
|---|---|
| Up / Down | Cursor to the previous / next row (headers and the empty state skipped; greyed rows included, so they can be read); scrolls to keep it in view; starts on the first on-sale row (or the first row) |
| Page Up / Page Down | Cursor 5 rows |
| Enter | Buy on the cursor's row (5.4); on a greyed row, the message line: Locked **"Not on sale yet: it arrives at level {n}."**, Later **"Not on sale yet: it goes on sale in {year}."** |
| Esc, P, click on the scrim | Close (back to the reading view if it was open under it) |
| Click a row | Moves the cursor there (nothing bought) |
| Click Buy | Buy that row's pack (5.4) |
| Wheel | Scrolls the list |
| Controller | Virtual cursor and A as the mouse; B closes (`BackOne`, the panel before the reading view) |

### 5.4 Buying

1. **Confirm.** `BuyAndOpenOver` asks with the shop's KeyConfirm (760 x 240, gold edge; Heading question, `Buy  (Enter)`
   Primary and `Cancel  (Esc)`), the shop's own words: **"Buy a pack of <b>{set}</b> for {price} DP?"** It sits on the
   shop's canvas (order 14), above the panel.
2. **Short of DP** (a race with the disabled state, or Enter on a disabled row): no confirm; the message line in `T.Bad`:
   **"Not enough DP: a pack costs {price} DP, you have {dp}. Win campaign duels for more."** (the shop's words).
3. **Opening:** the shop's pack opening over the editor (flip, Reveal all, Another, Done), unchanged.
4. **After Done:** the panel stays open and refreshes (DP, own line, the note, every Buy's state); the cursor stays on
   the same row. The message line compares the card's copies before and after:
   - more copies: `T.Good` **"You pulled {card}! You own {after} now."**
   - none: `T.TextSoft` **"No {card} this time. You own {after}."**

   The editor's ownership (grids, detail, reading view under the panel) refreshes too (spec).

---

## 6. Overlay order (top first) for Esc / B and the key gates

Leave dialog → name dialog → shop confirm / opening (shop canvas) → name menu / ban list menu → Find in packs panel →
the question bar or AskHowToSave bar → reading view → deck list → test hand → More panel → Back. Every new one joins
`Shortcuts`' overlay gate, `BackOne`, `FocusInput`'s `blocked`, the wheel guard and the Open/Close cleanup (spec 2).

---

## 7. Spec notes (where I think the spec or brief should change)

1. **Arrow order.** The spec keeps `<` `>` (decision 5) but doesn't say their order. With a newest-first menu, today's
   load order (No limits, 2026.10 TCG, GOAT, OCG, ..., then TCG April 2004 up to October 2026) would disagree with it.
   Recommended: the arrows step through the menu's order (`>` down a row). Owner decision; the fallback is today's order.
2. **"2026.10 TCG" and "TCG October 2026" both appear** (vendor copy and history copy, probably the same list), both
   "in play now". Out of this bundle's scope; worth a ticket to show one.
3. **Words for greyed rows:** the brief says "Opens at level 14" and "On sale from 2009"; the shop already says
   **"Arrives at level 14"** for the same rows (`ShopScreen.cs:458`), so the panel uses the shop's words. Same for
   "House Pack" and "OCG import" (brief: "House pack" / "Import").
4. **Rename of a campaign deck opened in free play** isn't covered. Renaming it there would leave `profile.Deck`
   pointing at the old name (`Renamed` is wired in the campaign only). Disabled with a reason (section 2).
5. **Save as… in the campaign** gets "Save & play it", like the bar it comes from (AskHowToSave has "Save new & play it").
   The spec says `SaveAsNew(typed, play: false)` only; drop the button if the owner doesn't want it.
6. **Both questions at once:** when the name was edited *and* most cards changed, the spec doesn't say which question
   comes first. Designed: the rename question wins; Rename then saves without a second question (the player chose one
   deck), Save as new keeps the old deck, so nothing is lost either way.
7. **Enter under AskHowToSave's bar** may reach the focus keys today: `FocusInput`'s `blocked`
   (`DeckEditor.Focus.cs:323`) lists `_reading`, `_browser` and `_leaveDialog` but not `_savePrompt`. PLAUSIBLE, not
   run. The new question bar gives Enter to Rename, so it must be blocked there; worth fixing for both bars.
8. **The 4th-copy note:** the brief's wording starts "You have 3." right under "You own 3."; the panel drops the repeat
   and keeps the rest word for word.
9. **Text floor:** the code's floor is 14 (`UiTheme.Floor`), the brief says 15. Everything new here is Small 16 or larger
   except small-caps captions and key hints at Caption 14.
10. **Key letters:** L and P are free today (the editor has no single-letter shortcuts). The help line (`DeckEditor.cs:1004`)
    is full at three Caption lines, so the keys go in tooltips and the panels' own hint lines, not in the help.

## 8. Owner decisions (defaults chosen; say if any should change)

1. **The arrows follow the menu's order** (newest first, grouped). Recommended. Alternative: today's load order.
2. **Save as… and Rename… sit in a "▼" menu on the end of the name field** (the field 34 px narrower, nothing else
   moves), with {cmd}+Shift+S and F2. Recommended. Alternative: two buttons, which means moving New, Delete, Decks...,
   Copy and narrowing the label field.
3. **The left column gets a third card-action row** (Find in packs, with the Ban Pass buttons moved beside it); the
   blocks below move down 38 px and the test result box goes from 150 to 112 tall. Recommended.
4. **"Save & play it" in the campaign's Save as… dialog.** Recommended (matches the existing bar).
5. **Greyed rows use the shop's words** ("Arrives at level 14", "House Pack", "OCG import"). Recommended.
6. **Rename is disabled for a campaign deck opened outside the campaign.** Recommended.
