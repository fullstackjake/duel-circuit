# Deck editor redesign, stages 1 and 2 (spec, 2026-12-11)

JAK-86 (parent), JAK-87 (stage 1, the top bar), JAK-88 (stage 2, layout and legibility). A build-ready spec: no code
changed. All sizes are on the 1920x1080 reference canvas unless a line says "px at 720" (x 0.667) or "px at 1280x800"
(the Steam Deck: the same 0.667 scale, the layout letterboxed between two 40 px bars).

**Status (2026-12-11):** stage 1 (JAK-87) and stage 2 (JAK-88) are built and checked in the app: see "As built" at the end. Check counts for stage 2: see "As built".

## 0. Sources

| Source | Read? | Notes |
|---|---|---|
| `CLAUDE.md` | yes | Pipeline, owner rules, house style. |
| Linear JAK-86, JAK-87, JAK-88 | yes (Linear tool) | The texts match the brief. |
| Design boards, claude.ai artifact `F95pf44DtU9Nrepos9mpnr` | yes | A Design canvas: `project/canvas.json`, `Main.dc.html` (board 1, the proposed editor, 1600x900), `TopBar.dc.html` (board 2, the bar now and proposed, 1600x470). Board 3 (`Campaign.dc.html`, stage 3+) not read: out of scope. Read as design data only. The boards are drawn at 1600 wide in CSS px, not the 1920 canvas, and are "a direction, not pixel-exact" (JAK-86). |
| `DECK-EDITOR-UX-REVIEW-2026-11-19.md`, `EDITOR-QUICK-FIXES-SPEC-2026-11-20.md`, `EDITOR-CLICK-FOCUS-SPEC-2026-11-19.md`, `EDITOR-BUNDLE-UI-2026-11-28.md`, `UI-THEME.md`, `TYPE-AND-FONTS-SPEC-2026-11-21.md` | headings and the parts this spec touches | Type scale section 1 and its owner decisions; bundle UI sections 1 (ban menu) and 2 (name menu). |
| `PICKERS-CONTROLLER-SPEC-2026-12-03.md` | E.9, H decision 8 (amended JAK-97), M (C3 as built), P (C4c as built) | Keys, zones, the panel stack, gold means "you can act". |
| Code (working tree, with the staged controller change) | `DeckEditor*.cs` (15 files, 9,848 lines), `UiTheme.cs`, `Icons.cs`, `CardDetail.cs`, `CardFace.cs`, `ControllerSupport.cs`, `InputMode.cs`, `FxSettings.cs`, the editor checks | Line numbers below are from 2026-12-11. |
| Fonts | cmap of `unity/Assets/Resources/GameFonts/*.ttf` read directly | See 3.7. |
| Screenshots | `build/qa-marker/shots/editor-framemarker-1920x1080.png`, `keyboard-editor-1280x800.png` | The current look. |

Where the boards and the code disagree, this spec says so in place and picks one. Three places:
the bar's rows (3.1), where the ban list box goes (3.1), and the size of the larger deck tiles (4.1).

## 1. What the player gets

**Stage 1, the top bar.**

- Save is the one bright blue button on the bar. When the deck has changes not saved, the words "● Unsaved" sit right
  beside it, not only a dot.
- The other buttons come in coloured groups, each with its own icon: **Your decks** (New, Decks…, Copy) blue, **Check
  this deck** (Sort, Test hand) teal, **Build for me** (Recipe, Build around card, Auto-fix) violet, **Everything else**
  (Undo, Redo, Import / Export, Back) grey, and **Clear deck** in a red outline at the far end of the second row.
- A gap between groups. You find Recipe by its colour and icon, not by reading every label.
- Every button is in the same place in free play and the campaign. Buttons that only work in the campaign show dimmed
  in free play, with a tooltip saying why.
- Import, Import .ydk and Export become one **Import / Export** menu.
- Delete, Rename and the label / folder box move into the deck name's ▼ menu. Delete asks a real question first.
- Build is called **Build around card**. It and Auto-fix get tooltips like Recipe's.
- The `<` `>` arrows beside the ban list go; the ban list box and its menu stay.
- Keyboard, mouse and controller reach everything they reach today.

**Stage 2, layout and legibility.**

1. A deck of 48 cards or fewer shows larger tiles, 12 to a row. Above 48 the tiles go back to today's size, 15 to a row.
2. The Main header says whether the deck is legal: "40 of 40 to 60 · Legal", or "2 problems ▼" that jumps to them.
3. The card on the left shows its whole text in most cases. The opening-hand block shows only when you have marked
   starters.
4. No text on this screen is smaller than 18 (12 px at 720, up from 9.3 px). Reading text follows Settings > Card text
   size.
5. The help lines under the results are full contrast.
6. Colours mean one thing each: gold is only the controller's diamond; a starter wears a white corner star; a card
   already in your deck shows its count, not a gold frame; red is only errors and removing cards; blue is the main
   action.
7. Deck tiles carry a kind letter (M, S, T, E). Limit badges are bigger, dark on amber; Forbidden is a red circle.
8. In the campaign the line under a result says "own 2"; the condition is in the left panel.
9. Each thing is said once: a card change shows in the change message, a lasting note on the status line. Save says
   "Saved Aster Burn."
10. The bot test's Cancel shows only while games run.
11. Every button, chip and arrow is at least 24 px tall at 720. The five filter pickers show ▼. Role chips are neutral
    until switched on.
12. Only the hints for what you used last show: mouse and keyboard help, or the controller's line.
13. Save's question bar no longer covers the Main header. The ban list menu lists the current list once. The Monster
    Levels chart has a key.

## 2. Today, measured from the code

### 2.1 The top bar (`DeckEditor.BuildToolbar`, `DeckEditor.cs:870-920`)

Focus keys are the Highlight style's: `t:` plus the item's centre in 8 px steps (`DeckEditor.Pad.cs:363-376`,
`PlaceKey`), or `t:field:<placeholder>` for a text field. Banker's rounding (`Mathf.RoundToInt`). Keys are as
measured at 16:9; at 1280x800 `Letterbox` may shift the y part (not checked).

| Control | x | y | w | h | Mode | Key(s) | Focus key | Built at |
|---|---|---|---|---|---|---|---|---|
| deck name field | 410 | 10 | 216 | 40 | both | type; F2 rename | `t:field:deck name` | `DeckEditor.cs:872` |
| ▼ (name menu: Save as…, Rename…) | 628 | 10 | 32 | 40 | both | Ctrl/Cmd+Shift+S, F2 | `t:80,4` | `DeckEditor.Names.cs:61` |
| Save (with a 10 px Warn dot, `Leave.cs:25-38`) | 668 | 10 | 70 | 40 | both | Ctrl/Cmd+S | `t:88,4` | `DeckEditor.cs:875` |
| New | 744 | 10 | 64 | 40 | both | | `t:97,4` | `DeckEditor.cs:876` |
| Delete (two clicks via the status line, `DeckEditor.cs:2238-2250`) | 814 | 10 | 80 | 40 | both | | `t:107,4` | `DeckEditor.cs:877` |
| Decks... | 904 | 10 | 90 | 40 | both | | `t:119,4` | `DeckEditor.cs:878` |
| Copy | 1000 | 10 | 66 | 40 | both | | `t:129,4` | `DeckEditor.cs:879` |
| label / folder field | 1072 | 10 | 192 | 40 | both | type | `t:field:label / folder` | `DeckEditor.cs:880` |
| Back | 1270 | 10 | 120 | 40 | both | Esc, pad B | `t:166,4` | `DeckEditor.cs:883` |
| Undo | 410 | 58 | 58 | 34 | both | Ctrl/Cmd+Z | `t:55,9` | `DeckEditor.cs:885` |
| Redo | 474 | 58 | 58 | 34 | both | Ctrl/Cmd+Y, Ctrl/Cmd+Shift+Z | `t:63,9` | `DeckEditor.cs:886` |
| Sort | 538 | 58 | 54 | 34 | both | | `t:71,9` | `DeckEditor.cs:887` |
| Clear | 598 | 58 | 56 | 34 | both | | `t:78,9` | `DeckEditor.cs:888` |
| Test hand | 660 | 58 | 86 | 34 | both | | `t:88,9` | `DeckEditor.cs:889` |
| Import (clipboard) | 752 | 58 | 66 | 34 | free | | `t:98,9` | `DeckEditor.cs:893` |
| Import .ydk | 822 | 58 | 100 | 34 | free | | `t:109,9` | `DeckEditor.cs:894` |
| Export | 926 | 58 | 62 | 34 | free | | `t:120,9` | `DeckEditor.cs:895` |
| Auto-fix | 752 | 58 | 62 | 34 | campaign | | `t:98,9` | `DeckEditor.cs:906` |
| Build | 818 | 58 | 54 | 34 | campaign | | `t:106,9` | `DeckEditor.cs:907` |
| Recipe | 876 | 58 | 62 | 34 | campaign | R | `t:113,9` | `DeckEditor.cs:900` |
| Import .ydk | 942 | 58 | 100 | 34 | campaign | | `t:124,9` | `DeckEditor.cs:909` |
| `<` (ban list back) | 1048 | 58 | 30 | 34 | both | | `t:133,9` | `DeckEditor.cs:911` |
| Ban list select box | 1080 | 58 | 278 | 34 | both | L | `t:152,9` | `DeckEditor.BanMenu.cs:139` |
| `>` (ban list on) | 1360 | 58 | 30 | 34 | both | | `t:172,9` | `DeckEditor.cs:913` |
| status line (not a target) | 410 | 98 | 980 | 26 | both | | | `DeckEditor.cs:914` |

Facts that matter for the build:

- 17 buttons, two fields, one select box, all `T.Button` grey (`DeckEditor.cs:760-775`, `Button()`), labels at Label 20
  shrinking to `UiTheme.Floor` 14.
- Free play and campaign swap `_freeTools` / `_campaignTools` (`DeckEditor.cs:374-375`). Import .ydk sits at x 822 in
  one and x 942 in the other. **Two different buttons share the key `t:98,9`** (Import in free play, Auto-fix in the
  campaign).
- Row 2 targets are 34 tall: 22.7 px at 720, under the 24 px minimum. The arrows are 30x34: 20x22.7 px.
- The top zone is "centre y < 126" (`DeckEditor.Pad.cs:349`).
- Save's question bars cover y 92 to 132: the rename bar (`DeckEditor.Names.cs:344`), the save-as bar
  (`DeckEditor.cs:2129`), the recovery bar (`DeckEditor.cs:2739`, 34 tall). The Main header is at y 126: covered.

### 2.2 The deck grid (`DeckEditor.cs:2967-3003`, `Grid`)

- Tile `DeckCard` = 62x90 (`DeckEditor.cs:32`). `perRow = 15` (`:2969`), x = 410 + (i % 15) x 66, y = top +
  (i / 15) x 96 (`:2975-2976`). Last column ends at 410 + 14 x 66 + 62 = 1396.
- Main: top 152, 4 rows (ends 152 + 3 x 96 + 90 = 530). Extra: top 564, 1 row. Side: top 688, 1 row
  (`:2920-2922`). A card past 15 in Extra or Side is not drawn.
- Drop zones (`DeckEditor.cs:926-928`): Main 406,148,998x390; Extra 406,560,998x100; Side 406,684,998x100.
- Headers: Main y 126, Extra 538, Side 662, each 980x22 at 15 (`:929-931`). `HeaderTop` repeats them
  (`DeckEditor.Feedback.cs:191`).
- 15 per row is also hard-coded as `DeckPerRow = 15` (`DeckEditor.Focus.cs:421`), used by `DeckStep`
  (`Focus.cs:450-466`), by the pad's moves (`DeckEditor.Pad.cs:619`) and by its landing rule (`Pad.cs:793-796`).
- Tile overlays: limit / problem badge 20x20 top-left (`DeckEditor.cs:3062-3071`), white text, amber `#E3A21A` (2.2:1)
  or red `#D9433F`; a Ban Pass "P" in gold `#C9A227` (`:2993`); the copy-pick chip 18x18 top-right
  (`DeckEditor.Copies.cs:166-179`). Starters get `CardView.Create(... highlight: true)` (a gold frame, `:2984`).
- At 720 a tile is 41x60 px. Plain faces show the name alone under 52 px on screen (`CardFace.cs:17-19`).

### 2.3 The left panel (`DeckEditor.BuildDetail`, `DeckEditor.cs:782-868`)

