# Pickers and a second controller style (design spec, 2026-12-03)

Design only, no code changed. Written by the UI Designer agent from the owner's week-long playthrough notes,
`build/design-pickers-2026-12-03/INVENTORY.md` (checked against the code where this spec relies on it),
CONTROLLER-NAV-RESEARCH-2026-12-03.md, HOVER-DESIGN-2026-11-07.md, EDITOR-CLICK-FOCUS-SPEC-2026-11-19.md,
RECIPES-LESSON-SPEC-2026-11-29.md and the code. The code wins. All sizes are reference pixels on the 1920x1080 canvas.

## A. What the player gets

- **No more clicking through long lists.** Every long `< >` list becomes one **Picker**: a panel with the whole list,
  grouped, with the current choice ticked and in view. You click a row, or move to it and press Enter or A. Lists over
  12 rows can be searched by typing. Short lists of 2 to 6 values (settings, chips) keep their stepper.
- **Picking a deck** on the campaign page and on the versus page opens a Picker. On the versus page it shows your decks
  first, then the recipes you can borrow, newest first. Every row says whether the deck can duel here.
- **The Recipe Book opens on what you just unlocked.** It shows the newest recipes first, with a NEW group at the top.
  A sort switch also offers Strongest first and Circuit order (today's order).
- **The editor's recipe menu becomes a Picker** with search and sort. A second button, "Build as a new deck", builds the
  recipe and goes straight to Save as. That is the owner's "load it and save it as my own" in one step.
- **A second controller style, "Highlight".** You move from item to item with the D-pad or the left stick, the current
  item is framed, and A chooses it. There is no pointer. It works on every screen, the duel board and the deck editor
  included. The current style, "Cursor", stays exactly as it is, and you choose the style in Settings. The mouse and
  keyboard keep working in both styles.

## B. The Picker component

### B.1 Closed control (the select box)

```
 YOUR DECK
 +----------------------------------------+-------+
 | Mirror Gate Burn                       |   v   |      x30 y(top+32) w480 h44
 +----------------------------------------+-------+
```

- The box: `T.Well` fill, 1 px `T.TextFaint` edge, the full `UiHover` button states. The label is Subhead strong,
  14 px left padding, one line, shrinking to `UiTheme.Floor`. The right segment is 44 px wide with a 1 px divider and a
  "▾" glyph. The whole box is one click target, so the label opens the list too. Tooltip: "Choose a deck".
- **< > quick-steps stay beside the two deck Pickers** (Owner decision 4, decided: keep them). On the campaign page
  and the versus page a 44 px "<" sits left of the box and a 44 px ">" right of it; the box narrows to fit. They step
  one deck at a time in the Picker's own order (B.4: your decks first), wrap as today, and act as today (the campaign
  page saves each step). Other Pickers (recipes, opponents, partners) get no arrows. Steppers that stay steppers keep
  theirs.
- On the versus page the deck line itself becomes the box: panel x30 y486 w720 h44, label
  `Deck: <b>{title}</b>  {note}`, with a right segment of 150 px that reads "Change ▾". The two arrows
  (CampaignScenes.cs:277-278) stay, beside the box (Owner decision 4). The hint at y836 becomes: "Change deck: pick one of yours, or borrow a
  recipe you've unlocked (a loaner win pays half DP)."

### B.2 Open panel layout

```
 x400                                                                         x1520
 +----------------------------------------------------------------------------+ y110
 | CHOOSE YOUR DECK                                  86 decks             [x] | 64
 | [ Type to search...                     ] [ Sort: Newest first ]          | 56 (only when >12 rows)
 | +------------------------------------------+ +---------------------------+ |
 | | YOUR DECKS  4                            | | Mirror Gate Burn          | |
 | | ✓ Mirror Gate Burn   your deck  ★★★☆ Ready| | Your deck · 40 / 12 / 5   | |
 | |   Dragon Toolbox     your deck  ★★☆☆ 2 pr.| | Strength ★★★☆☆            | |
 | | BORROW A RECIPE  71                      | | Ready to duel.            | |
 | |   NEW Rose Garden    Iris       ★★★★ Half | |                           | |
 | |   ...  15 rows of 44                     | |          [ Choose ]       | |
 | +------------------------------------------+ +---------------------------+ |
 | Enter choose · Esc close · type to search                                 | 52
 +----------------------------------------------------------------------------+ y970
```

- **Dim:** a full-screen `T.Scrim` at 0.55 under the panel. A click on it closes the Picker with no change.
- **Panel:** 1120 x 860 at (400, 110), `T.PanelDeep`, a 2 px `T.Focus` outline. A short list shrinks the panel to fit,
  with a minimum height of 320, and stays centred.
- **Header (h64):** the title (Title role, gold, x24 w600); the count, Caption `T.TextDim`, right-aligned at x760 w220;
  a close button "×" 48 x 48 at x1056 y8.
- **Search row (h56):** shown only when the list has more than 12 selectable rows. The search box is x24 w520 h44 with the
  placeholder "Type to search". The sort chip (where the use has sorts) is x560 w260 h44: "Sort: {name}". It is a
  stepper: left-click goes to the next sort, right-click to the previous one.
- **List:** x16, w680, 15 rows visible (660 tall). Row pitch 44 (a 42 px row plus a 2 px gap), touch-sized. Group
  headers are 36 tall: gold Small strong text, with the group's count in `T.TextDim`.
  - **Row columns:** marker x8 w28 ("✓" in `T.Good` on the current item); title x40 w300 (Body, one line, shrinking to
    the Floor); second column x346 w130 (Small, `T.TextMuted`); right column x480 w192 (Small, right-aligned).
  - **NEW tag:** a 46 x 20 green tag (`#2F8F4A`, "NEW") before the title. The title moves 52 px right to make room.
  - **Fills:** the current item uses `RowSelected`, the others `RowB`, hover uses `HoverStyle.Row`, and a disabled row
    uses `T.TextFaint` text.
  - **The cursor** is the gold `ArrowNav.Mark` frame, 2 px, as in the recipe menu today.
- **Preview (x712 w392 h660):** `T.Panel` fill. It updates as the cursor moves: the title (Subhead), then lines (Small).
  The primary button "Choose" sits at the bottom (x24, w344, h52). An optional second button sits above it (B.4).
- **Footer (h52):** the hint line, Small `T.TextMuted`. With a controller it shows the pad's words (E.4).
- Pickers with no preview (the short ones) are 720 wide at x600. The list is then x16 w688 and the columns stretch.

### B.3 Behaviour

| Do | Mouse | Keyboard | Controller (both styles) |
|---|---|---|---|
| Open | click the box | Enter on a focused box; the screen's own key (editor R) | A on the box (Highlight) or a cursor click on it |
| Move | hover moves the cursor (ignored for 2 frames after opening, as RecipeMenu does) | Up / Down, headers skipped | D-pad or left stick up/down, with hold repeat (E.2) |
| Page | wheel: one notch = one row (44 px) | Page Up / Page Down = 15 rows; Home / End | LT / RT = 15 rows |
| Jump group | - | Ctrl+Up / Ctrl+Down or Tab / Shift+Tab | LB / RB |
| Choose | click a row (chooses and closes) | Enter | A |
| Second action | its button | Shift+Enter | Y |
| Sort | the chip | F2 cycles | View cycles |
| Search | type anywhere while open | letters, digits and space go to the box; Backspace edits | X opens the on-screen keyboard (C4; until then X is hidden) |
| Cancel | click outside, or × | Esc clears the search first, then closes | B closes |

- The ends **stop**; nothing wraps. That matches RecipeMenu and BanMenu today.
- While open, the Picker takes every key and pad button. `ControllerSupport.Back/Page/North/Terms` handlers in
  DuelController.cs:672-690 must return when `Picker.AnyOpen`, as Back already does for `KeyConfirm.AnyOpen`. In the
  Cursor style the Picker marks itself as an ArrowNav screen in front (`FrontFrame`), so the D-pad drives its cursor and
  A is its Enter, the same path the shop uses today.
- The filter is case-insensitive substring over the title, the second column and the item's extra search words. Groups
  with no match hide. With no match the list shows one line: "Nothing matches "{text}". Backspace or Esc clears it."
- Opening puts the cursor on the current item, centred in view; with none, on the first selectable row.
- A choice closes the Picker, then calls `onPick`. The screen redraws as it does after a step today, except that the
  versus page redraws with `cycled: true` (so the Scout panel does not pop).

### B.4 Content per use

