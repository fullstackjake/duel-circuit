# Deck editor recipe dropdown; Replay Lesson lag and exit (spec, 2026-11-29, Linear JAK-49)

Owner request (2026-11-29):
- "Can we make choosing a recipe in the editor a dropdown. Having to click the recipe button over and over again to
  cycle recipes and save them is a massive pain."
- "When watching how to play a deck, first, there's some lag before the match starts, second, you can't exit the
  lesson. The only button I can press is the rematch button which makes me have a rematch with the last person I dueled
  with and then I concede to get back to the menu."

Written against `main` 66639de. The code wins.

## 1. Recipe dropdown (deck editor, campaign)

Today: `Recipe` (DeckEditor.cs:887) calls `NextRecipe` (:2174), which applies the next of `_recipes` (yours first, then
unlocked ones you own a quarter of) one per click.

New: `Recipe` opens a **recipe menu**, built like the ban list menu (`DeckEditor.BanMenu.cs`: rows, groups, arrows in
menu order, Enter, Esc, click outside closes). Rows:
- Group "Your recipes" (imported .ydk), then "Unlocked recipes": each row the recipe's title, its owner/source if known,
  and "{n}% owned"; sorted as `_recipes` is today. The current deck's recipe (its `title` note) is marked.
- Picking a row applies it through the existing `ApplyRecipe` (Undo reverts; the wishlist and status line as today,
  minus the "Click Recipe again for …" sentence). The menu closes.
- No recipes: the menu opens with the same two "no recipes" lines `NextRecipe` says today as its only (disabled) row.
- Key: the same key the Recipe button has today, if any; else pick a free one and add it to the hint/tooltip.
- `NextRecipe` stays for the checks and any keyboard shortcut that cycles (keep `DebugRecipe` working).
- Saving: unchanged — Save as offers the recipe's title (it's already the deck's `title` note).

## 2. Replay Lesson lag

Cause (diagnosis): `PrepareLesson` (DuelController.cs:6217) runs `ReplayMoments.Find` over the whole duel in its task
before the lesson can start (every time, cached or not); then `WatchReplay` jumps to the key turn in one synchronous
loop on the main thread (`while (_ticks < skipTo && …) Advance()`, :2392) — thousands of engine steps in one frame. The
first time a recipe is watched, `ReplayLesson.Make` also simulates up to 4 duels (~10 s; cached afterwards). The only
progress UI is a status line.

Fix:
- Don't compute moments in the lesson task; let WatchReplay's existing async moments search run after the board is up.
- Make the jump to the key turn non-blocking: advance in slices with a time budget (~8 ms per frame) behind a visible
  "Preparing the lesson…" overlay; input that would act on the board waits until the jump ends.
- A real progress overlay from the click until the lesson's key turn is on screen, for both "first time" (about 10 s)
  and "cached". It never blocks Esc (Esc cancels: back to the Recipe Book, nothing started).

## 3. Replay Lesson exit

Cause (diagnosis): a "Leave lesson" button exists in the lesson banner (BoardView.SetLesson, BoardView.cs:651-670 →
EndLesson) but sits in the right column where the card-detail panel covers it and reads like text; Esc never leaves a
replay; the ☰ menu opens the main menu without ending the lesson; **Rematch** is shown for every watched replay and its
handler (DuelController.cs:154) ignores `_watching`, so it re-runs the last real duel. At the replay's end nothing
returns to the book. `EndLesson` re-picks the book's selection and leaves `_watching`/`_runner` set.

Fix:
- Rematch is hidden (or disabled) for every watched replay (lessons and the Replays browser), and its handler returns
  when `_watching != null`.
- A clear, always-visible **Back to Recipe Book** button in the bottom-right controls during a lesson (not covered by
  the detail column; pad and keyboard reachable); the banner's Leave lesson moves clear of the detail column too.
