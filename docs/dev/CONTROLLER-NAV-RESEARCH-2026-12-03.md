# Controller focus navigation: research notes (2026-12-03)

Purpose: inform a second, selectable "focus mode" next to the existing virtual-cursor mode, and a better pattern for long pickers. Sourced claims carry a URL; everything else is from memory and is listed under "Not verified".

## 1. How console card and menu games navigate without a pointer

Web search returned almost nothing about specific card-game controller layouts, so most of this section is general knowledge of the genre (see Not verified).

- GBA-era card duel games: a single cursor on a field grid (rows of zones), moved with the d-pad. The hand is a separate row the cursor drops into. A shoulder button or Select/Up-past-the-edge jumps between areas (hand, own field, opponent field). One button confirms, one cancels, one opens a full card read-out panel while the cursor sits on any card. The cursor always rests on a real item, never in empty space.
- Modern digital card games on console: focus lives in a few zones (hand, own field, opponent field, graveyard or pile). Left/right moves within a zone; up/down changes zone; shoulders jump zone-to-zone. A dedicated button (often a stick click or face button) opens the card detail. Phase/turn advance sits on a separate button or a hold-to-confirm so it cannot be hit by accident. Legal-target highlighting narrows focus to valid targets only while choosing.
- Console deck builders: two panes, collection grid and deck list. Shoulders switch pane, triggers page the grid, a face button opens filter/sort, another quick-adds or removes the focused card (often with hold-to-remove or a repeat on the same button). Card detail stays visible in a side pane that follows focus.
- Menu-heavy RPG/strategy UIs: tab strips on shoulders, list on d-pad, detail pane updating live, a persistent bottom legend. Tab changes keep per-tab focus memory.

## 2. Platform conventions