| Use | Title | Groups and order | Second / right column | Preview | Second action |
|---|---|---|---|---|---|
| Campaign YOUR DECK (A3) | CHOOSE YOUR DECK | YOUR DECKS: the current deck, then the most recently used, then A-Z | "your deck" / stars + "Ready" or "{n} problems" under this circuit's rules | sizes, strength, the verdict and the first 3 problems | - |
| Versus deck (A1, all handlers) | DECK FOR THIS DUEL | YOUR DECKS (as above); BORROW A RECIPE (newest unlocked first, D.2); BORROW FROM THE LIBRARY (beaten Library decks, cup order) | owner's name ("your deck" for yours) / stars + "Ready", "{n} problems" or, for loaners, "Half DP" | the verdict; for a loaner, "Loaner: a win pays half DP." and this duel's list changes (`LoanerChanges`) | - |
| Alley/Brackets deck (A1 variant) | DECK FOR THIS TABLE | YOUR DECKS only | as campaign | as campaign | - |
| Editor recipe menu (RecipeMenu) | BUILD FROM A RECIPE | YOUR RECIPES; UNLOCKED RECIPES; NEED MORE CARDS (under a quarter owned, disabled, why: "Own a quarter of its cards to build it. The Recipe Book sells its pack.") | owner or "your .ydk" / "{n}% owned" | owner, strength, % owned, ban list fit | "Build as a new deck" (builds, then opens Save as with the title filled) |
| Free Duel character (A6), tag seat (A8), bot test opponent (A10) | CHOOSE A DUELIST | MET (beaten or faced, A-Z), EVERYONE ELSE (A-Z) | style word / number of decks | their style summary and deck titles | - |
| Free Duel deck, tag seat deck, bot test deck | CHOOSE THEIR DECK | THEIR DECKS (the character's own first), ALL DECKS (A-Z) | owner / stars | strength, the ban list it fits | - |
| Tag partner (A4) | CHOOSE A PARTNER | AVAILABLE (A-Z) | their deck / bond | style, their deck | - |
| Alley stake (A2) | CHOOSE YOUR STAKE | SPARE CARDS, cheapest first | rarity / value in DP | card name, rarity, grade, value | - |
| Editor Seen-in-duels chip (A12) | CARDS SEEN IN A DUEL | DUELS, newest first | opponent / date | the duel's line | - |

- Sorts: the versus and editor recipe Pickers offer "Newest first", "Strongest first" and "A-Z". The editor adds "Most
  owned". The chosen sort is kept per Picker in PlayerPrefs (`picker.sort.<id>`).
- **Recently used** (Owner decision 5) is a new optional save line, `deckused <name>`, holding the last 8 decks
  duelled with, most recent first. It is written when a duel starts. An old save has none, so the list falls back to A-Z
  after the current deck.
- **Favourites:** none (Default chosen). Recently used covers the need with less to build.
- **Empty states:** campaign, "You have no decks yet.", with a "New deck" button in the preview spot. Versus with no
  loaners: the BORROW group is omitted and a line under YOUR DECKS reads "Beat a duelist to borrow their deck here." A
  character with no decks: "No decks for {name}."

### B.5 Code it grows from and interface

It grows from `DeckEditor.RecipeMenu.cs`: the invisible click catcher, the header rows, the clamp stepping, the scroll
into view, and `ArrowNav.Mark`. It becomes a standalone `Picker.cs` that every screen can use. RecipeMenu and BanMenu
keep their own code until P2, when RecipeMenu moves onto the Picker. BanMenu stays (13 lists; it only gains pad keys).

```csharp
public enum PickerTone { Normal, Good, Warn, Muted }          // also says it in words, never colour alone
public sealed class PickerItem
{
    public string Id = "";            // returned to onPick
    public string Title = "", Second = "", Right = "";       // Right may hold rich text (stars)
    public PickerTone Tone = PickerTone.Normal;
    public string Group = "";         // header text; items arrive in display order, grouped
    public bool Enabled = true; public string DisabledWhy = "";
    public bool IsNew;
    public string SearchWords = "";
    public Func<string>? Preview;     // rich text, built when the cursor lands
}
public sealed class PickerSpec
{
    public string Id = "", Title = "", CurrentId = "", Empty = "";
    public IReadOnlyList<PickerItem> Items = Array.Empty<PickerItem>();
    public IReadOnlyList<(string name, Func<IReadOnlyList<PickerItem>, IReadOnlyList<PickerItem>> order)>? Sorts;
    public bool PreviewPane = true;
    public (string label, Action<string> act)? Second;
    public (string label, Action act)? EmptyAction;
}
public static class Picker
{
    public static bool AnyOpen { get; }
    public static void Open(RectTransform parent, PickerSpec spec, Action<string> onPick, Action? onClose = null);
    public static void Close();
    public static RectTransform SelectBox(RectTransform parent, float x, float y, float w, float h, string label,
        Action open, string tip, float segment = 44, string segmentLabel = "▾");
    // checks
    public static List<string> DebugRows();      // "# GROUP n", "✓ title · second · right", "- empty line"
    public static string DebugCursor { get; }
    public static void DebugType(string text);
    public static Vector2? DebugRowOnScreen(string title);
}
```

## C. Every cycler decided

| # | Decision | Reason |
|---|---|---|
| A1 versus deck | Picker | Own decks plus 100-150 loaners: the worst cycler in the game. |
| A2 Alley stake | Picker (P2) | Spare cards can number in the hundreds. |
| A3 campaign YOUR DECK | Picker | It is the owner's complaint; legality shown per row. |
| A4 tag partner | Picker (P2); partner deck stays a stepper, gains keys | Partners grow with beaten duelists; a partner has 1-3 decks. |
| A5 Alley exhibition | Stepper, gains keys | Met headliners are few. |
| A6 Free Duel character and deck | Picker (P2) | About 113 characters and the whole deck library. |
| A7 dev panel matchup | Unchanged | Dev-only (`-dev`). |
| A8 tag setup | Picker (P2) | Same lists as A6. |
| A9 editor ban list | Stepper plus its existing menu; the menu gains pad keys | 13 lists; the menu already exists. |
| A10 editor bot test | Picker (P2) | Same lists as A6. |
| A11 art / text versions | Stepper, unchanged | A handful per card. |
| A12 search chips | Steppers stay; Seen-in-duels becomes a Picker (P2) | Fixed small lists, except one entry per logged duel. |
| A13 filter row and result pages | Unchanged | Paging, not choosing; Page keys and LB/RB already work. |
| A14 settings rows | Steppers, gain Left/Right on the focused row | 2-5 values each. |
| A15 volume steppers | Unchanged | Already take keys and the D-pad. |
| A16 Album pagers | Unchanged | Already ArrowNav and LB/RB. |
| A17 card detail Artwork chip | Stepper, unchanged | A few styles. |
| A18 foil, hands, chain prompts | Unchanged | 2-3 values. |
| A19 prompt scroll arrows | Unchanged | Scrolling; Highlight auto-scroll makes them optional. |

## D. Recipe Book order

**What exists.** No unlock time is stored. A recipe counts as unlocked while `Profile.MatchWins` holds a won match where
that duelist plays that deck (RecipeBook.cs:98-131). `MatchWins` is a count per match, with no order. `Profile.Seen`
holds `RecipeBook.SeenKey` once a recipe's detail was shown. Strength is `DeckStrength.StarsFor(_state.Ratings, deck)`
(Elo bands; some decks are unrated).

**What must be added (engine).**
- `Profile.RecipeStamps: Dictionary<string,int>` (recipe Key → order number) and `Profile.RecipeSeq`, saved as optional
  lines `recipeat <seq> <key>` and `recipeseq <n>`. The Profile reader already ignores unknown keys
  (Profile.cs:1632-1641), so a newer save opened in an older build loses nothing that build needs.
- `RecipeBook.Stamp(Circuits, Profile)`: every unlocked recipe with no stamp gets `++RecipeSeq`, in `All()` order. It
  is called after each duel result that records a win (circuit, Tag Cup, guest) and once after load.
- **Old saves:** the first load stamps everything already unlocked in circuit order, so "newest" reads as the latest
  circuit first. That is a sensible order and needs no migration code beyond the call. New Game+ keeps the stamps.

**Orders** (a segmented switch at x40 y110 w640 h44: "Newest" · "Strongest" · "Circuit"; the list viewport moves to
y162 h838; keys O or F2, pad View; saved in PlayerPrefs `recipebook.order`):

| Order | Groups, top to bottom |
|---|---|
| **Newest** (recommended default) | NEW (unlocked, not yet seen; newest stamp first) · UNLOCKED (newest stamp first) · MY RECIPES · LOCKED (next to unlock first, in circuit order) |
| Strongest | UNLOCKED (Elo high to low; unrated last, newest first among them) · MY RECIPES · LOCKED |
| Circuit | today's order: MY RECIPES first, then band headings with locked rows in place |

- The groups are worked out when the book **opens**. A NEW row stays in the NEW group while you browse, even after its
  detail marks it seen, so rows never jump under the cursor. It moves at the next open.
- The NEW tag, the header's "{n} new" and the campaign button's "Recipe Book ({n})" stay as they are.
- **Opening:** the list sits at the top and the first NEW row is selected, else the first row. Reopening from a lesson
  keeps `Reopen(key)`.
- **"MY RECIPES"** moves below the unlocked recipes in Newest and Strongest. Its "Import .ydk" button moves to the
  screen header (x1540 y22 w160 h46, left of Back), so importing never needs scrolling.
- The loaner group in the versus Picker uses the same stamps, so both screens agree on "newest".

## E. The second controller style

### E.1 Name and setting

Candidates: **Highlight** (recommended: it says what you see, and the code and docs already call the gold frame "the
highlight"), **Step**, **Classic**.

- **Where:** Settings, CONTROLLER section. The first row, today's info-only "Controller: Plug and play", becomes
  **"Controller style"**, with the value button cycling "Highlight" / "Cursor".
  Help text: "Highlight: the D-pad or left stick moves a frame from item to item, and A chooses. Cursor: the left stick
  moves a pointer that A clicks, and the D-pad jumps it." Saved in PlayerPrefs as `pad.style`.
- A second new row, **"Button names"**, takes Auto / Xbox / PlayStation / Nintendo, default Auto (Default chosen).
- **No "Auto" style.** Both styles are pad styles. The mouse and keyboard always work, last input wins.
- **Default:** Cursor until the duel board (C2) ships, then Highlight for players who never chose (Owner decision 2).
- **Quick switch:** L3 (left stick press), a new bindable action "Switch style". It is an escape hatch if Highlight ever
  cannot reach something (Default chosen).
- **InputMode:** Highlight driving counts as highlight mode: `InputMode.Pointer` is false, hover looks are off and the
  frame shows. A real mouse moving more than 2 px returns to pointer mode: the frame hides, the item is remembered. The
  next D-pad, stick or A press brings the frame back on the remembered item if it is still on screen, else on the item
  nearest the mouse, else on the screen's start item.

### E.2 Focus model

- **Exactly one focused item per screen** while Highlight drives. Every screen, overlay and modal has a start item.
- **Start focus:** a screen's primary action (green or red `T.Primary` button, the next-up Duel), else the current
  choice, else the first item in reading order.
- **Focus memory:** per screen, by a stable key: a registered id, else the label text plus a position bucket. A rebuilt
  screen restores the key, or the nearest item to its old position. On return to a screen, the last item comes back.
- **Moving:** spatial search inside the current **zone** first (today's `Snap` scoring: a 45° cone, along + 2.5 × across).
  At a zone edge it follows the zone's explicit link if there is one, else it searches spatially across zones.
- **Edges:** grids, rows and lists stop. Only lists of 8 or fewer items wrap, and only on a fresh press, never while held.
- **Hold repeat:** a 0.40 s delay, then 10 steps/s. In lists of 40 or more, after 1.2 s, 20 steps/s. The left stick counts
  as a direction past 0.5 tilt, with the same repeat. The right stick scrolls the focused list or text, as it does in the
  editor today.
- **Auto-scroll:** a focused item inside a ScrollRect is scrolled fully into view with one row of margin. Moving past
  the last visible row scrolls one row and searches again, so off-screen rows are reachable.
- **Modal trap:** a dialog, `KeyConfirm`, Picker or menu keeps the focus inside itself. On close, the focus goes back to
  the item that opened it.
- **Clicks:** A is a left click on the focused item, X a right click. This keeps every existing click meaning.

### E.3 The highlight's look

- **Menus, rows, buttons:** the existing gold `KeyFrame` (`#FFC940`), 4 px, plus a 2 px outer edge of `#121620` at 0.9
  so it reads on light and gold surfaces. It is drawn on the controller canvas (order 100) so masks never clip it. A
  gentle alpha pulse runs from 1.0 to 0.75 over 1.2 s; Reduced motion turns the pulse off.
- **Cards** (board, editor, packs): the editor's white `CardFocus` ring (3 px, with a gap) plus the card's own lift. Gold
  already means "playable" on the board and "in deck" in the editor, so gold would mislead there.
- **Not colour alone:** the frame is a shape, and cards also lift. Contrast: gold on `#121620` is about 11:1, and the white
  ring is above 12:1.

- **Marker (Owner decision 8):** on the duel board and on card grids the gold diamond rides with the frame, at the
  focused item's lower right corner, and slides between items. Menus and lists show the frame alone.

### E.4 Button legend

The bottom strip that exists today (1100 x 26, `PlaceLegend`) shows the **context** for the focused item, one line, at
most 7 entries. Words come from the binding and the pad family (`Gamepad.current` type, or the Button names setting):

| Position | Xbox / Deck | PlayStation | Nintendo |
|---|---|---|---|
| south / east / west / north | A / B / X / Y | Cross / Circle / Square / Triangle | B / A / Y / X |
| shoulders / triggers | LB RB / LT RT | L1 R1 / L2 R2 | L R / ZL ZR |
| select / start | View / Start | Create / Options | − / + |

Words, not glyph icons, because the fonts carry no pad symbols. Example legends:
- Menu: "A  choose  ·  B  back  ·  L3  cursor style".
- Duel hand: "A  play  ·  X  card menu  ·  Y  phases  ·  hold LT  ask to chain  ·  hold RT  check field  ·  R3  read  ·  B  back".
- Editor result: "A  add  ·  X  add to Side  ·  Y  favorite  ·  LB/RB  page  ·  LT/RT  results / deck  ·  Start  deck menu".

### E.5 Hover-only information, drag and text

- **Hover:** in Highlight style the invisible virtual mouse is **parked at the focused item's centre**. Every hover
  handler that exists runs unchanged: `TipOnHover`, `HoverTip`, the duel's card detail, CampaignScreen's hover help, the
  editor's lift. Tooltips appear after their normal delay.
- **Drag:** no drag is needed. Editor actions become buttons (E.7). The board's drag-free actions already exist.
- **Text entry** (searches, deck names, labels, Save as, the Picker's search):
  - A on a text field opens an **in-game on-screen keyboard**: a 1000 x 430 overlay at the bottom centre with the field
    preview and 4 rows of 10 keys, each 88 x 72 (a-z, 0-9, space, - ' .).
  - Keys: X backspace, Y space, LB/RB move the caret, Start done, B cancel. Shift is a key.
  - A physical keyboard types as usual. On a Steam Deck, Steam+X still opens Steam's own keyboard.
  - Steam's floating keyboard API is not used: Steamworks is not integrated (G).

### E.6 Technical approach

Options considered:
1. **Unity Selectable navigation:** rejected. Most targets are `Ui.Clickable` rows, cards and discs, not Selectables. The
   screens rebuild on every step. A mouse click clears the selection.
2. **Extending ArrowNav to every screen:** rejected. ArrowNav is per-screen index stepping and would need code in every
   screen.
3. **A focus manager over the existing Snap target discovery, with optional zones:** **recommended**.

The recommended design:
- New `PadFocus` (a MonoBehaviour beside `ControllerSupport`). It reuses `ControllerSupport.Targets()`, moved to a shared
  `ClickTargets.Find()` and cached per frame, invalidated on press. Screens may register zones for order and links;
  unregistered screens still work through the discovered targets.
- **Clicks and hover go through the existing virtual mouse:** the mouse is parked and `Send()` is called. No synthetic
  events, and every existing click path is kept.
- **ArrowNav screens stay as they are.** When `ArrowNav.ScreenInFront`, the D-pad and A go to ArrowNav, as Highlight mode
  does today. New: `ArrowNav.Read` reports an edge hit (a move that stayed put). PadFocus then moves spatially out of the
  list to the screen's other buttons (Back, Build).
- **The deck editor and the duel board implement `IPadScreen`.** They keep their own focus models (the editor's `FocusZone`)
  and receive moves and buttons first.
- **Cursor style is untouched:** PadFocus does nothing unless `PadSettings.Style == Highlight`.
- **The Unity UI module:** `AssignDefaultActions` (BoardView.cs:822) binds the pad's Navigate and Submit. In Highlight
  style PadFocus clears `EventSystem` selection each frame (except an InputField being edited), so the D-pad never moves
  a hidden selection and A never also presses a selected button.

```csharp
public enum PadStyle { Cursor, Highlight }
public static class PadSettings { public static PadStyle Style { get; set; } public static string Family { get; } public static bool Persist = true; }
public sealed class PadZone
{
    public string Id = "";
    public RectTransform Area = null!;
    public Func<IReadOnlyList<(string key, RectTransform rt)>>? Items;   // null: discovered targets inside Area
    public string? Up, Down, Left, Right;                                 // zone links
    public bool Wrap;
    public Func<string?>? Start;                                          // the start item's key
    public Func<RectTransform, bool>? CanFocus;                           // narrowing (legal targets)
}
public interface IPadScreen
{
    RectTransform Owner { get; }
    bool PadMove(Vector2Int dir, bool repeat);    // true: handled
    bool PadButton(PadAction action);             // true: handled
    string? PadLegend { get; }
}
public static class PadFocus
{
    public static bool Driving { get; }
    public static RectTransform? Current { get; }
    public static void Zones(RectTransform owner, params PadZone[] zones);
    public static void Clear(RectTransform owner);
    public static void Register(IPadScreen screen);
    public static void Unregister(IPadScreen screen);
    public static void FocusOn(RectTransform target);
    public static void FocusKey(RectTransform owner, string key);
    // checks
    public static string DebugCurrentKey { get; }
    public static Rect? DebugFrameRect { get; }
}
```

**Bindings.**
- `PadAction` gains `SwitchStyle` (L3) and `Reader` (R3), so all 12 bindable buttons are used.
- The names change: Select → "Select / choose", RightClick → "Right-click / second action".
- Everything else stays: B back, LB/RB page, Y extra, Start pause, LT ask, RT check field, View terms. The swap-on-bind
  rule stays, and so does "Reset buttons" (its help text gains L3 and R3).

### E.7 Screen by screen

Existing highlights reused as-is (size S, verify plus the edge handoff): Shop and its sub-screens, Moth's van, Grading
Desk, Trader, Recipe Book, Scorebook, About, Import, Find in packs, Album.

**(1) Duel board (L).** It implements `IPadScreen`.

```
 [opp piles] [opp back row: S/T, field] [opp piles]
             [opp monster row + Extra Monster Zones]
             [own monster row]
 [own piles] [own back row]              [own piles]      [side column: detail, log]
             [hand ......................]                [prompt panel / turn controls]
```

- **Zones:** Hand; own back row; own monster row (the Extra Monster Zones join whichever monster row they sit in); the
  opponent's two rows; piles at the row ends (Deck, Extra, GY, Banished for each side); the prompt panel and turn
  controls.
- **Moving:** Up/Down change rows by column. Left/Right move along a row and onto the piles at its ends. Empty zones are
  skipped unless a prompt asks for a zone. LB/RB jump Hand → my field → opponent field → piles → prompt. When the focus is
  in a paged prompt list, LB/RB page it instead (today's `Prompt.PageBy`).
- **Start:** at your decision, the first playable hand card (the gold border), else the first pinned turn action. At a
  card selection, the first legal target. During the opponent's turn the focus may roam to read cards.
- **Card read-out:** the focused card fills the detail panel at once (the hover path). R3 opens the full reader
  (`ToggleReader`). View is the next term. X is the card's right-click menu.
- **Actions:** A on a card does today's click: the prompt panel filters to that card's actions, and the focus moves to
  the first action. B goes back to the card (`FocusAt` exists). Attacks are an action on the monster, then a target
  choice.
- **Selections** (select cards, tributes, targets, sums):
  - `CanFocus` narrows the focus to legal targets plus the prompt's Finish and Cancel. Moving never lands on another card.
  - A toggles a pick. Finish is a focusable button. B runs `Prompt.Back` (cancel, else finish), as now.
- **Dialogs** (yes/no, Chain?, option lists, position, announce): modal, trapped.
  - The focus starts on the first button as drawn. Concede and leave start on "No" (Default chosen).
  - Position choices run left to right. `PromptDialogs` tabs switch with LB/RB (`SelectTab`), and long lists use
    auto-scroll in place of the scroll arrows.
- **Kept:** Y opens the phase picker; Left/Right move among the lit phases, A goes, B closes. Hold LT asks for a chain
  and hold RT checks the field, both unchanged.
- **Focus memory:** by card identity (controller, location, sequence), so a `Render` that recreates every card keeps the
  focus. A card that left takes the focus to its zone's nearest card.

**(2) Deck editor (L).** It implements `IPadScreen` over its existing focus (DeckEditor.Focus.cs).
- **Zones:** top bar (Decks…, Recipe, ban list box, Save, Save as, Test hand, Close…); search and filters (search field,
  mode chip, scope chip, More); Results (5x5, `MoveFocus`); Deck (Main, Extra and Side, `DeckStep`); the left card panel's
  buttons.
- **Moving:** at a grid edge the focus moves spatially to the next zone. LT/RT jump straight between Results and Deck.
  LB/RB page results (as now).
- **Results:** A adds to Main/Extra (`KeyAdd`), X adds to the Side (`KeySide`), Y favourite.
- **Deck:** A takes that copy out (`KeyRemove`), X moves it Main ↔ Side, Y favourite.
- **No drag:** the change messages with Undo already show every change.
- **Start opens a "Deck menu"** (a short Picker without preview): Undo, Redo, Sort, Clear, Test hand, Save, Save as.
- The left panel follows the focus, the right stick scrolls its text (as now), and R3 opens the reading view.
- The recipe, ban list and Decks… lists open as Pickers or menus with the B.3 controls.

**(3) Campaign map and circuit detail (M).**
- **Zones:** header buttons; district tabs; the circuit list or map nodes; the detail panel (match rows with Duel and
  Scout, the YOUR DECK box, Edit deck, New deck); Library, Ladder, Alley and Guests use the same detail-panel zone.
- **Start:** the next-up Duel button.
- **Moving:** LB/RB switch the district tabs (Circuits / Library / Back Alley). Map nodes use spatial search. Hover help
  shows on focus (the parked pointer). B and T keep their keyboard shortcuts.

**(4) Shop and packs (S).** ArrowNav as built. New: the edge handoff reaches Back and the other non-list buttons. A pack
opening uses the card ring for its cards. `KeyConfirm` is unchanged.

**The rest:**

| Screen | Work | Size |
|---|---|---|
| Main menu, pause | discovered targets; start on the first item; its own Up/Down keys stay | S |
| Title | any button continues (as now) | S |
| Settings | rows are one zone; Left/Right step the focused row's value back and forth; focus kept by row name across `Refresh` | M |
| Road page, Weekend Cup | discovered targets; B already wired | S |
| Calendar chip | any button dismisses (as now) | S |
| Story scenes | A advances (as now) | S |
| Versus page, unlock cards, crowns | start on Duel!; the deck box is one up from it | S |
| Brackets | discovered targets; Y skip as now | S |
| Card detail | its chips and the version panel are a zone | M |
| Scouting, lessons, concede, reader | modal zones; B as now | S |
| Locker, Bounties, Trade panels | modal zones | S |
| On-screen keyboard | new | M |

### E.8 C2 build notes (2026-12-04, JAK-75)

Only what E.7 (1) leaves open. Section K's interface wins over E.6.

- **How the board joins `PadFocus`.** `ResolvePadScreen` names the board `PadScreen("board", PadKind.FrameMarker, root)`
  while a duel's board is in front and nothing C1 already resolves is over it. The board registers zones with `Items`
  keyed by card identity (`c<controller>:<location>:<sequence>`, a pile `p<controller>:<location>`, a prompt row by its
  choice index, a turn control by name) and implements `IPadScreen` for the buttons (Y, LB/RB, R3, B, Start, View, LT, RT)
  and for the row-and-column moves the spatial search gets wrong. Zones are rebuilt after every `Render` and whenever
  the prompt changes; the keys keep the focus.
- **One input path.** A and X stay the virtual mouse's left and right click parked on the focused item. Nothing in C2
  calls a prompt's answer directly, and the pad never answers a prompt the mouse could not. `ResponseLog` is untouched.
- **Narrowing.** While a card selection, a zone choice or a pinned card's action list is up, `CanFocus` lets through
  only the legal cards or zones and the prompt's own buttons. Empty zones are items only during a zone choice.
- **Overlays on the board** (the action menu, pile viewers and pile pickers, `PromptDialogs`, the phase picker, concede,
  the reader, check field): each is a modal zone set; the frame is trapped inside and goes back to the card or control
  that opened it. A prompt that arrives while the focus is elsewhere moves the focus to the prompt's start item only
  when it needs an answer from the player; a roaming focus on the opponent's turn is otherwise left where it is.
- **No prompt for you** (a replay, a CPU-vs-CPU duel, the opponent's turn, a tag partner's turn): the focus roams over
  every card and pile to read them, and the watch bar's or turn controls' buttons are a zone.
- **`PadAction.Reader`** (default R3): added to `PadAction`, `Defaults` and the Settings binding rows. `Load` already
  gives an action with no saved button its default when free, else the first free button, so an old save that bound
  R3 to something else keeps that.
- **The default.** `PadSettings.DefaultStyle` becomes `Highlight`. A saved "Cursor" stays Cursor; nothing saved reads
  as Highlight. App checks other than `-padcheck` keep running in the Cursor style whatever the default is.
- **The hint strip** keeps clear of the hand and the prompt panel at 1280x720 and 1920x1080 (`ReservedRight` and the
  strip's own width); when the board's line does not fit it drops entries from the right, never the first three.

### E.9 C3 build notes (2026-12-04, JAK-76)

Only what E.7 (2) leaves open. Sections K and L's interface wins over E.6.

- **How the editor joins `PadFocus`.** `ResolvePadScreen` names it `PadScreen("editor", PadKind.FrameMarker, root)` while the
  editor is in front; a Picker over it still resolves first (`Own`). The editor implements `IPadScreen` in the new
  `DeckEditor.Pad.cs`. Zones: `top` (the bar's buttons and the name fields), `search` (search field, chips, More, the
  active chip row, the pager), `results`, `deck` (Main, Extra, Side as one zone, moved by `DeckStep`), `panel` (the left
  card panel's buttons). Only `results` and `deck` carry the marker (`PadZone.Marker`); buttons show the frame alone.
- **Keys by data, never by view.** A result is `r:<base code>`, a deck copy `d<section>:<base code>:<copy>` (the editor's
  own focus identity). The grids are rebuilt after every change; the key keeps the frame.
- **One focus, two drawings.** The editor's `FocusZone` stays the truth for what the card actions act on. When the frame
  lands on a grid card the editor's focus follows (`FocusResult` / `FocusDeck`, not "viewed"), so the left panel follows.
  When the editor moves its focus (a removal, a search, Undo) the frame follows it. The white ring is not drawn while the
  frame is driving; it comes back with the mouse or the keyboard.
- **Card actions call the key paths, not clicks.** In the grids A, X and Y go through `PadButton` to `KeyAdd` (results),
  `KeyRemove` (deck), `KeySide` and the favourite toggle. A click would only arm the card ("click again to act"), and the
  key paths are the ones the ban list, copy limit, owned-copy rules and the undo history already sit behind. Everywhere
  else (bar, chips, panel buttons, dialogs) A is the virtual mouse's left click on the framed item, as in C1.
- **The focused copy removed:** the frame goes to the next copy of that card in the section, else the card now in that
  slot, else the slot before, else the nearest section with cards, else the card's result tile, else the first result,
  else the search field. Never nowhere. (The keyboard's rule in `RefocusAfterRemoval` is unchanged outside the style.)
- **LT / RT.** LT puts the frame in Results, RT in the Deck, each on the card last framed there (else its first card; an
  empty grid refuses with a line in the status). They arrive as `PadAction.Ask` and `PadAction.CheckField`.
- **The Deck menu** (Start): `Picker` with `PreviewPane = false`, rows Undo, Redo, Sort, Clear, Test hand, Save, Save as;
  a row that cannot act now (nothing to undo) is shown disabled with its reason. On close the frame returns to the item
  it left.
- **Panels the editor opens.** Each is one of: a Picker (`Own`, already works); a modal zone set inside the editor's
  screen (the frame is trapped, B closes it through `BackOne`, the frame returns to the opener); or, where neither is
  cheap, the pointer with "Pointer used here" in the hint line and B still closing it. The builder decides per panel and
  the result is recorded in section M. The unsaved-changes question is a modal zone and starts on Cancel.
- **Text fields** (search, deck name, label, Archetype, Save as, the name dialog): focusable. A gives the field the
  keyboard (a physical keyboard then types as today); the hint line reads that typing needs a keyboard for now; B or a
  move leaves the field. Nothing opens by itself. The on-screen keyboard is C4.
- **The hint strip** is placed through `ControllerSupport.LegendSpan` so it covers neither grid nor the top bar at
  1280x720 and 1920x1080; entries drop from the right, never the first three.
- **Cost.** The editor's pad path allocates 0 bytes a frame idle and with a direction held (an exact measure, as
  `-padcheck` row 72).
- **Checks.** The new rows go in `-padcheck` (a new `DuelController.PadCheck.Editor.cs`), not in `-focuscheck` or
  `-controllertest` as F says: `-padcheck` is the one check that chooses the Highlight style, restores the window and
  already owns the editor fallback row (17), which is rewritten to the new truth.

### E.10 C4c build plan (2026-12-10, JAK-77)

The owner played on a Steam Deck. The pad is the only input there, so every screen that still resolves to
`PadKind.Pointer` in the Highlight style ("Pointer used here") is a wall. C4c removes them. Written from the code at HEAD
(`-padcheck` 143 rows, all passing). Where K to N and this section differ, this section is right. No engine, rule, DP, CPU
or save change.

#### E.10.1 What each screen resolves to today

`DuelController.ResolvePadScreen` (`DuelController.Pad.cs:46-91`) is an allowlist, tried in this order: the check's test
panel (:48), a Picker (`Own`, :51), a story (`Own`, :52), title, Settings, the menu (`Frame`, :57-59), the deck editor
(:62-66), an ArrowNav screen named in `PadLists` (`List`, :22-25, :68-73), the same while its `KeyConfirm` is up (:76),
`CampaignScenes` when `PadView` is versus, results or guests, or an unlock card shows (`Frame`, :80-82), brackets (:83), the
campaign hub unless `PadPanelOpen` (:85), the board (`FrameMarker`, :88), else `Pointer("other")` (:90). The on-screen
keyboard is named before the resolver (`PadFocus.cs:398`).

**Covered today (no work):**

| Screen | Kind | Evidence |
|---|---|---|
| Title, main menu, the menu over a duel, Settings | Frame | `DuelController.Pad.cs:57-59` |
| Versus page (and the scouting panel over it), results, unlock cards, crowns, Special Guests | Frame | :80-82; `CampaignScenes.cs:287`, :838, :1319; the scouting panel is drawn under the same root (:359) |
| Brackets and the bracket entry | Frame | :83 |
| Campaign hub: header, district tabs, circuits, Library, Ladder, Back Alley tables, chalkboard, Unlisted, Tag Cup | Frame | :85; all drawn in `_detail` (`CampaignScreen.Alley.cs:575`, :1037) |
| Duel board and what it draws over its field | FrameMarker | :88; L |
| Deck editor and its panels | FrameMarker | :62-66; M |
| Every Picker, story scenes | Own | :51-56 |
| Shop (with the pack opening and its buy question), Recipe Book, Moth's van, Grading Desk, Card Trader, Scorebook, About, Import Cards | List | :22-25, :68-77 |
| On-screen keyboard | Frame | `PadFocus.cs:398` |

**Pointer today (the walls).** 23 screens or states a player can reach. The ones marked NEW are missing from K, L, M and
N's lists.

| # | Screen | Why it is Pointer (evidence) |
|---|---|---|
| 1 | Album (every tab, its panels, drawer, plate menu, Related, place mode) | Not in `PadLists`: it is no one list (`AlbumScreen.cs:311`, its own model in `AlbumScreen.Keys.cs`) |
| 2 | The Album over the deck editor | `DeckEditor.Pad.cs:88` returns `Pointer("album")` |
| 3 | Find in packs in the deck editor, with the Card Trader's question | `DeckEditor.Pad.cs:89` (`Pointer("editor.find")`) |
| 4 | The shop's opening or buy question over the deck editor | `DeckEditor.Pad.cs:89` (`BuyingLately`), and `DuelController.Pad.cs:65` gives `Pointer("editor")` when anything not the editor's covers it |
| 5 | Find in packs in the Album, with the Trader's question | Inside the Album's root (1) |
| 6 | Kit's bus (the Road page: The run, The bus, Mabel's stand, Pilot's Log, a road result) | Its own overlay (`CampaignScreen.Road.cs:244`), named nowhere |
| 7 | Weekend Cup | Its own overlay (`WeekendScreen.cs:52`) |
| 8 | Free Duel setup | `PadView` stays null (`CampaignScenes.cs:254`, :630-665) |
| 9 | Tag Duel setup | Its own overlay (`TagSetupScreen.cs:53`) |
| 10 | Replays browser | Its own canvas (`ReplayBrowser.cs:133-137`) |
| 11 | NEW: the coin toss, before every duel the player chooses in | `PadView` null (`CampaignScenes.cs:484-581`; `DuelController.Toss.cs:120`, :131) |
| 12 | Gus's lessons list | `PadView` null (`CampaignScenes.cs:907`) |
| 13 | NEW: the first-duel offer (a new campaign) | `PadView` null (`CampaignScenes.cs:953`) |
| 14 | NEW: a lesson's result | `PadView` null (`CampaignScenes.cs:970`) |
| 15 | The scout report on its own: from the campaign page, and NEW from the Weekend Cup | `PadView` null (`CampaignScenes.cs:349-353`; `DuelController.Weekend.cs:45-50`) |
| 16 | New game panel | `PadPanelOpen` (`CampaignScreen.Pad.cs:19`; built at `CampaignScreen.cs:657`) |
| 17 | Locker (Posters, Mats, Titles) | Same gate (`CampaignScreen.cs:713`) |
| 18 | Gus's bounty board | Same gate (`CampaignScreen.cs:1104`) |
| 19 | A bond trade with a partner | Same gate (`CampaignScreen.cs:1204`) |
| 20 | NEW: "Preparing the lesson…" | Its own overlay (`DuelController.Lessons.cs:337`) |
| 21 | NEW: Sell spares' confirm at the Grading Desk and in Moth's van | The screen stops reading ArrowNav while it is up (`GradingDeskScreen.cs:854`, `VanScreen.cs:846`), so `ArrowNav.ScreenInFront` goes false and the `KeyConfirm` rule does not hold it (`SparesConfirm` is not a `KeyConfirm`) |
| 22 | NEW: the Grading Desk's special order (with a search field) | The same skip (`GradingDeskScreen.cs:853`; built at :789, its field at :831) |
| 23 | NEW: the Grading Desk's slab reveal | The same skip (`GradingDeskScreen.cs:853`; built at :571) |

Not walls, though K to M list them:
- **"Card detail"** is no screen of its own: it is the board's panel (C2: X pins, R3 reads) and the editor's panel (C3).
- **Structure decks** (`StructureScreen.cs`): no player path opens it. Only `DuelController.CopiesCheck.cs:590` and
  `DuelController.Qa.cs:429` do. Left alone.
- **The board's History strip tiles and recent-actions strip:** hover only, but the History drawer is a zone (L) and
  lists the same actions. Left alone (see E.10.9).
- **Wishlist, Test hand, slab reveal elsewhere, Time Capsule:** the Wishlist is an Album filter, Test hand an editor panel,
  the foil, grade and slab showcases have no raycaster (pure pictures), and no Time Capsule screen exists.
- **Daytime, Last Call, Overtime, the calendar chip:** Overtime and the chip are in the hub's header (Frame), Last Call is a
  Shop view (List). The chip's tooltip is hover-only (E.10.5).

**List screens, the edge handoff.** Row 41's tour walks Shop, Recipe Book, About, Import, Scorebook, Trader (cards found
and none), Moth's van and the Grading Desk on a fresh save and reaches every click target. Search fields are
`Selectable`, so they are click targets, reached at the edge, and A opens the keyboard (`PadFocus.cs:610`). From reading,
the gaps are the panels in rows 21 to 23 above (the list stops reading, the screen falls to the pointer). Not toured and
not traced: the Shop's other views (box, prize, recipe, showcase, Last Call, counter), the Recipe Book's MY RECIPES rename,
the desk's Used tab and express tiles, a lived-in van.

**Pad-only dead ends today.** On a Pointer screen the Highlight style still gives the virtual cursor (the stick moves it,
the D-pad snaps it, A clicks: `ControllerSupport.cs:276-313`), so a pad-only player is slowed there, not trapped. The true
dead ends, from reading (none tried on a Deck):
1. **Text on a Pointer screen.** The keyboard hook needs a framed field (`PadFocus.cs:610`). A on the field only gives it
   focus for a physical keyboard: the Album's four fields (search, shelf search, theme, set: `AlbumScreen.Cards.cs:336`,
   :354, :735, :751), the Road's code box (`CampaignScreen.Road.cs:455`), the replay code (`ReplayBrowser.cs:152`), the
   desk's special-order search (`GradingDeskScreen.cs:831`). Only Steam's own keyboard (Steam+X) gets past them.
2. **Album actions on letter keys only** while the Album's own highlight drives: search (/), theme (T), set, Home and End,
   reverse (R), sort (S, also Y), related (L), find in packs (P), front page (A), stand (D), make hero (H), move (M), take
   off (Del), plate (N) (`AlbumScreen.Keys.cs:271-405`). Some have a panel button the cursor can click; the pages have none.
3. **B does nothing** on the hub, the versus page, guests, results, Free Duel, Tag setup, Weekend Cup, Replays, Locker,
   Bounties, Trade and New game. Pad B reaches only `DuelController.ControllerBack` (`DuelController.cs:6954-6972`), which
   knows the Scorebook, the Road, unlock cards, the Album, About, Import, the editor, brackets, the reader, the board's menu,
   lessons, then `_view.Prompt.Back()`. The Weekend Cup's comment says "Esc and the pad's back" but reads only Esc
   (`WeekendScreen.cs:79-90`). Every one has a Back or Close the frame or cursor reaches, so nothing traps; but a B over a
   live duel falls through to `Prompt.Back()` and may answer the board's open selection underneath (plausible, not tried).

#### E.10.2 The mechanisms, cheapest first

- **Discovered targets** (`PadKind.Frame`, no zones, `ClickTargets.FindUnder(root)`): plain button screens. The frame
  moves spatially, keys are label plus a 24 px place (`PadFocus.cs:859-871`), a modal inside the root traps by raycast
  (covered things are no targets), a scroll list scrolls from inside (`ScrollOn`). Used for every new Frame screen below
  unless a reason is given.
- **A zone with `StartAt`:** only where E.2's start item is not the first in reading order.
- **`IPadScreen`** (`PadFocus.Register`): only for B, LB/RB, Start, Y, or a move with a meaning beyond the frame. Every
  new screen gets one, because B must be the screen's (dead end 3) and must never fall through to the board.
- **`PadKind.Own`:** the Album, which already has a full pad model; it gains a Start menu for its letter keys.
- **`PadKind.List`:** none new. Find in packs reads ArrowNav but has no edge reports; it becomes Frame, and the core stops
  ArrowNav taking the pad on Frame screens (E.10.3).

#### E.10.3 The shared hooks (Part 0, Core, exact signatures)

Core lands first. After it, no other part touches the resolver, `PadFocus*.cs`, `ClickTargets.cs`, `ArrowNav.cs` or
`DuelController.PadCheck.cs`.

```csharp
// PadFocus.cs
/// <summary>A screen DuelController's list does not name: it names itself when open and in front (C4c).</summary>
public interface IPadSource
{
    /// <summary>The screen while it is open and its root is in front (PadFocus.InFront), else null. No allocation.</summary>
    PadScreen? PadScreenNow();
}
public sealed partial class PadFocus
{
    public static void AddSource(IPadSource source);      // once, at the screen's Init; asked in the order added
    public static void RemoveSource(IPadSource source);
    internal static IReadOnlyList<IPadSource> Sources { get; }
    /// <summary>The topmost thing at the root's centre is the root's own (what the resolver's PadFront asks).</summary>
    public static bool InFront(RectTransform root);
}

// ClickTargets.cs
/// <summary>A thing the frame may rest on though nothing clicks it (a tooltip's box): A clicks nothing there.</summary>
public interface IPadStop { }
public sealed class PadHoverStop : MonoBehaviour, IPadStop { }   // add beside a TipOnHover on an unclickable box
```

Behaviour changes, all in Core's files:

1. **Resolver order** (`DuelController.Pad.cs`): after the menu (:59) and before the editor (:62), ask
   `PadFocus.Sources`; the first non-null with a root wins. A `for` loop over the list, no LINQ.
2. **The editor no longer walls** (:65): when its root is not in front, fall through to the rules below (an ArrowNav list,
   a source) instead of `Pointer("editor")`. A shop opening over the editor then resolves as `list:Shop`.
3. **`CampaignScenes`** (:80-82): any non-null `PadView` is a Frame screen `scenes:<PadView>`. Part 1 sets the new views.
4. **A list screen's own panel** (new, after the `KeyConfirm` rule at :76, before `_padListRoot = null`): when
   `_padListRoot` is still active and in front but no ArrowNav list has been read for 3 frames
   (`Time.frameCount - ArrowNav.FrontFrame > 3`), the screen is `new PadScreen("list:<name>:panel", PadKind.Frame,
   _padListRoot)`. This covers rows 21 to 23 with no change in the desk or the van: their buttons and the order's field are
   discovered under the overlay. The 3 frames keep a one-frame gap (a buy just done, `ListKeys` acting) from flipping the
   kind.
5. **ArrowNav stands down** (`ArrowNav.cs:164`, `Pressed`): no pad move and no pad Enter while `PadFocus.Driving &&
   !PadFocus.ScreenReadsPad` (a Frame or FrameMarker screen drives). Today no Frame screen holds an ArrowNav reader; Find in
   packs in the editor will, and would move twice.
6. **Own screens get the left stick** (`PadFocus.cs:570`): the stick's direction (never the D-pad, which an Own screen reads
   itself) with the usual hold repeat goes to `IPadScreen.PadMove(dir, repeat)`. A story ignores it (`PadMove` is true);
   a Picker has no model. The Album passes it to `ArrowNav.Inject`.
7. **`IPadStop`** joins `ClickTargets.Fill` after `Selectable` (`ClickTargets.cs:78-80`).
8. **The check plumbing** (E.10.7): `-padrows <part>`, partial-method entries, the tour lifted out of row 41, a campaign
   for parts that need one, the watchdog 3600 s.

Not Core's: the frame's look. Stage A (JAK-97) changes its colour inside `PadFocus.Build`; Core does not touch `Build`,
`FrameGraphic` or `Draw` and treats the frame as an opaque service.

#### E.10.4 Per screen

Hint lines are built from `ControllerBindings.Label` (the pad family's words), at most 7 entries, dropped from the right,
never the first three. "L3 cursor style" is `SwitchHint(PadStyle.Cursor)`. Every new `IPadScreen` returns false from
`PadButton` while `Picker.AnyOpen` (the keyboard counts) and returns **true** for Back even when it does nothing, so B
never reaches `Prompt.Back()` under it.

**Part 1: Scenes** (`CampaignScenes.cs`, `TagSetupScreen.cs`, `ReplayBrowser.cs`, `DuelController.Lessons.cs`)

| Screen | Id, kind, how | Start | Buttons | Hint |
|---|---|---|---|---|
| Coin toss (won; First Light; a later game of three) | `scenes:toss`, Frame, discovered | The tipped side's red button (`Button` with `T.Primary` sets `_padStart`, :267), else Go first. The buttons appear after the 1.3 s flight: the existing `_emptyUntil` wait then the start | A as a click. B nothing (a choice is needed) | A choose · D-pad move · L3 cursor style |
| Coin toss (lost) | the same | Continue | A continues before the 2.5 s auto-continue; `chosen` already stops a double start (:536) | A continue · L3 cursor style |
| Free Duel | `scenes:free`, Frame, discovered | Duel! / Watch | Select boxes open their Pickers (Own); on close the frame returns by key. B: Back. Y: Random opponent | A choose · B back · Y random · D-pad move · L3 cursor style |
| Lessons list | `scenes:lessons`, Frame, discovered | The next-up lesson (its red button) | B: Back | A choose · B back · D-pad move · L3 cursor style |
| First-duel offer | `scenes:offer`, Frame, discovered | Practice duel | B nothing | A choose · D-pad move · L3 cursor style |
| Lesson result | `scenes:lessonresult`, Frame, discovered | Its red button (Next lesson or Try again) | B: "Lessons" | A choose · B lessons · D-pad move · L3 cursor style |
| Scout report on its own (campaign page, Weekend Cup) | `scenes:scout`, Frame, discovered | Close | B: close (its `closed` action). The right stick scrolls a long report (C1's `ScrollByStick`) | A choose · B close · R-stick scroll · L3 cursor style |
| Versus, guests (existing) | unchanged ids | unchanged | New: B closes the scouting panel if open (`Buttons["Close scouting"]`), else runs Back | unchanged |
| Tag Duel setup | `tagsetup`, Frame, discovered; `TagSetupScreen` implements `IPadSource` and `IPadScreen` | Start Tag Duel | The four duelist and four deck boxes open Pickers. B: Back (as its button, :61). Y: Random opponents | A choose · B back · Y random · D-pad move · L3 cursor style |
| Replays | `replays`, Frame, discovered under the replay canvas's panel | A zone `rows` with `StartAt` = the newest replay's Watch | LB/RB: < Prev / Next > (taken, so `_view.Prompt.PageBy` never runs). B: Close. A on the code field: the keyboard (central hook). Paste works | A choose · B close · LB/RB page · D-pad move · L3 cursor style |
| Preparing the lesson | `lessonprep`, Own (nothing to frame), a nested `IPadSource`/`IPadScreen` in `DuelController.Lessons.cs` like `PadStory` | none | B: `LessonEscape` (already what Esc does). Everything else does nothing | B cancel |

Notes:
- `PadView` gets the new values in the methods named; `Fresh` keeps clearing it. The existing `CampaignScenes.PadButton`
  (:220) grows the B rules; the ceremony rule stays first.
- The results screen keeps B doing nothing (a choice is needed); the unlock card's B stays `SkipAll`.
- The disc tooltip on the results' row (`CampaignScenes.cs:1162-1171`) gets a `PadHoverStop`.
- Rebuilds: Free Duel and Tag setup redraw after a Picker choice; Replays redraw on a page; the toss draws its buttons
  late. Keys are label plus place, so they hold. Two rows' "Watch" differ by place.

**Part 2: Campaign** (`CampaignScreen.cs`, `CampaignScreen.Pad.cs`, `CampaignScreen.Road.cs`, `CampaignScreen.RoadLog.cs`,
`CampaignScreen.RoadStand.cs`, `CampaignScreen.Alley.cs`, `CalendarChip.cs`, `WeekendScreen.cs`, `BracketScreen.cs`)

| Screen | Id, kind, how | Start | Buttons | Hint |
|---|---|---|---|---|
| New game, Locker, Bounties, Trade | `campaign` as now, Frame: `PadPanelOpen` returns false. The panels are children of the hub's root, their scrims cover the hub, so the hub's zones drop out and the frame is trapped. On open `PadZones` is called again with a fourth zone `panel` (Area the panel) and `StartAt`; on close without it | New game: New Game+. Locker: the poster, mat or title on your plate. Bounties and Trade: first in reading order | A as a click (New game and Trade keep "click again to confirm": A twice). B closes the panel (`CloseLocker`, `CloseBounties`, `CloseTrade`, New game's Cancel); the frame returns to the header button that opened it (C1's `_cover`) | A choose · B close · D-pad move · L3 cursor style |
| The hub itself | unchanged | unchanged | New: B runs the header's Menu button (Default chosen) | unchanged ("B back" becomes true) |
| Kit's bus (all tabs, a road result, the stand, the log) | `road`, Frame, discovered; `CampaignScreen` adds an `IPadSource` returning `_roadRoot` while `RoadShown` and in front | The run's red action, else the selected tab | LB/RB: the four tabs (`ShowRoadTab`). B: `RoadBack` (already routed by `RoadControllerBack`, kept). A on the code box: the keyboard | A choose · B back · LB/RB tabs · D-pad move · L3 cursor style |
| Weekend Cup | `weekend`, Frame, discovered; `WeekendScreen` implements `IPadSource` and `IPadScreen` | Enter, Duel or Collect when shown (its big button), else the selected tab | LB/RB: its tabs (`PickTab`). B: `BackClicked` (also fixes the pad half of :79-90) | A choose · B back · LB/RB tabs · D-pad move · L3 cursor style |
| Hub tooltips | `PadHoverStop` on the off-day line (`CampaignScreen.cs:2084`), the calendar chip's box (`CalendarChip.cs:114`), the Alley's late-gate line (`CampaignScreen.Alley.cs:709`), the bracket's gate line (`BracketScreen.cs:932`) | | A clicks nothing there; the parked pointer shows the tip | |
| Weekend tooltips | `PadHoverStop` on "new face" (:478), OPP. WINS (:705) and every `OneLineTip` (:1197-1200, a cut text's whole line) | | | |

Notes:
- `BuildRoad` destroys and remakes the Road's overlay on every open (`CampaignScreen.Road.cs:242-244`): the source reads
  `_roadRoot` live; call `PadFocus.Clear(old)` before the destroy if zones were set. The id `road` keeps the memory.
- Rebuilds: Weekend's `Refresh` on every row click, Locker's `ShowLocker` on a tab or a pick, Trade's `ShowTrade` on a
  pick, the Road's `DrawRoad`. A label that changes on arming ("Trade" to "Confirm", "New Game+: click again to confirm")
  changes the key; the frame then goes to the nearest item to where it was, the same button. Row M4 proves it.
- New game sets the UI selection on its first choice when not in pointer mode (`CampaignScreen.cs:698`): `StartItem`
  takes it, and `ClearSelection` stops a double press.
- `CampaignScreen.Update` already ignores its B and T keys while New game or the Locker is open (:582).

**Part 3: Album and Find in packs** (new `AlbumScreen.Pad.cs`, `AlbumScreen.cs`, `AlbumScreen.Keys.cs`,
`AlbumScreen.Cards.cs`, `FindPacksPanel.cs`, `DeckEditor.Pad.cs`, `DeckEditor.FindPacks.cs`)

| Screen | Id, kind, how | Start | Buttons | Hint |
|---|---|---|---|---|
| Album (every tab, panel, drawer, plate menu, Related, place mode, Find in packs inside it, its Trader question) | `album`, **Own**; `AlbumScreen` implements `IPadSource` and `IPadScreen` | the Album's own cursor | As today: D-pad and A through ArrowNav, LB/RB turn, LT/RT tabs, X its second action, Y View panel, View pages or grid, B back. New: the left stick moves its cursor (`PadMove` to `ArrowNav.Inject`); **Start opens the Album menu** | Its own legend (`AlbumScreen.Keys.cs:609-624`) plus "Start menu", seven entries at most |
| The Album menu | a Picker (Own), `PreviewPane = false`, title "ALBUM MENU" | the first enabled row | Rows by where the cursor is: Search…, Theme…, Set…, Sort, Reverse order, Filters, Every copy, Pages or grid, First page, Last page, Put on front page, Put on a stand, Make hero, Move, Take off, Choose plate, Find in packs, Related cards, Wishlist. A row that cannot act is disabled with its reason. A row runs the letter key's own path (`Keys(default, new AlbumKeys { R = true })`), so every guard stays. Search, Theme and Set open `PadKeyboard.OpenField` on `_searchField` or `_shelfSearch`, `_archetypeBox` (filters opened first), `_setBox` | the Picker's |
| The Album over the deck editor | `album` (the source is asked before the editor) | | `DeckEditor.PadScreenNow`'s `AlbumOver` line (:88) goes | |
| Find in packs in the editor | `editor.find`, Frame, discovered under the panel's root (`DeckEditor.PadScreenNow` returns it, not the pointer) | the selected row's Buy, else the first Buy, else Close | A: a row selects it, Buy buys (the shop opens over the editor: `list:Shop` after Core's change 2). B: Close (`BackOne` already). The Trader's question (`KeyConfirm`): its buttons are framed, B cancels (`KeyConfirm`) | A choose · B close · D-pad move · L3 cursor style |

Notes:
- **The Album stands down** while `Picker.AnyOpen` (its menu, the keyboard): `Update` returns before `_keys.Read`. The
  keyboard has no full-screen scrim, so the Album's probe stays in front under it and would read the D-pad twice.
- In the filters panel, a stop on the theme or set field opens the keyboard on A in the Highlight style (today it
  activates the field for typing).
- The scrubber's drag (`AlbumScreen.Book.cs:159-162`) and the wheel's page turns (:1210-1217) are LB/RB and the menu's
  First page and Last page.
- `FindPacksPanel`'s own `ReadArrows` stops taking the pad through Core's change 5; the Album's Find stays the Album's own.
- `FindPacksPanel` exposes `public RectTransform? Root` for `PadScreenNow`.

#### E.10.5 Hover-only, drag-only, wheel-only and right-click-only

- **Hover tooltips on clickable things** (wallet, Trader, Close up, Overtime, the Weekend Cup button, shop rows): the
  parked pointer shows them now. No work.
- **Hover tooltips on unclickable things:** `PadHoverStop` beside them (Part 1 and Part 2 lists above). The frame may rest
  there; A clicks nothing.
- **Drag:** the Album scrubber (above), the editor (C3's buttons), the board (C2). About's scrollbar handle: the D-pad and
  the right stick scroll the text already.
- **Wheel:** the Album's turns (LB/RB), scroll lists (the right stick, `ScrollByStick`).
- **Right-click:** outside the board and the editor only the Picker's sort chip (`Picker.cs:392`); the Picker's View steps
  it. Nothing to do.

#### E.10.6 Traps

1. **B falls through to the board.** `ControllerBack` ends in `_view.Prompt.Back()`; every new `IPadScreen` takes B.
2. **`Picker.AnyOpen` stand-down** in every new `PadButton`, in the Album's `Update`, and in any `Update` a part adds.
3. **Double input from ArrowNav** inside a Frame screen (Core change 5) and from the UI's selection (C1 clears it while
   driving; New game selects its first choice).
4. **Roots that are remade:** the Road's overlay on every open; Locker, Trade and Weekend views on every click. Never keep
   a `RectTransform` across a redraw; zones and sources read the live one.
5. **Things under scrims:** the hub's panels and Find in packs cover with a scrim inside the root: covered items drop out
   by raycast. Find in packs' scrim is itself a click target (it closes the panel, `FindPacksPanel.cs:97`); its centre is
   under the panel, so it is no target. Keep it so at 1280x800.
6. **Scroll rects:** discovered rows outside the viewport are no targets; the frame reaches them only from inside the list
   (`ScrollOn`). Locker's grid over ten posters, Weekend's deck list, the scout report, Bounties.
7. **Stacked overlays:** Album, Find in packs, the Trader's question, the shop's opening over it; versus, scouting; the hub,
   a panel, a Picker opened from it. Each closes one level on B.
8. **A held across a screen change** (the A that chose Duel! arriving on the toss): C1's enter block covers it because
   the id changes (`scenes:versus` to `scenes:toss`).
9. **Allocation:** `PadScreenNow` and the source loop run every frame; ids are constants, no string concatenation, no LINQ.
10. **The list panel rule's 3 frames:** a list that skips a read for one or two frames must not flip to Frame.
11. **1280x800:** shell screens scale as 1280x720 (0.667) with two 40 px bars. Small stops (Weekend's "new face" tag is
    84x22, about 56x15 px) must still take the frame; shots at 1280x800 show it.

#### E.10.7 Checks

**Plumbing (Core).**
- `-padrows <part>`: `editor` as now; `core`, `scenes`, `campaign`, `album` run only that part's rows, then row 99.
  `PadEditorOnly` reads the same argument. No value runs everything: rows 1 to 98, K1 to K8, then X, S, M, A, then 99.
- Each part's rows live in its own file and enter through a classic partial method (compiles before the part exists;
  `ref` is allowed, `out` is not):

```csharp
// DuelController.PadCheck.cs (Core declares and calls; each part implements its own in its file)
partial void PadRowsScenes(PadEditorKit k, ref IEnumerator? rows);    // DuelController.PadCheck.Scenes.cs
partial void PadRowsCampaign(PadEditorKit k, ref IEnumerator? rows);  // DuelController.PadCheck.Campaign.cs
partial void PadRowsAlbum(PadEditorKit k, ref IEnumerator? rows);     // DuelController.PadCheck.Album.cs
// Core's own: private IEnumerator PadRowsCore(PadEditorKit k)        // DuelController.PadCheck.Core.cs
```

- `PadEditorKit` gains `Engage`, `Move(GamepadButton)`, `Shot(string)` (files `pad-<part>-<name>-<w>x<h>.png`),
  `Until(Func<bool>, int)` and `Tour(string name, RectTransform root, bool list, Func<RectTransform, string?> named)`, the
  row 41 tour lifted into new `DuelController.PadCheck.Tour.cs` (row 41 calls it; its result line must not change).
- `IEnumerator PadEnsureCampaign()`: a campaign on the run's scratch `-mods` if none (as row 49's set-up does), for parts
  run alone.
- The exception catcher (`DuelController.PadCheck.cs:83`) also matches `PadRows`; the watchdog goes to 3600 s.
- Mutants: each part reads `PadMutantArg` and sets a static `DebugPadMutant` string on its own class (`PadFocus`,
  `CampaignScenes`, `CampaignScreen`, `WeekendScreen`, `AlbumScreen`), cleared at the end of its rows. Names carry the
  part's letter: `-padmutant s:toss`.

**Rows.** Every row runs in the Highlight style with the test gamepad, as rows 1 to 98 do; screenshots have no card
pictures (the run's empty art folder).

| Row | Part | Does and asserts | Mutant that fails it |
|---|---|---|---|
| X1 | Core | A test `IPadSource` returns the test panel: the screen id and kind are its; removed, the resolver goes on | `x:nosources` |
| X2 | Core | The shop's buy question and opening over the editor resolve `list:Shop`, not `Pointer("editor")`; A buys through the frame | `x:editorwall` |
| X3 | Core | The desk's Sell spares confirm: `list:GradingDesk:panel`, Frame, the frame on its Sell button; B closes; a staged one-frame gap in the list's reads keeps `List` | `x:nopanel` (and `x:noframes` for the gap) |
| X4 | Core | A Frame test panel holding an ArrowNav reader: one D-pad press moves the frame and the reader sees no move | `x:arrowpad` |
| X5 | Core | A `PadHoverStop` box is an item; the parked pointer shows its tooltip (`TermTooltip.Shown`); without the stop it is no item | `x:nostop` |
| X6 | Core | An Own test panel: the stick right gives `PadMove` one call, held gives repeats; the D-pad gives none | `x:ownstick` |
| X7 | Core | The Trader's search field from the List's edge: A opens the keyboard, "dr" and Done set the query (N's unverified List field) | existing `nokeyboard` |
| X8 | Core | Row 41 through the lifted `Tour`: the same line as before | none (a refactor guard) |
| X9 | Core | 0 bytes a frame with three sources registered, at rest and held (row 72's measure) | `x:alloc` |
| S1 | Scenes | A won toss: `scenes:toss`, start on the tipped button, Right moves, A chooses once | `s:toss` |
| S2 | Scenes | A lost toss: A on Continue before the auto-continue; the duel starts once | `s:toss` |
| S3 | Scenes | Free Duel: start on Duel!, a duelist box opens its Picker, the frame returns to it by key; Y random; B back to the menu | `s:free` |
| S4 | Scenes | Lessons: start on the next-up lesson; B back | `s:lessons` |
| S5 | Scenes | First-duel offer and lesson result: their starts; B "Lessons" | `s:offer` |
| S6 | Scenes | The scout report from the campaign page and from the Weekend Cup: `scenes:scout`, frame on Close, B closes | `s:scout` |
| S7 | Scenes | Versus: B closes scouting, then B is Back; B never reaches `Prompt.Back` (a staged board selection stays open) | `s:back` |
| S8 | Scenes | Tag setup: `tagsetup`, start on Start Tag Duel, the eight boxes reached, a Picker returns the frame, B back | `s:tag` |
| S9 | Scenes | Replays: `replays`, start on the newest Watch, RB pages and the board's prompt is not paged, A on the code opens the keyboard, B closes | `s:replays` |
| S10 | Scenes | Preparing the lesson: `lessonprep` Own, hint "B cancel", B cancels | `s:prep` |
| S11 | Scenes | Shots of S1, S3, S4, S8, S9 at 1280x800 and 1920x1080; each with the frame's rect on its item (row 4's rule) | none |
| M1 | Campaign | New game: still `campaign`, frame on New Game+, its help text shows, B closes, the frame back on the header button | `m:panels` |
| M2 | Campaign | Locker with more than ten posters: start on the one on your plate, Down scrolls the grid, a tab redraw keeps the frame, B closes | `m:panels`, `m:start` |
| M3 | Campaign | Bounties and Trade: reached, Trade arms (A) and the frame stays on that button after the redraw; B closes | `m:panels` |
| M4 | Campaign | The hub's B opens the menu | `m:hubback` |
| M5 | Campaign | Kit's bus: `road`, LB/RB through the four tabs, A on the code box opens the keyboard, B goes back step by step | `m:road` |
| M6 | Campaign | A road result waits on its Continue with the frame on it | `m:road` |
| M7 | Campaign | Weekend Cup: `weekend`, LB/RB tabs, a room row then a deck row (each a redraw) keep the frame, B is Back | `m:weekend`, `m:weekendback` |
| M8 | Campaign | Stops: the calendar chip and Weekend's OPP. WINS show their tips on the frame | `m:stops` |
| M9 | Campaign | Shots of M1, M2, M5, M7 at 1280x800 and 1920x1080 | none |
| A1 | Album | The Album resolves `album` Own; the hint has its words and "menu", not "Pointer used here" | `a:source` |
| A2 | Album | Start opens ALBUM MENU with the rows for the cursor's place; B closes; nothing changed | `a:menu` |
| A3 | Album | Search from the menu: the keyboard opens on the field, "dr" and Done filter the pages; the Album's cursor did not move while typing | `a:standdown` |
| A4 | Album | Theme and Set from the menu, through the filters | `a:menu` |
| A5 | Album | The left stick moves the Album's cursor one pocket, held repeats | `a:stick` |
| A6 | Album | Put on front page from the menu starts place mode; B cancels it | `a:menu` |
| A7 | Album | First page and Last page from the menu | `a:menu` |
| A8 | Album | The Album opened from the editor resolves `album` | `a:source` |
| A9 | Album | Find in packs in the editor: `editor.find` Frame, start on Buy, one D-pad press moves only the frame, B closes, the frame back on the editor's opener | `a:find` |
| A10 | Album | The Trader's question over it: the frame on its buttons, B cancels | `a:find` |
| A11 | Album | Shots of A1, A2, A3, A9 at 1280x800 and 1920x1080 | none |

Rows X10 to X19, S12 to S19, M10 to M19 and A12 to A19 are reserved for the review's fix round.

**App checks per part** (all exist; names from `DuelController.cs:783-913`): Core: the full `-padcheck` twice, `-pickercheck`,
`-editorcheck`, `-focuscheck`, `-searchcheck`, `-shopcheck`, `-copiescheck` (Sell spares), `-albumcheck`, `-campaigncheck`,
`-alleycheck`, `-clickcheck`, `-layoutcheck` (its hover end), `-controllertest`. Scenes: `-tagcheck`, `-replaycheck`,
`-campaigncheck` (versus, the lesson rows), `-firstlightcheck` (the toss without a coin), `-weekendcheck` (the cup scout).
Campaign: `-campaigncheck`, `-roadcheck`, `-roadsavecheck`, `-weekendcheck`, `-calendarcheck`, `-daytimecheck`,
`-careercheck` (Locker titles), `-alleycheck`, `-laddercheck`, `-rewardscheck` (8 rows already fail, JAK-82). Album:
`-albumcheck` (456), `-editorcheck`, `-searchcheck`, `-copiescheck`, `-focuscheck`, `-roadcheck` (the Album's Road page). App
checks other than `-padcheck` run in the Cursor style, so a change in them means a Cursor-style break.

**Order.** One agent at a time runs Unity.
1. Core alone: write, compile, `-padcheck` (all rows, then `-padrows core`), its mutants, its app checks. Its signatures are
   frozen once it lands.
2. Scenes, Campaign and Album are **written** side by side against E.10.3 (no file in common). They compile and run in
   turn: Scenes, then Campaign, then Album (the largest; it touches `DeckEditor.Pad.cs`, so `-padrows editor` runs again).
   Each: compile, `-padrows <part>`, each of its mutants with `-padrows <part>`, then its app checks. A compile error in
   another part's file is not yours: wait and retry.
3. Last: the full `-padcheck` twice on a fresh build, every app check above once, the shots opened.

#### E.10.8 Parts

| Part | Ships | Owns (touch nothing else) | `-padcheck` rows | Proven by |
|---|---|---|---|---|
| **0 Core** | sources, the resolver's new order, the editor fall-through, any `PadView`, the list panel rule, ArrowNav's stand-down, Own's stick, `IPadStop`, the check plumbing | `DuelController.Pad.cs`, `PadFocus.cs` (not `Build`, `FrameGraphic` or `Draw`), `PadFocus.List.cs`, `ClickTargets.cs`, `ArrowNav.cs`, `DuelController.PadCheck.cs`, `DuelController.PadCheck.Editor.cs` (`PadEditorOnly` and `PadEditorKit` only), new `DuelController.PadCheck.Tour.cs`, new `DuelController.PadCheck.Core.cs` | X1-X9 | full `-padcheck` (143 + X); its app checks |
| **1 Scenes** | toss, Free Duel, lessons, first-duel offer, lesson result, scout report, B on scenes, Tag setup, Replays, Preparing the lesson | `CampaignScenes.cs`, `TagSetupScreen.cs`, `ReplayBrowser.cs`, `DuelController.Lessons.cs`, new `DuelController.PadCheck.Scenes.cs` | S1-S11 | `-padrows scenes`; its app checks |
| **2 Campaign** | New game, Locker, Bounties, Trade, the hub's B, Kit's bus, Weekend Cup, hub and Weekend tooltips | `CampaignScreen.cs`, `CampaignScreen.Pad.cs`, `CampaignScreen.Road.cs`, `CampaignScreen.RoadLog.cs`, `CampaignScreen.RoadStand.cs`, `CampaignScreen.Alley.cs`, `CalendarChip.cs`, `WeekendScreen.cs`, `BracketScreen.cs`, new `DuelController.PadCheck.Campaign.cs` | M1-M9 | `-padrows campaign`; its app checks |
| **3 Album** | the Album as Own with its menu and fields, the Album over the editor, Find in packs in the editor | new `AlbumScreen.Pad.cs`, `AlbumScreen.cs`, `AlbumScreen.Keys.cs`, `AlbumScreen.Cards.cs`, `FindPacksPanel.cs`, `DeckEditor.Pad.cs`, `DeckEditor.FindPacks.cs`, new `DuelController.PadCheck.Album.cs` | A1-A11 | `-padrows album`, `-padrows editor`; its app checks |

Not in any part: the desk and the van (Core's list panel rule covers rows 21 to 23 without touching them), the board, the
editor's other files, `MenuScreens.cs`, `DuelController.cs`.

#### E.10.9 Needs the main session's word

1. **`docs/PLAYING.md`** (off-limits): its controller section should say which screens the Highlight style now covers
   and the Album's Start menu. After the build, for the Technical Writer, once the other agent is done with it.
2. **`-menucheck`** lives in `DuelController.cs` (:821) beside the off-limits menu check work. No part edits it. Whether to
   rerun it after Core is the main session's call; nothing planned here changes the menu or Settings.
3. Nothing else: no part needs `WindowSize.cs`, the Settings rows, `DuelController.ResolutionCheck.cs`,
   `DuelController.WatchShots.cs`, `DuelController.CheckPrefs.cs`, `DuelController.cs` or `docs/BUILDING.md`. Check flags
   are read in the check files (`Environment.GetCommandLineArgs`, as `-padrows` and `-padmutant` are now).

#### E.10.10 Stays pointer-only after C4c

- **The dev panel (F12):** developer only.
- **The system's open-file dialog** (Import Cards, Import .ydk in the editor and the Recipe Book): a window of the OS, not
  the game (`FilePicker.cs:10-17`). On a Deck it does not open at all on Linux, and under Proton it is Windows' dialog, which
  needs Steam Input's mouse. A pad-only player cannot pick a file.
- **The board's recent-actions strip:** hover only; the History drawer, a zone, lists the same actions. Whether a framed
  drawer row fills the card detail was not traced.

So the plain list for the owner: after C4c, a pad-only player can use every screen except the dev panel and the system's
file dialog (importing a file).

#### E.10.11 Not determined from reading

- Whether pad B over a live duel answers the board's selection underneath (trap 1): read, not tried.
- The Shop's other views, the Recipe Book's rename, the desk's Used tab and express tiles, a lived-in van: not traced.
- Whether a History drawer row fills the card detail when framed.
- Whether Locker, Bounties or Trade show anything on hover only.
- How Steam Input presents the Deck (G still says assumed).

The defaults chosen for C4c are in section H; what shipped is in section P.

## F. Build plan

Each stage ships on its own. Each check row must fail without its stage.

| Stage | Ships | Owns (touch nothing else) | Proven by |
|---|---|---|---|
| **P1** | `Picker`; campaign YOUR DECK and versus deck Pickers (every A1 handler); Recipe Book orders; recipe stamps; recently used | new `Picker.cs`; `CampaignScreen.cs` (DrawYourDeck); `CampaignScenes.cs` (ShowVersus deck box); `DuelController.cs` and the A1 handlers in `Brackets.cs`, `Ladder.cs`, `Alley.cs`, `Guests.cs` (row builders replace `cycleDeck`); `RecipeBookScreen*.cs`; engine `RecipeBook.cs`, `Profile.cs`; new `DuelController.PickerCheck.cs` | new `-pickercheck`; `--campaign-test` rows; reruns of `-campaigncheck`, `-alleycheck`, `-laddercheck`, `-layoutcheck` |
| **P2** | editor recipe Picker with sorts, search and "Build as a new deck"; Pickers for A2, A4, A6, A8, A10 and Seen-in-duels | `DeckEditor.RecipeMenu.cs`, `DeckEditor.cs` (bot test, chip), `TagSetupScreen.cs`, `CampaignScreen.cs` (tag partner), `DuelController.Alley.cs`, the A6 code in `CampaignScenes.cs`/`DuelController.cs` | `-editorcheck` recipe rows rewritten; `-pickercheck` rows; `-tagcheck`, `-alleycheck` |
| **C1** | the Controller style setting, `PadFocus`, frame, repeat, legend words, L3 switch; menus, title, settings, campaign map, versus, story, results, brackets, ArrowNav edge handoff | new `PadFocus.cs`, `PadSettings.cs`; `ControllerSupport.cs`, `ControllerBindings.cs`, `InputMode.cs`, `ArrowNav.cs` (edge report), `MenuScreens.cs`, `CampaignScreen.cs` (zones), new `DuelController.PadCheck.cs` | new `-padcheck`; `-controllertest`, `-clickcheck`, `-hovercheck`, `-menucheck` unchanged |
| **C2** | duel board | `BoardView*.cs`, `PromptPanel.cs`, `PromptDialogs.cs` | `-padcheck` board rows; `-boardcheck`, `-controlscheck`, `-clickcheck` |
| **C3** | deck editor | `DeckEditor.Focus.cs`, `DeckEditor.Keys.cs`, new `DeckEditor.Pad.cs` | `-focuscheck` and `-controllertest` new rows; `-editorcheck`, `-searchcheck` |
| **C4** | the rest of E.7, the on-screen keyboard, the 1280x800 pass (C4a, the keyboard, as built in N; C4c, the screens still on the pointer, planned in E.10 with its own parts table) | the remaining screens, new `PadKeyboard.cs` | `-padcheck` tour rows; screenshots at 1280x800 |

**`-pickercheck` rows (P1):**
1. The YOUR DECK box opens a Picker whose rows begin "# YOUR DECKS" with the current deck ticked. Picking the third row
   sets and saves `Profile.Deck`. Esc and a click outside leave it unchanged.
2. One wheel notch moves the list 44 ± 1 px.
3. The versus Picker shows YOUR DECKS, then BORROW A RECIPE ordered by stamp (newest first).
   - Picking a loaner sets the deck line to "(loaner · half DP)" with no Scout pop.
   - `Back`, `Page` and `North` do nothing underneath while it is open.
4. Typing "bur" leaves only matching rows. A no-match string shows the empty line. Backspace restores.
5. Keys: Down ×3 then Enter picks the 4th selectable row. Page Down moves 15 rows. Ctrl+Down jumps a group. The ends
   stop. The test gamepad's D-pad, RB, A and B do the same.
6. Layout at 1280x720, 1280x800 and 1920x1080: the panel is fully on screen, no row text overflows (the text rule), and
   the row pitch is at least 44.
7. A 150-item Picker opens within one frame of 100 ms.

**Recipe Book rows** (P1, in `-pickercheck` plus `--campaign-test`):
1. Two wins in a later circuit, then an earlier one: Newest lists the earlier circuit's recipe first.
2. A save fixture with no `recipeat` lines loads, stamps in circuit order and writes the lines back.
3. The order switch persists. Locked rows come after unlocked ones. The book opens at the top with the first NEW row
   selected. A seen row stays in NEW until the book reopens.

**`-padcheck` (C1 onward)** uses a test gamepad, `PadSettings.Persist = false`.
- **Menus:** the D-pad moves the frame to the next item (the frame's rect equals the item's, plus the border). A acts.
- **Settings:** Left/Right steps a value, and the focus survives `Refresh`.
- **Campaign:** the focus starts on the next-up Duel.
- **Mouse:** moving the mouse hides the frame; the D-pad restores it on the same item.
- **Selection:** A never presses an EventSystem-selected button.
- **Cursor style:** the D-pad still moves the cursor by `Snap` (a regression row).
- **Board (C2):** the start is a playable hand card; a target selection never focuses an illegal card; B returns to the
  card; the focus survives `Render`.
- **Editor (C3):** A adds, X sides, A in the deck removes, and Undo from the Start menu restores.

## G. Risks and open questions

- **Double input:** the UI module's default actions read the pad. Unless PadFocus clears the selection in Highlight
  style, A can also press `FocusPrimary`'s button. Today's Cursor style may already do this. Not verified in play.
- **Snap's cost:** `FindObjectsByType<Graphic>` plus one raycast per target on every press. With hold repeat at 20/s on the
  board or the editor this may hitch. Cache per frame, and prefer registered zones on heavy screens.
- **Screens rebuilt on every step** (Settings `Refresh`, `ShowVersus`, Recipe Book `Refresh`, board `Render`) destroy the
  focused object. Focus keys must be stable. This is the most likely source of "the frame jumped to the top".
- **Hover by parked pointer:** a hover that starts a timer or an animation (`HandLift`, tips) might flicker as the frame
  moves fast. Tips may need to wait until the focus rests (0.4 s).
- **Picker event leaks:** every `ControllerSupport` event handler must respect `Picker.AnyOpen`. A missed one lets the
  screen underneath act.
- **Loaner rows' cost:** loading 150 decks for stars and changes. Build the preview lazily; problems only for own decks.
- **Steam Deck:** no Steam Input or Steamworks code, so there is no floating keyboard API and no Steam glyph query.
  Nobody has run the game on a Deck. The Floor of 14 ref px is about 9.3 px at 1280x800, just over the 9 px guide. The
  Deck presents as an Xbox pad through Steam Input (assumed, not verified).
- **Nintendo pads:** the bindings are positional (buttonSouth). A Switch Pro's labelled A sits east. Labels follow the pad
  family, but the meaning stays by position unless remapped (Owner decision 6).
- **Unverified here:** that the versus arrows are reachable by Unity navigation today; how `Snap` behaves with
  overlapping panels; the exact board pixel layout (designed by location, not pixels).

## H. Owner decisions

All seven: **Decided (owner, 2026-12-03).**

1. **Mode name:** **Highlight.** (Offered: Highlight, recommended / Step / Classic.)
2. **Default controller style for players who never chose:** **Cursor until the duel board stage (C2) ships, then
   Highlight.** (Offered: that, recommended / Highlight from C1 / always Cursor.)
3. **Recipe Book default order:** **Newest first.** (Offered: Newest, recommended / Strongest / Circuit.)
4. **< > quick-steps beside the new deck Pickers:** **keep them.** The recommendation was to remove them; the owner
   keeps them for quick swaps. See B.1 for how they sit and step.
5. **YOUR DECKS order:** **current, then recently used, then A-Z.** (Offered: that, recommended / A-Z only / save order.)
6. **Confirm and back on Nintendo-style pads:** **by position everywhere, the bottom button confirms, labels follow
   the pad.** (Offered: that, recommended / Nintendo layout on Switch pads.)
7. **Stage order:** **P1, P2, C1, C2, C3, C4.** (Offered: that, recommended / P1, C1, C2, P2, C3, C4.)
8. **A focus marker beside the frame (added 2026-12-03, decided):** in Highlight style the **gold diamond** (the one
   that is the pointer in Cursor style) sits at the lower right corner of the focused item and slides to the next
   item on a move (about 0.08 s). It shows **on the duel board and on card grids** (the deck editor, packs, the
   Album); menus and lists keep the frame alone. (Offered shape: gold diamond, recommended / arrow pointer / bouncing
   chevron. Offered scope: board and card grids, recommended / everywhere / duel board only.) The marker is built in
   C1's focus core with an on/off per screen kind; C2 uses it on the board, C3 in the editor. A `-padcheck` row must
   show the marker sits on the focused item. The shape is our own; nothing is copied from another game.

   **Amended. Decided (owner, 2026-12-05), JAK-97:** gold means "you can act". Playable cards and "Place here" keep
   gold. The Highlight frame becomes a **white double frame**; the diamond stays gold and keeps its scope (the board and
   card grids). Empty zone frames go neutral. Legal targets and the picked card get a second cue that is not colour.
   E.3's gold frame and the C2 and C3 paragraphs below ("gold frame") are read with this change. The exact look is in
   the JAK-97 "As built" section.

Default chosen (say if one should change): no favourites; the L3 style switch and R3 reader; Button names Auto; an
in-game on-screen keyboard; editor recipes under a quarter owned shown disabled; MY RECIPES below unlocked in Newest and
Strongest, with Import .ydk in the header; the Start "Deck menu" in the editor; dialogs focus the first button except
Concede and leave; repeat at 0.40 s then 10/s (20/s in long lists); no wrap except lists of 8 or fewer.

Default chosen for C2 (2026-12-04, say if one should change): on the board the frame is `PadFocus`'s gold frame with the
gold diamond (decision 8 names the frame; E.3's white card ring is not built, because the board's "playable" gold is a
border on the card and the frame sits outside it); a prompt that needs your answer takes the focus, anything else
leaves a roaming focus alone; LB/RB cycle Hand, my field, opponent's field, piles, prompt, and page a paged prompt
list only while the focus is in it; R3 on a card with no detail does nothing; app checks other than `-padcheck` run in
the Cursor style.

Default chosen for C3 (2026-12-04, say if one should change): in the editor the gold frame with the diamond replaces the
white ring while the pad drives (one focus mark, not two); LT goes to Results and RT to the Deck; A on a deck card takes
that copy out at once, with no "press again" (Undo is on the change message and in the Deck menu); a text field takes
the keyboard on A and says a keyboard is needed, nothing pops up by itself; the unsaved-changes question starts on
Cancel; the new check rows live in `-padcheck`; a panel too big for this stage keeps the pointer and says so (the list
is in section M).

Default chosen for C4c (2026-12-10, say if one should change): the Album stays on its own highlight (`Own`) and gains a
Start "Album menu" for its letter keys, rather than the gold frame; B on the campaign hub opens the main menu; B does
nothing on the coin toss, the first-duel offer and the results (a choice is needed); the toss starts on the side Gus's tip
names, else Go first; Replays start on the newest replay's Watch; the Locker starts on what is on your plate; a tooltip on
a thing nothing clicks becomes a stop for the frame, where A does nothing; a list screen's own panel (Sell spares, the
special order, the slab reveal) uses the frame over the list's screen; Find in packs in the editor uses the frame, not a
list highlight; Structure decks are left alone (no player reaches them); the board's recent-actions strip stays
hover-only.

## I. As built (P1, 2026-12-03)

Written from the code in the working tree. Where this section and B to F differ, this section is right.

### What shipped

- `Picker.cs`: a reusable Picker (`Picker`, `PickerSpec`, `PickerItem`, `PickerTone`, `Picker.SelectBox`). Grouped rows, the
  current item ticked and in view, type-to-search above 12 rows, a preview pane, and mouse, keyboard and pad.
- The campaign page's YOUR DECK box (`CampaignScreen.cs`) opens it (title CHOOSE YOUR DECK, one group, YOUR DECKS).
- The versus page's deck line opens it for every duel type (`CampaignScenes.cs`, `DuelController*.cs`, through
  `OpenVersusDeckPicker`). The `<` `>` arrows stay beside both boxes and step in the Picker's order.
- The Recipe Book (`RecipeBookScreen*.cs`, `RecipeBook.cs`, `Profile.cs`): a Newest / Strongest / Circuit switch (Newest is
  the default, with a NEW group on top), unlock stamps saved as optional `recipeat <seq> <key>` and `recipeseq <n>` lines,
  recently used decks saved as optional `deckused <name>` lines, and "Import .ydk" in the screen header.
- The app check `-pickercheck <folder>` (with `-pickersave` and `-pickerwatchdog`, `DuelController.PickerCheck.cs`) and the
  harness rows "recipe order: 1..7" in `--campaign-test` (`RecipeStampsTest.cs`).

### Interface as built (differs from B.5)

- `PickerItem.IsNote`: a line of text inside its group that is not a row to choose ("Beat a duelist to borrow their deck
  here."). Notes are skipped by the cursor and hidden while a search is typed.
- `PickerSpec.Noun`: the word the header counts in ("86 decks"; "3 of 86 decks" while searching). Default "items".
- `onClose` runs only when the Picker closes with no pick (Esc, B, the ×, a click outside). A pick calls only `onPick`.
- `PickerSpec.Second` exists but no P1 Picker sets it.
- Added check hooks: `DebugScrollY`, `DebugPanelOnScreen`, `DebugOutsideOnScreen`, `DebugPitch`, `DebugSort`, `DebugQuery`,
  `DebugPreview`, `DebugSpecId`, `DebugFooter`, `DebugSearchShown`, `DebugTexts`. `DebugRows` also prints "NEW " on a NEW row.
- `RecipeOrder` and `RecipeGroup` are top-level types in `Ygo.Engine.Campaign`. `RecipeBook` gained `Stamp`, `StampOf`,
  `Ordered`, `Newest` and `DeckOrder`.

### Deviations

- **The left stick does not step the Picker's cursor.** The d-pad and the arrow keys do, with hold repeat (a step, then
  0.40 s later 10 a second, 20 a second after 1.2 s in a list of 40 or more). Reason: stick stepping waits for the Highlight
  style (stage C1). In the Cursor style, A clicks the row under the cursor.
- **The versus select box is 570 px wide, not 720,** with a 150 px "Change ▾" segment. Reason: the arrows sit beside it.
- **The campaign page's arrows and Picker share one order,** rebuilt (current, recently used, A-Z) only when the page opens
  and after a Picker pick. Reason: the arrows and the list must always agree while the player steps. Effect: after arrow
  steps the tick can sit below the first row.
- **On the versus page, YOUR DECKS puts the campaign deck first** (`RecipeBook.DeckOrder` with `profile.Deck`), while the tick
  follows the deck chosen for this duel. Reason: the order is the campaign's; the tick is this duel's choice.
- **Own-deck rows show "Ready" or "{n} problems" and no stars.** Reason: own decks have no strength rating. The code adds
  stars to any row whose deck has a rating, so a deck that were rated would show them; none is today. Loaner rows show their
  stars and "Half DP".
- **The Ladder and the final round offer your own decks only** (as their arrows always did), under the title DECK FOR THIS
  DUEL. The Locals bracket versus, the circuit, Tag Cup, guest and Library cup versus lend decks, as their arrows did.
  Back Alley tables (and the Alley bracket) offer your own decks under DECK FOR THIS TABLE, with no sort chip (`versus.table`).
- **Versus sorts** (Newest first, Strongest first, A-Z) apply within each group (YOUR DECKS, BORROW A RECIPE, BORROW FROM THE
  LIBRARY), and the arrows follow the saved sort. A sort changed and then closed with no pick redraws the screen, so the
  arrows take the new order.
- **`PickerItem.IsNote` and `PickerSpec.Noun` were added,** and `onClose` runs only on a close without a pick. Reason: the
  "no loaners yet" line, the header count, and a screen that must redraw only when nothing was picked.
- **The footer hint uses words** ("Enter choose · Esc close · type to search · F2 sort · Tab group · PgUp/PgDn page") rather
  than arrow glyphs. The code does not say why. The pad's hint reads "A choose · B close · LB/RB group ·
  LT/RT page · View sort".
- **Switching the Recipe Book's order regroups at once;** otherwise the groups stay as they were when the book opened (a
  NEW row stays in NEW while you browse). Reason: rows must not jump under the cursor.
- **The Recipe Book opens on the first unlocked unseen recipe in every order.** In Newest that is the top row and the list
  shows from its top; in Strongest and Circuit the list scrolls to it.
- **Where the engine stamps unlock numbers:** inside `Circuits.Migrate` (on load), `Circuits.Record` and
  `Circuits.RecordTag`. The book also calls the idempotent `RecipeBook.Stamp` when it opens, for a recipe unlocked by a path
  that stamped nothing.
- **The on-screen keyboard hint (pad X) is hidden until stage C4,** as B.3 planned. The pad's X does nothing in a Picker.
- **`-pickercheck`'s watchdog is 300 s** (`-pickerwatchdog <seconds>` changes it), not the 4 minutes first planned: the run
  grew with the fix round's rows.
- **A select box's label is always one line:** it shrinks to the Floor, then is cut (`Ui.OneLine`). Found by the test pass: a
  long versus line ("... (custom loaner) (not legal here)") wrapped across the box's edge.
- **A "<" in a group name is drawn as "(".** Legacy Text has no escape for it, and a zero-width character draws a box in
  the UI font (and failed `--texts-check`'s glyph list).

### Default chosen

- `deckused` records only your own decks: no loaners and no partner edits. It is recorded at the start of a campaign duel
  and written with the next normal save. Road duels are not recorded. It keeps the 8 most recent.
- No favourites.
- Sort ids: `versus`, `versus.table`, `campaign.deck` (PlayerPrefs `picker.sort.<id>`; the campaign list has no sorts).
- NEW tags in the versus Picker follow the Recipe Book's seen marks.

### Checked by

- `-pickercheck` (the Picker on both pages, keys, pad, wheel, search, layout, the Recipe Book's orders, an old save's stamps)
- `--campaign-test`, rows "recipe order: 1..7"
- On the final Mac build (2026-12-03), all 0 FAIL: `-pickercheck` 44 ok (47 with `-pickersave` on a copy of a real save: 41
  recipes unlocked, all stamped, the latest circuit first, no line of the save lost), `-campaigncheck` 453, `-alleycheck` 230,
  `-shopcheck` 175, `-daytimecheck` 26, `-calendarcheck` 29, `-weekendcheck` 116, `-laddercheck` 42, `-layoutcheck` 85.
- Harness, all 0 FAIL: `--campaign-test` 1110 ok, `--career-test` 104, `--calendar-test` 102, `--daytime-test` 80,
  `--weekend-test --tournament` 86, `--road-test` 95, `--champions-test` 44, `--texts-check`, `--deckbuilding-test`;
  `--arbitrage` found nothing DP-positive.
- Each new row was shown to fail with its feature broken (by the builders, and again by the test pass with three breaks of
  its own). Broken save files (malformed `recipeat` / `recipeseq` / `deckused` lines, a truncated file) load without an error.
- Left as it is: a hand-edited `recipeat 2147483647` makes later numbers wrap (no crash; such lines are renumbered at the next
  load); `deckused` keeps the names of deleted decks until 8 newer ones push them out (the lists show only decks that exist);
  the versus deck line shows the deck's file name ("aster-burn") where the Picker shows its title, as before this stage.

### Not verified

- A physical controller (the check uses a test gamepad).
- A real mouse wheel.
- The Windows build.
- A Steam Deck.
- Non-US keyboard layouts.

## J. As built (P2, 2026-12-03)

Written from the code in the working tree (JAK-73). Where this section and B to F or I differ, this section is right. No
engine, rule, DP, CPU or save format change.

### What shipped

- **The editor's recipe Picker** (`DeckEditor.RecipeMenu.cs`). The Recipe button and R open a Picker titled BUILD FROM A
  RECIPE. Groups: YOUR RECIPES (imported .ydk files), UNLOCKED RECIPES, NEED MORE CARDS (unlocked, under a quarter owned:
  shown, cannot be built, the preview says why). Search above 12 rows. Sorts: Newest first, Strongest first, A-Z, Most
  owned, each within its group and kept in PlayerPrefs `picker.sort.editor.recipe`. Choose builds over the open deck as
  before (Undo reverts). R closes the Picker when it has no search row; with one, R is typed into the search.
- **"Build as a new deck"** (the button, Shift+Enter, pad Y). It asks the usual "Save changes?" first when the open deck
  has unsaved changes. Then it builds and opens Save as with the recipe's title filled in ("Title (2)" when the name is
  taken, cut to the name length limit). Save makes the new deck the open one and leaves the old deck's file untouched.
  Cancelling Save as (its button, Esc, B or a click outside) puts the editor back exactly as it was: cards, name, Undo and
  Redo, unsaved state and the recovery copy.
- **Pickers in place of `< >`:**
  - Back Alley stake: CHOOSE YOUR STAKE (`DuelController.Alley.cs`, `OpenStakePicker`), spare cards cheapest first.
  - Tag Cup partner: CHOOSE A PARTNER (`CampaignScreen.cs`, `OpenPartnerPicker`), A-Z. The partner's deck stays a stepper.
  - Free Duel, each side: CHOOSE A DUELIST (MET, then EVERYONE ELSE; "You" first on the left side) and CHOOSE THEIR DECK
    (THEIR DECKS, then ALL DECKS A-Z) (`CampaignScenes.cs` `ShowFreeDuel`, `DuelController.cs`).
  - The tag setup's four seats (`TagSetupScreen.cs`): the same two Pickers; "You" only in the first seat.
  - The editor's bot test opponent and deck (`DeckEditor.cs`): the same two Pickers, whole roster.
  - The editor's Seen-in-duels chip (`DeckEditor.cs`): CARDS SEEN IN A DUEL, "All n duels" then the duels newest first.
  - The dev panel's arrows are unchanged. Short fixed lists stay steppers.
- **`DuelistPickers.cs` (new):** `DuelistPickerData`, `DuelistPickers.Duelists(...)` and `DuelistPickers.Decks(...)`, shared by
  the Free Duel, the tag setup and the bot test.
- **`Picker.cs`:** the Picker's canvas opens above the screen it opens from (`max(32, that canvas + 1)`, so the tag setup's 34
  stays behind it); the second button is greyed on a disabled row; the footer names the second action ("Shift+Enter build as
  a new deck", "Y build as a new deck"). Check hooks: `DebugCursorEnabled`, `DebugSecondOnScreen`, `DebugTitle`,
  `DebugFooterWidths`.
- Closing the editor closes its own Pickers (ids starting "editor."). Another screen's Picker stays.
- The app checks: `-pickercheck` rows named "P2..." (`DuelController.PickerCheck.cs`) and the recipe rows of `-editorcheck`
  rewritten for the Picker (`DuelController.EditorCheck.cs`).

### Interface as built

- `PickerSpec.Second` (a label and an action) now has a user: the recipe Picker's "Build as a new deck". It is called with the
  row's id. It does nothing on a disabled row.
- `DuelistPickers.Duelists(id, data, offerYou, current, decksOf)` and `DuelistPickers.Decks(id, data, who, choices, current)`.
  Row ids are a roster index, `DuelistPickers.You` for you, and a deck name. Previews are built only when the cursor lands
  on a row.
- `DuelistPickerData` holds `Roster`, `Offered`, `Met`, `DeckTitle`, `Stars` and `BanlistOf`. Each screen fills it:
  `FreePickerData` (`DuelController.cs`), `TagSetupScreen.PickerData` (set by the game after `Init`) and the editor's own.
- Picker ids: `free.duelist`, `free.deck`, `tag.duelist`, `tag.deck`, `tag.partner`, `alley.stake`, `editor.bot`,
  `editor.bot.deck`, `editor.seen`, `editor.recipe`. The recipe Picker's sort id is `editor.recipe` (PlayerPrefs
  `picker.sort.editor.recipe`).
- `DeckEditor` gained `RecipeStamp`, `DeckRatings` and `MetDuelist` (set by `DuelController`), and `DebugNameDialogInput`.
  The recipe Picker's ids are recipe deck names.
- The Free Duel's `ShowFreeDuel` takes `Action<int>` for the duelist and the deck (it took `Action<int, int>` with a delta).
  Its buttons "duelist0/1" and "deck0/1" open the Pickers; "Change deck" is gone.

### Deviations

- **The bot test lists the whole roster,** as its arrows did, not only the duelists open in free play.
- **MET means the save holds a win or a loss against that duelist** (`MetDuelist`). With no save, everyone is under EVERYONE
  ELSE.
- **The same duelist may sit in two tag seats,** as before.
- **The partner row's right column is the first part of the bond line** (or "full strength" for the Shop Regular).
- **The Seen rows are titled** "Last duel", "The duel before" and "{n} duels back", with the opponent and date beside them.
- **An empty recipe Picker has no preview pane** (it shows the line Recipe used to say).
- **Cancelling Save as does not take back** the wishlist entries or owed grants a build triggers. A plain pick never did either.
- **The stake's `stake<` and `stake>` check hooks still step;** `stake` opens the Picker.
- **The partner deck stepper did not gain keys.** That is left for stage C1.
- **The left stick still does not step a Picker** (as in P1).

### Review findings and what was done

1. and 2. "Build as a new deck" could orphan the open deck's unsaved edits, and cancelling left the recipe over the open
   deck. Fixed: the question comes first, and cancel restores the editor.
3. The editor's bot and Seen Pickers stayed open when the editor was closed from outside. Fixed.
4. The partner Picker ticked nothing on a save that never chose a partner. Fixed: it ticks the partner the cup shows.
5. The partner deck stepper has no keys. Not done: it belongs to stage C1.
6. The recipe Picker looked unlocks up once per row. Fixed: once per open, with an open-time row (see the test pass, 1).
7. The longer footer might not fit. Measured: 775 px (keys) and 593 px (pad) in 1,072 px. A row now checks it.
8. The suggested name could lose its " (2)". Fixed.

### Test pass findings and what was done

Found by the independent test pass on a fresh build, fixed in a second round:

1. The open-time row allowed "100 ms plus a frame", and that frame grew with the slowness it should catch (a 180 ms sleep
   passed); on a fast frame it failed at random. Fixed: fixed limits, a cold open at most 150 ms and a warm one at most
   100 ms. Measured: 90 to 109 ms cold, about 49 ms warm. The cold path was not made faster.
2. The empty recipe Picker drew its sort chip about 100 px past the panel's right edge and offered "Build as a new deck"
   with nothing to build. Fixed: an empty one has no sorts and no second action; the "with none ready" row checks it.
3. Search by the second column had no row. Added (an owner's name finds their recipe). Search words still have no row.
4. With `-pickersave`, 12 of the P2 rows failed: the save's queued story, then the campaign screen it opens, sat over the
   editor. Fixed in the check (`ClearOverlaysForP2`). The P2 rows run on the check's own save in both modes.
5. Stake cards of equal value had no stable order. Fixed: value, then card name; the Picker and `stake<` / `stake>` agree.
   No row tests the tie order.

Left as it is:
- Two copies of one card with the same rarity and value show as identical stake rows (they are separate copies).
- A long second column shrinks to the Floor and is then cut with "...", so row text sizes vary a little.
- The Free Duel deck list is re-read only when the deck editor closes (older than this stage), so a deck saved in this
  session shows there after the editor has closed once.
- `-alleycheck`'s Back Alley table "Puts up" line can run out of room when a long random card name comes up (1 run in 4 here;
  `CampaignScreen.Alley.cs`, not this stage).

### Default chosen

- "Build as a new deck" asks "Save changes?" first on an unsaved deck, and cancelling Save as puts the editor back as it
  was. Reason: choosing "as a new deck" must never cost the open deck.
- "Build as a new deck" fills "Title (2)" when the plain title is taken (a built-in recipe's file is named like its title,
  so the plain title nearly always clashes and the dialog would refuse it).
- The cyclers that became Pickers lost their `<` `>` arrows (B.1: only the two deck Pickers keep them).
- The bot test lists the whole roster.
- MET means a win or a loss on the save; with no save, everyone is under EVERYONE ELSE.
- The same duelist may sit in two seats.
- The partner row's right column is the first part of the bond line.
- The Seen rows are titled "Last duel", "The duel before" and "{n} duels back".
- An empty recipe Picker has no preview pane.
- Cancelling Save as leaves the wishlist entries and owed grants a build triggered.
- The partner deck stepper has no keys until stage C1.
- No stick stepping in a Picker until stage C1.

### Checked by

- `-pickercheck` rows "P2.A2" (stake), "P2.A4" (partner), "P2.A6" and "P2.A7" (Free Duel, dev panel arrows), "P2.A8" (tag
  setup), "P2.A10" and "P2.A12" (bot test, Seen in duels), "P2.E" (the recipe Picker on a real save) and "P2.6" (footer and
  layout at three sizes).
- `-editorcheck` recipe rows: the groups, the ticks, NEED MORE CARDS, the keys and R, Undo, search, the empty line, and
  "Build as a new deck" (the question first, Save as, Save, cancel restoring).
- On the final Mac build (2026-12-03), all 0 FAIL: `-pickercheck` 71 ok (74 with `-pickersave` on a copy of a real save),
  `-editorcheck` 220, `-tagcheck` 11, `-alleycheck` 230, `-campaigncheck` 453, `-shopcheck` 175, `-laddercheck` 42,
  `-layoutcheck` 85, `-daytimecheck` 26, `-weekendcheck` 116, `-calendarcheck` 29, `-searchcheck` 89, `-focuscheck` 94.
- Harness, all 0 FAIL: `--campaign-test`, `--texts-check`, `--deckbuilding-test`, `--career-test` 104, `--calendar-test` 102,
  `--daytime-test` 80, `--weekend-test --tournament` 86, `--road-test` 95, `--champions-test` 44. Nothing under `src/`,
  `campaign/`, `personalities/` or `decks/` changed.
- Each new row was shown to fail with its feature broken, by the builder (four mutant builds) and by the test pass (one of
  its own). Rows no break was aimed at: the A4 `DebugPickPartner` row, the A6 "typing finds" row and the editor's "Up and
  Down" row (these failed only as knock-ons), and the stake tie order (no row).
- Mods decks with a 64-character name, rich-text tags in a title, and "<" and "&" in names: the tags show as plain text,
  long titles shrink and end in "...", the text rule stays clean.

### Not verified

- A physical controller (the check uses a test gamepad).
- A real mouse wheel.
- The Windows build.
- A Steam Deck.
- Cancelling Save as after a build that changed the wishlist: the wishlist is not restored, by design (see Deviations).

## K. As built (C1, 2026-12-04)

Written from the code in the working tree (JAK-74). Where this section and E to H differ, this section is right. No engine,
rule, DP, CPU or save format change; the saved extras are two PlayerPrefs keys and a new binding key.
Commit: the one that adds this section ("JAK-74 Controller C1" on `main`, on top of `5ef4dcc`).

### What shipped

- **The setting.** Settings, CONTROLLER: "Controller style" (Cursor / Highlight, default Cursor, PlayerPrefs `pad.style`) and
  "Button names" (Auto / Xbox / PlayStation / Nintendo, default Auto, `pad.names`). They replace the info row "Controller:
  Plug and play". A new bindable action "Switch style" (default L3, the left stick press) flips the style on any screen.
  "Reset buttons" now names L3 in its help.
- **`PadFocus`** (`PadFocus.cs`, `PadFocus.List.cs`): one focused item per screen, moved by the D-pad or the left stick, with
  hold repeat, focus memory by key, auto-scroll, zone links, wrap, narrowing, modal trapping, the right stick scrolling, the
  gold frame and the diamond marker. A is a left click and X a right click at the item, through the virtual mouse parked on it.
- **`ClickTargets`** (`ClickTargets.cs`): the clickable things on screen, found once a frame, shared with the Cursor style's
  D-pad jump.
- **The allowlist** (`DuelController.Pad.cs`, `ResolvePadScreen`) and the campaign screen's zones (`CampaignScreen.Pad.cs`).
- **Hints in the pad family's words** (`PadSettings.ButtonName`, `ControllerBindings`): per screen, with "Pointer used here"
  on a screen the style does not cover.
- **The mouse rule** (`MouseWatch`): one rule for the real mouse taking over, read by `PadFocus` and `ControllerSupport`.
- **ArrowNav edges** (`ArrowNav.cs`): the step helpers report an edge, so the frame goes out of a list to the buttons around it.
- **`-padcheck <folder> [-padwatchdog <seconds>]`** (`DuelController.PadCheck.cs`): 49 rows, 1 to 48 and a last row 99 (the window).

### Interface as built (differs from E.6)

- `enum PadStyle { Cursor, Highlight }`; `enum PadNames { Auto, Xbox, PlayStation, Nintendo }`; `enum PadFamily { Xbox,
  PlayStation, Nintendo }`.
- `static class PadSettings`: `const PadStyle DefaultStyle`, `static bool Persist = true`, `static event Action? StyleChanged`,
  `PadStyle Style { get; set; }`, `PadNames Names { get; set; }`, `ParseStyle(string?)`, `ParseNames(string?)`, `Reload()`,
  `ToggleStyle()`, `StyleLabel(PadStyle)`, `NamesLabel(PadNames)`, `PadFamily Family { get; }`, `CurrentPadFamily()`,
  `FamilyOf(params string?[])`, `ButtonName(string button, PadFamily family)`, `Func<PadFamily?>? DebugPadFamily`.
  E.6 had `string Family`; it is an enum.
- `enum PadKind { Pointer, Frame, FrameMarker, Own, List }` and `readonly struct PadScreen(string id, PadKind kind,
  RectTransform? root)` with `PadScreen.Pointer(string id)`; a null root makes the kind `Pointer`. Not in E.6.
- `sealed class PadZone`: `Id`, `Area`, `Items`, `Up`, `Down`, `Left`, `Right`, `Wrap`, `Start`, `CanFocus` as in E.6, and
  three more: `StartAt` (`Func<RectTransform?>`, the start item as an object, tried before `Start`), `ClickTarget`
  (`Func<RectTransform, RectTransform?>`, the part A clicks) and `Marker` (`bool?`, the diamond for the zone; null follows the kind).
- `interface IPadScreen { RectTransform Owner { get; } bool PadMove(Vector2Int dir, bool repeat); bool PadButton(PadAction
  action); string? PadLegend { get; } }`. `PadMove` has the extra `repeat` flag and y is up (+1). `PadButton` gets every
  action except `SwitchStyle`, Ask and Check field included.
- `PadFocus` is `sealed partial class PadFocus : MonoBehaviour` with `[DefaultExecutionOrder(-2000)]`, not a static class.
  Its statics: `Resolve` (`Func<PadScreen>?`), `Owns`, `Driving`, `Current`, `Zones(RectTransform owner, params PadZone[])`,
  `Clear(RectTransform)`, `Register(IPadScreen)`, `Unregister(IPadScreen)`, `FocusOn(RectTransform)`, `FocusKey(RectTransform
  owner, string key)`, `LegendText`, `ParkPoint`, `ScreenReadsPad`, `SelectBlocked`, `RightBlocked`, `Consumed(PadAction)`,
  `SwitchStyle(Vector2 pointer)` and the `Debug...` hooks. Constants: `StickTilt` 0.5, `StickRest` 0.15, `RepeatDelay` 0.40,
  `RepeatStep` 0.10, `FastAfter` 1.2, `FastStep` 0.05, `LongList` 40, `WrapMax` 8, `StickDominance` 1.5, `Border` 8 (see Deviations). `PadFocus.StickDirection(Vector2)` is the stick's direction rule.
- `static class ClickTargets`: `Find()`, `FindUnder(Transform root)` (raycasts only the things under the screen in front) and
  `Invalidate()`; `struct ClickTarget { Handler, Rect, Center }`. E.6 had `ClickTargets.Find()` alone.
- `PadAction.SwitchStyle` added. `PadAction.Reader` (R3) was not added (C2). `ControllerBindings` gained `Cached(id, make)`,
  `Label(string)`, `Label(PadAction)`, `Legend()`, `LegendWithSwitch()`, `SwitchHint(PadStyle to)`, `HighlightLegend()` and
  `PointerHereLegend(string? own, bool highlight = false)`. `Load` gives an action with no saved button its default, else
  the first free button.
- `ArrowNav` (E.6 had "`ArrowNav.Read` reports an edge hit"): the step helpers `Step`, `NextRow` and `PageRow` flag an edge
  when a pad move finds nothing, and they still return -1. New: `ReportEdge()`, `MarkRow(RectTransform row, int index = -1)` (the index is the row's number as the step helpers count it; the tour uses it), `ListCount`, `LastStep`, `LastHelper`, `LastMarked` (check hooks),
  `Inject(Vector2Int)` (the stick's tilt and held repeats), `SuspendPad(int)`, `PadSuspended`, `EdgeFrame`, `EdgeMove`,
  `FrontOwner`, `FrontProbe`, and the `ArrowNavRow` component `MarkRow` adds (with `Index`).
- `static class MouseWatch` (`Moved`, `At`, `Rearm()`), in `ControllerSupport.cs`. `KeyFrame.SetSuppressed(bool)`.
  `InputMode` counts `PadFocus.Driving` as highlight mode. `Picker.Root`. `StoryScreen.Advance()` (public now) and `Skip()`.
  `MainMenu.Root`, `OverDuel`; `SettingsScreen.Root`; `CampaignScreen.Root`, `PadPanelOpen`; `CampaignScenes.PadView`,
  `CeremonyRunning`.
- E.6 says `PadFocus` clears the EventSystem selection each frame. It clears it while it drives a `Frame` screen, stops the
  UI's navigation events on a frame the pad is used, and gives the selection back when the pad lets go (see finding 7).

### Deviations

1. **The frame is 8 px, not 6:** 2 dark, 4 gold, 2 dark (`Border`). E.3 has the gold band and one outer edge. Reason: a 6 px
   frame vanished on a gold button, so the band got a dark inner edge too (hand-over note; the code's comment says the
   inner edge stops a gold item's own edge swallowing the band).
2. **`PadFocus` is a MonoBehaviour with static members, and `PadSettings.Family` is an enum.** Reason: it needs an `Update`
   (E.6's code sketch did not), and the family picks words, not a string.
3. **New screen kinds `Own` and `List`.** E.6 knew zones and `IPadScreen` only. Reason: a Picker, a story and the ArrowNav
   screens already read the pad themselves.
4. **The ArrowNav edge is in the step helpers,** not in `ArrowNav.Read`, and the pad hands the stick and held repeats to
   the list (`Inject`). Reason: the list's own highlight stays as it was; the helpers are where a move finds nothing.
5. **The Cursor style's hint line gained "L3 highlight style" when it fits** at the smallest size the strip allows
   (`LegendWithSwitch`); otherwise the old line shows. Everything else in the Cursor style is unchanged.
6. **The press that brings the frame back does not move or choose** when it is the D-pad, the stick or A. Other buttons
   (B, Y, LB, RB, Start, View) bring the frame back and act on the same press; X is held back until it is let go. E.1 says only
   that the next press brings the frame back.
7. **A held direction stops at every zone edge.** Only a fresh press follows a link, wraps or crosses zones. E.2 has the
   held-wrap rule only. Scrolling on past a list's last visible row still repeats.
8. **Wrap is opt-in** (`PadZone.Wrap`, and 8 items or fewer). E.2 says lists of 8 or fewer wrap. No real C1 screen sets it;
   only the check's panel does.
9. **Search falls back to the half-plane.** E.2 has the 45 degree cone only (the Cursor style's `Snap` still does). With
   nothing in the cone, `PadFocus` takes the best score in the half-plane that way, and out of a zone only items in view.
   The code gives no reason; it keeps an item off to one side reachable.
10. **Keys:** a registered id (`Items` keys), else the object's own name (not "Box") or its label text, with a position in 24 px
    steps added either way; a text field by its placeholder. E.2 has the label plus a position bucket only. Reason: a select
    box's label is the deck shown, which changes.
11. **The mouse rule is 2 px by `MouseWatch`, and a keyboard key also hides the frame.** E.1 names the mouse only. A stick
    held past tilt since the frame hid does not wake it (a drifting stick never does; it must rest first). A near-diagonal
    stick is no direction: one axis must be at least 1.5 times the other (`StickDominance`). With the pad unplugged the frame
    lets go and the mouse's pointer shows (not while a button is being bound).
12. **The legend is per screen, not per focused item,** and the general line has six entries: choose, back, move, second
    action, page and the style switch. E.4's menu example has three. On Nintendo the small buttons read "Minus" and "Plus",
    not signs. Reason: a word the font carries.
13. **Selection handling:** E.6's "clear the selection each frame" became clear while driving, block the UI's navigation on a
    pad-used frame, and give the selection back on letting go. Reason: finding 7.
14. **Screens E.7 listed that are not in C1** (they use the pointer, with "Pointer used here"): Find in packs and the Album
    ("existing highlights reused": the Album's D-pad still moves its own highlight and the hint says so), the Road page, the
    Weekend Cup, card detail, lessons, concede and the reader, the scout report from the campaign page, the Locker,
    Bounties and Trade panels, the campaign's New game. The duel board and the deck editor are C2 and C3. The on-screen
    keyboard is C4. The calendar chip is not named in the code; what the pad does there was not traced.
15. **Story: B is Skip** in the Highlight style (E.7 has A advancing only). **Empty Picker: A runs its empty action**
    (its "New deck" button), the only thing on it. Reason: both had nothing else the pad could reach (finding 3).
16. **Scorebook:** the D-pad scrolls it, LB and RB switch its tabs, and the frame goes out at either end or sideways.
    **Recipe Book:** Left and Right page it, with the edges at the first and last page. These are the screens' own keys; C1
    only reports the edges.
17. **Settings:** A steps a row forward and Left steps it back (a two-way value takes the same step); a volume repeats
    while held and the others step once a press. Binding rows and Reset buttons do not step. Beyond E.7's Left and Right.
18. **Main menu:** the frame starts on the current option and remembers the last one (E.7: the first item); New game
    beside Campaign is an item; B over a duel goes back to it. The menu keeps a key focus of its own (`_keyFocus`), apart from
    the mouse's hover focus, so a resting pointer cannot move where the frame starts.
19. **Tips wait:** G suggested hover tips wait for the focus to rest (0.4 s). Not built; tips use their own delay.
20. **More files than F's list:** C1 also changed `AboutScreen`, `CampaignScenes`, `GradingDeskScreen`, `ImportScreen`,
    `Picker`, `RecipeBookScreen`, `ScorebookScreen`, `ShopScreen`, `StoryScreen`, `TraderScreen`, `UiHover`, `VanScreen` and
    `DuelController.cs`. Reason: marking rows, reporting edges, the scene and story hooks, the frame hiding the list's own.
21. **The Picker's stick steps it in the Highlight style** (P1 and P2 deferred it to C1), and the partner deck stepper's Left
    and Right work (P2 deferred it too).
22. **No screen uses `Marker`, `FrameMarker`, `Wrap`, links or `CanFocus` yet.** They are built and tested on the check's panel
    for C2.

### Screens

**Frame side** (`PadKind`):

- `Frame`: title, main menu, the menu over a duel, Settings, the campaign map and its detail (circuits, Library, Ladder, Back
  Alley, Tag Cup partner), the versus page, the results and unlock cards, the Special Guests list, brackets.
- `Own`: story scenes, every Picker (even one open over a pointer-side screen).
- `List`: Shop (with its buy question), Recipe Book, Moth's van, Grading Desk, Card Trader, Scorebook, About, Import Cards.

**Pointer side** (C2, C3, C4, and anything unknown): the duel board, the deck editor, Find in packs, the Album, the Road
page, the Weekend Cup, the Free Duel and Tag Duel setup, Replays, card detail, lessons, the scout report from the campaign
page, the campaign's New game, Locker, Bounties and Trade panels. The scout report opened over the versus page or the Special
Guests list is part of that screen's frame (the code resolves by the screen's view; no row covers it).

### Review findings and what was done

1. A held A across a screen change clicked the screen beneath. Fixed: a button held when a screen comes in front is no press
   (row 36).
2. Non-list clickables were unreachable on list screens. Fixed with `ArrowNav.MarkRow`: only marked rows are the list's (row 41).
3. The story's Skip and an empty Picker's action were unreachable. Fixed (rows 27 and 42).
4. A list with no highlighted row reported no edge. Fixed (row 31). The Recipe Book with no recipes has no row.
5. The right stick scrolled the focus out of view. Fixed: the focus moves to the nearest item fully in view (row 35).
6. Neither pointer nor frame after a key or a slow mouse drag. Fixed with one mouse rule (`MouseWatch`, row 37).
7. Keyboard Enter was lost after the pad. Fixed: the cleared selection is given back (row 38).
8. Screen handlers ignored modals. Gated; row 45 covers one gate (B while a button is being bound), each of its two guards alone.
9. The cost of a held direction. Waste removed and measured (row 39).
10. Stale state. Fixed; no row.
11. Repeat rate on long lists, held moves crossing links, X on wake and the first A after the mouse. Fixed (rows 9, 40, 44).
12. Marker per zone and all actions to `IPadScreen.PadButton`. Done.
13. A throwing row restored nothing. Fixed.
14. The architect's own: nine screens had no row in the Highlight style. A reachability tour, row 41, now covers every
    frame-side screen. After the fix round those nine were first moved to the pointer, then brought back in a scope pass once
    each passed the tour.

### Default chosen

Where E to H were silent:

- Default style Cursor (H.2: Highlight only once C2 ships); names Auto. Anything but "Highlight" saved reads as Cursor.
- Start items: the next-up Duel on the campaign page, Duel! on the versus page and the results' first choice, the current
  option on the menu, the first row in Settings; else a selected button, else the first item top left.
- The stick counts past 0.5 tilt and only after it has rested (below 0.15) since the frame last went.
- L3 from Cursor puts the frame on the item nearest the pointer; to Cursor leaves the pointer where the frame was.
- A and X pressed to switch style or bring the frame back do not click until let go.
- The right stick scrolls at up to 1400 reference px a second.
- Auto family names come from the pad's type, product, maker and display name ("dualshock", "dualsense", "playstation",
  "sony" give PlayStation; "switch", "nintendo", "joy-con", "pro controller" give Nintendo); else Xbox.
- Results and unlock cards: any pad button finishes a moment; A never clicks under it.
- A resolver that throws gives the pointer and a warning.
- Row 39's limits: a frame under 50 ms, `PadFocus` at most 15 ms in a frame and 1 ms on average.

### Checked by

- `-padcheck <folder> -mods <fresh empty folder>`: 49 rows (1 to 48 and 99) (DEVELOPING.md, App checks). It needs a test gamepad, mouse and
  keyboard, never reads or writes the saved controller settings, forces an empty art folder, and puts back PlayerPrefs and
  the window size.
- Regression: `-controllertest`, `-clickcheck`, `-hovercheck` (the end of `-layoutcheck`; it has no flag), `-menucheck`,
  `-pickercheck`, `-editorcheck`, `-campaigncheck`, `-alleycheck`, `-shopcheck`, `-focuscheck`, `-searchcheck`,
  `-layoutcheck`, `-laddercheck`, `-tagcheck`, `-daytimecheck`, `-calendarcheck`, `-weekendcheck`, `-albumcheck`,
  `-scorebookcheck`, `-aboutcheck`, `-importcheck`, `-copiescheck`, `-rewardscheck`, `-themecheck`.
- Counts on the final code (the architect's run, 2026-12-04, a fresh Mac build in `build/qa-pad1/final`, one check at a
  time, every log opening at `window: Screen 1280x720` and the saved window still 1280x720 after each): `-padcheck` 49 ok
  and 0 failed, twice; click 26, picker 71, editor 220, campaign 453, alley 230, shop 175, focus 94, search 89, layout 85,
  ladder 42, tag 11, daytime 26, weekend 116, album 456, scorebook 16, about 39, import 65, copies 69, rewards 76, theme 98,
  calendar 29 (with a save copy), controllertest 8, all 0 failed; menu 11 ok and its 2 sound rows failing muted, as before
  C1. Harness: `--campaign-test`, `--texts-check`, `--deckbuilding-test` passed; `--career-test` 104, `--calendar-test`
  102, `--daytime-test` 80, `--weekend-test --tournament` 86, `--road-test` 95, `--champions-test` 44.
- Screenshots opened by the architect at 1920x1080 and 1280x800: the frame on the main menu (Free Duel), Settings (Card
  tilt), the campaign map (the red next-up Duel), the versus page (Duel!), an open Picker (its own cursor, no second frame),
  and the test panel with the frame and the diamond marker on a dark and on a pale surface.
- Baselines on 5ef4dcc (before C1, taken at 1280x720 on `build/qa-pick2`), 0 failed unless said: click 26, album 456,
  scorebook 16, about 39, menu 11 (and 2 sound rows that fail muted, as its guide says), controllertest 8, import 65, copies
  69, rewards 76, theme 98, picker 71, editor 220, campaign 453, alley 229 or 230, shop 175, focus 94, search 89, layout 85,
  ladder 42, tag 11, daytime 26, calendar 29, weekend 116.
- Traps for a test run (from the hand-over): `-controllertest` does not quit: run `-editor classic -controllertest`, kill it
  after 90 s and count `controller test: ok`. Check builds use the PlayerPrefs domain `com.ygocampaign.game.qa`; a crashed
  check can leave values there. A check that leaves the window at another size changes every later check's start (see test
  pass finding 1).

### Test pass findings and what was done

Found by the independent test pass on a fresh build:

1. HIGH, test tooling: `-padcheck` stopping on an exception after its 1920x1080 screenshots quit without restoring the
   window, so the check builds' saved window stayed 1920x1080 and every later check ran at that size. Six rows then failed in
   `-alleycheck` (3), `-shopcheck` (1) and `-weekendcheck` (2), on the pre-C1 build too. They were first reported as
   failures of the checks themselves; that was wrong. Fixed: the window and its saved size keys are restored on every exit
   path (a normal end, a failed row, an exception, the watchdog), and row 99 guards it. Proven with a throwing mutant and a
   watchdog exit followed by a `-clickcheck` that opened at 1280x720.
2. MEDIUM: the pad unplugged left both the frame and the mouse pointer. Fixed: `PadFocus` lets go when the pad is gone (row 47).
3. LOW: a 45 degree stick changed a Settings value. Fixed: one axis must be at least 1.5 times the other (row 48).
4. LOW: the 1920x1080 menu shot had the frame on Quit: a stale parked pointer moved the menu's mouse focus. Fixed with a
   separate key focus in the menu; row 18 now names the item the frame is on in each shot.
5. MEDIUM: rows 16, 36, 41 and 45 passed with half their feature broken. Strengthened: 16, 36 and 45 test each of their two
   guards alone; 41 walks every list's own highlight through its marked rows. A real-run persistence row (46) was added.
   Rows 4, 13 and 18 assert the literal 8 px. Row 39's limit for `PadFocus` in one frame is 15 ms, set from measurements (peaks
   4.7 to 9.1 ms over four runs).
6. Not done: `-padsave <copy of a save>`. On a copy of the owner's save the tester found every campaign target reachable once a
   queued unlock card was dismissed.

### Found, not fixed in C1 (for tickets)

- At 1920x1080 three texts clip: the Back Alley's "The champions return with the strongest decks..." line, the Weekend Cup's
  "Midnight Open: Round of 16" label, and the shop's seeded pack tag row.
- The hint strip overlaps the footer line on the menu and Settings, and sits off-centre on the campaign and versus pages (not
  compared with the build before C1).
- The tag partner's bond text runs under its Edit deck and Trade buttons on a lived-in save.

### Not verified

- A physical controller (the checks use a test gamepad).
- A real PlayStation or Switch pad: the family is found by name strings only.
- The Windows build, and a Steam Deck.
- A Special Guests list with guests, and the unlock cards' buttons by pad.
- The Grading Desk's express tiles, a lived-in van, and a real Trader trade.
- The Recipe Book with no recipes.
- A live duel under the pause menu (the check stages it).
- The scout report over the versus page or the guests list, the calendar chip, and a pack opening inside the Shop, by pad.
- `-padsave` (a copy of a real save): not built.
- Mutation results: the builder showed every row failing on mutant builds (groups A to J and later ones; logs under
  `build/qa-pad1/run/mut*` and `build/qa-pad1/proofs`), and the test pass repeated it with its own mutants for rows 2, 5, 16,
  28, 31, 37, 38, 40, 43, 44 and 45 (`build/qa-pad1/ev-mut*`). The architect read the reports and the FAIL lines; it did not
  rebuild the mutants itself. Row 36 asserts only one of its two guards alone.
- One `-albumcheck` run just after midnight (2026-12-04, at 1280x720, before the window leak) gave 453 ok and 3 failed rows
  (JAK-43 and JAK-45 rows) on both the build before C1 and the C1 build; later runs gave 456. Not explained.

## L. As built (C2, 2026-12-04)

Written from the code in the working tree (JAK-75). Where this section and E to H differ, this section is right. No engine,
rule, DP, CPU or save format change; the saved extras are the new default style and a new binding key (Read card).
Built by a Unity Architect agent (Opus), reviewed by a Code Reviewer agent (Opus), tested by an Evidence Collector agent
(Opus), documented by a Technical Writer (Sonnet). Committed locally with the JAK-75 prefix, not pushed.

### What shipped

- **The duel board in the Highlight style.** `BoardView.Pad.cs` (new). The board is one `PadFocus` screen of kind
  `FrameMarker`: a gold frame and the gold diamond on the focused card, zone, pile or button. Zones: hand, your field, the
  opponent's field, the piles, the decision list (prompt), the field's turn controls, the watch bar, the header, the gear
  menu, the History drawer and the overlays. The D-pad or left stick moves between them; LB / RB cycle hand, your field,
  theirs, the piles and the decision list; A and X are the virtual mouse's clicks; B backs out; Y, LT, RT, Start and View
  are the Cursor style's; R3 reads.
- **Selections narrow the focus** to the legal cards, piles or zones plus the decision's own buttons. A decision that needs
  an answer takes the focus; once it is answered the focus goes back to the card it came from.
- **Read card** (`PadAction.Reader`, default R3). The framed card fills the detail panel; R3 opens the full reader for it
  and again closes it.
- **Checking the field** (the dialog's ▼ Check Field, or RT held): the pad roams the board to read, and A and X click
  nothing except "▲ Back". B ends a sticky check.
- **No drags by pad.** A or X held: the D-pad does not move the focus and the pointer stays where it was pressed.
- **Big hands.** The framed hand card lifts above its neighbours and A clicks a point high on it.
- **The default style is Highlight** for a player who never chose. A saved "Cursor" stays Cursor.
- **`-padcheck`**: 74 rows, 1 to 73 and the last row 99 (the window guard). Rows 49 to 65 are C2's first build, 66 to 73 came
  from the review's fix round. The rows are in `DuelController.PadCheck.Board.cs` (new). Its watchdog is 1200 s now (480 s).
- **New files:** `BoardView.Pad.cs`, `DuelController.PadCheck.Board.cs` (and their `.meta`).
- **Other files changed:** `PadFocus.cs`, `PadSettings.cs`, `ControllerBindings.cs`, `ControllerSupport.cs`, `PromptPanel.cs`,
  `PromptDialogs.cs`, `BoardView.cs`, `BoardView.Reader.cs`, `BoardView.CheckField.cs`, `DuelController.Pad.cs`,
  `DuelController.cs`, `DuelController.PadCheck.cs`, `MenuScreens.cs` (the Reset buttons help names R3).

### Interface as built (differs from E.8)

- `enum PadAction` gained `Reader` (after `SwitchStyle`). `ControllerBindings.Defaults`: `Reader` is `"rightStickPress"`;
  `Name` is "Read card" and `Help` says what it does. An old save loads as before: a binding already on R3 keeps it and Reader
  takes the first free button. The Settings binding rows list it.
- `PadSettings`: `const PadStyle DefaultStyle = PadStyle.Highlight`; `static PadStyle? CheckStyle` (the style while `Persist`
  is off and nothing was chosen: `DuelController.InitPad` sets Cursor on every check run); `static Func<string?>?
  DebugSavedStyle` (the saved value as a reader, for row 56; null reads PlayerPrefs; writing is never redirected).
  `ParseStyle` now reads "Cursor" as Cursor, "Highlight" as Highlight, and nothing or junk as `DefaultStyle`.
- `PadFocus`: `static RectTransform? FrontRoot` (the root of the Highlight screen in front, null when the pointer is used),
  `static bool FocusIfItem(RectTransform target)` (focus now if it is one of the screen's items this frame, else nothing
  changes), `static bool IsItem(RectTransform target)`. `PadZone.CoverLayer` (`RectTransform?`): things in this layer may
  cover the zone's items without hiding them from the focus (cards passing over one another, a lifted hand card).
  A frame hold: when the focused thing is redrawn the frame stays put up to 0.2 s while its key is found again; it is
  dropped when the screen changes.
- `ControllerSupport`: `event Action? Reader` (R3), `static Func<(float left, float right)?>? LegendSpan { get; set; }`
  (where the hint strip may go, in screen pixels), `static bool FitsStrip(string text)`, `static Func<bool>?
  HoldPointerWhileDown { get; set; }` (the screen wants the pointer held still while A or X is down).
- `PromptPanel`: `List<(string key, RectTransform rt)> PadItems()` (the rows on this page keyed `q<choice>`, the pinned turn
  actions the same, then the pager and action buttons keyed `t:<name>`), `bool Paged`, `RectTransform? PadFirst()`,
  `RectTransform? PadFirstPinned()`.
- `PromptDialogs`: `RectTransform? PadStart` (where the focus starts in the dialog as drawn), `int TabCount` (the "Use which
  effect?" tabs, else 0), `int Tab`.
- `BoardView`: `RectTransform? PadRoot`, `static string PadKey(int owner, uint location, int sequence)`, `void PadReadShown()`.
  Keys: a card `c<controller>:<location>:<sequence>`, a pile `p<controller>:<location>`, a decision row `q<choice index>`,
  a turn control `t:<name>@<x>,<y>` (its place in 24 px steps), an overlay thing `o:<overlay>:<name>@<x>,<y>`.
- `DuelController.ResolvePadScreen` returns `new PadScreen("board", PadKind.FrameMarker, root)` when the board is in front
  and the attract mode is not showing.
- `DuelController`: the `Reader` event goes to `BoardView.PadReadShown()` when the board is in front (so R3 works in the
  Cursor style too).

### Deviations

1. **The options dialog starts on OK** ("Use which effect?"): E.7 says the first button as drawn. LB / RB change its tabs.
2. **The first pinned turn action is the turn disc on the play board** (E.7: "the first pinned turn action"). The play board
   hides its list; the pinned actions in the list are the start only in the developer layout.
3. **R3 also works in the Cursor style** (for the card the detail panel shows).
4. **The hint strip sits beside the hand** on the board (right of it when there is room), not centred.
5. **A decision gives the focus back to the roamed card** once nothing is asked, as the Default chosen for C2 says only for a
   roaming focus.
6. **The opponent's hidden hand is not focusable in your own duels** (nothing to read or pick). It is when you watch.
7. **The detail panel's Pin and Details buttons and the recent-actions strip are not focusable.** X pins, R3 reads. The
   History strip's hover tiles need the pointer.
8. **The frame hold (0.2 s) applies to every screen,** not only the board, and is dropped when the screen changes.
9. **B on a pile picker closes it and goes on** to the decision's own Back (as the Cursor style does); B on a pile viewer
   only closes it; B on the phase picker closes it and does nothing else.
10. **`CardClicked` records `_focusCard` before the no-decision path.** This also changes the Cursor style: its cursor returns to
    the card that opened a menu when there is nothing asked.
11. **`-padcheck`'s watchdog went from 480 s to 1200 s.** Rows 1, 32 and 46 were adjusted for the new default (row 32 now
    uses the Replays list, since the board is covered).
12. **E.3's white card ring is not built** (see Default chosen for C2 in H).

### Screens

**Frame side** (`PadKind`), new in C2:

- `FrameMarker`: the duel board (a duel, a replay, a CPU duel, a tag duel), and what is drawn over its field: a card's
  actions, a pile viewer or picker, the dialogs, the phase picker, Concede, the replay's moments, the reader, the lessons
  menu. A screen of C1 over the board (the menu over a duel, a story, the results) still comes first.

**Pointer side** (C3, C4, and anything unknown): the deck editor, Find in packs, the Album, the Road page, the Weekend Cup,
the Free Duel and Tag Duel setup, Replays, card detail, lessons, the scout report from the campaign page, the campaign's New
game, Locker, Bounties and Trade panels. The board's History strip tiles, the detail panel's buttons and its recent-actions
strip also need the pointer.

### Review findings and what was done

All from one Code Reviewer pass; one fix round.

1. HIGH: the dialog's ▼ Check Field button hid the dialog with no pad way back, and A clicked the card under it. The same
   with RT held. Fixed: A and X click nothing while the field is checked except "▲ Back", B ends a sticky check (rows 66, 67).
2. HIGH: A or X held while the D-pad moves could drag a hand card onto the field. Fixed by two guards (`PadMove` swallows the
   move; the pointer is held where it was pressed), row 68. The fix round's mutant M5 passed row 68, but only because another
   of its eleven breaks made every Up / Down move throw; the test pass's own mutant, with only the two guards removed, fails
   it (the hand card is dragged and played).
3. HIGH: a covered hand card could be framed while A clicked the covering card (hands of about 14 and more). Real cause: the
   end cards' centres fall below the screen. Fixed: the framed hand card lifts, A clicks a `PadPoint` high on the card, and a
   press is refused when the topmost hit is not the framed item (row 69: an 18-card hand, 18 of 18).
4. MEDIUM: B on a card's menu with nothing asked sent the focus to a stale card. Fixed (row 70).
5. LOW: B on a pile picker did not reach `Prompt.Back`. Fixed (row 71).
6. LOW: per-frame garbage in the board's pad path. The first fix (slots and keys built once per redraw) left about 1.36 KB a
   frame, which the first measure was too coarse to see (it read 0 or 1085 by chance). Found in the second round with an exact
   measure and fixed there: `PadLegendSpan` used the three-float `Mathf.Min` / `Mathf.Max`, which build a params array on every
   call (about 587 bytes a call, twice a frame), and `BoardStart` used LINQ while a focus request was pending (about 350 bytes
   a frame for up to 1 s). Row 72 now requires 0 bytes a frame, also with a request pending (the growth of
   `Profiler.GetMonoUsedSizeLong` over 5000 calls with the collector off, the median of five tries;
   `GC.GetAllocatedBytesForCurrentThread` reads 0 in this Mono).
7. LOW: the 0.2 s frame hold showed over a new screen. Fixed (the hold is dropped on a screen change); no row.
8. The check rows themselves: row 60 now focuses a field card through a redraw; row 56 no longer reads or writes prefs on any
   platform; row 73 added (watching a replay). Not added: a real yes/no, options or position prompt (rows 58c and 58d stay
   staged), and a selection with more cards than fit.

### Default chosen

Where E to H were silent (the C2 paragraph in H holds the rest):

- The board's frame is the gold frame with the diamond; the white card ring of E.3 is not built.
- LB / RB: hand, your field, the opponent's field, the piles, the decision list. In a paged decision list they page it.
- The start: at your decision the first playable hand card (leftmost), else in the Battle Phase the first monster that can act,
  else the turn disc; at a selection the first legal target as the decision lists them; with nothing asked, the first card of
  your hand, then your field, theirs, the piles.
- A held direction stops where the hand meets your field and where your field meets the opponent's.
- R3 on a card with no readable detail does nothing; on a pile it reads the top card.
- Dialogs: a position choice starts on the first position, a yes/no on Yes, a picker on its first card, "Use which effect?" on
  OK. Concede starts on Keep playing.
- Hint line: seven entries at most, dropped from the right, never the first three.
- App checks other than `-padcheck` run in the Cursor style (`PadSettings.CheckStyle`).

### Checked by

All on a fresh build of the final code (`build/qa-pad2/lastapp`, the tree compared with the build's by diff and hash), every
log opening `window: Screen 1280x720`, the Mac's screen locked (`CGSSessionScreenIsLocked = Yes`) for every run, 2026-12-04.

- `-padcheck <folder> -mods <fresh empty folder>`: 74 ok, 0 failed, twice (rows 1 to 73 and 99). Before that, five runs in
  a row on the builder's build of the same product code, 74 and 0 each.
- Row 63: one whole turn played by pad gives the mouse's `ResponseLog` byte for byte (51 responses; pad at 1280x720 and at
  1920x1080).
- 0 failed: picker 71, editor 220, campaign 453, alley 230, shop 175, focus 94, search 89, layout 85, ladder 42, tag 11,
  daytime 26, calendar 29, weekend 116, scorebook 16, about 39, import 65, copies 69, theme 98, board 24, controls 40,
  `-controllertest` 8. `-menucheck` 11 ok and its 2 sound rows (muted, expected).
- Not clean, and the same on the C1 build under the same conditions (none touches C2's code; causes not proven):
  - `-clickcheck` 25 ok, 1 failed: "the same card picked again in a new decision within 250 ms is dropped" (two real-time
    0.15 s waits; fails on the C1 build too while the screen is locked).
  - `-rewardscheck` 60 ok, 8 failed (R9, U13, U1 to U5, U7), the same 8 on the C1 build that afternoon; it was 76 and 0 on the
    C1 build that morning. The failing logs have one extra line before R9, "calendar: counted a Circuit duel (Natural)": a
    duel counted through the real end-of-duel path while the check set up its clear, and the eight rows follow from it.
  - `-albumcheck` 454 ok, 2 failed in the full run (two JAK-44 rows: the pack bought in Find in packs cost 130 DP where the
    row expects 150), 456 and 0 on an immediate rerun, and 453 ok, 3 failed on the C1 build in the same minutes (the same
    130 against 150).
- Harness: `--campaign-test`, `--texts-check`, `--deckbuilding-test` passed; `--career-test` 104, `--calendar-test` 102,
  `--daytime-test` 80, `--weekend-test --tournament` 86, `--road-test` 95, `--champions-test` 44.
- Screenshots opened by the architect from the final run: the hand card and the monster zone at 1280x720, the opponent's card
  and the target selection at 1920x1080, the yes/no dialog, the phase picker and the tag duel board at 1280x720: the frame and
  the diamond on the right item each time, the hint strip clear of the hand and the decision panel, no card pictures. The test
  pass opened all 27 of the build before the second round.
- Mutants: M1 to M4 (first build) failed the rows of their groups, against older code. M5 (fix round, eleven breaks) failed
  rows 56, 60, 66, 67, 69, 70, 71, 72, 73 and others. The test pass's own mutant (only the two drag guards removed) failed
  row 68. M6 (second round: keys by object, a string allocated in `PadLegendSpan`) failed rows 60 and 72 (and 52, 59).
  Rows 66 to 73 other than 68, 60 and 72 are proven only by M5, whose mutations interfere; row 71's Graveyard viewer part
  had no mutant.

### Test pass findings and what was done

One independent pass (Evidence Collector, Opus) on a fresh build of the code after the first fix round. It did not see the
second round below.

- `-padcheck` gave 73 ok and 1 failed in both of its runs: row 72 once (1085 bytes a frame), row 60 once (the focus key read
  "" after a redraw). **Second round** (builder; measured before anything was changed):
  - Row 72 was a game bug: about 1.36 KB allocated every frame on the board in the Highlight style (see review finding 6).
    Fixed in `BoardView.Pad.cs` (two-argument `Mathf.Min` / `Max` in `PadLegendSpan`; loops in `BoardStart`). The row stays
    strict at 0 bytes, with an exact measure, and also with a focus request pending.
  - Row 60 was the check: over 20 redraw cycles the focus key read "" in 20 to 22 gaps, each closed by itself within 1 or 2
    frames with no input (about 400 ms on the locked screen, where a frame takes about 200 ms); the frame stays drawn through
    the gap, the pointer is parked nowhere (A clicks nothing) and a staged A press in a gap acted on the same card. The row's
    last read now waits up to 10 frames for the key and still requires the same key. Its diagnostics stay in the log.
  - The two stale row-range comments were corrected.
- Row 68 can fail (its own mutant; see Checked by).
- LOW, not changed: a face-down opponent card under the frame leaves the last card in the detail panel (the mouse does the
  same; nothing hidden is shown).
- LOW, not changed: `PadMove` loops over the cached slot list while code it calls could rebuild it; safe today because the
  list holds for the frame.
- Weak rows, not changed: row 65 only checks that the screenshot files exist; rows 56 and 57 read staged saved values; rows
  58c, 58d, 71a and 69 use staged dialogs, a staged picker and a staged hand.
- `-rewardscheck`: found failing by the pass; the same on the C1 build (see Checked by).

### Found, not fixed in C2 (for tickets)

- `PadFocus: the screen resolver failed` (a NullReferenceException) is logged once in row 45. It also happens on the C1 build.
- `-rewardscheck` and `-albumcheck` fail rows on the C1 build too under the final run's conditions (see Checked by).
- `PadMove` iterates the shared slot list while its callees could rebuild it (a latent "Collection was modified").
- A face-down opponent card under the frame leaves the previous card in the detail panel.
- `BoardStart`'s branches for a non-card selection or a dialog still build lists while a focus request is pending (up to 1 s
  a decision).
- At 1920x1080 the hint strip covers the footer line on the menu, Settings and the campaign page (as in C1).
- The Chain pill shows AUTO when the presenter's mode is set directly (staging only).
- C1's row 46 still writes real prefs in the check domain.
- One `-tagcheck` run gave 10 ok and 1 failed ("the tag duel is under way", a random lineup inside its 60 s); the rerun gave 11
  and 0.
- `-clickcheck`'s row "the same card picked again in a new decision within 250 ms is dropped" fails on both the C1 build and
  this one while the Mac's screen is locked. The row uses two real-time 0.15 s waits; the cause is likely frame throttling
  under the lock, not proven. Not changed in C2.

### Not verified

- A physical controller (the checks use a test gamepad).
- The Windows build.
- A real yes/no, options or position prompt by pad (rows 58c and 58d are staged).
- A selection with more cards than fit.
- Lessons, including the lesson pointer.
- The developer layout (F12).
- The gear menu and the History drawer by pad.
- An unlocked screen: the Mac's screen was locked for every run of the final checks.
- Extra Monster Zones and the Field zone by pad; the Banished and Extra Deck viewers; a Picker over the board; the tag
  partner's turn and any pad decision in a tag duel.

## M. As built (C3, 2026-12-04)

Written from the code in the working tree (JAK-76). Where this section and E to H differ, this section is right. No engine,
rule, DP, CPU or save format change; no new saved key.
Built by a Unity Architect (Opus), reviewed by a Code Reviewer (Opus), one fix round with the builder, tested by an
Evidence Collector (Opus, partial: see Checked by), documented by a Technical Writer (Sonnet).

### What shipped

- **The deck editor in the Highlight style.** `DeckEditor.Pad.cs` (new). The editor is one `PadFocus` screen of kind
  `FrameMarker`: a gold frame on the focused item, and the gold diamond on a card in either grid. Zones: the top bar, the
  search and filters, Results, the Deck (Main, Extra and Side as one), the left card panel's buttons, the middle column's
  buttons, and the open panel. The D-pad or left stick moves between them, spatially at a grid's edge; LT jumps to Results,
  RT to the Deck; LB / RB page the results.
- **Cards.** In Results A adds, X adds to the Side, Y toggles the favourite. In the Deck A takes that copy out, X moves it
  between Main and Side, Y toggles the favourite. No drag. All go through the keyboard's paths (`KeyAdd`, `KeyRemove`,
  `KeySide`, the favourite), so the limits and the Undo history are the keyboard's.
- **The Deck menu.** Start opens a Picker without a preview: Undo, Redo, Sort, Clear, Test hand, Save, Save as. A row
  that cannot act is disabled with its reason. The cursor starts on the first enabled row.
- **The card panel follows the frame.** The right stick scrolls its text, R3 opens the reading view. The white ring is
  hidden while the frame drives.
- **Panels.** A panel over the editor traps the frame; B closes it and the frame returns to the item that opened it. A
  panel over a panel works the same way, one level at a time. The unsaved-changes question starts on Cancel. See Screens.
- **Text fields** take the keyboard on A and need a physical keyboard (C4 adds the on-screen one). B or a move lets go.
- **`-padcheck`**: 134 rows: 1 to 98 with their sub-rows, and 99 (the window guard). Rows 74 to 98 are the editor's, in
  `DuelController.PadCheck.Editor.cs` (new); row 17 is rewritten. Its watchdog is 2400 s now (1200 s). New flags
  `-padrows editor` (only row 17, the editor rows and row 99) and `-padmutant <name>`.
- **New files:** `DeckEditor.Pad.cs`, `DuelController.PadCheck.Editor.cs` (and their `.meta`).
- **Other files changed:** `DeckEditor.cs`, `DeckEditor.Focus.cs`, `DuelController.Pad.cs`, `DuelController.PadCheck.cs`,
  `PadFocus.cs`, `PadFocus.List.cs`, `ClickTargets.cs`, `Picker.cs`.

### Interface as built (differs from E.9)

- **Keys.** A result `r:<base code>`; a deck copy `d<0|1|2>:<base code>:<copy>` (section Main, Extra, Side; the copy
  ordinal among equal cards); a text field `<prefix>field:<placeholder>`; any other item `<prefix><x>,<y>` (its place in the
  editor, 8 px steps). The prefix is `t:` top bar, `s:` search and filters, `p:` card panel, `x:` middle, `m:` inside a
  panel.
- **Zones: seven, not five.** `modal`, `results`, `deck`, `top`, `search`, `panel`, `middle`, each with the editor's root as
  its area. `modal` lists the top panel's items and is the only zone that may have the focus while a panel is open.
  `middle` holds the clickables between the card panel, the top bar and the search column. `PadFind` (the editor's own, in
  place of `ClickTargets.FindUnder`) sorts what it finds into the four button zones by where it sits in the 1920x1080
  layout. Only `results` and `deck` carry the marker.
- `DeckEditor.PadScreenNow()` (public): the screen the resolver names while the editor is open: `editor` (`FrameMarker`),
  or `Pointer("album")` under the Album, or `Pointer("editor.find")` under Find in packs and the shop's question over it.
  `ResolvePadScreen` also gives `Pointer("editor")` when something that is not the editor's own covers its root.
- **The panel stack.** `PadModalRoot()` names the top panel in B's order: the unsaved-changes question, the name dialog, the
  name menu, the ban list menu, Save's bar, the reading view, the Decks list, Test hand, More. A panel remembers the key of
  the item that opened it (`_padPanels`) and returns the frame there. Only the top panel's items may have the focus
  (`PadInTopPanel`). Y, LB, RB and View act on nothing under a panel; View still closes More.
- `PadFocus.KeepFrameWhileTyping(RectTransform owner)`: while a text field of that screen has the keyboard, a keyboard key
  does not take the frame away. Other screens: a key hides the frame, as in C1.
- `PadFocus.StickScrollsOwn(RectTransform owner)`: the right stick does not also scroll the framed item's list on that
  screen (the editor scrolls the card text itself).
- `PadFocus.DebugForgetItems()` (check hook): the items are listed afresh on the next look.
- `ClickTargets.Version` (`int`, goes up on every `Invalidate`): a screen's own cache of clickables ends with it.
- `PickerSpec.StartId` (`string`): where the cursor starts when no row is current. The Deck menu uses it.
- `DeckEditor.DebugMutant` (`internal static string`): one editor pad behaviour off for a run; set only by `-padcheck
  -padmutant`. `PadFocus.DebugNoTypingKeep` and `PadFocus.DebugStickBoth` are the two `PadFocus` ones.
- Editor hooks in `DeckEditor.cs`: `PadInit` (at the end of the constructor's setup), `PadOpened` (when the editor opens),
  `PadUpdate` (each frame the editor is in front), `SortDeck()` (the toolbar's Sort and the Deck menu's).
- **The focused copy removed:** the frame goes to the next copy of that card in the section, else the card now in that slot,
  else the slot before, else the nearest section with cards, else the card's result tile, else the first result, else the
  search field (`PadLand`).
- **The hint line** is `DeckEditor.PadLegendNow()` (by what the frame is on: a result, a deck card, a field, typing, a
  button, a panel, the unsaved-changes question); seven entries at most, dropped from the right, never the first three. A
  Picker's line is never written over.

### Deviations

1. **Seven zones, not five** (E.9): `modal` and `middle` are new. Reason: a panel needs a zone of its own to trap the frame,
   and the editor has buttons that are in none of the four parts E.9 names.
2. **The new rows live in `-padcheck`** (`DuelController.PadCheck.Editor.cs`), not in `-focuscheck` or `-controllertest` as F
   says. This was already chosen in E.9.
3. **Files outside F's C3 row,** each for a reason: `DeckEditor.cs` (the hooks `PadInit`, `PadOpened`, `PadUpdate`; `SortDeck`
   so the Deck menu runs the toolbar's Sort); `DuelController.Pad.cs` (the resolver names the editor);
   `DuelController.PadCheck.cs` (row 17 rewritten, the editor rows wired in, the watchdog 2400 s, `-padrows`);
   `PadFocus.cs` (`KeepFrameWhileTyping`, `DebugForgetItems`, and the per-frame garbage in the zone listing and the frame's
   corners); `PadFocus.List.cs` (`StickScrollsOwn`); `ClickTargets.cs` (`Version`); `Picker.cs` (`StartId`).
   `DeckEditor.Keys.cs`, in F's row, is not changed.
4. **The ban list's limit is a warning text in the editor, not a refusal.** Row 80b therefore asserts that the pad and the
   keys give the same text, not that the add is refused.
5. **B while a text field has the keyboard** lets go of the field and goes no further. The next B goes back. (E.9: "B or a
   move leaves the field".)
6. **Start with a panel open does nothing** (the Deck menu does not open over a panel).
7. **`ResolvePadScreen` also gives the pointer** when something that is not the editor's own covers its root.
8. **The Deck menu's rows** are titled "Undo", "Redo", "Sort", "Clear", "Test hand", "Save" and "Save as…", and the menu
   itself "DECK MENU".
9. **`-padmutant`: 39 runtime switches in `DeckEditor.Pad.cs`** (one per run), plus the two `PadFocus` ones; `wakestart`
   fails no row.

### Screens

**Frame side** (`PadKind`), new in C3:

- `FrameMarker`: the deck editor, and the panels it opens over itself.

**Panels the editor opens.**

| Panel | How the pad uses it |
|---|---|
| The unsaved-changes question | Trapped panel. The frame starts on Cancel. B is Cancel. |
| Save's bar | Trapped panel. |
| Save as, the name dialog | Trapped panel. A text field in it takes the keyboard on A. |
| The name menu (the deck name's ▼) | Trapped panel. |
| The ban list menu | Trapped panel. |
| The reading view | Trapped panel. R3 or B closes it. |
| The Decks list | Trapped panel. |
| Test hand | Trapped panel. |
| The More filters panel | Trapped panel. View closes it. |
| The recipe list | Picker (`Own`). |
| The bot test's duelist and deck | Pickers (`Own`). |
| Seen in duels | Picker (`Own`). |
| The Deck menu | Picker (`Own`), no preview. |
| Find in packs | The pointer ("Pointer used here"). B still closes it. |
| The Card Trader's question | The pointer. |
| The shop's buy question over Find in packs | The pointer. |
| The Album hand-off | The pointer. The Album is C4. |

**Pointer side** (C4, and anything unknown): Find in packs and the questions it opens, the Album, the Road page, the Weekend
Cup, the Free Duel and Tag Duel setup, Replays, card detail, lessons, the scout report from the campaign page, the
campaign's New game, Locker, Bounties and Trade panels. The board's History strip tiles, the detail panel's buttons and its
recent-actions strip also need the pointer.

### Review findings and what was done

One review pass (4 MEDIUM, 5 LOW); one fix round; all fixed.

1. A panel opened over another panel did not take the frame. Fixed: only the top panel's items may have it, and a closed
   panel gives the frame back to its opener (rows 90b, 90c, 91).
2. The editor overwrote a Picker's hint line, in both styles. Fixed: it writes none while a Picker is open (row 79b).
3. The frame jumped off a button that was just pressed. Fixed: the frame follows the editor's focus only from a card
   (row 77b).
4. "0 bytes a call" was false inside the grids. Fixed: the editor lists its own clickables (`PadFind`), makes its keys once
   per card, and `DeckStep` no longer builds an array (row 96).
5. Y, LB, RB and View acted under a panel. Fixed (row 91c).
6. The typing keep applied to every screen. Fixed: per owner screen (`KeepFrameWhileTyping`) (row 93).
7. A leave question opened by the mouse woke the pad on the item nearest the mouse. Fixed: the panel's start (row 90d).
8. A stale start key. Fixed: no pending key; the start is asked for when the frame next drives the editor.
9. An exception in the allocation measure would have hung the run. Fixed (the measure's switch is put back in a `finally`).

Also found and fixed in the build: the right stick scrolled twice (the editor's own text and the framed item's list).
Fixed with `StickScrollsOwn` (row 88b).

Allocation, bytes a call (5000 calls, collector off, median of five tries), before then after:

| What | Before | After |
|---|---|---|
| Frame at rest | 97 | 0 |
| Held at a grid's edge | 97 | 0 |
| A step's pad path in Results | 19,722 | 0 |
| A step's pad path in the Deck | 19,716 | 0 |
| The editor's detail redraw, per step | about 69 KB | about 69 KB (the keyboard arrows pay the same; left alone) |
| `ControllerSupport.Update`, at rest | 31 | 31 (shared C1 code, not fixed) |

### Default chosen

Where E to H were silent (the C3 paragraph in H holds the rest):

- The frame starts on the editor's focused card (the first result on open); in a panel, on its own start (Cancel in the
  unsaved-changes question, else its first button in reading order).
- A grid's edge: a fresh press crosses to the nearest thing that way (a 45 degree cone first, then the half-plane); held, it
  stops.
- LT and RT go to the card last framed in that grid, else its first. An empty grid says so on the status line.
- The Deck menu starts on its first enabled row.
- Hint line: seven entries at most, dropped from the right, never the first three.
- `-padmutant`: a quick run with `-padrows editor`.

### Checked by

Fresh build of the final code (`build/qa-pad3/fin`), window 1280x720 in every log, the screen locked at the start and end of
every run (`build/qa-pad3/finrun/locks.txt`; logs in `finrun/runs/<check>/log.txt`). 0 failed unless said:

| Check | Rows |
|---|---|
| `-padcheck` (twice) | 134, 134 |
| picker, editor, campaign, alley, shop | 71, 220, 453, 230, 175 |
| focus, search, layout, ladder, tag | 94, 89, 85, 42, 11 |
| daytime, calendar, weekend, scorebook, about | 26, 29, 116, 16, 39 |
| import, copies, theme, board, controls | 65, 69, 98, 24, 40 |
| album, `-controllertest` | 456, 8 |
| menu | 11 + 2 (the two sound rows, muted, as its guide says) |
| click | 25 + 1 (the 250 ms row, JAK-81; the same on the C2 build, see below) |
| rewards | 60 + 8 (JAK-82; the same on the C2 build, see below) |

- click and rewards were rerun on the C2 build (`build/qa-pad2/lastapp`) right after, screen locked, 1280x720: the same
  failing rows, 25 + 1 and 60 + 8 (`build/qa-pad3/fincmp`).
- Nine harness suites pass on `build/bin/pad3` (C3 changes nothing under `src/`): campaign, texts, deck-building, career 104,
  calendar 102, daytime 80, weekend 86, road 95, champions 44.
- The builder's own runs on its last build (`b6`): `-padcheck` 134 / 0 three times in a row; a full run takes about 6 minutes
  with the screen locked.
- Screenshots (`finrun/runs/pad1/out/pad-editor-*`, seven at 1280x720 and seven at 1920x1080), all opened: the frame and the
  diamond on a Results, a Main and a Side card, the Deck menu, the unsaved-changes question on Cancel, the ban list menu, the
  frame on Save. The hint strip sits under the deck column, clear of both grids. No card pictures.
- Mutant sample rerun on the final build, one per run, no exception in any log (`build/qa-pad3/finmut`): add (25 rows), remove
  (77, 85b to 85g, 97), side (76a, 78, 81, 97), jump (86, 97), marker (17, 74, 87), trap (17 rows: 89, 90 to 90d, the 91
  group), cancel (90, 90b, 90d), alloc (17, 74, 93, 96), stack (90b), followall (77b), swallow (91, 91c), pickerlegend (79b),
  stickboth (88b), keyplace (37 rows), wakestart (none). The builder's full table: `build/qa-pad3/mut5`, `mut6`.

- Mutants: 39 runtime switches in `DeckEditor.Pad.cs`, one per run, plus `keepframe` and `stickboth` in `PadFocus`. The
  names are the `Mutant("...")` calls. `wakestart` fails no row.

### Test pass findings and what was done

The test pass was partial: the Evidence Collector read the diff and the check's code, opened the 14 screenshots and read
three logs, then handed back before the baseline run ended; it ran no app. The architect read the rest of the logs and ran
the mutant sample. No blocking defect. Nothing was changed after the test pass; its findings are not fixed:

1. MEDIUM, from the code, not tried in the app: the reading view's text cannot be scrolled by pad in the Highlight style
   (the editor's own scroll is off while it is open, `DeckEditor.Focus.cs` `Wheel`; `StickScrollsOwn` stops `PadFocus`'s).
   The left panel shows the same text and scrolls.
2. LOW: the right stick scrolls nothing in the ban list menu and More (the D-pad reaches every row); in the Decks list it
   scrolls the card text behind the list.
3. LOW, seen in the screenshot: the ban list menu's frame starts on "No limits", not on the list in play (E.2's start rule
   puts the current choice first).
4. LOW: the hint over Find in packs and its two questions is "Pointer used here" followed by the editor's Cursor line.
5. LOW: the Deck menu's hint says "LB/RB group" (the Picker's generic line; the menu has no groups); the seven-entry cap
   drops "B back" on a deck card and "R3 read" on a result.
6. Row 96's rest and held figures run 5000 calls inside one frame, so once-a-frame work (the resolver, the first listing of
   a frame) is in neither; the step figures do force a fresh listing each call. The resolver reads as allocation-free.
7. Rows no mutant proves alone: 92, 83 (only keyplace, which fails nearly everything), 95a / 95b (only wake), 98 (files
   exist). Rows 80a, 81, 82 compare the pad's status line with the keys' with no reset between (80b resets). Staged
   openers: 74 (campaign, the duel screen's button), 79b, 91's Find in packs rows, 88b, 98's ban list menu.

### Found, not fixed in C3 (for tickets)

- `ControllerSupport.Update` allocates 31 bytes a frame at rest. It is C1's shared code.
- The editor's detail redraw allocates about 69 KB a step (the keyboard arrows pay the same).
- The help lines under the results mention only the mouse and keys.
- The mutant `wakestart` fails no row: the wake rule is a second guard that the pending start already covers.
- The test pass's findings 1 to 7 above.
- `PadFocus: the screen resolver failed` once in each `-padcheck` log (row 45, as in C1 and C2).

### Not verified

A physical controller (every pad input came from the check's test gamepad); Windows; an unlocked screen (every run was
locked); the test pass's findings 1 and 2 in the app; the ban list menu and the Decks list scrolled by pad; Undo bringing
back a card under the frame; the on-screen keyboard (C4); the Album by pad (C4). The mutant sample and most baseline logs
were read by the architect, not by an independent tester.

## N. As built (C4a keyboard, 2026-12-06)

The on-screen keyboard of the Highlight style (E.5). The Album and the replay browser are not covered by C1 to C3, so their
fields are listed under "Not covered".

### What shipped

- A on a framed text field opens a 1000 x 430 overlay at the bottom centre (its bottom edge 38 reference pixels up, over the
  hint strip): a preview of the text with a caret bar, Shift at the preview's right end, and 4 rows of 10 keys, each 88 x 72
  (`a`-`j`, `k`-`t`, `u`-`z` then `-` `'` `.` and Space, `1`-`0`). A types the framed key, X backspace, Y a space, LB / RB move
  the caret, Start is Done, B is Cancel (the text the field had when the keyboard opened comes back).
- The hook is central: `PadFocus.Buttons` opens it for any framed `InputField`, so every field built by `Ui.Input` on a
  screen the Highlight style covers gets it (the editor's search, deck name, label, Archetype, Save as and its name dialog,
  the Recipe Book rename, the shop, the Card Trader, the Grading Desk, Moth's van, the Road code, the Album and the replay
  browser once they are Highlight screens).
- A Picker with a search row (more than 12 rows) opens it on X; its hint line gains "X  type" in the Highlight style.
- A physical keyboard types into the overlay (text, Backspace with repeat, Delete, arrows, Home, End; Enter is Done, Esc is
  Cancel). A mouse click on a key does what A does; a mouse click on a field still gives the field the physical keyboard.
- Typing goes through the field's own `text` setter, so value-changed events (live search) run per key; Done runs
  `onSubmit` then `onEndEdit` (Enter's events); Cancel restores the text through the same setter.
- Cursor style: nothing changes (the keyboard refuses to open outside the Highlight style).

### Interface as built

- `PadKeyboard : MonoBehaviour, IPadScreen`: `static bool OpenField(InputField)`, `static bool OpenText(string placeholder,
  Func<string> get, Action<string> set, int maxLength)`, `Current`, `IsOpen`, `Busy` (open, or closed this frame), `ClosedFrame`,
  `Done()`, `Cancel()`, `Root`, plus `Debug...` members. It is a `PadKind.Frame` screen of its own (id `keyboard`, one zone
  `keys`, item keys `k:<char>`, `k:space`, `k:shift`; it moves by its own `PadMove`, so Shift sits above the last column).
  Canvas sorting order 90 (the focus frame's controller canvas is 100).
- `PadFocus`: `CurrentKey`; `FrontScreen` names the keyboard first while it is open; `Buttons` opens it; `WatchMouseAndKeys` does
  not hide the frame on a key while it is open.
- `Picker.AnyOpen` is true while the keyboard is open and one frame after (every handler that waits for a Picker waits for it).
  The Picker's `Update` does nothing while `PadKeyboard.Busy`; its footer is rewritten when the style changes.
- Focus return: the owner screen's root and the focused key are kept at open and given back by `PadFocus.FocusKey` on close.

### Deviations

1. **X, not A, opens it in a Picker** (B's table says X; the Picker's search is not a field the frame can rest on).
2. **Shift is outside the 40-key grid**, beside the preview: a-z, 0-9, space and three marks already fill 4 x 10.
   Shift is one-shot (it clears after one key) and shows capitals on the letters while on.
3. **The editor's old "A gives the field the physical keyboard" is replaced** by the keyboard; its hint says
   "A  type (on-screen keyboard)". Row 93 was rewritten for it (it asserted the old behaviour).
4. A's physical Enter on a Picker-search keyboard just closes it (a Picker search has no end-edit event).
5. `-padmutant nokeyboard` (fails row 93 and K1 to K6b) and `nomodal` (fails no row: a second guard) are new switches in `PadKeyboard` (`DebugDisabled`, `DebugNoModal`).

### Owner decisions

- The overlay does not blink its caret and shows the field's placeholder (dim) while empty.
- Done fires `onSubmit` too (as Enter does): in the editor's search that also focuses the first result in the editor's own
  focus model, as Enter does; the frame stays on the field.

### Screens and fields

- **Covered (hook is central):** every Picker search (X), the deck editor's search, deck name, label, Archetype, Save as and
  the name dialog (A), and any `Ui.Input` field on a screen already on the frame (Recipe Book rename, shop search, Card Trader,
  Grading Desk, Moth's van). Checked in the app: a Picker's search and the editor's search and deck name. The other screens'
  fields use the same hook but were not opened by pad in a check.
- **Not covered:** the Album's four fields and the replay browser's code field (those screens are pointer screens until
  they get Highlight), the Road page's code box (pointer screen), Find in packs' search (pointer).

### Checked by

Build `build/qa-keyboard`, window 1280x720 start, muted, fresh `-mods`, empty card-picture folder for `-padcheck`:
`-padcheck` 143 ok / 0 failed (was 134: 8 new rows K1 to K7 with K6b, K8 shots; row 93 rewritten); `-pickercheck` 71 / 0;
`-editorcheck` 220 / 0; `-focuscheck` 94 / 0; `-searchcheck` 89 / 0; `-controllertest` 8 ok / 0. (Those five ran on the build
before row K8 was added; K8 only takes the shots.) Mutants: `-padrows editor -padmutant nokeyboard` fails 93 and K1 to K6b
(8 rows); `nomodal` fails none. Shots (1280x800, opened): `pad-keyboard-picker-1280x800.png`, `pad-keyboard-editor-1280x800.png`.

### Not verified

A physical pad; Windows; the keyboard from the Recipe Book, shop, Trader, Grading Desk and van fields; the physical-key
path on a real keyboard (only the test keyboard's text events); long-text scrolling in the preview beyond the fit rule; an
unlocked screen.

## O. As built (JAK-97 marker, 2026-12-10)

Stage A of the Steam Deck follow-up. The design is in the shared note `jak97-marker-design.md`; decision 8 in H carries the
owner's word (2026-12-05). Stage B (JAK-77) is planned in E.10 and not built yet.

### What shipped

- **White means "you are here", gold means "you can act".** The Highlight frame is a white double frame: five 2 px bands,
  outside in a dark edge (`#121620` at 0.9), a white line, a dark gap, a white line and a dark inner edge, 10 px in all.
  The dark edges carry it on bright surfaces, the white lines on dark ones. The diamond stays gold, on the board and the
  card grids only.
- **One recipe, `FocusMark` (in `UiHover.cs`).** The pad frame (`PadFocus`), every list highlight (`ArrowNav.Mark`: the
  Shop, the Recipe Book and the other lists), the Album cursor, the Grading Desk rows and the Import screen's keys use it.
  The on-screen keyboard reuses the pad frame, so it follows.
- **Crisp at 1280x800.** `FocusMarkSnap` snaps the frame once to whole screen pixels and derives every band edge from that,
  so the lines do not go grey or gap at the 0.667 scale.
- **Pulse:** only the white lines pulse (1.0 to 0.75 over 1.2 s). Reduced motion: no pulse.
- **Empty zone frames are neutral** (`Playmat.ZoneNeutral`, `#8C96A8`) on every mat, and so is the seam between the
  halves. Extra Monster Zones stay violet. "Place here" stays gold.
- **A second cue besides colour.** During a selection, field cards you can pick wear a "Pick" tag and a picked one
  "✓ Picked" (upright on the opponent's and on sideways cards). The 45-degree badge on picked cards is gone. A picked
  row in the decision list starts with "✓ "; rows are always measured with room for it. The pile picker's caption reads
  "✓ Picked". The target glow holds still in Reduced motion.

### Deviations from the design note

1. **No "+" / "✓" chips on hand cards.** Selections from the hand and the piles open the picker overlay, so a tag on a
   hand card cannot occur. Row 106 would accept "+", but nothing draws it. `PickTag` draws on the card layer, not as a
   child of the hand card.
2. **The "Pick" tag sits inside the card, over the top of its name**, not half outside: outside it would be crossed by the
   focus frame and collide with the change tags.
3. **Shop pack spotlight:** the frame is drawn above the enlarged (1.18x) card and sits just inside its border.
4. `ImportScreen`'s two check getters were changed to read a `FocusMark` (the old ones threw and hung `-importcheck`).

### Review findings and what was done

Code Reviewer (Opus): no blockers. Fixed in the one fix round: the "✓ " prefix was not counted when a row's text was cut
or paged (now always measured with room for it, row 109); snapping was per band, lagged a frame and could gap (now one
holder-level snap, resnapped from `PadFocus.Draw`, `ArrowNav.Mark` and before the canvases render; mutant `nosnap`); the shop
spotlight frame went under the card; check hygiene (textures destroyed, `PickedRow` fails cleanly).

### Test pass findings and what was done

Evidence Collector (Opus), fresh build `build/qa-marker-ev`: no blocker.

Fixed after it (a second, small round, because the first item was a regression):

- **The Album cursor covered the pocket caption** ("×4 · 2 versions") and the rarity mark: the 10 px frame kept the old
  offsets, so 6 px sat inside the pocket. Now all 10 px are outside a pocket (in the gutter, drawn after every pocket);
  grid tiles get 6 px out and 4 in (wholly outside would leave the grid). New `-albumcheck` row "JAK-97: the cursor's
  white double frame covers nothing..." walks the 18 pockets of the first spread and 10 grid tiles; `-albummutant
  oldcursor` fails it (18 pockets with a band over the caption).
- Row 104's seam assert could not fail under `goldzones` (the seam colour was set before the mutant). `Playmat.SetTheme`
  sets the seam again; the mutant now fails the seam too.
- Three `-hovercheck` row texts said "gold frame"; they now say "white double frame".

Left as found: the two white lines are unequal at the 0.667 scale (outer 1 px, inner 2 px; both distinct in the shots).
The list-highlight shot exists at 1440x810 only and the picked-row shot at 1280x720 only.

### Owner decisions

Defaults taken; say the word to change one.

1. **One marker everywhere** (taken, as the brief's default): the white double frame for the pad frame and every list
   highlight, menus included. Offered: gold kept in menus and lists.
2. **The "Pick" tag covers the top of a field card's name** while a selection is open ("✓ Picked" hides most of it; the
   detail panel still names the card). Recommended: keep. Offered: a smaller tag, or shape only.
3. **Editor ring:** the white 3 px selection ring stays (it shows for the mouse too). Offered: the double frame there too.
4. **Pulse:** kept, white lines only, off in Reduced motion. Offered: no pulse.
5. **Seam** between the halves: neutral too. Offered: keep it gold.
6. **White** is pure `#FFFFFF` in both themes. Offered: the theme's card-focus tint in Back Alley.
7. **Thickness** 10 px. Offered: 12 px with 3 px lines (bolder, covers more).
8. **Diamond:** unchanged, board and card grids only.
9. **Two highlights at once** (the Album filter panel with a pocket; the keyboard over a Picker row) existed before and
   now look the same as each other. Recommended: fix in stage B with the Album (one stays, the other dims). Ticket filed.

### Checked by

- **Evidence Collector, fresh build `build/qa-marker-ev`** (muted, fresh `-mods`): `-padcheck` 153 ok / 0 failed at
  1280x800, 1920x1080, 1024x768, 1680x1050, 2560x1440 and 1440x810, and at 1280x800 with Reduced motion. `-layoutcheck`
  85, `-pickercheck` 71, `-editorcheck` 220, `-focuscheck` 94, `-rescheck` 63 (run without size flags), `-boardcheck` 24,
  `-matcheck` 8, `-themecheck` 98, `-pilecheck` 21, `-controlscheck` 40, `-shopcheck` 175, `-aboutcheck` 39,
  `-importcheck` 65, `-copiescheck` 69, `-stylecheck` 18, `-ordercheck` 10, `-alleycheck` 233: all 0 failed.
  `-clickcheck` 25 and 1 (known). `-albumcheck` 452 and 4: the 3 known (JAK-43, two JAK-45) and one text-rule row that
  depends on the cards drawn (JAK-110; the unchanged build passes or fails it by content).
- **Mutants** (`-padmutant`, 1280x800): goldframe fails 100, 101, 102; whitediamond 100; noedge 100, 101, 102; nolines 34,
  102; nosnap 102; oldmark 103; goldzones 104; neutralplace 105; notags 106, 107; oldpicked 107, 109; pulsemotion 108;
  notickroom 109. None fails nothing.
- **After the Album fix, build `build/qa-marker2`:** rerun by the session at 1280x800: `-padcheck` 153 ok / 0 failed;
  `-albumcheck` 3 failed (the known JAK-43 and two JAK-45), the new JAK-97 row ok (28 spots, 0 covered). The builder
  ran the same at 1920x1080 and the `oldcursor` and `goldzones` mutants. The other checks were not rerun on this build
  (it differs from `qa-marker-ev` in `AlbumScreen.Book.cs`, `Playmat.SetTheme`, and check code only); `-hovercheck` was
  not run after its three row texts changed.
- **Opened by the session:** the marker on the bright and dark panel, the list highlight, the shop pack spotlight, the
  picked row, the "✓ Picked" card, and the Album cursor before and after the fix (first pocket, bottom-right pocket, a
  grid tile) at 1280x800. The Evidence Collector opened about 30 more (mats `vera` and `infernity`, zones, tags, picker,
  keyboard, settings, the editor, the Deck menu at 1024, 1920 and 2560).
- Harness tests were not run: nothing under `src/`, `campaign/`, `personalities/` or `decks/` changed.

### Not verified

- A real pad, a Steam Deck, fullscreen, Windows. Audio (every run was muted).
- A Retina 2x window; a scale below 0.5.
- A long list scrolling with the frame on it was not watched (row 43 holds a list and passes, but takes no pictures).
- Field Spell art brightening a mat half under the frame (no card pictures in checks' mats).
- A selection with many field cards (the staged one had 6), the opponent's hand as targets, a defence-position monster
  in the tag geometry row.
- The pile picker's "✓ Picked" caption (the picker closes on a single pick).
- The Grading Desk row frame on the real screen by pad (its shots are in mouse mode). By geometry the top band may touch
  the tallest letters of the card name by about 1 px.
- The Album's spread view and front page cursor after the fix (same 10 px outward, but a later neighbour may draw over it).
- Rows 100 and 103 read colours and structure, not pixels; row 102 scans one side of one test button. A frame hidden
  behind something on a real screen would pass them; the screenshots are the check for that.
- `-rewardscheck` and `-menucheck` were not run (known failures, JAK-82 and the muted sound rows).

## P. As built (C4c, the remaining screens, 2026-12-11)

JAK-77, on top of the marker (O). Plan: E.10. Four parts: Core (committed first, alone), then Scenes, Campaign and Album,
written side by side and compiled in turn. No engine, rule, DP, CPU or save change. `-padcheck` is 209 rows.

### What shipped

- **Core:** screens name themselves (`IPadSource`, `PadFocus.AddSource`), asked after the menu and before the editor. The
  editor no longer walls what covers it (the shop's question and opening over it are `list:Shop`). A list screen's own
  panel (Sell spares at the desk and the van, the special order, the slab reveal) is `list:<name>:panel`, a Frame screen
  whose B closes it. Any `CampaignScenes.PadView` is a Frame screen. ArrowNav stands down on Frame screens. Own screens
  get the left stick. `IPadStop`/`PadHoverStop`. `-padrows <part>`, rows X1 to X13.
- **Scenes:** the coin toss (won and lost), Free Duel, the lessons list, the first-duel offer, a lesson's result, the scout
  report on its own, Tag Duel setup, Replays (LB/RB page, the keyboard on the code field), "Preparing the lesson". B on
  versus and guests closes scouting, then goes Back. Rows S1 to S12.
- **Campaign:** New game, Locker, Bounties and Trade inside the hub's frame; the hub's B opens the menu; Kit's bus
  (`road`, LB/RB tabs, the keyboard on the route code); the Weekend Cup (`weekend`, LB/RB tabs); tooltip stops on the
  calendar chip, the off-day line, the Alley's and the bracket's late-gate lines, and the Weekend Cup's "new face",
  OPP. WINS and cut lines. Rows M1 to M15.
- **Album:** the Album is `album`, an Own screen with its own cursor (D-pad or left stick). Start opens ALBUM MENU, a
  Picker with a row for every letter key and for four controls only the pointer reached (Clear filters, Open its
  checklist, Incomplete only, Started only). The keyboard opens on search, shelf search, theme and set. Find in packs in
  the editor is `editor.find`, a Frame screen. Rows A1 to A16.

### Deviations from E.10

1. **The list panel rule** roots the screen on the panel (the overlay's stretched child on top), not on `_padListRoot`,
   with a zone that starts on the panel's primary button. B is a Core model (`PadListPanel`) that clicks the panel's
   Close, Cancel or Back and always takes B. The quiet frames count from the later of the last read and the frame the
   list came back in front.
2. **KeyConfirm is found by a marker component** (`KeyConfirm.IsUnder`), not by name.
3. **A stop wins over a handler above it** (`ClickTargets.Fill`), so a stop inside a ScrollRect or a row is an item. E.10.3
   said "after Selectable".
4. **A broken or destroyed source is skipped**, logged once.
5. **The hub's day strip** (chip, Overtime, Close up, the Weekend Cup button) is its own full-screen layer and zone
   (`strip`). The chip's stop otherwise caught Down from the header and hid the district tabs. The day note stays on the
   hub's root, on top of every panel, in a zone of its own.
6. **Every unused button is taken** on the new Frame screens (LB, RB, Y, View, the triggers, R3), not only B. They
   otherwise reached the duel's prompt paging, skip and phase picker. A, X, Start and L3 are never taken.
7. **The scout report has no right-stick scroll**: it has no scroll view.
8. **The Album keeps the stick's move itself** and merges it into its keys; `ArrowNav.Inject` is cleared by any other
   reader that frame.
9. **One highlight in the Album:** under a Picker or the keyboard none of its own marks is drawn; under one of its own
   panels (sort menu, filters, Find in packs, plate menu, cover question, cover drawer) only that panel's.
10. **The Album's filter stops and the on-screen keyboard apply only while the pad drives** (`AlbumScreen.PadDriving`).
    Mouse and keyboard play in the Highlight style is as before C4c.
11. **Theme and set suggestions are stops.** Done on the keyboard takes the only match, or puts the cursor on the first
    suggestion when there are several.
12. **Find in packs:** its scrim is a child under the panel, not the root; its own row mark is hidden while the frame
    drives.
13. **Outside the planned files, by grant:** one line in `DuelController.ControllerBack` (B on the Weekend Cup in the
    Cursor style goes Back); `Picker.cs` hides its cursor mark while the keyboard is open over it (JAK-109); rows 32, 43
    and 91 in the Core check files now expect the new screens (row 32 uses a test Pointer panel).
14. **Scenes' starts** on the toss, lessons, offer, lesson result and scout come from a focus applied when the pad takes
    over, not from the zone's `StartAt`: a remembered item from an earlier visit would otherwise win.

### Review findings and what was done

Core (12 findings, one round): the per-frame name reads on the KeyConfirm path; the panel rule's timing after a cover
closes; stops under a ScrollRect; source guards; four weak rows (X3, X7, X8, X9); row 91's expectation; `-padrows` with a
bad value is refused. Rows X10 to X13 added (the cover case, the special order, the slab reveal, the van).

Scenes and Campaign (one round): unused buttons fell through (S12, M13); the day note could sit under a panel and B with
a rebound Back did not dismiss it (M15); focus calls fired with the mouse in use (gated on the pad driving); the shot rows
framed their items themselves (they now show each screen's own start); stops and the Locker's scroll had no row (M12,
M14); M11 passed without a chip.

Album (one round): keyboard-only players in the Highlight style got the on-screen keyboard and a double pick (A15); a
cancelled keyboard left the field waiting (A4); L3 mid-typing committed a filter (A16); Theme… and Set… skipped the docked
panel's guard (A2); two highlights with the cover drawer (A12); A9 could not catch a double move. Listing every Album
control found the four pointer-only controls above.

### Test pass findings and what was done

Evidence Collector, fresh build `build/qa-c4ev`: no blocking defect. `-padcheck` 209 ok, 0 failed at 1280x800, 1920x1080
and 1280x720; all 45 mutants fail their rows; 27 other checks at their baselines. Not fixed, filed or listed below:

- Weak rows: S4 (the next-up lesson is also first in reading order on a fresh save), M12 (the cut line's tip is checked
  as shown, its text is empty in the check), A15 and A16 (Enter and L3 are simulated), A9 (needs a card with one pack on
  sale). No row stages a live board selection under B; the rows count the duel's pad handlers instead.
- The hint strip covers the bottom status line of the hub and Kit's bus at 1920x1080. It predates this stage.
- B on the hub opens the menu, and B on that menu does not come back.
- The Find in packs hint says "D-pad move" where other screens say "D-pad / stick move". A road result's hint says
  "B back" though B waits for Continue there.
- `-albumcheck`'s two JAK-44 buy rows fail at random when the pack bought is Gus's Pick (JAK-111, a check fault).

Filed: JAK-111 (that check), JAK-112 (the hint strip), JAK-113 (everything else in this list). JAK-109 (two highlights
at once) is fixed here, in the Album and in the Picker.

### Owner decisions

Recommendation first. Each default is built; say if one should change.

1. **The Album keeps its own cursor and gains a Start menu**, not the frame. Recommended: keep. The Album already had a
   full pad model, and the menu reaches every letter key.
2. **B on the campaign hub opens the main menu.** Recommended: keep, and make B on that menu return to the hub (a small
   follow-up).
3. **B does nothing on the coin toss, the first-duel offer and the results.** Recommended: keep; a choice is needed.
4. **Bounties and Trade start on the first item in reading order, which is Close.** Recommended: change to the first
   bounty or offer, so a first A does not close the panel.
5. **The slab reveal swallows B.** Recommended: keep; A finishes the reveal.
6. **A tooltip on a thing nothing clicks is a stop where A does nothing.** In the Cursor style the D-pad can land there
   too. Recommended: keep.
7. **The off-day line on the Tag Cup row now shows its tip to the mouse as well** (it could not before). Recommended: keep.
8. **A theme or set typed with several matches puts the cursor on the first suggestion; one match is taken.**
   Recommended: keep.
9. **The card panel's theme chips have no stop of their own.** The menu's Theme… and the filters reach the same result.
   Recommended: leave.
10. **The hint strip over the bottom status line at 1920x1080.** Recommended: its own ticket; move the strip or reserve
    its band on every screen at once.

### Checked by

- **Core:** builder's full `-padcheck` three times; ten mutants; the coordinator's own fresh build (`build/qa-c4core-v`),
  166 ok, 0 failed; the main session's run of the same, 166 ok. Committed alone.
- **Parts:** each builder ran `-padrows <part>`, its mutants and its app checks after its fix round (13, 16 and 17 ok,
  0 failed; editor 71, core 14).
- **Evidence Collector (Opus), fresh build:** the runs above; all 28 part shots opened at both sizes (one frame on the
  start item in each, no card pictures).
- **Coordinator:** read Core's diff; opened the toss, Replays, Tag setup, Free Duel, New game, Locker, Kit's bus,
  Weekend Cup, Album, Album menu and keyboard shots; reran the full `-padcheck` on the evidence build; ran `-albumcheck`
  on a Core-only build to place JAK-111.
- **Models:** Opus for the Unity Architect builders (four), the three Code Reviewers and the Evidence Collector; Sonnet
  for the Technical Writer. No separate UI Designer pass: E.10.4 fixed each screen's start, buttons and hint.

### Still pointer-only after C4c

- **The system's open-file dialog** (Import Cards, Import .ydk in the editor and the Recipe Book): a window of the OS.
- **The dev panel (F12):** developer only.
- **The board's recent-actions strip:** hover only; the History drawer lists the same actions.
- **Hover tooltips inside the Album's panels and the Shop:** not traced; they have no stop.
- Structure decks: no player path opens the screen.

### Not verified

- Nothing ran on a real pad, a Steam Deck or Windows, or with sound.
- A real keyboard typing Enter in the Album's theme box in the Highlight style; a real L3 press with the keyboard up.
- A live board selection under B on the scenes (the handler count stands in).
- The mouse first and then the pad on a screen that sets its start late (toss, lessons, Kit's bus).
- The Album's four new menu rows have no row that runs them. The table of Album controls and their pad routes is from
  reading.
- A lessons list whose next-up lesson is not the first; a Locker with more than ten mats; a long Bounties list; Trade
  with several offers.
- The Shop's other views and the Recipe Book's rename by pad (not traced in E.10 either).
- The Album menu in the Sets and Front tabs; a style switch with a hub panel or the Album menu open.
- The docs' row and mutant counts were taken from the check files and the run (209 rows, 45 mutants), not recounted line
  by line.
