# Loading screen at launch (JAK-197), 2026-12-27

## Why

Owner: after the splash the game "feels like it's stuck" for a few seconds. Measured on the Mac play copy (main
94841e0, a copy of the real save, warm disk):

- 8.3 s from opening the app to the title.
- 2.6 s pass before our code runs (engine start and the Unity splash).
- `DuelController.Start` (`DuelController.cs:89` to `:1051`) then runs 5.6 s in one call on the main thread. No frame is
  drawn in that time, so the window holds the splash's last frame. Slowest steps: board built 1.6-1.8 s, title shown
  1.2-1.5 s, sounds created 0.76 s, road set up 0.51 s, campaign and save loaded 0.4 s.

Unity's API has to run on the main thread, so the work can't move to a worker. What we can do is draw between steps.

## What the player gets

- Within one frame of the splash ending: a dark screen with the Duel Circuit logo, a thin progress bar and the word
  "Loading". No card pictures, no character art, nothing that needs the card data.
- The bar moves forward as launch goes on: at least 8 moves, each at least 1% of the bar, never backward, never past
  full before the title. (Changed after review, 2026-12-27: 12 steps were only reached with moves under 2 px.)
- If a launch step fails, the loading screen stays and says the game could not start and where the log is; Esc quits.
- When launch is done the loading screen fades into the title in about 0.2 s. The title's attract duel and music start
  as they do today.
- Launch is not slower than today by more than 0.3 s (measured: `startup: done` total).
- A check run (`-<name>check`, `-autoshot`, `-qaplay`, `-p0`...) behaves as today. The loading screen may show, but no
  check may see a half-built game.

## Design

`Start` becomes a coroutine that yields one frame at chosen points; the loading screen is a small overlay drawn above
everything until `Start` is done.

### Part A: `LoadingScreen` (new file `unity/Assets/Scripts/LoadingScreen.cs`)

```csharp
namespace YgoCampaign.Game
{
    /// <summary>The launch's loading screen (JAK-197): logo, a progress bar, "Loading". Its own Canvas above all others.</summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>Builds it and shows it at 0. Needs no card data, fonts loaded by GameFonts are optional.</summary>
        public static LoadingScreen Show();
        /// <summary>Progress 0..1; never moves backward. <paramref name="step"/> is for the log and the check, not shown.</summary>
        public void Set(float progress, string step);
        /// <summary>Fills the bar, fades out over <paramref name="seconds"/> (unscaled time) and destroys itself.</summary>
        public void Finish(float seconds = 0.2f);
        /// <summary>For checks: is it on screen, the bar's fill 0..1, how many times Set moved it, steps in order.</summary>
        public static bool Visible { get; }
        public float Fill { get; }
        public IReadOnlyList<string> Steps { get; }
    }
}
```

- Look: background the splash's colour (`m_SplashScreenBackgroundColor`, about #1F1F20) so the splash-to-loading cut
  doesn't flash. Logo from the same source the title uses, centred a little above the middle, at most 40% of the
  window's width. Bar: 320 pt wide, 6 pt high, centred under the logo, track at 15% white, fill in the UI's gold.
  "Loading" under the bar in the UI font at the size the text rule allows (14 px at 1080 or more), 60% white.
- Scales with the window like the other shell screens; fine at 1280x720, 1920x1080, 2304x1296 and ultrawide.
- Sorting order above every other Canvas, including dev panels. Blocks clicks and keys from reaching what's under it.
- Uses unscaled time: checks run the game at high speed.

### Part B: `DuelController.Start` as a coroutine (`DuelController.cs`)

- `private System.Collections.IEnumerator Start()`. First lines: `StartupLog.Mark("DuelController.Start")`, the frame
  rate settings, `LoadingScreen.Show()`, `yield return null` (so the loading screen is drawn before any heavy step).
- After each existing `StartupLog.Mark("<step>")` up to "first duel set up": `_loading.Set(<weight so far>, "<step>")`
  then `yield return null`. Weights come from the measured cost of each step (table below), so the bar moves at an even
  pace, not one jump per step.
- A step that takes over 1 s (board built, title shown) should be split with extra yields where its code has natural
  seams (for example between building the two halves of the board), each with its own `Set`. Don't restructure a step
  to get a seam; a 1.7 s pause with the bar visible is acceptable.