- Confirm/cancel: Xbox A/B, PlayStation Cross/Circle, Switch A/B (Nintendo physical A is on the right, so it matches Xbox B position). Many Japan-market PlayStation titles use Circle to confirm. Best practice: follow the platform default and offer a swap option.
- D-pad and left stick both move focus. Right stick scrolls or pans. Shoulders (LB/RB, L1/R1) switch tabs or panes. Triggers page. Start/Options pauses or opens the menu. Select/View/Share opens secondary info.
- Glyph prompts must follow the last-used device (Xbox, PlayStation, Switch, Deck).
- Steam Deck Verified (Valve's Steamworks docs): on-screen glyphs must match the active input and not show mouse/keyboard glyphs when using a controller; the default controller configuration must reach all functionality; text must be legible, with a stated minimum of 9 px character height at 1280x800 (about 12 in / 30 cm viewing); games should raise the on-screen keyboard when text is needed. https://partner.steamgames.com/doc/steamdeck/compat and https://partner.steamgames.com/doc/steamhardware/compat
- Summary page of the ratings: https://www.gamingonlinux.com/guides/view/what-steam-deck-steam-machine-steam-frame-and-steamos-verified-ratings-mean/

## 3. Focus-navigation design rules

Supported by Xbox Accessibility Guideline 113 (focus must be highly visible for every element, and must never move to hidden or offscreen elements): https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/113. Guideline 112 covers consistent interaction and logical order: https://devdocs.xbox.com/gaming/accessibility/xbox-accessibility-guidelines/112

- Exactly one focused item at all times (after any screen change, modal, or list refresh).
- Initial focus: the most likely action (primary button, first list row, or current selection). On return, restore the previously focused item; if it no longer exists, pick the nearest neighbour.
- Spatial (nearest-neighbour) search suits grids and irregular boards; explicit neighbour links suit small fixed menus and zone-jumps. Mixed is normal.
- Edges: stop at edges in grids and hand rows; wrap only in short single-axis lists, and never wrap during held input.
- Highlight: a thick outline plus a size/shape change or marker, not colour alone; high contrast on every background; also animate lightly.
- Hold repeat: about 0.3-0.5 s initial delay, then roughly 8-15 steps per second; accelerate for long lists.
- Auto-scroll to keep focus fully visible with a margin; modals trap focus and restore it on close.
- A bottom button legend that changes with focus context.
- Never require a pointer. Hover-only info (card text, tooltips) needs a button. Drag-and-drop becomes pick-up / put-down or direct "move to..." actions.

## 4. Engine notes: Unity uGUI and Input System

- Selectable.navigation modes: Automatic (default), Explicit, Horizontal, Vertical, None. Explicit lets you set selectOnUp/Down/Left/Right. https://docs.unity3d.com/Packages/com.unity.ugui@2.0/api/UnityEngine.UI.Navigation.html and https://docs.unity3d.com/2022.2/Documentation/Manual/script-SelectableNavigation.html
- Set initial selection with EventSystem First Selected or `SetSelectedGameObject` when a screen opens. A known trap: a mouse or touch click on empty space clears selection and navigation then does nothing; the usual workaround is to re-select the last selected object (set null first). https://discussions.unity.com/t/ui-navigation-breaks-if-you-deselect-all-objects-with-mouse-or-touch/731198
- Automatic navigation struggles with dynamic layouts (pooled list rows, hidden canvases still enabled, overlapping panels), so a common approach is a custom focus manager: screens register focus targets with a rect, group, and optional explicit neighbours; the manager does the spatial search, memory, and highlight. A discussion of uGUI navigation tricks: https://gamedeveloper.com/design/stupid-unity-ui-navigation-tricks
- InputSystemUIInputModule maps Navigate, Submit, Cancel, and Point actions; a custom manager can ignore its Navigate and read InputActions directly, so the virtual-cursor mode and focus mode can both exist. (Memory.)
- Text fields on Steam Deck: call Steam's `ShowFloatingGamepadTextInput` (or `ShowGamepadTextInput`) and read the result via the dismissed callback. https://partner.steamgames.com/doc/api/isteamutils
- Offering both modes: store a setting (Cursor / Focus / Auto), switch on the device last used, hide the virtual cursor in Focus mode and hide the focus highlight in Cursor mode, and switch glyph sets with the device. (Memory.)

## 5. Long-list pickers

- 5 items: a plain focus-navigated row or list; < > stepping is acceptable but a visible list is better.
- 20 items: a scrolling list with a preview pane; focus memory; a "recent" or "current" marker; optional sort.
- 100+ items: sort (recent, name, favourites), grouping with jump targets, page jump on triggers, letter jump on shoulders, filter button, type-to-filter (keyboard and Steam on-screen keyboard), a "Recently used" section pinned at the top, and a tile grid with a preview pane for visual items.
- New items: a "NEW" badge, newest first by default, badge clears once viewed.
- Mouse users get the same list with a scroll wheel, search box, and click; one list model serves both inputs.

## What this suggests for our game

- Build a single focus manager with registered targets, groups, and focus memory, separate from the virtual cursor.
- Make mode a setting (Cursor / Focus / Auto by last device) and swap glyphs and the legend with it.
- Use spatial search by default, with explicit links only for zone jumps (hand, field, graveyard, opponent).
- Shoulders jump zones or tabs, triggers page lists, a face button reads the card, Start pauses; document one fixed map.
- Replace hover tooltips and drag with buttons and pick-up/put-down.
- Replace < > pickers with one scrolling list and preview pane, with trigger paging and shoulder letter-jump for 100+ items.
- Put "Recently used" and "NEW" at the top of deck and recipe pickers.
- Use the Steam floating gamepad keyboard for any text field.
- Highlight with outline plus shape change, 9 px minimum text at 1280x800, and a bottom legend on every screen.
- Guard against the uGUI clear-selection trap by re-selecting after any mouse click on empty space.

## Not verified

- All GBA-era and console card-game behaviours in section 1 (no source found; the search found nothing on Master Duel, MTG Arena or Marvel Snap controller layouts).
- Nintendo/PlayStation button-swap details and the Japan Circle-confirm convention.
- Right stick, shoulder and trigger meanings, Start/Select meanings.
- Repeat delay and rate numbers, wrap rules, and focus-memory advice (general practice, not cited).
- InputSystemUIInputModule behaviour and the cursor/focus side-by-side approach.
- Picker pattern suitability by list size.
- Exact signature of ShowFloatingGamepadTextInput (only the ISteamUtils page was cited, not read in full).
- Steam Deck 9 px figure comes from a search summary of Valve's docs, not read directly.