| Block | y | h | Notes |
|---|---|---|---|
| Card (`CardDetail`) | 20 | 420 | Art min(200, 0.42 x 420 = 176); text box from about y 282 to the bottom, about 130 px, cut with "▼ more" (`CardDetail.cs:553-595`). Card text `FxSettings.Scaled(16)` (`CardDetail.cs:316`). |
| Versions (ART `<` label `>`, CARD TEXT switch) | 446 | 50 | Only for cards with several arts or texts. Arrows 26x28 (17x19 px at 720). |
| Detail block ("In deck: 3 · …") | 500 | 52 | Caption-sized best fit; takes 446-552 when versions are hidden (`FitDetail`, `:3634`). |
| Add / To Side / Remove one | 556 | 34 | |
| Mark starter / Related / ☆ Favorite | 598 | 34 | |
| Find in packs / Copies / + Pass / − Pass | 640 | 34 | Campaign only (`FindPacks.cs:54`, `Copies.cs:59`, `:847-851`). |
| OPENING HAND caption + odds | 684 / 710 | 24 / 92 | Always shown; with no starters it shows how-to text (`ShowOdds`, `:3469-3480`). |
| TEST AGAINST A BOT + two select boxes | 814 / 842 / 878 | 24 / 30 / 30 | |
| Play 100 games / Cancel | 916 | 34 | Cancel always shown (`:865`). |
| Test result | 958 | 112 | 4 lines. |

Empty space: with versions hidden and a short detail, y 446 to 500 sits empty under the card (about 54 px), and the
card text above it is cut.

### 2.4 Middle column below the grids, and the search column

