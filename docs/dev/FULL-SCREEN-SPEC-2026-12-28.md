# Full screen keys (JAK-217)

Spec, 2026-12-28. Branch `full-screen`.

## What is already there

The ticket as first filed said the game has no full-screen switch. That was wrong.

- Settings > SOUND AND SCREEN > **Window** already switches "Full screen" / "Windowed" (`MenuScreens.cs`, `WindowSize.Toggle`).
- `WindowSize.Toggle` goes to a borderless full screen (`FullScreenMode.FullScreenWindow`) at the display's own
  resolution and comes back to the remembered window size. The one exception is a portrait desktop off the Mac
  (the Steam Deck case, JAK-107), which asks for `ExclusiveFullScreen`. Leave that as it is.
- Unity remembers the mode between launches; `ProjectSettings.asset` has `fullscreenMode: 1`,
  `allowFullscreenSwitch: 1`, `resizableWindow: 1`.
- On Windows the player's built-in Alt+Enter also switches (Unity's own handling, not ours). Not verified on Windows.

So the ticket's items 1 and 4 need no code. What is missing is items 2 and 3.

## What to build

### 1. F11 switches full screen

- F11, on every platform, on every screen, calls `WindowSize.Toggle()`: the same path as the Settings row.
- It works while a text field has focus (F11 types nothing).
- It does nothing in a check run unless the check asks for it (checks size their own window).
- An open Settings screen shows the new state without being reopened (it already redraws when the shown size
  settles; make sure the Window row's value follows too).
- The Settings row's help line names the keys: F11 everywhere, and Alt+Enter where it works (see 2).

### 2. Alt+Enter

- **Windows and Linux:** left to Unity's built-in switch. We add no second toggle there (two toggles would cancel).
- **Mac:** Unity has no built-in Alt+Enter, so Option+Return calls `WindowSize.Toggle()` itself.
- **Everywhere:** an Enter pressed while either Alt key is held is not "confirm". Today the game reads
  `KeyCode.Return` / `KeypadEnter` directly in eleven places (`ArrowNav.cs` x2, `BoardChooser.cs`,
  `AlbumScreen.Keys.cs`, `DeckEditor.Filters.cs`, `DeckEditor.Focus.cs`, `DeckEditor.Keys.cs`,
  `DeckEditor.BanMenu.cs`, `Picker.cs`, `BoardView.Play.cs`, `SellSpares.cs`), and Unity's event system sends
  Submit on Enter to the selected control (`Ui.Clickable.OnSubmit`, input fields' `onSubmit` / `onEndEdit`).
  All of them must ignore Enter while Alt is down.
- One shared helper owns the rule (for example `Keys.EnterDown`, "Return or keypad Enter went down and no Alt is
  held"), with a seam a check can drive. Every site that reads Enter goes through it. Sites that also accept
  Space keep doing so.
- A text field must not take Alt+Enter as "submit" either (search box, replay code, theme and set boxes).

### 3. Not in this ticket

- No exclusive full-screen option.
- No change to what the Windows maximize button does.
- No Windows-native code. Nothing here can be tried on Windows from this Mac; say so in the report.

## Checks

Extend `-rescheck` (the Resolution check, `DuelController.ResolutionCheck.cs`); do not add a new check flag.

- **F11 row:** a staged F11 goes through `WindowSize.Toggle` and the mode asked for is the one `FullScreenPlan`
  gives; a second F11 asks for the window again at the remembered size. Use the existing `DebugIgnoreSets` style
  seams so the check does not have to really change the screen for every case, plus one real round trip.
- **Option+Return on the Mac** takes the same path; on a staged "not a Mac" it does not toggle.
- **Alt+Enter is not Enter:** with Alt staged down and Enter staged, none of these confirm: a Settings row
  (ArrowNav), an open Picker, a duel prompt (`BoardView.Play`), the deck editor, the board chooser, the album,
  Sell spares, and a selected `Clickable` (Submit). With Alt up the same staged Enter does confirm (so the row
  cannot pass by Enter being dead).
- **No stray readers:** a row that scans the scripts and fails if anything outside the helper (and check code)
  reads `KeyCode.Return` or `KeyCode.KeypadEnter` with `Input.GetKey*`.
- **Mutants**, each proven to fail its row and nothing else: `-resmutant altenter` (the helper ignores Alt),
  `-resmutant f11dead` (F11 does nothing), `-resmutant mactwice` (Option+Return toggles on "not a Mac" too).
  Follow the naming the check already uses for mutants if it has one.
- Everything that passed before still passes: `-rescheck` in full, `-launchcheck`, `-boardrows "S1-,FB-"`,
  `--board-words-test`, `--texts-check`.

## Rules that apply

- Old saves and old PlayerPrefs load unchanged. No new saved setting is needed: Unity keeps the mode.
- LF line endings. No card pictures in docs. Never commit `vendor/ygopro-core`.
- Document the keys and the new rows in `docs/DEVELOPING.md` (the `-rescheck` row and the keys table if there is one),
  and add an "As built" section at the end of this file.

## As built (2026-12-28)

- **`EnterKey.cs`** owns the rule: `EnterKey.Down()` (any keyboard) and `EnterKey.Down(Keyboard)`: Return or keypad Enter
  went down and no Alt is held. Every screen that read Enter itself asks it now. No new seam: a check presses a test
  keyboard (`InputSystem.QueueStateEvent`), as the other key checks do.
- **The UI's Submit** goes through `GameInputModule` (the event system's input module): no Submit in the frame Alt+Enter goes
  down. That covers every `Button` as well as `Clickable`. **Text boxes** are `GameField` (made by `Ui.Input`): Alt+Enter is
  dropped and the box keeps typing, so no `onSubmit` or `onEndEdit` handler sees it. `GameField.OnUpdateSelected` is
  InputField's own loop with that one case added, since nothing in it can be overridden alone: compare it when
  `com.unity.ugui` is updated.
- **`WindowSize.ReadKeys`** switches on F11, and on Option+Return on a Mac. A key during the launch sequence ends that sequence,
  or its check would take the switch back.
- **Settings:** the Window row follows a mode change that changes no size too. Its help ends "Keys: Option+Return or F11." on a
  Mac, "Keys: F11 or Alt+Enter." on Windows and "Key: F11." elsewhere.

**Added to the spec**

- "Press any key" (the title, pack openings, scenes, the Album, the calendar) ignores F11 and Alt: switching the window would
  have dismissed them (`EnterKey.AnyDown`).
- The Input System keeps its key states across a change of window (`ClickSupport` sets `IgnoreFocus`). An Alt let go in another
  window (Alt+Tab) could then read as held for good and leave Enter dead. An Alt that was down when the window came back
  doesn't count until it has been seen up; a Mac is asked whether Option really is down.

**Different from the spec**

- The duel prompt place is a prompt's kind of button (`Ui.Button`, Submit) and the lesson menu, which is the only Enter that
  `BoardView.Play` reads. No duel is played in the check. The Settings row takes Enter by Submit, not `ArrowNav`; About's
  buttons stand for `ArrowNav`.
- The scan also looks for `enterKey`, `numpadEnterKey` and `Key.Enter`: the game reads the Input System, and `KeyCode` was
  only in the branches that aren't compiled.
- `f11dead` and `mactwice` are also passed to the real launch, so the F11 row carries both its staged half and its real one.

**On a Mac, F11 is Show Desktop** unless that shortcut is off or changed in System Settings: the game never gets the key then.
Option+Return is the one to count on, so the Mac's help names it first.

**Not verified:** anything on Windows or Linux (Unity's own Alt+Enter, Alt+Tab, F11 there), and a physical key press: the real
round trips are real screen changes on a real launch path, with the keys pressed by a test keyboard.
