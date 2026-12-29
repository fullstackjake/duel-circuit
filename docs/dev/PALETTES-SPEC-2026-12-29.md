# Colour palettes, stage 0 and 1 (JAK-214)

Spec, 2026-12-29. Parent: JAK-211 (owner decisions 5 and 6, decided 2026-12-28). Exact colour values and the board's
literal-to-role map are in `docs/dev/PALETTES-DESIGN-2026-12-29.md` (UI Designer); this file fixes the model, the
files and the interfaces.

## What the player gets

- Settings > SOUND AND SCREEN > **Colors**, above Window: **Classic** ("The game's own colors.") or **Ink black**
  ("Black background for OLED screens; uses less light."). Default Classic. A swatch strip in the row (ground, panel,
  text, you, them). The Settings screen re-themes at once.
- While some screens are not covered, the help line ends "Some screens keep classic colors for now."
- Classic changes no pixel.
- Ink black: true black ground (#000000), near-black panels (#0C0D10), text #E0E0E0, on the duel board, the results
  overlay, the letterbox, the top bars, Settings, and every shell screen that already reads `UiTheme`.
- Stays navy in both palettes for now: title screen, story-scene chrome, Grading Desk, map frame, the rest of
  `MenuScreens`.
- Never recoloured: card pictures and faces, rarity, foil and grade colours, portraits, mats, seat-frame art,
  backdrops, map, coin, logo. Gameplay colours (blue you, red them, gold can act) belong to no palette.

## The model: palette x place

The player picks a palette; the story picks the place. Each palette holds its own values for each place.

```csharp
public enum Palette { Classic, InkBlack }
public enum Place { MainStreet, BackAlley }

public sealed class UiTheme
{
    public static Palette Palette { get; set; }         // set by ColorSettings; raises Changed when it changes
    public static Place Place { get; set; }             // set where Current was set; raises Changed when it changes
    public static UiTheme Resolve(Palette palette, Place place);
    public static UiTheme Current { get; set; }         // get: Resolve(Palette, Place). set (kept for old call sites and
                                                        // checks): Place = value.IsAlley ? BackAlley : MainStreet
    public bool IsAlley { get; }                        // a flag on the instance, true for every palette's alley theme
    public Palette Of { get; }                          // the palette this instance belongs to
    public static event Action? Changed;
}
```

- `Resolve(Classic, MainStreet)` is the existing `UiTheme.MainStreet` instance and `Resolve(Classic, BackAlley)` is
  `UiTheme.BackAlley`, so every `== UiTheme.BackAlley` in the checks still holds under Classic.
- The call sites that set `UiTheme.Current = UiTheme.MainStreet / BackAlley` move to `UiTheme.Place = ...`. (Their
  old form keeps working through the setter.)
- `VanScreen.ThemeOverride` and the hover check's theme loop keep working: they go through the `Current` setter or
  set `Place`.

```csharp
/// The duel board's colour roles (about 20; the list and both palettes' values are in the design file).
public sealed class BoardTheme
{
    public static readonly BoardTheme Classic, InkBlack;
    public static BoardTheme Current { get; }           // by UiTheme.Palette; the board is the same in both places
    public static BoardTheme For(Palette palette);
    // roles: Ground, Side, Header, Log, LogText, Tray, Glass, PaneEdge, Pin, Details, WaitingText, PhaseCore,
    // TitleStrip, DamageFlash, HealFlash, Scrim, ... (the design file is the list)
}

/// The Colors setting (PlayerPrefs, like FxSettings).
public static class ColorSettings
{
    public static Palette Palette { get; set; }         // PlayerPrefs "colors.palette": "classic" / "ink"; a missing
                                                        // or unknown value is Classic; setting applies UiTheme.Palette
    public static Palette? DebugOverride;               // check runs: wins over the pref, never written
    public static void Apply();                         // at start-up, before the first screen is built
    public static string Label(Palette p);              // "Classic", "Ink black"
    public static string Help(Palette p);
}

/// WCAG contrast, shared (moved out of the checks: PadCheck.Marker.cs:58, PlainCheck.cs:310).
public static class Contrast
{
    public static float Luminance(Color c);
    public static float Ratio(Color a, Color b);        // 1..21
    public static Color Over(Color top, Color ground);  // alpha-composited, for text or tints with alpha
}
```

- A check run starts on Classic whatever the player's pref says (`DebugOverride = Classic`), so every existing check
  and screenshot is unchanged; `-themecheck`, `-hovercheck` and the new board rows set the palette themselves.
- A palette change while a duel is on screen: the board re-reads `BoardTheme.Current` on `UiTheme.Changed` for its
  chrome (Settings can be opened from the duel menu). If a full live re-theme of the board is not reasonable, the
  board applies it at the next duel and the Settings help line says so while a duel is open: say which in "As built".

## Parts and files

Three parts, no file in two of them. Part 0 (done before the others start, by the session): the two enums and the
`UiTheme.Palette` / `Place` / `Resolve` / `Of` members as stubs that resolve every palette to the Classic themes.

**A. Palette model, shell and Settings** (Unity Architect)
- `UiTheme.cs` (the Ink black main-street and alley themes, `Resolve`), new `ColorSettings.cs`, new `Contrast.cs`.
- `MenuScreens.cs` (the Colors row, swatches, live re-theme of Settings, the help-line note), `Ui.cs` if a shared
  control hard-codes a colour that a covered screen shows, top bars, the letterbox and camera clear colour, the call
  sites of `UiTheme.Current =`, `PadCheck.Marker.cs` and `PlainCheck.cs` (use `Contrast`).
- `DuelController.ThemeCheck.cs` and `DuelController.HoverCheck.cs`: loop palette x place.
- A contrast-table row (in `-themecheck`): for each palette x place x declared role pair, text >= 4.5:1, non-text and
  gameplay colours on the ground >= 3:1, Ink black main text <= 16:1. The pairs are declared in one table in
  `UiTheme.cs` or beside it.
- Ink black screenshot rows: declared empty-ground spots have max channel 0; declared panel spots at most 0x18.

**B. The duel board** (Unity Architect)
- New `BoardTheme.cs`; `BoardView*.cs`, `BoardFx.cs`, `AttackArrow.cs`, `Playmat.cs` only where they draw chrome
  (never the mat art), the duel results overlay.
- Every literal in the design file's map moves to its role; a literal the map does not list stays and is reported.
- `-boardcheck`: Classic is pixel-identical (compare shots before and after, same seeds, same size); new rows for
  Ink black (ground spots max channel 0, log text and waiting text contrast, the damage flash's red share under 0.8);
  a `-boardmutant` for each new row.

**C. The colour-literal ratchet** (general-purpose)
- `tools/check_color_literals.py`: counts `Hex(`, `H(`, `new Color(`, `new Color32(` and `<color=#` per `.cs` file under
  `unity/Assets/Scripts` against a committed baseline (`tools/color_literals_baseline.txt`); fails if any file goes
  up or a new file has any; `--write` rewrites the baseline (it may only go down unless `--allow-up` is given, for a
  theme file). Its own self-test (`--self-test`) on made-up files. Listed in CLAUDE.md's checks by the session.
- The baseline is written by the session after A and B land.

## Verify

- Unity build with 0 `error CS`; `-themecheck`, `-hovercheck`, `-boardcheck` (all rows, plus each new mutant),
  `-rescheck` (it opens Settings), `-menucheck`, `-alleycheck`, `-focuscheck`.
- Classic pixel-identity: the same check shots from a build of main and from this branch, compared file by file.
- `--texts-check` (the new words), `python3 tools/check_color_literals.py`.
- Each new row is shown failing by a mutant or a deliberate break.

## Not verified by design

All contrast and flash numbers are arithmetic. Nobody has looked at these colours on a real OLED screen. Windows
and Linux are not run here.

## Owner decisions

Recommendation first; the build goes ahead on the recommendation.

1. **The setting's words.** "Colors" with "Classic" / "Ink black" (American spelling, as the rest of the game's
   words). Alternative: "Colours".
2. **A duel in progress.** The board changes palette at once when it can; otherwise at the next duel, with a line
   saying so. Alternative: lock the row during a duel.
3. **Check runs ignore the player's palette** and start on Classic, so checks on the owner's machine don't change
   with their setting. Alternative: honour it.

Decided (owner, 2026-12-28, on JAK-211): Ink black ships while some screens stay navy, with the help-line note;
ground #000000, panels #0C0D10, text #E0E0E0.