- Esc during a lesson (after closing any overlay) leaves it; the ☰ menu offers "Back to the Recipe Book" first.
- At the replay's end, the result banner offers Back to Recipe Book (and Watch again).
- `EndLesson` disposes the runner, clears `_watching`, restores the menu music/theme, and reopens the book **on the same
  recipe**; from-the-shop books still return to the shop when closed.

## 4. How to verify
`-editorcheck` rows: the recipe menu opens, lists yours then unlocked with % owned, arrows/Enter/Esc/click outside,
picking applies (Undo reverts), no-recipe state; `DebugRecipe` still works. `-campaigncheck` (next to the existing lesson
row ~3198) rows: (a) no frame over ~150 ms between Watch and the key turn on screen (cached lesson); (b) a cached lesson
starts in under ~3 s; (c) the overlay shows while preparing; (d) Rematch absent/disabled in a lesson and in a Replays
browser replay, and pressing its handler starts nothing; (e) Back to Recipe Book visible and hit by a raycast at its
centre even with the card-detail column shown; (f) Esc leaves the lesson to the same recipe, `_watching` null; (g) at the
replay's end an exit is offered; (h) the ☰ menu offers the way back; (i) a book opened from the shop returns to the shop
after a lesson. Each fails without its fix. Rerun `-editorcheck`, `-campaigncheck`, `-layoutcheck`, `-focuscheck`,
`-shopcheck`, `-albumcheck`.

## Owner decisions
Defaults chosen (not asked; say if one should change):
1. The dropdown replaces cycling on the button; the old cycling stays only as an internal/check path.
2. Rematch is removed from every watched replay, not just lessons.
3. Esc leaves a lesson (after closing overlays).

## As built (2026-11-29)
The code wins. Differences from the text above:

- **Recipe menu.** `DeckEditor.RecipeMenu.cs`. The Recipe button and **R** (campaign only) both open it; R again, Esc or a
  click outside closes it. Rows: "Your recipes", then "Unlocked recipes", each with the title, who plays it (your own
  show "your .ydk") and "{n}% owned"; the deck's current recipe has a ✓ and the cursor starts on it. Keys: Up, Down,
  Page Up, Page Down, Home, End, Enter. A pick calls `ApplyRecipe` (Undo reverts, the wishlist is set, Save as offers the
  name). With no recipe the menu shows one disabled row with the old "no recipes" line. `NextRecipe` stays for checks.
  The tooltip names R.
- **Lag.** `PrepareLesson` no longer finds moments. `WatchReplay` with `jumpToTurn` leaves the jump to
  `ContinueLessonJump`: slices of 8 ms a frame behind the "Preparing the lesson…" overlay (a bar; Esc cancels), then
  the moments search starts. The first time a recipe is watched it plays practice duels (about 5 s); later it's read from
  `mods/replays/lessons`. The overlay's first-time line still says "about 10 seconds".
- **Exit.** **Back to Recipe Book** sits in the bottom-right controls and replaces Copy code and Replays in a lesson. The
  banner's **Leave lesson** moved clear of the detail column. Esc closes what's open (lesson menu, Moments, gear,
  history), then leaves. ☰ opens a lesson menu: Back to the Recipe Book, Main menu (ends the lesson), Settings. At the
  end the result offers Back to Recipe Book and Watch again. `EndLesson` frees the replay and duel and reopens the book
  on the same recipe (`RecipeBookScreen.Reopen`); a book opened from the shop goes back to it when closed.
- **Rematch.** Hidden in every watched replay (`WatchReplay` clears the last result's buttons), and its handler returns
  while `_watching` is set.
- **Checks.** `-editorcheck`: the recipe menu rows. `-campaigncheck`: `DuelController.LessonCheck.cs`, rows (a) to (i).
- **Known.** The first time a lesson opens there's still a ~0.2 s frame while the playmats are painted (not part of this
  ticket). In a lesson, **< Back**, Restart and Moments still jump in one go, as in every replay.
- **Not tested:** real gamepad, audio, other machines.