- `_title.Open()` and what follows stay in the last stretch; then `_loading.Finish()`, then `StartupLog.Mark("Start done")`.
- New field `private bool _started;` set true right before "Start done". `Update`, `LateUpdate`, `OnGUI` and every
  other Unity message on `DuelController` (all partial files) return at once while it is false. Audit every other
  component that `Start` creates along the way (`BoardView`, the screens, sounds, the pad cursor, `StartupLog`'s driver,
  check drivers): none may touch a part of the controller that isn't built yet. Fix by guarding, not by reordering.
- No `try`/`catch` may wrap a `yield`; C# forbids it. Keep the existing handlers by moving their bodies into local
  functions or by yielding outside the `try`.
- If any step throws, the loading screen must not stay up over a dead game: log as today, hide the loading screen, and
  let the existing error path run.
- Check flags: every `-<name>check` flow that starts from `Start` keeps starting after the game is fully built. A check
  that reads `StartupLog` (`DuelController.StartupCheck.cs`) must still see every mark once and in order.

Weights (share of the 5.6 s, from four launches): cards, art, decks 0.03; board built 0.31; deck editor 0.04; sounds
0.14; campaign and save 0.07; album 0.04; road 0.09; title screen built and the small steps after it 0.03; title shown
0.25.

### Part C: `StartupLog` and the startup check

- `StartupLog` keeps its marks and adds none for the yields. Add one summary figure: `yields: N frames, M ms waiting
  for frames` so the cost of drawing is visible in every log.
- `-startupcheck` gets rows: the loading screen was visible before the first heavy step; `Set` moved the bar at least 8
  times, each by at least 1%, and never backward; fill was 1 at `Finish`; it is gone within 1 s of "Start done"; no Unity message on
  `DuelController` ran its body before `_started` (count calls that returned early, and assert at least one did, so
  the guard is proven live).
- Mutants (`-startupmutant`): `noload` (the loading screen never shows), `backward` (one `Set` goes backward),
  `noguard` (`Update` runs its body before `_started`). Each must fail its own row and no other.

## Files

| Part | Files | Owner |
|---|---|---|
| A | `unity/Assets/Scripts/LoadingScreen.cs` (+ `.meta`) | Unity Architect |
| B | `unity/Assets/Scripts/DuelController.cs` and guards in other `DuelController.*.cs` / components | same agent |
| C | `unity/Assets/Scripts/StartupLog.cs`, `DuelController.StartupCheck.cs`, `docs/DEVELOPING.md` (startup rows) | same agent |

One agent builds all three: B touches the file the others hang from, so splitting would only make conflicts.

## How to verify

- Build a check copy into `build/qa-loading`; never over `build/unity`.
- `-startupcheck` passes; each mutant fails its own row only.
- Launch time: three normal launches with a copy of the real save before (main 94841e0: 5.57-5.72 s `startup: done`)
  and after; the after figure is within 0.3 s.
- A screen recording or `-autoshot` frames show the loading screen within 0.2 s of the splash ending and the bar at
  three different fills.
- Every app check that starts from `Start` still passes: at least `-menucheck` (unmuted), `-campaigncheck`,
  `-boardcheck -boardrows "HE-,FB-"`, `-shopcheck`, `-pickercheck`, `-rescheck` (unpinned window), `-replaycheck`,
  `-startupcheck`, plus `-p0 you -p1 <id>` and `-qaplay ... -qagames 1` reaching a duel.
- Harness: `--campaign-test`, `--deckbuilding-test`, `--texts-check` (no engine change expected).
- Windows: not testable on this Mac; say so.

## Owner decisions

1. **Stepped bar, not a spinner.** Recommended and chosen: a bar that moves at each step. A smoothly spinning graphic
   would freeze during each step (the main thread is busy), which looks more stuck than a bar that only moves forward.
2. **The Unity splash stays for now.** It costs about 2 s before our code runs. Recommended next: replace or turn it
   off so the loading screen is the first thing shown; that needs a check of what the current Unity licence allows, so
   it is not in this change.
3. **Words.** Chosen: just "Loading". Alternative: the step's name ("Building the board"...). Not chosen: more text to
   translate and maintain for a 5-second screen.
4. **Making launch shorter** (lazy sounds, lazy Road, a lighter title) is a separate ticket; this one only makes the
   wait visible.
- **Unity splash: Decided (owner, 2026-12-27): turn it off in this change.** Checked on this machine: Unity Personal on
  6000.3.27f1 accepts the setting and a built app honours it (an empty app's scene loads at 0.01 s instead of 2.01 s).
  The loading screen is then the first thing shown.