- Charts 410,792,980x112 (`DeckEditor.cs:933`; drawn `:3009-3050`; level labels at 11 and 12, below the floor, set by
  `Label()`'s role mapping to 14).
- Problems block 410,912,980x160 at 14 (`:935`), links over it (`:938`, `DeckEditor.Feedback.cs:515-555`). Order:
  story, Ban Passes, analysis, problems, text notes (`:2928-2955`).
- The controller hint strip is a screen overlay along the bottom (`ControllerSupport.PlaceLegend`, span 410 to 1390 from
  `DeckEditor.Pad.cs:961-968`): about y 1046 to 1078 at 16:9; in the bottom bar at 1280x800.
- Search column: box 1410,10; chips 97x26 at y 56 and 86 (`:963`); pickers 85x28 at y 118 (`:982`); count, active row,
  scope at y 152, 26 tall; results 1410,184,500x750 (5x5, `ResultCard` 88x128, pitch 100x150); Prev / Next y 940, 32
  tall; help 1410,980,500x90 at 14 in `T.Caption` x 0.55 alpha = `#595D65` on `#1A1F2B`, **2.49:1** (`:1042-1047`).
- Change message ("pill") 296x24 at x 1094 on the section's header (`DeckEditor.Feedback.cs:230`); its Undo 56x20.

## 3. Stage 1: the top bar

### 3.1 Decisions on the shape

- **Two rows.** One row cannot hold it: the 15 controls at their smallest legible width (icon 18 + label at 18 +
  padding) need about 1,490 px; the middle column is 980 (x 410 to 1390). The boards also draw two rows.
- **Rows by job, not by the board's exact split.** The board puts Back on row 1 and Undo, Redo, Import / Export and the
  ban list on row 2. That row 2 needs about 1,110 px with the ban list box at 200: it does not fit. This spec moves
  Import / Export to row 1 (beside the deck's other file work) and the ban list box to the line under the bar, beside the
  status line (the "context row"). Owner decision 4.
- Group colours and words are the board's. Save's blue is darkened from the board's `#2F6FE4` (white text 4.65:1) to
  `#2563EB` (5.17:1; 4.86:1 under the hover tint) so it keeps AA when lit.

### 3.2 The new bar

Every button: height 40; icon 18x18 at x 10, centred; label from x 34 to w − 10, Label role 20 best-fitting down to 18,
left-aligned; the button's `RectTransform.name` is `#<id>` (the pad key, 6.2). Gaps: 4 inside a group, 12 to 16
between groups.

Row 1, y 10:

| Id | Group | Label | Icon | x | w | Fill | Label colour | Icon colour | Key | Tooltip (title / body) |
|---|---|---|---|---|---|---|---|---|---|---|
| (field) | | deck name | | 410 | 200 | `T.Inset` (as today) | | | type, F2 | |
| `namemenu` | Everything else | ▼ | glyph ▼ (Noto) | 612 | 36 | `T.Button` | `T.Text` | | Ctrl/Cmd+Shift+S, F2 | "Deck" / "Save as… (Cmd+Shift+S), Rename… (F2), Label / folder…, Delete deck…" |
| `save` | Save | Save | `bar-save` | 656 | 78 | **`#2563EB`** | `#FFFFFF` | `#FFFFFF` | Ctrl/Cmd+S | "Save" / "Save this deck (Cmd+S)." + dirty: "\nIt has changes you haven't saved." + built-in: "\nBuilt-in decks are read-only: Save makes your own copy." |
| (label) | | ● Unsaved | | 738 | 80 | none | Warn `#E3A21A` (8.1:1 on Base) | | | not a target |
| `new` | Your decks | New | `bar-new` | 830 | 74 | `#22355C` | `#E8ECF4` (10.2:1) | `#8FB8FF` (6.0:1) | | "New" / "Start an empty deck. Asks first if this one has unsaved changes." |
| `decks` | Your decks | Decks… | `bar-decks` | 908 | 94 | `#22355C` | `#E8ECF4` | `#8FB8FF` | | "Decks" / "Open one of your decks, grouped by label." |
| `copy` | Your decks | Copy | `bar-copy` | 1006 | 82 | `#22355C` | `#E8ECF4` | `#8FB8FF` | | "Copy" / "Save a copy of this deck and keep working on the copy. The original stays as it was." |
| `files` | Everything else | Import / Export ▼ | `bar-files` | 1104 | 168 | `T.Button` | `T.Text` | `T.TextSoft` (8.4:1) | | "Import / Export" / "Bring a deck in from the clipboard or a .ydk file, or copy this one as a YDKE link." |
| `back` | Everything else | Back | `bar-back` | 1310 | 80 | `T.Button` | `T.Text` | `T.TextSoft` | Esc, pad B | "Back" / "Leave the editor (Esc). Asks first if there are unsaved changes." |

Row 2, y 56:

| Id | Group | Label | Icon | x | w | Fill | Label | Icon | Key | Tooltip (title / body) |
|---|---|---|---|---|---|---|---|---|---|---|
| `undo` | Everything else | Undo | `bar-undo` | 410 | 80 | `T.Button` | `T.Text` | `T.TextSoft` | Ctrl/Cmd+Z | "Undo" / "Undo the last change (Cmd+Z)." |
| `redo` | Everything else | Redo | `bar-redo` | 494 | 80 | `T.Button` | `T.Text` | `T.TextSoft` | Ctrl/Cmd+Y | "Redo" / "Redo what Undo took back (Cmd+Y)." |
| `sort` | Check this deck | Sort | `bar-sort` | 590 | 76 | `#17524D` | `#FFFFFF` (8.9:1) | `#8FE8DA` (6.3:1) | | "Sort" / "Sort Main, Extra and Side: monsters, then Spells, then Traps." |
| `hand` | Check this deck | Test hand | `hand` (exists) | 670 | 114 | `#17524D` | `#FFFFFF` | `#8FE8DA` | | "Test hand" / "Draw a random opening hand from this deck." |
| `recipe` | Build for me | Recipe | `bar-recipe` | 800 | 94 | `#4A3A82` | `#FFFFFF` (9.5:1) | `#D6C8FF` (6.1:1) | R | today's words (`DeckEditor.cs:902-903`) |
| `build` | Build for me | Build around card | `bar-build` | 898 | 180 | `#4A3A82` | `#FFFFFF` | `#D6C8FF` | | "Build around card" / "Build a whole deck from the cards you own, around the card on the left (Undo reverts). A full, legal deck asks first." |
| `autofix` | Build for me | Auto-fix | `bar-autofix` | 1082 | 102 | `#4A3A82` | `#FFFFFF` | `#D6C8FF` | | "Auto-fix" / "Make this deck legal under the picked ban list with cards you own: what breaks the list goes, owned cards fill the gaps (Undo reverts)." |
| `clear` | Removes cards | Clear deck | `cancel` (exists) | 1268 | 122 | none (Base shows) | `#FFB3AE` (10.6:1) | `#FFB3AE` | | "Clear deck" / "Take every card out of Main, Extra and Side. Undo brings them back." |

Context row, y 100, h 36: the status line `Text` at 410,100,690x36 (one line, Small 18, cut with "…" and a tooltip as
today), and the ban list select box at **1110,100,280x36** (inside: label 10,0,238x36; ▼ 250,0,24x36). Key `t:banlist`.

**Clear deck's outline**: `FrameGraphic.Make("Edge", rt, 0, 2, #F08A84)` (7.5:1 against Base). No fill.

**Free play and campaign.** Same slots in both. In free play `recipe`, `build`, `autofix` are shown with
`interactable = false`, label and icon at 40% alpha (as `SetCardButtons`, `DeckEditor.cs:82-91`), and the tooltip body
is replaced by: Recipe "Campaign only: Recipe builds a deck from one of your recipes, from the cards you own.", Build
"Campaign only: it builds from the cards you own.", Auto-fix "Campaign only: it fixes the deck with cards you own."
Disabled buttons are not pad items (`PadFind` skips non-interactable Selectables, `Pad.cs:319`). Owner decision 6.

**Fit at 1280x720 and 1280x800.** The smallest target is `namemenu` 36x40: 24x26.7 px. All others are 40 tall
(26.7 px) and at least 74 wide (49 px). The longest label, "Build around card", needs about 136 at Label 20 and 122 at
18 (Barlow Condensed SemiBold, about 8 px a character at 20); its box is 180 − 44 = 136. If the builder's measure shows it
cut at 20, best fit takes it to 18-19; it may not go under 18. Row 1 ends at 1390, row 2 at 1390. Nothing changes with
window size: the canvas scales.

**Colours live in a new `EditorPalette`** (5.1), the same in both themes (like `T.Primary`). `UiTheme` is not changed in
stage 1.

### 3.3 Save's states and the unsaved words

| State | Save button | Beside it (738,10,80x40) | Save tooltip |
|---|---|---|---|
| No changes | blue `#2563EB`, label "Save" | nothing | "Save this deck (Cmd+S)." |
| Unsaved changes (`_dirty`) | same | "● Unsaved" (● from Noto Sans Symbols 2, then a space, Small 18, Warn) | adds "It has changes you haven't saved." |
| Built-in deck open | same | as above | adds "Built-in decks are read-only: Save makes your own copy." |
| Cup-locked deck (Weekend Cup) | same; a click says the lock notice on the status line, as today | as above | |
| Hover / press | `UiHover` tint (white text 4.86:1 at the hover mix) | | |

The Save button's first `Text` child stays exactly "Save" (checks find it by that, 7.3). "● Unsaved" is its own `Text`,
not a child of the button. The 10 px dot (`DeckEditor.Leave.cs:25-38`) goes; `DebugUnsavedMark` reports the words'
visibility. Board 1 drew "Save · unsaved" inside the button: that would change the button's label. Owner decision 8.

### 3.4 The Import / Export menu (new `DeckEditor.Files.cs`)

A dropdown like the name menu: invisible click-catcher, panel `T.PanelDeep` with `T.Focus` outline at **832,52,440x140**
(right edge under the button's right edge, 1272), rows 432x44 from y 4, label at x 14 (Body), second text right-aligned
in 200 at x 226 (Small, `T.TextMuted`). ▼ on the button turns ▲ while open.

| Row id | Label | Right text, free play | Free play | Campaign |
|---|---|---|---|---|
| `clipboard` | Import from clipboard | YDKE link or .ydk text | runs `Import()` | disabled, right text "Free play only" |
| `file` | Import a .ydk file… | pick a file | runs `PickYdkFile()` | runs `PickYdkFile()`, right text "becomes a recipe" |
| `export` | Export to clipboard | copies a YDKE link | runs `Export()` | disabled, right text "Free play only" (owner decision 7) |

A disabled row has no hover, a click does nothing, and its tooltip says "In the campaign, bring decks in as .ydk files:
each becomes one of your recipes." (clipboard) or "Free play only." (export). Keys: Up / Down move (skipping disabled
rows), Enter runs, Esc closes. Status words after each run stay as today (`DeckEditor.cs:2584`, `:2655`, `:2675`).

### 3.5 The deck name menu (▼), the label dialog, the Delete question

Name menu panel at **410,52,330x168**, rows 322x40 from y 4 (`DeckEditor.Names.cs:70-109` grows from 2 rows to 4):

| # | Row name | Label | Right text | Disabled when (reason as tooltip) |
|---|---|---|---|---|
| 0 | `SaveAsItem` | Save as… | Cmd+Shift+S (Ctrl on Windows) | never |
| 1 | `RenameItem` | Rename… | F2 | `RenameBlocked()` as today |
| 2 | `LabelItem` | Label / folder… | the current label, or "none" | never |
| 3 | `DeleteItem` | Delete deck… (text `#FFB3AE`) | | built-in: "Built-in decks can't be deleted (only your own decks in mods/decks)."; campaign deck in free play: "Campaign decks are deleted from the campaign (Campaign > Edit deck)."; cup-locked: the lock notice. Same words as `Delete()` today (`DeckEditor.cs:2240-2242`). |

Row indices 0 and 1 keep their place (`DebugNameMenuItemOnScreen(1)` is Rename).

**Label / folder dialog** (built like the name dialog, `Names.cs:173-210`): scrim 0.7, panel 560x220 centred.
Title (Subhead): "Label / folder for {deck name}". Body (Small, `T.TextSoft`): "Decks with the same label sit together in
Decks…. Leave it empty for none." Field 28,100,504x40, placeholder "label / folder", text = the deck's label. Buttons at
y 152: **Set label** 302,152,110x40 blue `#2563EB` white text; **Cancel** 422,152,110x40 grey. Enter = Set label, Esc
or B = Cancel. Set label calls `SetLabel(text)` (marks the deck changed, as typing in the old field did) and writes the
status "Label set to {label}. Save to keep it." or, empty, "Label cleared. Save to keep it." The `#label` note format is
unchanged (`DeckEditor.cs:2780-2785`); old decks load as before.

**Delete question** (new `DeckEditor.Question.cs`, one generic panel used by Delete and Clear deck): scrim 0.7, panel
560x220 centred, `T.PanelDeep`.

| Part | Words |
|---|---|
| Title (Subhead, bold) | "Delete {deck name}?" |
| Body (Small, `T.TextSoft`) | "Its file is deleted for good. Undo can't bring it back." |
| Buttons, right-aligned at y 152 | **Delete deck** 290,152,132x40: no fill, 2 px `#F08A84` edge, text `#FFB3AE`. **Cancel** 432,152,100x40: grey. |

The highlight starts on Cancel. Enter runs the highlighted button; Left / Right move it; Esc and pad B cancel. Delete
deck runs today's delete (`_library.Delete`, `NewDeck()`, status "Deleted {name}."). The lock and built-in checks run
before the question: a refused delete never asks (`DebugDelete()` keeps returning the refusal, used by
`DuelController.WeekendCheck.Screens.cs:585`). The status-line "Click Delete again to confirm" path (`Confirmed("delete",
…)`) goes.

### 3.6 The Clear deck question

Owner decision 5. Default: ask when the deck holds 10 or more cards in all; fewer clear at once.

| Part | Words |
|---|---|
| Title | "Clear all {n} cards from {deck name}?" |
| Body | "Main, Extra and Side empty out. Undo brings them back." |
| Buttons | **Clear deck** (red edge, as Delete deck) and **Cancel**; starts on Cancel. |

`ClearDeck()` itself is unchanged and still clears at once; the bar button, the Deck menu row and nothing else call a
new `AskClearDeck()`. `DebugClearDeck()` keeps calling `ClearDeck()` (used by `DuelController.FocusCheck.cs:319`, `:507`).

### 3.7 Icons

All bar icons are drawn in code in `Icons.cs` (no image files, no glyph from another product). New keys start `bar-`;
`KeyOf` (`Icons.cs:94-104`) must pass them through (`if (v.StartsWith("bar-")) return v;`). Space: x and y from −1 to 1,
y up (as `Platform`, a bar at y −0.72, the bottom). A new helper, `Seg(x, y, ax, ay, bx, by, w)` = `Edge(distance from
(x, y) to the segment a-b − w)`.

| Key | Shape recipe |
|---|---|
| `bar-save` | A check: `Seg(-0.55,0.02, -0.15,-0.38, 0.11)` and `Seg(-0.15,-0.38, 0.6,0.45, 0.11)`. |
| `bar-new` | A plus: `Box(x,y,0.6,0.1)` and `Box(x,y,0.1,0.6)`. |
| `bar-decks` | Today's `zone-deck` shape (two card outlines, one offset). |
| `bar-copy` | Two square outlines: back `CardOutline(x+0.18,y-0.18,0.42,0.42)` shown only outside the front's box; front `CardOutline(x-0.15,y+0.15,0.42,0.42)`. |
| `bar-undo` | Shaft `Seg(-0.55,0.2, 0.25,0.2, 0.09)`; the right half of `Ring(x-0.25,y+0.05,0.25,0.09)` (x ≥ 0.25); return `Seg(0.25,-0.3, -0.1,-0.3, 0.09)`; head `Seg(-0.55,0.2, -0.25,0.5, 0.09)` and `Seg(-0.55,0.2, -0.25,-0.1, 0.09)`. |
| `bar-redo` | `bar-undo` mirrored in x. |
| `bar-sort` | Three bars, left edges at −0.6: half widths 0.6, 0.42, 0.24 at y 0.45, 0, −0.45, each 0.09 tall. |
| `hand` | Exists (three card outlines). |
| `bar-recipe` | A book: `CardOutline(x,y,0.5,0.62)`, spine `Box(x+0.3,y,0.06,0.62)`, title line `Box(x-0.1,y+0.25,0.22,0.06)`. |
| `bar-build` | A wand: `Seg(-0.6,-0.6, 0.2,0.2, 0.09)`; a sparkle at (0.45,0.45): `Seg` ±0.22 across, both diagonals at 0.07. |
| `bar-autofix` | `Ring(x,y,0.62,0.09)` and `bar-save`'s check scaled by 0.6. |
| `bar-files` | Two arrows: `Arrow(x+0.32,y+0.05,1)` scaled 0.55 (up, import) and the same flipped in y at x−0.32 (down, export). |
| `cancel` | Exists (an X); Clear deck uses it. |
| `bar-back` | `Seg(0.55,0, -0.45,0, 0.1)` with head `Seg(-0.55,0, -0.2,0.35, 0.1)` and `Seg(-0.55,0, -0.2,-0.35, 0.1)`. |

**Fallback.** These are code, so they always exist. A misspelt key would fall to `KeyOf`'s default ring
(`Icons.cs:89`): a new `Icons.Known(string verb)` returns false for that, and a check row fails on it (7.1, S1-3). The
only glyph on the bar is ▼ (U+25BC); the cmap of `NotoSansSymbols2-Regular.ttf` has it (Barlow does not; read
2026-12-11). Also in Noto: ▾ ★ ✓ ✕ ● ■; not in any project font: ← → ↶ ↷ ⟲ ⇄ ⚙ ≡. Use no arrow glyph anywhere.

### 3.8 Where every old control went

| Was | Now |
|---|---|
| deck name field 410,10,216x40 | same field, 410,10,200x40 |
| ▼ 628,10,32x40 (Save as…, Rename…) | ▼ 612,10,36x40 (Save as…, Rename…, Label / folder…, Delete deck…) |
| Save 668,10,70x40, dot | Save 656,10,78x40 blue, "● Unsaved" beside it |
| New 744,10 | New 830,10 |
| Delete 814,10 | name menu row 3, then the Delete question |
| Decks... 904,10 | Decks… 908,10 (label spelled with "…") |
| Copy 1000,10 | Copy 1006,10 |
| label / folder field 1072,10 | name menu row 2, then the label dialog |
| Back 1270,10,120 | Back 1310,10,80 |
| Undo 410,58 | Undo 410,56 |
| Redo 474,58 | Redo 494,56 |
| Sort 538,58 | Sort 590,56 |
| Clear 598,58 | Clear deck 1268,56,122x40, red edge, may ask (3.6) |
| Test hand 660,58 | Test hand 670,56 |
| Import (free) 752,58 | Import / Export menu row `clipboard` |
| Import .ydk (free 822, campaign 942) | Import / Export menu row `file` (both modes) |
| Export (free) 926,58 | Import / Export menu row `export` |
| Auto-fix (campaign) 752,58 | Auto-fix 1082,56 (dimmed in free play) |
| Build (campaign) 818,58 | Build around card 898,56 (dimmed in free play) |
| Recipe (campaign) 876,58 | Recipe 800,56 (dimmed in free play) |
| `<` 1048,58 and `>` 1360,58 | gone (owner decision 1); `CycleBanlist` stays for `DebugCycleBanlist` |
| Ban list box 1080,58,278x34 | 1110,100,280x36 on the context row |
| status line 410,98,980x26 | 410,100,690x36 |
| Deck menu (Start) row "Clear" | row "Clear deck", goes through `AskClearDeck()` |

Words that name the old buttons change too: Build's ask (`DeckEditor.cs` in `BuildFromCollection`, "Click Build again
to build") becomes "Click Build around card again to build (Undo brings it back)."; the ban list menu's tooltip and the
"No ban list picked" line keep "Click Ban list above or press L" (still true).

## 4. Stage 2: layout and legibility

The new vertical plan of the middle column (x 410 to 1390), used by several points:

| Band | y | h |
|---|---|---|
| Bar row 1 / row 2 | 10 / 56 | 40 / 40 |
| Context row (status, ban list box) | 100 | 36 |
| Main header (counts, Legal chip, change message) | 140 | 36 |
| Main grid (zone 406,176,998x428) | 180 | up to 420 |
| Extra header / Extra grid (zone 406,638,998x98) | 604 / 642 | 34 / 90 |
| Side header / Side grid (zone 406,770,998x98) | 736 / 774 | 34 / 90 |
| Charts | 872 | 88 |
| Problems and analysis block (scrolls) | 964 | 76 |
| Hint strip (pad legend, or the keys line, 4.12) | 1044 | 32 |

### 4.1 Deck tiles grow with the deck

Rule (Main only; Extra and Side are always the small size, 15 to a row, one row):

| Main cards n | Per row | Tile | Pitch x / y | Rows |
|---|---|---|---|---|
| n ≤ 48 | 12 | 70x102 | 78 / 106 | ceil(n / 12), at most 4 |
| n ≥ 49 | 15 | 62x90 | 66 / 96 | ceil(n / 15), at most 4 |

Tile i at x = 410 + (i % perRow) x pitchX, y = top + (i / perRow) x pitchY (top-left; the code places by centre).

| Case | Tiles at | Last tile ends |
|---|---|---|
| Main 3 | x 410, 488, 566; y 180 | 636, 282 |
| Main 40 | rows of 12, 12, 12, 4 | x 1314 (col 11), y 180 + 3 x 106 + 102 = 600 |
| Main 48 | 4 full rows of 12 | x 410 + 11 x 78 + 70 = 1338, y 600 |
| Main 49 | rows of 15, 15, 15, 4 | x 1396, y 180 + 3 x 96 + 90 = 558 |
| Main 60 | 4 full rows of 15 | x 1396, y 558 |
| Extra 15 | one row, y 642 | x 1396, y 732 |
| Side 15 | one row, y 774 | x 1396, y 864 |

At 720 (and 1280x800): large tile 46.7x68 px, small 41.3x60 px. Both are under the plain face's 52 px, so at 720 the
face shows the name alone, as today. At 1080 the large tile is 70 px: the Compact face with its stat strip.

**Board vs code.** Board 1 draws larger tiles than 70x102. The canvas has 420 px for four rows with the two-row bar,
the context row and today's charts; bigger tiles need a shorter chart (owner decision 11). This spec builds 70x102.

### 4.2 The Legal / problems label

A chip on the Main header row, right-aligned to x 1390, y 140, h 36, width = text + 24 (at most 300). Text Label role
20, bold, best fit to 18. The header text ("Main 40 (+1)   Monster 17 · Spell 14 · Trap 9") stays at the left.

| State | Words | Fill / text | Contrast | A click, Enter or pad A |
|---|---|---|---|---|
| No problems, a real list | "{n} of 40 to 60 · Legal" | `#14533B` / `#D6F5E6` | 7.75:1 | nothing (not a target, not a pad item) |
| No problems, free play's No limits | "{n} of 40 to 60 · No ban list ▼" | `#4A3D1C` (`T.WarnBar`) / `#FFE3A3` | 8.49:1 | opens the ban list menu |
| k problems (under 40 counts as one) | "{n} of 40 to 60 · 1 problem ▼" / "… · {k} problems ▼" | `#6B2B26` / `#FFE0DD` | 8.48:1 | scrolls the problems block to its top and focuses the first problem that names a card (`FocusProblem`, `DeckEditor.Feedback.cs:556`) |

"40 to 60" comes from `DeckRules.MainMin` / `MainMax`, not literals. Pad key `x:legal` (6.2). The change message on the
Main header moves left so its right edge is 8 px left of the chip (4.9); on Extra and Side it keeps its right edge at
1390.

The bottom block's order changes so problems are seen first: problems, then the text-shortfall notes, then Ban Passes,
then the analysis, then the deck's story (today: story, passes, analysis, problems, notes; `DeckEditor.cs:2928-2955`).
The block (410,964,980x76) becomes a `ScrollRect` (wheel, the right stick, and the scrollbar of `CardDetail`'s kind);
its content holds the text and the problem links, so links scroll with their lines.

### 4.3 The card's text in full; the opening hand only when it has something to say

The left column becomes a stack laid out by one method, `LayoutLeft()`, run after every `ShowDetail`, `ShowOdds` and
mode change. Fixed parts (never move, so the pointer and pad keys stay put):

| Part | x, y, w, h |
|---|---|
| Add / To Side / Remove one | 20 / 140 / 260, 740, widths 110 / 110 / 120, h 36 |
| Mark starter / Related / ☆ Favorite | 20 / 166 / 282, 782, widths 140 / 110 / 98, h 36 |
| Find in packs / Copies / + Pass / − Pass (campaign) | 20 / 162 / 264 / 324, 824, widths 136 / 96 / 56 / 56, h 36 |
| TEST AGAINST A BOT caption | 20,866,360x20 |
| Opponent select box / its deck | 20,888,360x36 / 20,928,360x36 |
| Play 100 games / Cancel | 4.10 |
| Test result | 20,1008,360x66 (3 lines) |

Flexible parts, stacked upward from y 732 (8 above the first button row), each with a 6 px gap:

| Part | Shown when | Height |
|---|---|---|
| OPENING HAND caption + odds | at least one starter is marked and Main has cards | 22 + 72 (3 lines at 18) = 94 |
| Detail block ("In deck: 3 · …") | a card is picked | measured: 24 per line, 1 to 4 lines (24 to 96), best fit down to 18, then "…" with the tooltip, as `FitDetail` does |
| Versions panel (ART `<` 1 of 16 `>`, CARD TEXT switch) | the card has several arts or texts | 58: captions 0..20, `<` 0,22,36x36, label 40,22,64x36, `>` 108,22,36x36, CARD TEXT caption 150,0,210x20, switch 150,22,210x36 |
| Card (`CardDetail` root) | always | from y 20 to the top of the next part − 6; never under 420 |

Heights that result (card height H; the text box is about H − 306 at 1080, as `CardDetail.Layout` keeps the art at 200):

| Case | H | Card text room |
|---|---|---|
| Free play, no versions, 2-line detail, no starters | 732 − 54 − 20 = 658 | about 352 (16 lines at 18) |
| Campaign, versions, 4-line detail, starters | 732 − 100 − 102 − 64 − 20 = 446 | about 140 (6 lines) |
| Today, any case | 420 | about 130 |

With no starters the how-to text ("Select a card and press Mark starter…") moves into Mark starter's tooltip: "Mark
starter / Mark the picked card as one that can start your combo. The left panel then shows your odds of opening with
one." `CardDetail` text in the editor: `TextSizeOverride = EditorType.Reading(18)` (4.4); the "▼ more" hint stays for
texts longer than the box.

### 4.4 Small text

- **The editor's floor is 18** (12 px at 720 and at 1280x800), owner decision 2. A new `EditorType` (5.2): every
  `resizeTextMinSize = UiTheme.Floor` in `DeckEditor*.cs` (23 places: `DeckEditor.cs` 16, `Filters.cs` 6,
  `Feedback.cs` 1) becomes `EditorType.Floor`; `Label()` and `Button()` (`DeckEditor.cs:757-775`) lift any size under 18
  to 18; rich-text `<size=14>`…`<size=17>` runs in `DeckEditor*.cs` (11 places) become `<size=18>`.
- **Reading text follows Settings > Card text size** (Normal 1, Large 1.2, Larger 1.4, `FxSettings.TextScale`):
  card text, the detail block, the odds, the status line, the problems block, the help lines, the keys line, the line
  under result tiles and the test result. 18 becomes 22 at Large and 25 at Larger. Each of those blocks either scrolls
  (card text, problems block) or best-fits back to 18 in its box (the rest), then cuts with "…" and a tooltip.
- **Fixed** (do not scale, so the layout holds): button and chip labels (Label 20, best fit to 18), section headers,
  CAPS captions, the chips' and pickers' text.
- **Out of scope**, keep their own sizes: the shared `Picker` panels opened from the editor (recipe, bot, Seen in duels;
  `Picker.cs` uses `UiTheme.Floor` in 9 places), the reading view (already a reading area), the More panel's inside, Find
  in packs, the Album over the editor, and card faces (their own 7 px floor, `TYPE-AND-FONTS` R3). Listed for a later
  ticket.
- Fallout this spec already places: charts (4.13), chips and pickers (4.11), the search column (4.11), the help (4.5).

### 4.5 Help lines at full contrast

The help block moves to **1410,1010,500x66** (3 lines at 18) in `T.TextSoft`: `#CCD4E6` on `#1A1F2B` = **11.08:1**
(12.09:1 in the Back Alley theme), from 2.49:1. Words, the same in free play and the campaign:

```
Click a card to see it. Click it again to add it.
In your deck, click it again to take it out. Drag works too.
Right-click: Side Deck. Shift+click: at once.
```

The keys line ("Enter add · Del remove · Cmd+S save · Cmd+Z undo · Cmd+F or / search · Esc back", Ctrl on Windows)
moves to the hint strip (4.12). `DebugHelp` returns the three lines, a newline, then the keys line, so
`DuelController.EditorCheck.cs:120-121`'s pattern still matches.

### 4.6 Colour roles

| Where | Today | Now |
|---|---|---|
| Starter tile in the deck and in the test hand | gold frame (`CardView` `highlight: true`, `DeckEditor.cs:2984`, `:3504`) | `highlight: false`; a starter star bottom-left: chip 18x18 (20x20 on large tiles) `#0E121B`, `Icons.For("star")` 14x14 in `#FFFFFF` (18.7:1) |
| Result already in the deck | gold frame (`highlight: copies > 0`, `:3214`) and "x2" in `CardView.Actionable` (`:3234`) | `highlight: false`; the "x2" chip stays, text `#FFFFFF` on `#13203A` |
| Ban Pass "P" badge | gold `#C9A227` (`:2993`) | `#7FB2FF` (`T.Info`) square, text `#161B27` (7.96:1) |
| "Ban Passes: 2 of 3 used" line | `T.GoldHex` (`:2942`) | `T.InfoSoftHex` |
| "+1 by Ban Pass" in the detail | `T.GoldHex` (`:3377`) | `T.InfoSoftHex` |
| Ban list menu group headers | `T.Gold` (`DeckEditor.BanMenu.cs:212`) | `T.TextSoft`, bold |
| Decks list folder headings | `T.Gold` (`DeckEditor.cs:2831`) | `T.TextSoft`, bold; `DebugBrowser` (`:2860`) finds them by name `"FolderHeading"`, not colour or size |
| Drag ghost frame | `T.Highlight` gold (`:1583`) | `T.Info` |
| Favourite star on results | `#FFD24A` (`:3224`) | stays (yellow, a card's own mark), moves left of the kind letter (4.7) |
| DP amounts in the reading view | `T.GoldHex` (`:1160`) | stays (the game-wide currency colour), owner decision 9 |
| Copy picker's gold (`DeckEditor.Copies.cs:306`, `:367`, `:479`, `:513`, `:535`) | gold | out of scope (the reading view's Copies tab); listed |
| Leave question's Save (`DeckEditor.Leave.cs:84`), name dialog's main button (`DeckEditor.Names.cs:258`), rename bar's Rename (`:370`) | `T.Primary` red | `EditorPalette.Action` `#2563EB` |
| Problem and Forbidden badges, removal flashes, "not owned", refusals | red | stay red (errors and removing) |

Gold left on this screen: the pad's diamond only (`PadFocus` marker), plus the DP exception above.

### 4.7 Kind letters and limit badges

Overlay map on every deck tile and result tile:

| Corner | What | Small tile 62x90 | Large tile 70x102 and results 88x128 |
|---|---|---|---|
| Top-left | limit / problem badge | 24x24 | 26x26 |
| Top-right | kind letter chip; the copy-pick chip moves 2 px left of it | 16x18 | 18x20 |
| Bottom-left | starter star (4.6), deck tiles only | 18x18 | 20x20 |
| Bottom-right | free: the pad's diamond sits here (decision 8) | | |
| Results only | favourite star 22x22 left of the kind letter; "x2" in-deck chip as today | | |

Kind letter: bold, 12 (small) or 13 (large, results), on `#0E121B`: **M** (Main Deck monster) `#FFD9A8` 14.0:1,
**S** Spell `#A8F0D2` 14.3:1, **T** Trap `#F5B8DC` 11.4:1, **E** Extra Deck monster `#E3DBFF` 14.1:1 (the board's
colours). These sit on a card, so the card face's 7 px floor applies, not 18: 12 is 8 px at 720.

Badges:

| Badge | Shape | Fill / text | Contrast |
|---|---|---|---|
| Limited 1 or 2 | square | `#E3A21A` / `#161B27` digit | 7.74:1 (today white, 2.22:1) |
| Forbidden "✕" (U+2715, Noto) | **circle** (`Icons.Round`) | `#D9433F` / white | 4.35:1 (a glyph: 3:1 needed) |
| Problem (over a limit, not out yet, not owned…) | square | `#D9433F` / white, as today | |
| Ban Pass "P" | square | `#7FB2FF` / `#161B27` | 7.96:1 |

Bigger badges need more room on the plain face: `CardFit.Badged` (`CardFace.cs:14`) reserves the badge corner in
`PlainCards`; that reserve grows to the new sizes (5.2, part 2A).

### 4.8 Result captions

The line under a result in the campaign becomes `own {n}` (`T.InfoSoft`) or `not owned` (`T.Bad`); the grade part
(`DeckEditor.cs:3239-3240`, "· ◆ Near Mint") goes. The left panel's own-copies line already carries it
(`OwnCopiesLine`, used in `ShowDetail`). Free play, Forbidden and Seen-in-duels captions are unchanged. Caption size:
Caption role lifted to 18, reading-scaled, one line in 98 px, "…" past it.

### 4.9 Feedback said once

| Event | Change message (pill) | Status line |
|---|---|---|
| Add | "+ {name} ({k} of {limit})" | not written |
| Take out | "− {name}" | not written |
| Move to Side / Main | "{name} → Side" | not written |
| Sort, Clear deck, Undo, Redo | as today | not written (`Change`'s Bulk line, `DeckEditor.cs:1688`, goes) |
| A copy pick dropped by a change | as today | the dropped line (lasting) |
| Refusal (3 copies, not owned, section full) | red message | the reason with what to do (lasting), as today |
| Auto-fix | "Auto-fixed for the list" | its list of changes (lasting) |
| Build around card, Recipe, Import | their message | their own lasting line, as today |
| Ban Pass + / − | "Ban Pass: + {name} ({used} of {passes})" | not written |
| Save | none | "Saved {name}." (today the full path, `DeckEditor.cs:2235`) |

A change that writes no status clears a status line that was about a card change or a refusal; lasting lines from
other sources (a search note, a lock notice) stay. The pill is 296x40 at y = header top − 3 (Main 137, Extra 601, Side
733), right edge at the Legal chip's left − 8 on Main and at 1390 on Extra and Side; its Undo / Redo button 64x36 at
x 228, y 2 (24 px at 720).

### 4.10 The bot test block

| State | Play 100 games | Cancel | Result (20,1008,360x66) |
|---|---|---|---|
| Idle | 20,968,360x36 | hidden | last result, or "Your deck plays quick games against the bot, alternating who goes first." |
| Running | 20,968,240x36, disabled, label "Playing… {done} of {games}" | 266,968,114x36 | "You've won {w} so far ({p}%)" |
| Finished / cancelled | 20,968,360x36 | hidden | "You won {w} of {done} ({p}%)" / "Going first {a}% · second {b}%" / "Average game: {t} turns" |

Pad keys `p:play`, `p:cancel` (stable while the buttons resize). When Cancel hides under the frame, the frame goes to
`p:play`.

### 4.11 Targets, ▼ on pickers, neutral role chips

Minimum: 36 on the canvas in both directions (24 px at 720 and at 1280x800). Search column, new geometry:

| Control | Today | Now |
|---|---|---|
| Role chips (10) | 97x26 at y 56 / 86 | 97x36 at y 56 / 96, x 1410 + col x 101; icon 18x18 at 4,9; label 24,0,71x36 |
| Pickers (5) | 85x28 at y 118 | 85x36 at y 136; label 0,0,67x36; "▼" (Noto) 67,0,18x36 in `T.TextSoft` |
| More | 60x28 | 1850,136,60x36 |
| Result count / active row / scope | y 152, h 26 | y 176, h 36; active ends ‹ › 14x26 become 36x36 |
| Results grid | 1410,184,500x750 | 1410,216,500x750 (More panel and no-match note move down 32 with it) |
| Prev / page / Next | y 940, h 32 | y 970, h 36 |
| Help | 1410,980,500x90 | 1410,1010,500x66 |

Elsewhere: version arrows 26x28 to 36x36 (4.3); left panel buttons 34 to 36 (4.3); bot select boxes 30 to 36; the
pill's Undo 56x20 to 64x36 (4.9); Save's question bars' buttons 30 to 36 and the recovery bar's 28 to 36 (4.13); the
More panel's Clear these and Close 30 to 36 (`DeckEditor.Filters.cs:86-87`); the name menu ▼ 32 to 36 wide (3.2).

Role chips: off = `T.Inset` (neutral), icon and label `T.TextSoft`; on = the chip's own colour (`ChipColors`,
`DeckEditor.cs:37`) with white text, as today's "on". Today's off state is a 35% tint of the colour (`ChipColor`,
`:3268-3272`).

Label fit: "S/T removal", "Sp. Summon", "Board wipe" at Label 18 in 71 px are close. The builder measures each; a chip
whose label does not fit at 18 drops its icon (the label then has 89 px). It never shrinks under 18.

### 4.12 Hints for the last input only

| Last input | Help lines (4.5) | Keys line (hint strip) | Controller line |
|---|---|---|---|
| Mouse or keyboard (`ControllerSupport.Instance.IsActive == false`) | shown | shown at 410,1046,980x30, Small 18, `T.TextSoft`, centred | hidden (ControllerSupport hides it) |
| Controller (`IsActive == true`) | hidden | hidden | shown, as today, in the same strip |

Checked once a frame in `Update` (cheap: a bool compare). At 1280x800 the controller line sits in the bottom letterbox
bar; the keys line stays in the canvas at 1046.

### 4.13 Save's bar, the ban list's twin, the levels key

- **Save's bars** (rename, save-as, recovery) move to **406,98,998x40** (all three 40 tall): over the context row
  (status and ban list box), clear of the Main header at 140. Their buttons are 36 tall at y 2.
- **The current list listed twice.** `vendor/LFLists/0TCG.lflist.conf` names the current list `2026.10 TCG` (LATEST
  LISTS, "in play now") and `lflists/history.lflist.conf` names the same list `TCG October 2026` (TCG HISTORY, "in play
  now"): two rows, one list (`BanMenuRows`, `DeckEditor.BanMenu.cs:52-104`). I believe this is the double the review
  saw; the builder confirms on the real menu. Rule: a TCG HISTORY list with no format end and the same `Date` as a LATEST
  LISTS TCG list is a twin. The menu shows one of the two: the LATEST one, unless the history twin is the current list
  (then that one, and the LATEST twin is hidden). Both stay in `_banlists`, so a deck's `#banlist TCG October 2026` note
  still loads. `MenuOrder` follows the menu.
- **Monster Levels key.** Charts box 410,872,980x88. Split: caption 14,4 (18, caps); bar 14,28,440x28; legend 14,60,
  440x24. Levels: caption 500,4,160x20; key at 664,4,310x20: "■ Lv 1-4   ■ Lv 5-6   ■ Lv 7+" with each ■ in its column
  colour (`#9FD8FF` 10.8:1, `#FFD86B`, `#FFB347` 9.3:1 on the panel); columns at x 500 + (lv − 1) x 34, 28 wide, baseline
  y 66, at most 24 tall; counts above them (18), level digits 68..86 (18). The right-hand "Lv 5-6: / Lv 7+:" block
  (`DeckEditor.cs:3048`) goes; its counts are in the columns. Key tooltip: "Level 5 and 6 monsters need one tribute,
  7 and up two."

## 5. Files and interfaces

### 5.1 Stage 1

| Part | Agent | Files it owns (touch nothing else) |
|---|---|---|
| 1A Icons | Unity Architect (or general-purpose) | `Icons.cs` |
| 1B Bar, Save, pad keys, keys | Unity Architect | `DeckEditor.cs` (`BuildToolbar` moved out; `Open`'s mode toggles `:374-375`; Build's ask words), new `DeckEditor.Bar.cs`, new `EditorPalette.cs`, `DeckEditor.Leave.cs`, `DeckEditor.BanMenu.cs` (select box move, arrows gone), `DeckEditor.Pad.cs`, `DeckEditor.Keys.cs` |
| 1C Menus and questions | Unity Architect | `DeckEditor.Names.cs`, new `DeckEditor.Files.cs`, new `DeckEditor.Question.cs` |
| 1D Checks | general-purpose (Opus) | `DuelController.EditorCheck.cs`, `DuelController.PadCheck.Editor.cs`, `DuelController.cs` (the `-editormutant` argument only) |

1B and 1C compile against each other through the members below; write them first, as stubs, in this order. 1D starts
once 1B and 1C compile. One Unity at a time.

```csharp
// EditorPalette.cs (1B). Same in both themes.
internal static class EditorPalette
{
    public static readonly Color Action = Ui.Hex("#2563EB");        // Save, every dialog's main button
    public static readonly Color DecksFill = Ui.Hex("#22355C"), DecksText = Ui.Hex("#E8ECF4"), DecksIcon = Ui.Hex("#8FB8FF");
    public static readonly Color CheckFill = Ui.Hex("#17524D"), CheckIcon = Ui.Hex("#8FE8DA");
    public static readonly Color BuildFill = Ui.Hex("#4A3A82"), BuildIcon = Ui.Hex("#D6C8FF");
    public static readonly Color RemoveEdge = Ui.Hex("#F08A84"), RemoveText = Ui.Hex("#FFB3AE");
}

// DeckEditor.Bar.cs (1B)
private enum BarGroup { Save, Decks, Check, Build, Other, Remove }
private Button BarButton(string id, float x, float y, float w, string label, string icon, BarGroup group, Action onClick, string tipTitle, string tipBody);
private void BuildToolbar();                       // moved from DeckEditor.cs:870-920
private void ShowBarForMode(bool campaign);        // dims recipe/build/autofix in free play, sets their tooltips
private Text _unsavedWords = null!;                // "● Unsaved"
private RectTransform _filesButton = null!, _nameMenuOpener = null!;   // menu anchors (1C reads)
public List<(string id, string label, string group, Rect rect, bool shown, bool interactable, string icon)> DebugBar();  // rect in canvas units, y down from the top
public Vector2? DebugBarButtonOnScreen(string id);

// Icons.cs (1A)
public static bool Known(string verb);             // false when the key falls to the default ring

// DeckEditor.Files.cs (1C)
private RectTransform? _filesMenu;
private void OpenFilesMenu(); private void CloseFilesMenu();
private void FilesMenuKeys(NavKeys k);
public bool DebugFilesMenuOpen { get; }
public List<string> DebugFilesMenuRows();          // "id · label · right · on|off"
public void DebugPickFilesMenu(string id);

// DeckEditor.Question.cs (1C)
private RectTransform? _question;
private void Ask(string id, string title, string body, string act, bool removes, Action onAct);   // starts on Cancel
private void CloseQuestion();
private void QuestionKeys(NavKeys k);
private void AskClearDeck();                       // 3.6; the bar and the Deck menu call it
public (string id, string title, string body, string[] buttons, string highlighted)? DebugQuestion { get; }
public void DebugAnswerQuestion(string button);    // "Delete deck", "Clear deck" or "Cancel"

// DeckEditor.Names.cs (1C)
private RectTransform? _labelDialog;
private void OpenLabelDialog(); private void CloseLabelDialog();
public List<string> DebugNameMenuRows();           // "label · right · on|off"
public void DebugPickNameMenu(int row);
public void DebugSetLabel(string label);           // as Set label does
```

`DebugLabelAndCopy` (`DeckEditor.cs:2866`) calls `SetLabel(label)` then `Duplicate()` (the field it typed into is gone).
`DebugTextFields` lists "label" only while the label dialog is open.

### 5.2 Stage 2

`DeckEditor.cs` (3,709 lines) holds most of stage 2. To let parts run side by side, a mechanical first step (part 2-0,
one agent, no behaviour change, checks rerun) moves code to new partial files:

| New file | Moved from `DeckEditor.cs` |
|---|---|
| `DeckEditor.Left.cs` | `BuildDetail` (782-868), `ShowDetail` (3363-3406), `ShowVersions` (3408), `TextNote` (3426), `ShowOdds` (3469-3480), `ShowTestProgress` (3606-3620), `FitDetail` (3634) |
| `DeckEditor.Search.cs` | `BuildSearch` (942-1050), `ActiveEnd`, `ShowActiveEnds`, `ShowResults` (3172-3263), `ResultUnders`, `ChipColor` |
| `DeckEditor.Deck.cs` | `BuildDeckArea` (922-940), `RefreshDeck` (2885-2965), `Grid` (2967-3003), `DrawCharts` (3009-3050), `Badge` (3062-3071) |

Then:

| Part | Agent | Files |
|---|---|---|
| 2A Grid, tiles, header, problems block, charts (points 1, 2, 7, 9's pill, 13's levels key) | Unity Architect | `DeckEditor.Deck.cs`, `DeckEditor.Feedback.cs`, `DeckEditor.Focus.cs` (`DeckStep`), `PlainCards.cs` (badge reserve), `DeckEditor.Copies.cs` (`PickChip` position only) |
| 2B Left panel and type (points 3, 4, 10) | Unity Architect | `DeckEditor.Left.cs`, new `EditorType.cs`, `CardDetail.cs` (one property), `DeckEditor.FindPacks.cs` and the `BuildCopiesButton` lines of `DeckEditor.Copies.cs` (positions only; 2A owns the file, so 2B sends 2A the two `Button(...)` lines, or 2A makes them) |
| 2C Search column, help, hints, captions (points 5, 8, 11, 12) | Unity Architect | `DeckEditor.Search.cs`, `DeckEditor.Filters.cs` |
| 2D Colours, feedback words, Save's bars, ban twin, pad (points 6, 9's words, 13's bar and twin) | Unity Architect | `DeckEditor.cs` (what is left), `DeckEditor.BanMenu.cs`, `DeckEditor.Names.cs`, `DeckEditor.Leave.cs`, `DeckEditor.Pad.cs`, `DeckEditor.Keys.cs` |
| 2E Checks | general-purpose (Opus) | `DuelController.EditorCheck.cs`, `.FocusCheck.cs`, `.SearchCheck.cs`, `.CopiesCheck.cs`, `.PadCheck.Editor.cs`, `.TextRule.cs`, `DuelController.cs` (layout check's editor rows, `:6071-6160`) |

Where a split is not clean: `Pad.cs` reads the deck geometry (2A) for its moves; 2D owns `Pad.cs` and calls 2A's
`PerRow` / `TilePitch`. `Feedback.cs` (2A) and the status words (2D) meet in `Change`: 2D owns `Change` in
`DeckEditor.cs`; 2A owns `ShowPill`. The type floor (2B) touches every file's `resizeTextMinSize`: 2B adds
`EditorType.cs` first; each part replaces the floor in its own files.

```csharp
// EditorType.cs (2B)
internal static class EditorType
{
    public const int Floor = 18;
    public static int Reading(int size) => Mathf.RoundToInt(Mathf.Max(size, Floor) * FxSettings.TextScale);
    public static int Size(TextRole role) => Mathf.Max(UiTheme.Size(role), Floor);
    public static void Lift(Text text, bool reading = false);   // fontSize and resizeTextMinSize to at least Floor (Reading when reading)
}

// CardDetail.cs (2B): null keeps today's FxSettings.Scaled(16); the duel never sets it.
public int? TextSizeOverride { get; set; }

// DeckEditor.Deck.cs (2A)
private static int PerRow(DeckSection section, int count);
private static Vector2 TileSize(DeckSection section, int count);
private static Vector2 TilePitch(DeckSection section, int count);
private static float SectionTop(DeckSection section);      // 180, 642, 774
private int NearestInRow(DeckSection section, int row, float x);   // the slot in that row whose centre is nearest x
public (int perRow, Vector2 tile, Vector2 pitch, int rows) DebugGrid(DeckSection section);
public List<(DeckSection section, int index, string kind, string badge, string badgeShape, bool starter)> DebugTileMarks();
public (string text, string state, Rect rect)? DebugLegalChip { get; }
public void DebugClickLegalChip();
public string DebugLevelsKey { get; }

// DeckEditor.Left.cs (2B)
private void LayoutLeft();
public List<(string part, Rect rect, bool shown)> DebugLeftLayout();   // "card", "versions", "detail", "opening", "row1"…

// DeckEditor.Search.cs (2C)
public (bool help, bool keysLine, bool padLegend) DebugHints { get; }
public List<(string what, Rect rect)> DebugTargets();       // every clickable of the base screen, canvas units

// DeckEditor.cs (2D)
public string DebugStatusAfter(Action act);                 // runs it, returns the status line (for 9's rows)
```

`DeckPerRow` (`DeckEditor.Focus.cs:421`) is deleted; every use goes through `PerRow` and, across sections,
`NearestInRow` (4.1's rows differ in pitch between Main and Extra, so "the same column" means "the nearest x").

## 6. Controller and keyboard

### 6.1 Zones and order (unchanged in number and order)

`modal`, `results`, `deck`, `top`, `search`, `panel`, `middle` (`DeckEditor.Pad.cs:63-73`). Start item unchanged:
the editor's focused card, else the first result, else the search field (`PadStartAt`, `:181-186`). Changes:

- `top` is "centre y < 138" (was 126), so the context row's ban list box stays in `top`.
- The panel stack (`PadModalRoot`, `:142-155`) in B's order: leave question, **Delete / Clear question**, name dialog,
  **label dialog**, name menu, **Import / Export menu**, ban menu, Save's bar, reading view, Decks list, test hand, More.
  `Modal` (`DeckEditor.BanMenu.cs:372`), `Covered` (`DeckEditor.Feedback.cs:256`) and `CloseBundleOverlays` (`DeckEditor.BanMenu.cs:375`) gain
  the three new panels.

### 6.2 Focus keys

`PlaceKey` (`Pad.cs:363`) gets one rule before the place rule: a `RectTransform` named `#<id>` is `<prefix><id>`. So a
key no longer depends on where the item sits.

| Item | Key today | Key after stage 1 | After stage 2 |
|---|---|---|---|
| deck name field | `t:field:deck name` | same | same |
| ▼ name menu | `t:80,4` | `t:namemenu` | same |
| Save, New, Decks…, Copy, Back | `t:88,4`, `t:97,4`, `t:119,4`, `t:129,4`, `t:166,4` | `t:save`, `t:new`, `t:decks`, `t:copy`, `t:back` | same |
| Delete | `t:107,4` | gone (name menu row) | |
| label field | `t:field:label / folder` | gone; in the dialog `m:field:label / folder` | |
| Undo, Redo, Sort, Clear, Test hand | `t:55,9`, `t:63,9`, `t:71,9`, `t:78,9`, `t:88,9` | `t:undo`, `t:redo`, `t:sort`, `t:clear`, `t:hand` | same |
| Import / Import .ydk / Export | `t:98,9`, `t:109,9` or `t:124,9`, `t:120,9` | `t:files` | same |
| Auto-fix, Build, Recipe | `t:98,9`, `t:106,9`, `t:113,9` | `t:autofix`, `t:build`, `t:recipe` (campaign; not items in free play) | same |
| `<`, `>` | `t:133,9`, `t:172,9` | gone | |
| ban list box | `t:152,9` | `t:banlist` | same |
| Legal chip | | | `x:legal` (only while it acts) |
| problem links | `x:<place>` | same | `x:problem-<n>` (n = line among problems) |
| left panel buttons, version arrows, text switch, bot boxes, Play, Cancel | `p:<place>` | same | `p:add`, `p:side`, `p:removeone`, `p:starter`, `p:related`, `p:favorite`, `p:find`, `p:copies`, `p:passplus`, `p:passminus`, `p:artprev`, `p:artnext`, `p:text`, `p:opponent`, `p:opponentdeck`, `p:play`, `p:cancel` |
| search column buttons | `s:<place>` | same | `s:mode`, `s:chip-<token>`, `s:pick-kind`, `s:pick-attribute`, `s:pick-type`, `s:pick-level`, `s:pick-sort`, `s:more`, `s:activeleft`, `s:activeright`, `s:scope`, `s:prev`, `s:next` |
| search field | `s:field:<placeholder>` | same | same |
| results, deck copies | `r:<code>`, `d<s>:<code>:<copy>` | same | same |
| inside panels | `m:<place>` | same; new panels use place keys | same |

Every place key that changes changes once, to a name; after that a key survives any layout change. No key is saved to
disk.

### 6.3 Buttons on the bar and in the new menus

| Button | On the bar | In a menu or question |
|---|---|---|
| A | click (the virtual mouse, as today) | runs the row / button |
| B | Back (asks first), as today (`BackOne`) | closes it; the frame returns to its opener (`t:files`, `t:namemenu`, or the item that opened the question) |
| X | right-click (nothing on bar buttons) | nothing |
| Y | the left card's favourite (`ControllerFavorite`), as today | swallowed (`PadButton`'s modal rule, `Pad.cs:695-701`) |
| LB / RB | page the results, as today | swallowed |
| View | More, as today | swallowed |
| Start | Deck menu: Undo, Redo, Sort, **Clear deck**, Test hand, Save, Save as… | swallowed |
| D-pad | moves along the row, then to the other row, then to the context row, then down into the middle | moves the cursor |

Nothing falls through to the duel: the editor is in front, `DeckEditor.ShownLately` already holds the frame's Esc
(`DeckEditor.cs:177`), and each new panel is in `PadModalRoot` and `Modal`.

Keyboard: no key moves. Ctrl/Cmd+S, Ctrl/Cmd+Shift+S, F2, R, L, P, C, Ctrl/Cmd+Z / Y, Ctrl/Cmd+F, "/", Enter, Del, Esc
behave as today (`DeckEditor.Keys.cs:9-21`). Esc closes the top thing in 6.1's order. In the new menus Up / Down /
Enter / Esc work as in the name menu; in the questions Left / Right / Enter / Esc.

## 7. Verification

All app checks run one at a time, `-mute`, fresh `-mods`, absolute paths, at high speed except animation shots. A new
argument `-editormutant <name>` sets `DeckEditor.DebugMutant` for `-editorcheck`, `-focuscheck` and `-searchcheck` runs
(today it is set only by `-padcheck -padmutant`, `DeckEditor.Pad.cs:28-33`; move the field and `Mutant()` out of the
`#if ENABLE_INPUT_SYSTEM` block). Each new row says its mutant; with the mutant on, that row must fail.

### 7.1 Stage 1 rows

| Row | Check | Asserts | Mutant |
|---|---|---|---|
| S1-1 bar slots | `-editorcheck` | `DebugBar()` in free play and in the campaign: the same ids in the same rects (exactly), each shown; recipe / build / autofix interactable only in the campaign | `bar:modeslots` (free play keeps today's x for its tools) |
| S1-2 bar groups | `-editorcheck` | each fill is its group's `EditorPalette` colour; Save is the only `Action` fill; Clear deck has no fill and a `RemoveEdge` frame; gaps between groups ≥ 12, inside groups 4 | `bar:savegrey` |
| S1-3 bar icons | `-editorcheck` | every bar button has a child `RawImage` "Icon" whose key `Icons.Known` and whose colour is its group's icon colour | `bar:noicon` |
| S1-4 bar fit | `-editorcheck` at 1280x720 and 1920x1080 | every bar target ≥ 24 px both ways on screen; no two overlap; all inside x 410 to 1390; each label's preferred width at its size (≥ 18) fits its box | `bar:narrow` (Save 30 wide) |
| S1-5 unsaved words | `-editorcheck` | a change shows "● Unsaved" and Save's tooltip says so; Save hides it; `DebugUnsavedMark` follows | `unsaved:dotonly` |
| S1-6 Import / Export | `-editorcheck` | rows, words and on/off in both modes (3.4); Export puts `DeckCodes.ToYdke(deck)` on the clipboard; Esc closes | `files:noexport` |
| S1-7 name menu | `-editorcheck` | 4 rows, exact words; Delete off with the built-in reason on a built-in deck; Label / folder… opens the dialog; Set label then Save writes `#label` | `names:nolabel` |
| S1-8 Delete question | `-editorcheck` | title, body, buttons exact; starts on Cancel; Esc keeps the file; Delete deck deletes it, opens a new deck, says "Deleted {name}." | `delete:noask` |
| S1-9 Clear question | `-editorcheck` | 10+ cards ask with exact words, Cancel keeps them; 9 cards clear at once | `clear:noask` |
| S1-10 tooltips | `-editorcheck` | Build around card's and Auto-fix's tooltips exact; free play's three dimmed tooltips exact | `bar:notips` |
| S1-11 arrows gone | `-editorcheck` | no button labelled `<` or `>` in the top part; `DebugMenuOrder` unchanged; L opens the menu | `ban:arrows` |
| S1-12 bar keys | `-padcheck` | each bar item's key is `t:<id>` in both modes; the D-pad from Save goes right through New, Decks…, Copy, Import / Export, Back; free play skips the three dimmed buttons | `bar:placekeys` |
| S1-13 menus by pad | `-padcheck` | A on `t:files` opens the menu, the frame is trapped, B closes, frame on `t:files`; same for `t:namemenu`; Delete deck… by pad starts the question on Cancel, B cancels, frame on `t:namemenu` | `files:notrap`, `question:start` |
| S1-14 nothing under | `-padcheck` | with each new panel open, Y, LB, RB, View, Start act on nothing under it (no page change, no favourite, no Deck menu) | none: guards the outcome (see As built) |

Existing rows that must change in stage 1:

| Row | File:line | Why |
|---|---|---|
| Decks button found by label "Decks..." | `DuelController.PadCheck.Editor.cs:718` | label is "Decks…" |
| Deck menu rows include "Clear ·" | `DuelController.PadCheck.Editor.cs:352` | row is "Clear deck" |
| `MenuRow("Clear")` then a clear | `DuelController.PadCheck.Editor.cs:529` | row "Clear deck", and it may ask (answer it) |
| Rename through the ▼ menu | `DuelController.EditorCheck.cs:740-751` | still works (row 1); its shot `name-menu` shows 4 rows |
| ban menu by A on the box | `DuelController.PadCheck.Editor.cs:846` | still `StartsWith("Ban list")`; the box now on the context row |
| Build's "Click Build again" text, if any row matches it | search `EditorCheck.cs` near `:1165` | words change (3.8) |

Kept on purpose (no change): `ClickButton("Save" / "Back" / "New" / "Copy" / "Cancel")` (`EditorCheck.cs:188`, `:194`,
`:201`, `:320`, `:341-342`, `:354`, `:365`, `:371`, `:383-384`, `:392`, `:401`, `:412`, `:428-429`, `:448`, `:466`,
`:684-686`, `:772`, `:794`, `:807`, `:819`, `:822`, `:870`, `:879`, `:893`, `:902`, `:1000`), `LabelOf == "Save"`
(`PadCheck.Editor.cs:221`, `:631`, `:1261`), `LabelOf == "▼"` (`:749`, `:845`), `Part("top", "Recipe")` (`:903`),
`DebugButtonOnScreen("Sort")` (`CopiesCheck.cs:181`): their labels stay. This holds only if every bar button's first
`Text` child is its label (icons are `RawImage`, the "● Unsaved" words are outside the button).

### 7.2 Stage 2 rows

| Point | Row | Check | Asserts | Mutant |
|---|---|---|---|---|
| 1 | S2-1 tile rule | `-editorcheck` | `DebugGrid(Main)` for Main 3, 40, 48, 49, 60 cards: 12/12/12/15/15 per row, tile 70x102 or 62x90; every tile inside its zone; Extra 15 and Side 15 on one row each | `grid:always15` |
| 1 | S2-2 moves across rows | `-focuscheck` (keyboard) and `-padcheck` | Down from Main's last row lands in Extra on the tile nearest in x; Up back; drag of a large tile onto Extra works | `grid:column` (uses the index column) |
| 2 | S2-3 Legal chip | `-editorcheck` | the three states' words and colours; a click on "k problems ▼" scrolls the block to 0 and focuses the first named card; "No ban list ▼" opens the menu | `legal:nojump` |
| 3 | S2-4 left layout | `-editorcheck` | `DebugLeftLayout()`: free play, no versions, no starters: card ≥ 640 tall; campaign worst case ≥ 420; parts never overlap; the three button rows at 740, 782, 824 in every case; opening hand hidden with no starters | `left:fixed420` |
| 4 | S2-5 floor 18 | every editor shot (`TextRule` with a floor argument, `DuelController.TextRule.cs:52`) | 0 texts under 18 at 1080 on editor shots (card faces excepted, as now) | `type:floor14` |
| 4 | S2-6 Card text size | `-editorcheck` | at Larger, card text 25, detail block 25 or best-fit ≥ 18, bar labels unchanged | `type:noscale` |
| 5 | S2-7 help contrast | `-searchcheck` | help colour vs the panel ≥ 7:1 (measured from the `Text` colour and the panel `Image`); exact words; same in the campaign | `help:dim` |
| 6 | S2-8 colour roles | `-editorcheck` | no `Graphic` under the editor root (card faces and the DP text excepted) has a gold colour (`#FFC940`, `#FFD86B`, `#C9A227`, `T.Gold`); starters carry the star chip and no highlight; results in the deck have no highlight; the leave question's Save is `Action` | `colour:goldstarter` |
| 7 | S2-9 tile marks | `-editorcheck` | `DebugTileMarks()`: kind letters right for a mixed deck; badge sizes 24 / 26; limited badge dark on amber; Forbidden round | `marks:nokind` |
| 8 | S2-10 captions | `-searchcheck` (campaign scope) | every campaign result line is "own N" or "not owned"; the left panel names the grade | `caption:grade` |
| 9 | S2-11 said once | `-focuscheck` | an add shows "+ X (k of n)" and leaves the status line as it was; Save says "Saved {name}." exactly | `feedback:twice` |
| 10 | S2-12 bot Cancel | `-editorcheck` | idle: no active Cancel; running: Cancel shown, Play disabled; after Cancel: hidden | `bot:cancel` |
| 11 | S2-13 targets | `-editorcheck` at 1280x720 and 1280x800 | every `DebugTargets()` item ≥ 24 px both ways; pickers end in ▼; role chips off are `T.Inset` | `targets:chip26` |
| 12 | S2-14 hints | `-padcheck` | after a mouse move: help and keys line shown, no pad legend; after a pad press: the reverse | `hints:both` |
| 13 | S2-15 Save's bar | `-editorcheck` | each bar's rect does not overlap the Main header's | `savebar:old` |
| 13 | S2-16 one row per list | `-editorcheck` | `DebugBanMenuRows()` lists no two lists with the same content; the current list appears once | `ban:twins` |
| 13 | S2-17 levels key | `-editorcheck` | `DebugLevelsKey` exact | `levels:nokey` |

Existing rows that stage 2 breaks:

| Row | File:line | Why |
|---|---|---|
| Save status starts "Saved to" | `DuelController.EditorCheck.cs:227` | now "Saved {name}." |
| last problems line is the not-out-yet problem | `DuelController.EditorCheck.cs:243` | problems come first in the block now |
| problem links lines / positions | `DuelController.EditorCheck.cs:152-177` | the block scrolls and reorders; links are found by line among problems |
| Decks list headings by `fontSize == 16` and `T.Gold` | `DeckEditor.cs:2860-2864` via `EditorCheck.cs:536`, `:593` | size 18 and not gold; find by name |
| status starts "Added {card}" / "Took out {card}" | `DuelController.PadCheck.Editor.cs:259`, `:293` | status not written; assert the pill |
| pill texts "+ {name}" | `DuelController.FocusCheck.cs:185`, `:202` | now "+ {name} ({k} of {n})" |
| pill overlaps no button | `DuelController.FocusCheck.cs:509-510`, `:539` | new pill rect and the Legal chip; must still be empty |
| text hint "▼ more" on a long text | `DuelController.FocusCheck.cs:415-450` | the box is taller; `DebugFocusLongText` must find a text longer than the new box |
| editor names clear of badges | `DuelController.cs:6071-6160` (`-layoutcheck`) | badges grow; reserve grows with them |
| plain faces, badged sheet | `DuelController.PlainCheck.cs:189-191`, `:315` | `CardFit.Badged`'s reserve changes |
| help regex | `DuelController.EditorCheck.cs:120-121` | passes only if `DebugHelp` appends the keys line (4.5) |
| result tiles' under-lines | `DuelController.EditorCheck.cs:289-297` | free play unchanged; check it still holds |
| every `TextRule` on editor shots | `EditorCheck.cs:37`, `SearchCheck.cs:45` | new floor surfaces anything not lifted |

### 7.3 Screenshots

Open every one. Sizes: 1280x720, 1280x800, 1920x1080 (window sizes; the checks restore the window afterwards).

| Name | Content |
|---|---|
| `redesign-bar-free-<size>` | free play, a saved deck, no changes |
| `redesign-bar-free-unsaved-<size>` | after one change: "● Unsaved" |
| `redesign-bar-campaign-<size>` | the campaign, same deck |
| `redesign-files-menu-<size>`, `redesign-name-menu-<size>` | each menu open |
| `redesign-delete-question-<size>`, `redesign-clear-question-<size>` | each question |
| `redesign-pad-bar-<size>` | the pad frame on `t:build` (shows the diamond is not on buttons) |
| `redesign-main60-<size>` | a 60-card Main |
| `redesign-main3-<size>` | a 3-card Main |
| `redesign-main48-<size>` | 48 cards: the large tiles full |
| `redesign-extra15-side15-<size>` | 15 Extra and 15 Side |
| `redesign-problems-<size>` | a deck with 3 problems, chip and block |
| `redesign-left-full-text-<size>` | a long card text, no versions |
| `redesign-left-worst-<size>` | campaign: versions, 4-line detail, starters |
| `redesign-larger-text-1920x1080` | Card text size Larger |
| `redesign-hints-mouse-<size>`, `redesign-hints-pad-<size>` | 4.12 |

Shots follow the project rule: no card pictures (the checks run on plain faces or filler).

## 8. Risks and traps

1. **`LabelOf` and `DebugButtonOnScreen` read the first `Text` under a button** (`PadCheck.Editor.cs:143`,
   `DeckEditor.Leave.cs:150-155`). An icon drawn as a glyph `Text`, or "Unsaved" inside Save, would break about 40 rows.
   Icons are `RawImage`.
2. **Place keys** (`Pad.cs:363-376`) change whenever anything moves; today two buttons share `t:98,9` across modes. The
   `#id` rule fixes both; any button left without a name keeps a place key that will move in stage 2.
3. **15 per row is assumed in four places**: `Grid` (`DeckEditor.cs:2969`), `DeckPerRow` (`Focus.cs:421`), the pad's
   row test (`Pad.cs:619`) and landing (`Pad.cs:793-796`). Columns no longer line up between Main (12) and Extra (15):
   use x, not the index.
4. **Drag maths**: drop zones are fixed rects (`DeckEditor.cs:926-928`); `_deckViews` keeps each tile's home position
   for the slide animation (`DeckEditor.cs:2986`, `Feedback.cs:339`). Both must use the new sizes; a slide between a
   48 and a 49-card deck changes every tile's size at once (no slide then: redraw).
5. **`HeaderTop`** (`Feedback.cs:191`) duplicates the header ys; the pill, problem links and `DebugPillOverlaps`
   (`Focus.cs:573-584`) read it.
6. **`CardDetail` is shared with the duel**. Only `TextSizeOverride` and the root's size change; `Layout()` already
   handles a taller root (`size.y >= 360` takes the "full" branch).
7. **`PlainCards`' badge reserve** is in layout units for `CardFit.Badged`; bigger badges without a bigger reserve put
   the name under the badge (the `-layoutcheck` names row).
8. **The type floor reaches widths**: chips (71 px for "S/T removal" at 18), the ban box label, the detail block, the
   test result. Measure, then grow the box or drop an icon; never go under 18.
9. **`ControllerSupport.IsActive` is the pad-last flag**; a keyboard press does not turn it off (`ControllerSupport.cs
   :212-227`). With the pad connected and the keyboard used, the pad line stays until the mouse moves: acceptable, and the
   Highlight style hides the frame on a key already.
10. **Ban list twins**: hide one row only. Removing the list from `_banlists` would break decks saved with its name and
    `EditorCheck.cs:666-701`'s menu-order rows.
11. **Clear and Delete paths**: the checks call `DebugClearDeck()` and `DebugDelete()` directly; route only the bar, the
    menu and the Deck menu through the questions.
12. **Letterbox at 1280x800**: place keys and `DebugBar` rects are measured from the root's rect; if `Letterbox` makes the
    root taller than 1080, compare in canvas units from the layout's top-left, not the root's.
13. **The help moves when the pad is used** (4.12); the search check's layout overlap test (`SearchCheck.cs:472`) must
    allow a hidden item.
14. **`Change()`'s Bulk status line** (`DeckEditor.cs:1683-1689`) also clears stale lines; removing it must keep that
    (4.9's clearing rule).
15. **Stage 2 needs 2-0 first**: four agents in `DeckEditor.cs` at once is not possible.

## 9. Owner decisions (recommendation first; the build takes the first unless you say otherwise)

1. **The ban list `<` `>` arrows.** *Recommended:* remove them; the box and its menu (L) stay. *Or:* keep them, stepping
   only through LATEST LISTS.
2. **This screen's text floor.** *Recommended:* 18 (12 px at 720 and on the Deck). *Or:* 16 (10.7 px), less layout work.
3. **The bar's rows.** *Recommended:* two rows (3.1: one row needs about 1,490 px of 980). *Or:* one row of icons only
   with tooltips (fails the owner's "colour and icon to tell them apart" only partly, but loses the words).
4. **Where the ban list box goes.** *Recommended:* the context row under the bar, beside the status line, at
   1110,100,280x36. *Or:* row 2 as on the board, with Undo and Redo as icon-only buttons and the box cut to 160 (list
   names cut with "…").
5. **Clear deck asks first.** *Recommended:* only for 10 or more cards (Undo brings them back anyway). *Or:* always;
   *or:* never.
6. **Recipe, Build around card and Auto-fix in free play.** *Recommended:* shown dimmed in their slots, with a tooltip
   saying "Campaign only". *Or:* hidden, slots left empty.
7. **Export in the campaign.** *Recommended:* off, as today. *Or:* on (it only copies a link).
8. **The unsaved cue.** *Recommended:* "● Unsaved" beside Save. *Or:* inside the button, "Save · unsaved" as on board 1
   (needs the checks to find Save by id).
9. **DP amounts in the editor stay gold** (the game's currency colour). *Recommended:* keep. *Or:* grey.
10. **Card changes stop writing the status line** (point 9). *Recommended:* yes, the change message only. *Or:* keep both.
11. **Large deck tiles.** *Recommended:* 70x102, 12 to a row (fits the charts as they are). *Or:* 78x114 with the charts
    folded into one 40 px line.
12. **Label / folder editing.** *Recommended:* a small dialog from the name menu. *Or:* a field inside the menu itself.

## As built

### Stage 1 (JAK-87, the top bar): built, checked in the app, not yet on real hardware

Stage 2 (JAK-88, section 4 and 5.2) is not built. Everything below is read from the code of 2026-12-11; where it differs
from sections 3 and 5.1, this section wins. Numbers are on the 1920x1080 canvas.

**Where things are** (all under `unity/Assets/Scripts/`):

| File | What it holds |
|---|---|
| `EditorPalette.cs` (new) | The group colours of 5.1, same in both themes |
| `DeckEditor.Bar.cs` (new) | `BuildToolbar` (moved out of `DeckEditor.cs`), `BarButton`, `ShowBarForMode`, `ContextBar` (the slot for the bars), `DebugBar`, `DebugBarLook`, `DebugBarButtonOnScreen` |
| `DeckEditor.Files.cs` (new) | The Import / Export menu |
| `DeckEditor.Question.cs` (new) | `Ask`, the Delete deck and Clear deck questions, `AskClearDeck`, `PanelTakesClicks` (shared with the leave question and the name and label dialogs) |
| `DeckEditor.Names.cs` | The ▼ menu (4 rows), `DeleteBlocked`, `DeleteTarget`, the label dialog |
| `DeckEditor.Leave.cs` | The "● Unsaved" words and Save's tooltip text |
| `DeckEditor.cs` | `Delete()` asks through `Ask`, the old `Confirmed` is gone; Save's and the recovery bars use `ContextBar`; the Main header |
| `DeckEditor.BanMenu.cs` | The ban list box on the context row (`#banlist`), the menu below it, the arrows gone (`CycleBanlist` stays for checks); `Modal` and `CloseBundleOverlays` know the new panels |
| `DeckEditor.Pad.cs` | Pad keys from `#<id>` names, the top zone, `PadAlongRow`, the new panels in `PadModalRoot`; `DebugMutant` moved out of the `ENABLE_INPUT_SYSTEM` block so the bar's mutants build everywhere |
| `DeckEditor.Keys.cs`, `.Focus.cs`, `.Feedback.cs` | Keys and Esc order for the new panels; `DebugTextFields` (the label field only while its dialog is open); the Main change message's position |
| `Icons.cs` | `ForBar`, `Known`, the `bar-` keys, `Seg`. The shapes are the builder's own, not 3.7's recipes |
| Checks | `DuelController.EditorCheck.Bar.cs` (new, S1-1 to S1-11), `.EditorCheck.cs`, `.PadCheck.Editor.cs` (S1-12 to S1-16), `.FocusCheck.cs`, `.cs` (the `-editormutant` argument and the pad mutant prefixes) |

**Where the build differs from the spec's numbers.** Rows 1 and 2 end where the spec says (1390), and the context row, the
name field and the ▼ are as specced (410, 612). The rest moved so the labels fit and the groups keep their gaps.

| Item | Spec (3.2) | Built |
|---|---|---|
| Save | x 656, w 78 | x 656, w 80 |
| "● Unsaved" | 738,10, 80x40 | 740,10, 90x40 (4 right of Save; it measures 89 at 18) |
| New | x 830, w 74 | x 842, w 74 |
| Decks… | x 908, w 94 | x 920, w 102 |
| Copy | x 1006, w 82 | x 1026, w 78 |
| Import / Export | x 1104, w 168 | x 1116, w 180 (its ▼ is a separate glyph at the end, the label stops before it) |
| Undo, Redo | 410 and 494, w 80 | 410 and 496, w 82 |
| Test hand | w 114 | w 118 |
| Auto-fix | w 102 | w 106 |
| Icons | 18 x 18 at x 10 | 22 x 22 at x 8 (so the shapes read at 1280x720); the label still starts at 34 |
| Import / Export menu | 832,52, 440x140 | 856,52, 440x140 (right edge under the button's, 1296) |
| Ban list menu | not given | 950,140, 440 wide, at most 920 tall (right edge with the box, 1390) |
| Main header | 126 (unchanged) | 410,134, 980x18, overflowing |

Same as the spec: Back 1310 w 80, Sort 590 w 76, Recipe 800 w 94, Build around card 898 w 180, Clear deck 1268 w 122; the
name menu 410,52, 330x168 with 322x40 rows; the context row's status line 410,100, 690x36 and the ban list box
1110,100, 280x36; the label dialog and the questions 560 wide, 220 tall, centred. The pad's top zone is y below 138 (was
126), so the ban list box is a pad item of the top part and the bar has three pad rows.

**Stage 1 stop-gaps that stage 2 replaces.**

- **The change message's position.** Main's message now ends 8 left of the ban list box (x 806, 296 wide, y 127). While
  the recovery bar is up it moves to y 137, so it reaches 9 into the grid's first row (152) until it fades. Extra and
  Side keep their old place. Stage 2's 4.9 places it for good.
- **The bars' slot.** Save's "replaces most" bar, the rename bar and the recovery bar all sit in the status line's slot
  (410,100, 690x36), their buttons 36 tall at y 0. They were 406,92, 998 wide.
- **The Main header's y.** 134, not 126, so its letters start under the context row's bars (100 to 136). The grid still
  starts at 152. Stage 2 moves both (4.1).

**Found, not fixed.**

- **The rename bar's slot cuts ordinary names.** Its words get 348 wide (the Rename, Save as new and Cancel buttons take
  the rest of the 690). The names are cut with "…" and the sentence stays whole; the tooltip has the whole question
  ("Rename <old> to <new>, or save it as a new deck?"). Found by the builder, left for stage 2.
- **The ban list menu may leave a stale pad opener** when it is shut by picking a list. Reported by the builder; no row
  covers it. The Import / Export menu, the label dialog and the questions switch off at once (`SetActive(false)` before
  `Destroy`), so the pad's panel stack sees them gone in the same frame.
- **The highlight frame of a question opened by the mouse is hidden** until a key or the pad is used. The same as every
  other screen, by design (the mouse hides the frame).
- **From the independent test pass (2026-12-11, `build/qa-editor-s1e`): no player-facing defect.** What it left is in
  JAK-115: Delete of a changed deck probably leaves its recovery copy (traced, not run); in the campaign, Delete is not
  refused for the deck you play; row S1-14 passes with its own mutant `swallow` on; the `redesign-*` shots carry the
  check's cursor diamond; no shot shows the recovery bar. One row was fixed after the pass: the recovery-bar row read the
  change message while it was still fading in (3 of 20 runs), and now waits for the fade.

**Verified.** `-editorcheck` (270 rows, 51 of them the bar's: `-editorrows bar`), `-padcheck` (216), `-focuscheck` (94),
`-searchcheck` (89), `-copiescheck` (69), `-pickercheck` (71), `-layoutcheck` (85), `-startupcheck` (8) and
`-themecheck` (98), with mutants (`-editormutant`, `-padmutant`; the names are in DEVELOPING.md, "Deck editor check
switches"). The counts are the ones the stage's last test pass reported, not re-run for this section. All runs were
muted. The window sizes are 1280x720, 1280x800 and 1920x1080 (the fit row sets them itself and puts the window back).

**Not verified.**

- A real controller, the Steam Deck, and Windows.
- Audio (every run was muted).
- Hover tooltips drawn on screen. The rows read the tooltip's title and body, not the picture of it.
- The "Import a .ydk file…" system panel (the rows stop at the menu row).
- A real cup started from the Weekend Cup screen. The lock rows set `DeckEditor.CupLocked` directly.

### Stage 2 (JAK-88, layout and legibility): built, checked in the app, not yet on real hardware

Everything below is read from the code of 2026-12-11; where it differs from sections 4, 5.2 and 6, this section wins.
Numbers are on the 1920x1080 canvas.

**Where things are** (after the 2-0 split, under `unity/Assets/Scripts/`):

| File | What it holds |
|---|---|
| `EditorType.cs` | `Floor` (a property, 18), `Reading`, `Size`, `Lift`, `Scale` |
| `CardDetail.cs` | Three editor-only overrides, null in the duel: `TextSizeOverride`, `TagSizeOverride`, `FloorOverride` (the last also gives the printing box its short more-line, "+28 versions · 29 copies") |
| `PlainCards.cs` | The badged face's reserve for the bigger badges: the name ends at 0.72, the level chip and the Link grid sit right of the window, out of the top band |
| `DeckEditor.Deck.cs` | The grids (`PerRow`, `TileSize`, `TilePitch`, `SectionTop`, `SlotCentreX`, `NearestInRow`), the Legal chip, the problems block (a `ScrollRect`), the charts and the Levels key, the tiles' marks (`KindLetter`, `Badge`, `StarterStar`) |
| `DeckEditor.Left.cs` | `LayoutLeft` (the stack), `FitDetailBox`, `FitReading`, the bot test's three states, `LiftCardPanel` |
| `DeckEditor.Search.cs` | The role chips, pickers, active row, result captions, the help and keys line (`FitHints`), `DebugHints`, `DebugTargets` |
| `DeckEditor.Filters.cs` | The More panel (its inside keeps its own sizes; `MoreLabel`) |
| `DeckEditor.Feedback.cs` | The change message (`PillTop`, `PlaceMainPill`, `SetPillText`, `DebugPillWords`), the problem links (`#problem-<n>`) |
| `DeckEditor.cs` | `Change` and its status words (`SetCardStatus`, `ClearCardStatus`), Delete's recovery clean-up, Save's bars, the Decks list, the test hand |
| `DeckEditor.BanMenu.cs` | `HiddenTwins` (one row per list), the menu shut at once on a pick |
| `DeckEditor.Pad.cs`, `.Focus.cs`, `.Copies.cs`, `.FindPacks.cs`, `.Bar.cs`, `.Names.cs`, `.Leave.cs`, `.Question.cs` | Pad keys and moves across rows, the frame's returns, the right stick on the problems block; the Copies button and pick chip positions; the context bars' geometry; the dialogs' text at the floor |
| Checks | `DuelController.EditorCheck.Layout.cs` (new: S2-1, 3, 4, 6, 8, 9, 12, 13, 15, 16, 17 and the shots), `.EditorCheck.cs`, `.EditorCheck.Bar.cs`, `.FocusCheck.cs` (S2-2, S2-11), `.SearchCheck.cs` (S2-7, S2-10), `.PadCheck.Editor.cs` (S2-2, S2-2b, S2-14), `.CopiesCheck.cs`, `.PlainCheck.cs`, `.TextRule.cs` (the editor's floor), `.cs` (the layout check's editor names row, the `-editormutant` and `-padmutant` names) |

**Where the build left the spec.**

| Item | Spec | Built |
|---|---|---|
| Main's change message | top 137, 296x40 | top 138 (header 140 − 2), so it starts where Save's bars (406,98,998x40) end and the recovery bar never covers a pixel of it. Extra 601 and Side 733 as specced |
| Versions panel (ART, CARD TEXT) | 58 tall | 62 tall: captions 24 high (a caption at 18 needs it), the controls at y 26 |
| Opening hand block | 94 | 96 (caption 24, odds 72) |
| Bot caption | 20,866,360x20 | 20,862,360x24 |
| Campaign worst-case card | 446 tall | 440 (the 96 px detail block, the 96 opening hand, the 62 versions panel, three 6 px gaps) |
| Result captions | reading size, scaled | 18 at every Card text size: the grid's pitch fixes the 98 x 22 box |
| Role chips | all keep their icon, or drop it if the label does not fit at 18 | "Sp. Summon", "S/T removal" and "Board wipe" drop their icon; the other seven keep it (S2-13 asserts exactly these three) |
| Picker labels | a "▼" at the end | cut with a tooltip that says them whole; the Sort picker shows its value alone ("Best match ▼") |
| Plain badged face | badge corner reserved | the level chip and a Link's grid also moved out of the top band (chip at 0.62,0.22; grid at 0.78,0.29) |
| Copy-pick chip | 2 px left of the kind letter | the same, and as wide as the kind letter (16 or 18) and 2 taller |
| Problems list | first seven, then "...and N more" | the same (kept) |
| `EditorType.Floor` | `const int` | a property, so `type:floor14` can lower it; use it only where a value is read at run time |
| Change message words | the single add only | also merged: "+ Name ×2 (2 of 3)"; over a limit: "+ Name (2, 1 allowed)" |
| Undo, Redo | "as today" | "Undone: + Name ×2": the step's own words, with no count |
| The card detail's "more versions" | not specced | in the editor "+28 versions · 29 copies" (the duel keeps "and 28 more versions · 29 copies"), so the first printing still fits at 18 |
| The card panel's small lines | inside `CardDetail` | lifted from `DeckEditor.Left.cs` (`LiftCardPanel`), after every layout, so the duel's `CardDetail` keeps its sizes |

**Decided during the build (architect, 2026-12-11).**

- Hover tooltips are outside the editor's floor of 18. They are shared UI, drawn over the editor like the Picker panels, and
  keep 14. The reviewer noted that 4.4 does not list them.
- Marks on card tiles (the kind letter, the badges, the starter star, the copy-pick chip) keep the card face's floor of 7 px
  on screen. They are found by name in the text rule.
- An add over a ban list's allowance is let through and reads "+ Name (k, n allowed)"; the Legal label and the problems
  block say why.

**From JAK-115, done in stage 2.**

- Delete of a deck also removes its recovery copy; a recovery bar that offers another deck stays and still restores it.
- Clear deck on an empty deck says "The deck is already empty." and records no change.
- The label dialog's body no longer ends "Decks….": it reads "Decks with the same label sit together in Decks…", then "Leave it empty for none." on a second line.
- The ban list menu is switched off at once when a pick shuts it (no stale pad opener).
- The frame returns to the ban list box (`t:banlist`) after a list is picked from the Main header's "No ban list ▼" label,
  whose own key is gone with the pick.

**Still open (JAK-115).**

- ~~Whether Delete is refused for the campaign's current deck.~~ **Decided (owner, 2026-12-12): refuse it.** Built after
  stage 2: in the campaign, Delete deck… is off for the deck you play ("{deck} is the deck you play in the campaign.
  Choose another deck on the campaign page first, then delete this one."); other campaign decks stay deletable. One new
  row among the bar rows, mutant `delete:current`; `-editorcheck` is 326 rows and `-editorrows bar` 53 from that commit on.
- Row S1-14 has no mutant that can fail it. With `swallow` on, a second guard blocks the same buttons, so the row still
  passes. The row guards the outcome, not one switch.

**Verified.** By the checks agent's proving on the finished tree (`build/qa-editor-s2e`, all runs muted, 0 failed in each,
every mutant run once; the mutant names are in DEVELOPING.md, "Deck editor check switches"):

| Check | ok lines |
|---|---|
| `-editorcheck` | 325, at 1280x720, 1280x800 and 1920x1080 (`-editorrows layout` 55, `-editorrows bar` 52) |
| `-padcheck` | 221 |
| `-focuscheck` | 98 |
| `-searchcheck` | 92 |
| `-copiescheck` | 69 |
| `-pickercheck` | 71 |
| `-layoutcheck` | 95, at 1280x800 |
| `-plaincheck` | 39 |
| `-startupcheck`, `-themecheck` | 8 and 98, both run with the real pictures |

The other checks ran with no pictures (an empty `-pics` folder and `-hdpics off`).

**Independent test pass** (Evidence Collector, a fresh build `build/qa-editor-s2ev`, 2026-12-11): every count above
matched its rerun exactly, `-editorcheck` also 325 ok with the real pictures, and all 24 mutants failed the rows they
should. No defect that blocks a player. The duel's card panel and the plain faces on the board look the same as on the
stage 1 build (`-layoutcheck`, `-plaincheck` and `-clickcheck` shots compared side by side). The owner's 10 deck files,
copied to a scratch folder, all open with their tiles and chip drawn and no error logged. A probe crossed 48/49 by add,
Undo, Redo, Sort, drag and the pad, ran Card text size Normal, Large and Larger in both modes, cancelled and finished a
bot test, and opened an old CRLF deck file and one with unknown card codes: all right. What it left is in JAK-115: a
long search query's chip overflows its box; free-play captions under pictured results show about 9 characters at
1280x720; a deck file with more than 60 Main cards draws only 60 tiles (also on stage 1); a merged message for a card
whose name ends in ")" misplaces its "×N" (traced, not run); and some weak rows (S2-4 never reaches the 4-line worst
case, S2-1 never crosses 48/49 by a real change).

**Not verified, and known.**

- With no pictures, `-themecheck`'s face audit finds blank faces on the editor and the versus screen. It does the same on the stage 1 build, so it is older than stage 2: not a stage 2 failure.
- A real controller, the Steam Deck, and Windows.
- Audio (every run was muted).
- Hover tooltips drawn on screen. The rows read the tooltip's title and body, not its picture.
- The "Import a .ydk file…" system panel.
- Changing Card text size while the editor is open (by the code only the hints refit at once; the left column refits on
  the next redraw).
- 3456x2168.
