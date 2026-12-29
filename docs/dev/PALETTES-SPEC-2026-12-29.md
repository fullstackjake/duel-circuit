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

## After the design (2026-12-29): what changed in this spec

The design file wins over the sections above where they differ.

- **The board has 45 roles, not about 20.** Classic uses many near-equal navies and may not move a pixel, so each
  keeps its own role; in Ink black they collapse to a few values.
- **Two new `UiTheme` roles, `PanelEdge` and `ControlEdge`** (the 1 px edges). In Classic they are `Color.clear`
  and the edge object is not made, so no pixel moves.
- **The lowest text tier is #8F939D (Main Street) and #968D80 (alley), not #80848E**, which is 4.06:1 on
  `RowSelected`. The 4.5:1 rule wins over the ticket's example value.
- **Ink black darkens `Primary`, `Chip` and `ImportChip`**: #E0E0E0 on Classic's red button is 4.10:1.
- **The flash's red share is counted in linear light** (as WCAG does), and must be under 0.8 there. The design's
  value is #ED5E5E at 0.45.
- **There is no full-screen heal flash**; the teal plate glow stays.
- **Screens that stay navy are built inside a Classic scope**, or their shared buttons would turn near-black on navy:

```csharp
public static IDisposable UiTheme.Hold(Palette palette);   // Current answers this palette until disposed; nests
```

- **File split, final.** No file is in two parts.
  - **A** also owns: `Ui.cs` (all of it: `Ui.Button`, `Ui.HintPlate`, `Ui.BoxButton`, `UiHover`, the edge helper),
    `SettingsSound.cs`, `CardDetail.cs`, `BoardChooser.cs`, the camera clear colour, and the `Hold` scope round every
    screen that stays navy (title, main menu, story scenes, Grading Desk, loading, Replays, Tag Duel setup, Recipe
    Book, structure decks, the free-duel board chooser). The colours `Ui.Button`, `Ui.HintPlate`, `CardDetail`'s
    backing and the camera clear need become `UiTheme` roles (Classic: today's literal), not `BoardTheme` roles, so
    A never waits on B.
  - **B** also owns: `PromptDialogs.cs`, `PromptPanel.cs`, `TermHelp.cs` (the decision dialogs go to Ink black in
    stage 1), with the design's `Dialog*` roles in `BoardTheme`.
  - B reads `UiTheme.Palette`, `UiTheme.Changed` and `UiTheme.Current.Text` only; it does not call anything A is
    adding. A's `-themecheck` covers the shell; the board's rows are all in B's `-boardcheck`.
- **The "max channel 0" spot on the board** is in the top strip (the mat, which is art, covers 95.5% of the field
  height) or in the developer layout.
- **Classic exemptions.** 20 Classic pairs are under their threshold today (design, section 5). Classic may not
  change, so the contrast row lists them by name and fails if one is added or if a listed one stops being under.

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

4. **Decision dialogs in stage 1.** Converted with the board (part B): otherwise the pane used most in a duel is
   navy on a black board. Alternative: stage 2.
5. **45 exact board roles.** Classic stays identical. Alternative: about 20, moving some Classic pixels by a few
   steps out of 255.
6. **The mat stays as it is** (art is never recoloured), so Ink black saves less light in a duel than elsewhere.
   Alternative, later: a separate "Dim mat" switch.

Decided (owner, 2026-12-28, on JAK-211): Ink black ships while some screens stay navy, with the help-line note;
ground #000000, panels #0C0D10, text #E0E0E0.
7. **The play layout's title in Ink black is checked at 11:1, not Classic's 12:1** (row S2-7). The design's softer
   title colour measures 11.83:1 over the brightest mat. Taken as built; the alternative is a slightly brighter
   title in Ink black. Classic keeps 12:1.
8. **The Album's cloth stays slate blue in Ink black** (`AlbumLook.Cloth`, #2C3340, the Themes shelf; about 38% of
   that screen). It is one of the Album's fixed colours with the leather and the stitching (UI doc 2.1), so it is
   treated as art, like the mats. Taken as built; the alternative is a darker cloth in Ink black only. Found by the
   test pass, 2026-12-29.

## As built (part A)

**The model.** `UiTheme.Palette` (the player's) and `UiTheme.Place` (the story's) resolve to one of four themes. `Current`'s
setter now sets the place only. `IsAlley` and `Of` are per theme. `Hold(palette)` nests; `UiHover` keeps the palette its
button was built in.

**New files.** `ColorSettings.cs` (pref `colors.palette`: `classic` or `ink`), `Contrast.cs`, `ThemePairs.cs` (the pair table
and Classic's exemptions), `PaletteEdge.cs` (the 1 px edges), `PaletteRebuild.cs`, `PaletteMutant.cs`,
`DuelController.PaletteCheck.cs`.

**Different from the spec or the design:**

- **Edges are drawn into the pane's own mesh** (a `BaseMeshEffect`), not as child objects: a pane whose children are
  cleared keeps its edge, and no sibling moves. Classic never makes the component. A change back to Classic switches it off.
- **`Ui.Pane`, `Ui.Well`, `Ui.TopBar`.** The shell screens' panes, wells and top bars now go through these (134 one-word
  changes over 42 files). In Ink black the ground, a well and a bar are all #000000, so the helper can't tell them apart by
  color.
- **Four screens are built once and kept** (the shop, Card Trader, Album, deck editor). They are built again at the first
  opening after the palette changes. They still don't follow a change of place, as before.
  `-palettefresh` runs their own checks on a rebuilt screen.
- **21 Classic exemptions, not 20.** The table is worked out from the roles, so a pair is listed once. Two of them are
  `OnPrimary` on `Primary` (below).
- **No "next duel" note.** The board changes at once (part B), so the row's help never needs it.
- **`T.Pick(literal, role)`** for the literals no role matches: Settings' own, and white words on shared buttons.
- **`-palette ink`** starts any check run in Ink black, for looking at screens.
- **`-hovercheck`** is new: those rows ran only at the end of `-layoutcheck`.
- `-soundcheck` lists the Settings rows in order, so it now expects "Colors" before "Window".

**After the review:**

- **The lesson's prep card** follows the palette. It lies over the board, which does. It is built once, so it is built again
  after a change.
- **`DuelController.Guests.cs`** had five colors, all in status words. They are now the `Warn` and `Bad` roles, which have
  the same values in all four themes. Nothing looks different.
- **What a rebuilt screen carried wrongly:** the editor's bot test words and the Album's worn cover went blank, and three
  search boxes were empty over a filtered list. The first two kept a "same as last time" key past the rebuild.
- **Every hold has a name**, and `-themecheck` makes all ten navy screens anew in both palettes. Before, it opened four of
  them, and they had been built in Classic at start-up.
- **`-roadsaveclear`** took the player's palette. It now counts as a check run.
- **`-campaigncheck` and `-alleycheck` with `-palette ink`** failed on six rows that compared a screen with Classic's own
  values, or a navy screen with Ink black's. The screens were right. The rows now ask for the palette the screen is in.

**After the test pass:**

- **`OnPrimary`**, a new role: the words on a red button lit by the cursor (Find in packs, Sell spares). They were
  `OnAccent`, which is for gold, and measured 2.94:1 in Ink black. They are now `Text` there (5.01:1). Classic keeps its
  dark words, 3.18:1 on Main Street and 3.53:1 in the Back Alley, so both are listed as exemptions.
- **The Grading Desk's special order buttons** are 60 high, not 48, and their words are 14 to 20. "Quarter Century Secret
  Rare" with its price shrank to 12 before. This changes Classic too.

Windows that open over a navy screen (the picker, Sell spares, the key confirm) follow the palette, over their dim.

## As built (part B): the duel board

- **`BoardTheme.cs` holds 53 roles**: the design's 45, its edge, button and dialog roles, and `RowHereBar` (the gold bar
  on the current row, which the design describes but gives no role). Roles have no alpha: the site keeps its own.
- **The board repaints at once.** The board is built once and Settings opens over a duel, so waiting for the next duel
  would leave it half in each palette. `BoardPaint` registers a graphic with its role (`.Paint(t => t.Pane)`) and recolours
  it on `UiTheme.Changed`, only if it still has the old role's colour, so a gameplay tint put on since is left alone. No
  decision is asked again and nothing is rebuilt. `BoardView.Palette.cs` holds the few cases left over.
- **Pane edges are drawn by `PaneEdgeMesh`**, a mesh effect on the pane itself: no object is added, and Classic has none.
- **Added to the map**: the dialogs' dim (`PromptDialogs.Draw`) reads `Scrim`.
- **`Playmat.cs` is unchanged**: the map has no row for it.
- **The black spot is in the developer layout only.** The design says `Ground` shows in the top 4.5% in play. It does not:
  the mat is grown past the field at both ends and shows behind the clear top bar.
- **A dialog's pane is opaque in Ink black.** At Classic's 0.96 its own blue outline showed through and lifted it to
  `#0F1219`, over the 0x18 ceiling. `BoardTheme.DialogAlpha` is the one alpha a palette holds: 0.96 and 1.
- **The winner's band has a pane edge in Ink black**, one line round the band and its buttons.
- **A pressed or hovered control** is put to rest before it is repainted, and its edge is drawn from the fill's mesh, so it
  follows a control drawn smaller while pressed.
- **The rows are a stage of their own** (`INK`), and the whole `-boardcheck` and `-revealcheck` also pass with `-palette ink`.
