# Colour palettes: exact values (JAK-214)

UI design, 2026-12-29. Fills in `docs/dev/PALETTES-SPEC-2026-12-29.md`. Line numbers are from commit
`507fd4a`; `96ad93e` after it changed only `UiTheme.cs` and the spec, so they still hold.

All contrast and flash numbers are arithmetic (WCAG 2.x relative luminance; alpha blended in sRGB first, because the
project's colour space is Gamma). Nobody has looked at these colours on a real OLED screen or in the game.

## What the builders must know first

1. **`UiTheme` has no edge role.** "A lighter step plus a 1 px edge" needs two new ones, `PanelEdge` and `ControlEdge`.
   In Classic they are `Color.clear` and the edge object is not created, so no pixel moves.
2. **The board needs 45 roles, not about 20.** Classic uses many near-equal navies, for example
   (.05,.06,.10), (.05,.07,.11), (.05,.07,.12). One role cannot hold two Classic values without moving a pixel. In Ink
   black they collapse to a few values.
3. **In a played duel the black ground is only a strip.** The mat is art and is not recoloured. It covers the field, 95.5%
   of the height (`BoardView.cs:1086`). `Ground` shows in the top 4.5%, behind the clear top bar. Take the "max channel 0"
   spot there, clear of the plates, hands and buttons, or in the developer layout.
4. **The decision dialogs are not in part B's file list.** `PromptDialogs.cs`, `PromptPanel.cs`, `CardDetail.cs`,
   `TermHelp.cs` and `Ui.Button` / `Ui.HintPlate` draw on the board with their own navy literals. Left alone, they are
   navy panes on a black board. Their map is at the end of section 4.
5. **"Red share under 0.8" depends on how it is counted.** WCAG counts it in linear light. Today's flash is 0.818 in
   sRGB and 0.951 in linear light at full strength. Mixing in 1.4% white would pass the sRGB count and still fail WCAG's.
   The values in section 6 pass both.
6. **#80848E can't be the lowest text tier.** It is 4.06:1 on `RowSelected` #1E2633, and `TextDim` is used there. The
   lowest tier is #8F939D.
7. **`Text` on the red button.** #E0E0E0 on #B8432F is 4.10:1, so Ink black darkens `Primary`, `Chip` and `ImportChip`.

## 1. Ink black, Main Street

Classic values are shown rounded to 8 bits; `UiTheme.cs` is the exact source. "@" is alpha.

| Role | Classic | Ink black | Why |
|---|---|---|---|
| `Base` | #121620 | #000000 | ground, owner value |
| `Deep` | #0D1017 | #000000 | ground, owner value |
| `Panel` | #1A1F2B | #0C0D10 | owner value |
| `PanelDeep` | #161B27 | #08090B | owner value |
| `Well` | #0E1118 | #000000 | ground, owner value; needs a `ControlEdge` |
| `Inset` | #232A38 | #15171C | owner value |
| `RowA` | #20273A | #0F1014 | one step over the ground; dark enough for a `ControlEdge` at 3:1 |
| `RowB` | #1C2232 | #0A0B0E | half a step under `RowA` |
| `RowSelected` | #2E3A55 | #1E2633 | owner value; always with a `Highlight` bar |
| `RowWon` | #232B1E | #10180E | same hue, darker |
| `RowChampion` | #2B2534 | #19141F | same hue, darker |
| `RowPlayable` | #2B2716 | #1C180C | same hue, darker |
| `GoldWash` | #3A3220 | #2A2211 | same hue, darker |
| `Unlock` | #3A2F12 | #241C08 | same hue, darker |
| `Button` | #2A3448 | #1C1F26 | one step over `Inset`, so a button on a tile still shows; with `ControlEdge` |
| `ButtonOff` | #1C2333 | #121419 | under `Button`, over the rows |
| `TabOn` | #3A4A66 | #2C3648 | must differ from every other fill: `UiHover` tells a picked tab by this colour |
| `ButtonDone` | #24402C | #14281A | same hue, darker |
| `Primary` | #B8432F | #A23A2A | darkened: `Text` is no longer white, and on #B8432F it is only 4.10:1 |
| `Chip` | #3D6FB5 | #2F5C9C | darkened for the same reason |
| `ImportChip` | #C8622F | #944620 | darkened for the same reason |
| `Highlight` | #FFC940 | #FFC940 | unchanged: gold can act |
| `Focus` | #5999FF @ 0.60 | #5999FF @ 0.60 | unchanged |
| `CardFocus` | #FFFFFF | #E0E0E0 | = `Text` |
| `HoverEdge` | #FFFFFF @ 0.22 | #E0E0E0 @ 0.30 | 0.22 to 0.30: the hover step is smaller on near-black |
| `Disabled` | #ABABB8 | #A6A5A8 | multiplier: `Button` x this = about `ButtonOff` |
| `Scrim` | #000000 | #000000 | unchanged |
| `Glass` | #080A12 | #000000 | keep the site alpha |
| `GlassSoft` | #0F141F | #0C0D10 | keep the site alpha |
| `Divider` | #FFFFFF @ 0.15 | #2A2E37 | the panel edge colour |
| `NoticeBar` | #3A2E52 | #241A36 | same hue, darker |
| `WarnBar` | #4A3D1C | #2E260F | same hue, darker |
| `Brass` | #B8862B | #B8862B | unchanged |
| `Locked` | #3A4050 | #262930 | an album spine too, with `TextQuiet` on it, so it stays dark |
| `GoodStripe` | #3FA56B | #3FA56B | unchanged |
| `PipOn` | #2F5A35 | #1F4527 | `Good` words sit on it |
| `Meter` | #4CAF6A | #4CAF6A | unchanged |
| `Placeholder` | #13203A | #101A2C | same hue, darker |
| `Text` | #FFFFFF | #E0E0E0 | owner value |
| `TextBright` | #E0E6F2 | #CFCFD4 | top of the owner's lower tiers |
| `TextBody` | #D9DEEB | #C9CACF |  |
| `TextSoft` | #CCD4E6 | #BFC1C8 |  |
| `TextMuted` | #BFC7DB | #B2B5BD |  |
| `TextFaint` | #B3BDD1 | #A6A9B2 |  |
| `TextQuiet` | #9EABC4 | #9A9EA8 |  |
| `TextDim` | #8A93A6 | #8F939D | lowest tier. Not #80848E: that is 4.06:1 on `RowSelected` |
| `Caption` | #FFFFFF @ 0.50 | #E0E0E0 @ 0.62 | 0.5 would be under 4.5:1; 0.62 passes on every surface |
| `OnAccent` | #161B27 | #0C0D10 | on gold only |
| `Quote` | #F2E6B8 | #E4D9AE | darkened under 16:1 |
| `Intro` | #D9D9B3 | #CFCFAD | slightly darker |
| `Sign` | #FFC940 | #FFC940 | unchanged |
| `Gold` | #FFC940 | #FFC940 | unchanged |
| `GoldSoft` | #FFD86B | #FFD86B | unchanged |
| `LibraryGold` | #E6C27A | #E6C27A | unchanged |
| `Good` | #7BD88F | #7BD88F | unchanged |
| `Warn` | #E3A21A | #E3A21A | unchanged |
| `Bad` | #FF8A8A | #FF8A8A | unchanged |
| `BadStrong` | #D9433F | #E96C68 | lifted: #D9433F is 4.37:1 on `RowA` and 3.50:1 on `RowSelected` |
| `BadWarm` | #FF8A6A | #FF8A6A | unchanged |
| `Info` | #7FB2FF | #7FB2FF | unchanged |
| `InfoSoft` | #9FD8FF | #9FD8FF | unchanged |
| `Violet` | #B98CFF | #B98CFF | unchanged |
| `VioletSoft` | #D7A6FF | #D7A6FF | unchanged |
| `Import` | #FF9E6B | #FF9E6B | unchanged |
| `HoverMix` (number) | 0.1 | 0.1 | unchanged |
| `AccentHoverMix` (number) | 0.06 | 0.04 | smaller: a hovered `Primary` or `Chip` must keep 4.5:1 |
| `RowHoverMix` (number) | 0.05 | 0.05 | unchanged |
| `PressMix` (number) | 0.35 | 0.35 | unchanged |
| `PressScale` (number) | 0.97 | 0.97 | unchanged |

Two new roles, both places:

| Role | Classic | Ink black | Where |
|---|---|---|---|
| `PanelEdge` | none (not drawn) | #2A2E37 | 1 px inside `Panel` and `PanelDeep` panes, under top bars, round modals |
| `ControlEdge` | none (not drawn) | #5A606B | 1 px inside buttons, input wells, sliders, tabs not picked |

- `Base`, `Deep` and `Well` are all #000000. A top bar on a screen needs a `PanelEdge` line under it, and a well needs a
  `ControlEdge`, or neither can be seen.
- `ControlEdge` is 3.32:1 on the ground, 3.07:1 on `Panel` and 3.01:1 on `RowA`, but 2.83:1 on `Inset`. That is allowed: a
  button's words identify it. The check should not list `ControlEdge` on `Inset`.
- `RowSelected` always has a `Highlight` bar, 4 px at the left edge. The fill alone is a weak sign.
- Hovered fills keep `Text` at 4.5:1 or more: `Primary` 4.70, `Chip` 4.71, `ImportChip` 4.70 (alley 4.56, 5.47, 4.55).

## 2. Ink black, Back Alley

Same ground and panels (owner values); controls, washes and text are warm.

| Role | Classic | Ink black | Why |
|---|---|---|---|
| `Base` | #0D0B0A | #000000 | ground, owner value |
| `Deep` | #080706 | #000000 | ground, owner value |
| `Panel` | #1A1614 | #0C0D10 | owner value |
| `PanelDeep` | #161210 | #08090B | owner value |
| `Well` | #090807 | #000000 | ground, owner value; needs a `ControlEdge` |
| `Inset` | #241E1A | #15171C | owner value |
| `RowA` | #221C18 | #0F1014 | one step over the ground; dark enough for a `ControlEdge` at 3:1 |
| `RowB` | #1C1714 | #0A0B0E | half a step under `RowA` |
| `RowSelected` | #3D2E25 | #1E2633 | owner value; always with a `Highlight` bar |
| `RowWon` | #1F2619 | #10180E | same hue, darker |
| `RowChampion` | #2A1F2C | #1A131C | same hue, darker |
| `RowPlayable` | #2C2414 | #1D180D | same hue, darker |
| `GoldWash` | #3A2F1C | #2A2213 | same hue, darker |
| `Unlock` | #3A2C10 | #241C08 | same hue, darker |
| `Button` | #2E2622 | #211E1B | warm iron, one step over `Inset` |
| `ButtonOff` | #1A1613 | #141210 | under `Button`, over the rows |
| `TabOn` | #4A3A30 | #3A3029 | must differ from every other fill: `UiHover` tells a picked tab by this colour |
| `ButtonDone` | #22381F | #17271A | same hue, darker |
| `Primary` | #B8432F | #A23A2A | darkened: `Text` is no longer white, and on #B8432F it is only 4.10:1 |
| `Chip` | #4F6470 | #3E5260 | darkened for the same reason |
| `ImportChip` | #C8622F | #944620 | darkened for the same reason |
| `Highlight` | #FFC940 | #FFC940 | unchanged: gold can act |
| `Focus` | #E0B070 @ 0.60 | #E0B070 @ 0.60 | unchanged |
| `CardFocus` | #EDE6DA | #E3DCCF | = `Text` |
| `HoverEdge` | #EDE6DA @ 0.22 | #E3DCCF @ 0.30 | 0.22 to 0.30: the hover step is smaller on near-black |
| `Disabled` | #919494 | #9B9997 | multiplier: `Button` x this = about `ButtonOff` |
| `Scrim` | #000000 | #000000 | unchanged |
| `Glass` | #070605 | #000000 | keep the site alpha |
| `GlassSoft` | #100D0B | #0C0D10 | keep the site alpha |
| `Divider` | #3FE0D0 @ 0.55 | #3FE0D0 @ 0.45 | owner value: neon at 0.45 |
| `NoticeBar` | #3A2438 | #2B1B29 | same hue, darker |
| `WarnBar` | #4A3A18 | #2E250F | same hue, darker |
| `Brass` | #B8862B | #B8862B | unchanged |
| `Locked` | #3A332E | #2A2623 | an album spine too, with `TextQuiet` on it, so it stays dark |
| `GoodStripe` | #3FA56B | #3FA56B | unchanged |
| `PipOn` | #2E5230 | #1F4527 | `Good` words sit on it |
| `Meter` | #4CAF6A | #4CAF6A | unchanged |
| `Placeholder` | #2A201A | #1E1712 | same hue, darker |
| `Text` | #EDE6DA | #E3DCCF | owner value |
| `TextBright` | #E6DED1 | #D3CCBF | warm tier |
| `TextBody` | #DDD5C8 | #CBC4B6 | warm tier |
| `TextSoft` | #D0C7B8 | #C0B9AB | warm tier |
| `TextMuted` | #C2B8A8 | #B4AC9E | warm tier |
| `TextFaint` | #B3A999 | #A9A193 | warm tier |
| `TextQuiet` | #A0968A | #9E9689 | warm tier |
| `TextDim` | #8E8476 | #968D80 | lowest warm tier; 4.5:1 on `RowSelected` |
| `Caption` | #EDE6DA @ 0.55 | #E3DCCF @ 0.62 | 0.5 would be under 4.5:1; 0.62 passes on every surface |
| `OnAccent` | #120F0D | #0D0B0A | on gold only |
| `Quote` | #F2E6B8 | #E4D9AE | darkened under 16:1 |
| `Intro` | #D9D2B0 | #CFC8A8 | slightly darker |
| `Sign` | #FF4FA3 | #FF4FA3 | neon pink, unchanged |
| `Gold` | #FFC940 | #FFC940 | unchanged |
| `GoldSoft` | #FFD86B | #FFD86B | unchanged |
| `LibraryGold` | #E6C27A | #E6C27A | unchanged |
| `Good` | #7BD88F | #7BD88F | unchanged |
| `Warn` | #E3A21A | #E3A21A | unchanged |
| `Bad` | #FF8A8A | #FF8A8A | unchanged |
| `BadStrong` | #D9433F | #E96C68 | lifted: #D9433F is 4.37:1 on `RowA` and 3.50:1 on `RowSelected` |
| `BadWarm` | #FF8A6A | #FF8A6A | unchanged |
| `Info` | #7FB2FF | #7FB2FF | unchanged |
| `InfoSoft` | #9FD8FF | #9FD8FF | unchanged |
| `Violet` | #B98CFF | #B98CFF | unchanged |
| `VioletSoft` | #D7A6FF | #D7A6FF | unchanged |
| `Import` | #FF9E6B | #FF9E6B | unchanged |
| `HoverMix` (number) | 0.1 | 0.1 | unchanged |
| `AccentHoverMix` (number) | 0.06 | 0.04 | smaller: a hovered `Primary` or `Chip` must keep 4.5:1 |
| `RowHoverMix` (number) | 0.05 | 0.05 | unchanged |
| `PressMix` (number) | 0.35 | 0.35 | unchanged |
| `PressScale` (number) | 0.97 | 0.97 | unchanged |

`UiTheme.NeonCyan` (#3FE0D0) does not change.

## 3. BoardTheme

The board is the same in both places. A role's value has no alpha: the call site keeps its own, as `UiTheme.Glass` does.

| # | Role | Paints | Classic | Ink black | Note |
|---|---|---|---|---|---|
| 1 | `Ground` | the board canvas behind the mat (also the camera clear) | `#14171F` | #000000 |  |
| 2 | `Side` | the side column of the developer / watch layout | `#1B1F2A` | #08090B | PanelDeep tier |
| 3 | `Header` | the top bar of the developer layout | `#0F1117` | #000000 |  |
| 4 | `TitleStrip` | campaign title strip, matchup panel, developer prompt panel | `#161A23` | #0C0D10 |  |
| 5 | `Log` | the duel log box | `#11141B` | #08090B |  |
| 6 | `LogText` | the log's lines | `new Color(0.78f, 0.8f, 0.84f)` | #B8BCC4 | owner value |
| 7 | `Pane` | glass panes: chain-prompt chip, hands chip, gear and lesson menus, decision list | `new Color(0.06f, 0.08f, 0.13f)` | #0C0D10 | alpha stays at the site |
| 8 | `Callout` | chain panel, effect callouts, recent-strip tip, effect text, attack readout | `new Color(0.04f, 0.06f, 0.1f)` | #0C0D10 | alpha stays at the site |
| 9 | `Details` | card detail backing, history kind badge, toast | `new Color(0.05f, 0.06f, 0.1f)` | #0C0D10 | alpha stays at the site |
| 10 | `Compare` | second (pinned compare) detail pane, ace cut-in band | `new Color(0.05f, 0.07f, 0.12f)` | #0C0D10 | alpha stays at the site |
| 11 | `Drawer` | duel history drawer, watch-bar backing | `new Color(0.05f, 0.07f, 0.11f)` | #08090B | alpha stays at the site |
| 12 | `Recap` | skipped-turn recap, hold-to-skip panel | `new Color(0.04f, 0.07f, 0.12f)` | #0C0D10 | alpha stays at the site |
| 13 | `PhasePanel` | the Change phase panel | `new Color(0.05f, 0.09f, 0.16f)` | #0C0D10 | alpha stays at the site |
| 14 | `Tray` | reveal tray, summon form and its wing | `new Color(10/255f, 14/255f, 22/255f)` | #08090B | alpha stays at the site (0.85 tray, 1 form) |
| 15 | `TrayTag` | a predicted fate's hollow tag | `new Color(0x12/255f, 0x16/255f, 0x20/255f)` | #0C0D10 | alpha 0.95 at the site |
| 16 | `Modal` | KEY MOMENTS panel | `#161B27` | #0C0D10 |  |
| 17 | `Raised` | chain rows not resolving | `new Color(0.1f, 0.13f, 0.2f)` | #15171C |  |
| 18 | `Heading` | KEY MOMENTS heading row | `#1E2535` | #15171C |  |
| 19 | `RowHere` | KEY MOMENTS current row | `#2E3A55` | #1E2633 | RowSelected; add the Highlight bar (4 px, #FFC940) in Ink black only |
| 20 | `Thumb` | history drawer: tile with no card | `new Color(0.12f, 0.14f, 0.2f)` | #15171C |  |
| 21 | `StripTile` | recent strip: tile with no card | `new Color(0.1f, 0.12f, 0.18f)` | #15171C |  |
| 22 | `Badge` | column count badge, not ready | `new Color(0.06f, 0.08f, 0.12f)` | #0C0D10 | alpha 0.9 at the site |
| 23 | `Disc` | number discs: summon form badge, pile badge | `#13203A` | #15171C |  |
| 24 | `LabelPlate` | the plate behind a disc label | `new Color(0.03f, 0.04f, 0.08f)` | #000000 | alpha 0.88 at the site |
| 25 | `ChipFill` | Pin and Details buttons | `new Color(0.16f, 0.22f, 0.34f)` | #15171C | alpha 0.95; ControlEdge round it |
| 26 | `SkipFill` | Skip to my turn button | `new Color(0.12f, 0.2f, 0.34f)` | #15171C | alpha 0.95; its blue edge stays a literal |
| 27 | `ControlOn` | summon form: the picked segment | `#3A4A66` | #2C3648 |  |
| 28 | `ControlOff` | summon form: segment not picked, chip, disabled Confirm | `#1C2333` | #121419 |  |
| 29 | `ControlFaint` | summon form: chip of a monster left out | `new Color(0.11f, 0.14f, 0.2f)` | #121419 | alpha 0.6 at the site |
| 30 | `OffEdge` | edge of the disabled Confirm | `#3A4050` | #2A2E37 | inactive control, no 3:1 needed |
| 31 | `Danger` | the Concede button's fill | `#B23A32` | #A23A2A | as UiTheme.Primary, so #E0E0E0 on it passes |
| 32 | `PhaseCore` | the dark disc under the phase words | `new Color(0.03f, 0.06f, 0.14f, 1)` | #0C0D10 | the ring round it is blue / red, unchanged |
| 33 | `Text` | white words on panes, and the banner headline while undecided | `Color.white` | #E0E0E0 | only the white listed in the map |
| 34 | `TextTitle` | the play layout's duel title over the mat | `#E8ECF4` | #E0E0E0 | keeps its black outline |
| 35 | `TextWaiting` | waiting line, gear menu labels | `new Color(0.85f, 0.88f, 0.95f)` | #CFCFD4 |  |
| 36 | `TextBody` | a callout's card text | `new Color(0.86f, 0.89f, 0.95f)` | #CFCFD4 |  |
| 37 | `TextRecap` | skip recap lines | `new Color(0.9f, 0.92f, 0.96f)` | #CFCFD4 |  |
| 38 | `TextSoft` | chip help lines, chain row second line | `new Color(0.78f, 0.82f, 0.9f)` | #BFC1C8 |  |
| 39 | `TextOwner` | whose link: chain rows, callouts | `new Color(0.8f, 0.84f, 0.92f)` | #BFC1C8 |  |
| 40 | `Scrim` | full-field dims, result banner and its button row (alpha at the site) | `new Color(0, 0, 0)` | #000000 | same in both; a role so later palettes can move it |
| 41 | `DamageFlash` | full-field flash on a hit you take or of 2000+ | `new Color(0.9f, 0.1f, 0.1f)` | #ED5E5E | section 6 |
| 42 | `PlateHitFlash` | red glow on a duelist's plate on a hit | `new Color(1f, 0.22f, 0.22f)` | #FF6A6A | section 6 |
| 43 | `PlateHurtGlow` | red light behind a portrait just hurt | `new Color(1f, 0.15f, 0.15f)` | #FF6A6A | section 6 |
| 44 | `PlateDangerPulse` | red pulse behind a portrait at 1000 LP or less | `new Color(1f, 0.1f, 0.1f)` | #FF6A6A | section 6 |
| 45 | `HealFlash` | teal glow on a duelist's plate on a heal | `new Color(0.3f, 1f, 0.85f)` | #4DFFD9 | same colour in both; section 6 |

New on the board, no Classic literal in the board files:

| Role | Classic | Ink black | Where |
|---|---|---|---|
| `PaneEdge` | none (not drawn) | #2A2E37 | 1 px round `Side`, `TitleStrip`, `Log`, `Details`, `Compare`, `Drawer`, `Tray`, `Modal`, `Callout`. Panes that already have a coloured edge keep it |
| `ControlEdge` | none (not drawn) | #5A606B | 1 px round `Button`, `ChipFill`, `ControlOff` |
| `Button` | `new Color(0.22f, 0.25f, 0.32f)` (`Ui.cs:82`) | #1C1F26 | every `Ui.Button` on the board |

**Near-equal values that must stay separate roles**, because Classic may not change a pixel:

- `Pane`, `Callout`, `Details`, `Compare`, `Drawer`, `Recap`, `PhasePanel`, `Tray`, `Badge` and `LabelPlate`. In Ink
  black seven are #0C0D10, two #08090B and one black.
- `Raised`, `Thumb` and `StripTile`; `ControlOff` and `ControlFaint`; `ChipFill` and `SkipFill`.
- `TextWaiting`, `TextBody` and `TextRecap`; `TextSoft` and `TextOwner`.
- `DamageFlash`, `PlateHitFlash`, `PlateHurtGlow` and `PlateDangerPulse`.

## 4. The literal-to-role map

A script counted 590 colour literals in `BoardView*.cs`, `BoardFx.cs`, `AttackArrow.cs` and `Playmat.cs`: **121 move to a
role, 469 stay**. A line with two literals counts twice. Comments don't count.

### Moves to a role

Alpha in the literal stays at the call site: `new Color(0.06f, 0.08f, 0.13f, 0.9f)` becomes `B.Pane.WithAlpha(0.9f)`.

| File:line | Literal | Role |
|---|---|---|
| `BoardView.Callouts.cs:190` | `new Color(0.04f, 0.06f, 0.1f, 1f)` | `Callout` |
| `BoardView.Callouts.cs:206` | `new Color(0.8f, 0.84f, 0.92f)` | `TextOwner` |
| `BoardView.Callouts.cs:212` | `Color.white` | `Text` |
| `BoardView.Callouts.cs:223` | `new Color(0.86f, 0.89f, 0.95f)` | `TextBody` |
| `BoardView.Columns.cs:122` | `new Color(0.06f, 0.08f, 0.12f, 0.9f)` | `Badge` |
| `BoardView.Columns.cs:123` | `Color.white` | `Text` |
| `BoardView.Concede.cs:38` | `new Color(0, 0, 0, 0.55f)` | `Scrim` |
| `BoardView.Concede.cs:45` | `Color.white` | `Text` |
| `BoardView.Concede.cs:49` | `#B23A32` | `Danger` |
| `BoardView.Panel.cs:1606` | `new Color(0.3f, 1f, 0.85f, healAlpha)` | `HealFlash` |
| `BoardView.Panel.cs:1606` | `new Color(1f, 0.22f, 0.22f, hitAlpha)` | `PlateHitFlash` |
| `BoardView.Phase.cs:46` | `new Color(0, 0, 0, 0.45f)` | `Scrim` |
| `BoardView.Phase.cs:49` | `new Color(0.05f, 0.09f, 0.16f, 0.96f)` | `PhasePanel` |
| `BoardView.Phase.cs:53` | `Color.white` | `Text` |
| `BoardView.Phase.cs:83` | `Color.white` | `Text` |
| `BoardView.Play.cs:28` | `#E8ECF4` | `TextTitle` |
| `BoardView.Play.cs:54` | `new Color(0.05f, 0.07f, 0.11f, 0.88f)` | `Drawer` |
| `BoardView.Play.cs:110` | `#0F1117` | `Header` |
| `BoardView.Play.cs:284` | `Color.white` | `Text` |
| `BoardView.Play.cs:300` | `new Color(0.06f, 0.08f, 0.13f, 0.97f)` | `Pane` |
| `BoardView.Play.cs:309` | `new Color(0.85f, 0.88f, 0.95f)` | `TextWaiting` |
| `BoardView.Play.cs:358` | `new Color(0.06f, 0.08f, 0.13f, 0.97f)` | `Pane` |
| `BoardView.Play.cs:530` | `new Color(0.04f, 0.06f, 0.1f, 0.95f)` | `Callout` |
| `BoardView.Play.cs:531` | `Color.white` | `Text` |
| `BoardView.Play.cs:543` | `new Color(0.05f, 0.07f, 0.11f, 0.97f)` | `Drawer` |
| `BoardView.Play.cs:620` | `new Color(0.1f, 0.12f, 0.18f, 1)` | `StripTile` |
| `BoardView.Play.cs:622` | `Color.white` | `Text` |
| `BoardView.Play.cs:636` | `new Color(0.05f, 0.06f, 0.1f, 0.95f)` | `Details` |
| `BoardView.Play.cs:698` | `new Color(0.12f, 0.14f, 0.2f, 1)` | `Thumb` |
| `BoardView.Play.cs:707` | `Color.white` | `Text` |
| `BoardView.Play.cs:741` | `new Color(0, 0, 0, 0.8f)` | `Scrim` |
| `BoardView.Play.cs:790` | `new Color(0.05f, 0.06f, 0.1f, 0.94f)` | `Details` |
| `BoardView.Play.cs:798` | `Color.white` | `Text` |
| `BoardView.Reader.cs:30` | `new Color(0, 0, 0, 0.78f)` | `Scrim` |
| `BoardView.Skip.cs:44` | `new Color(0.12f, 0.2f, 0.34f, 0.95f)` | `SkipFill` |
| `BoardView.Skip.cs:48` | `Color.white` | `Text` |
| `BoardView.Skip.cs:75` | `new Color(0.04f, 0.07f, 0.12f, 0.95f)` | `Recap` |
| `BoardView.Skip.cs:90` | `new Color(0.9f, 0.92f, 0.96f)` | `TextRecap` |
| `BoardView.Skip.cs:125` | `new Color(0.04f, 0.07f, 0.12f, 0.94f)` | `Recap` |
| `BoardView.Skip.cs:129` | `Color.white` | `Text` |
| `BoardView.Tray.cs:32` | `new Color(10 / 255f, 14 / 255f, 22 / 255f, 0.85f)` | `Tray` |
| `BoardView.Tray.cs:33` | `new Color(10 / 255f, 14 / 255f, 22 / 255f, 1f)` | `Tray` |
| `BoardView.Tray.cs:34` | `new Color(0x12 / 255f, 0x16 / 255f, 0x20 / 255f, 0.95f)` | `TrayTag` |
| `BoardView.Tray.cs:298` | `#FFFFFF` | `Text` |
| `BoardView.Tray.cs:750` | `Color.white` | `Text` |
| `BoardView.Tray.cs:763` | `#1C2333` | `ControlOff` |
| `BoardView.Tray.cs:765` | `#3A4050` | `OffEdge` |
| `BoardView.Tray.cs:767` | `Color.white` | `Text` |
| `BoardView.Tray.cs:783` | `#13203A` | `Disc` |
| `BoardView.Tray.cs:788` | `Color.white` | `Text` |
| `BoardView.Tray.cs:817` | `#3A4A66` | `ControlOn` |
| `BoardView.Tray.cs:817` | `#1C2333` | `ControlOff` |
| `BoardView.Tray.cs:818` | `Color.white` | `Text` |
| `BoardView.Tray.cs:829` | `#3A4A66` | `ControlOn` |
| `BoardView.Tray.cs:829` | `#1C2333` | `ControlOff` |
| `BoardView.Tray.cs:834` | `Color.white` | `Text` |
| `BoardView.Tray.cs:852` | `#1C2333` | `ControlOff` |
| `BoardView.Tray.cs:852` | `new Color(0.11f, 0.14f, 0.2f, 0.6f)` | `ControlFaint` |
| `BoardView.cs:304` | `new Color(0.04f, 0.06f, 0.1f, 1f)` | `Callout` |
| `BoardView.cs:315` | `new Color(0.1f, 0.13f, 0.2f, 1f)` | `Raised` |
| `BoardView.cs:319` | `new Color(0.78f, 0.82f, 0.9f)` | `TextSoft` |
| `BoardView.cs:338` | `new Color(0.8f, 0.84f, 0.92f)` | `TextOwner` |
| `BoardView.cs:360` | `Color.white` | `Text` |
| `BoardView.cs:717` | `new Color(1f, 0.15f, 0.15f)` | `PlateHurtGlow` |
| `BoardView.cs:732` | `new Color(1f, 0.1f, 0.1f, danger ? 0.12f + 0.2f * beat : 0)` | `PlateDangerPulse` |
| `BoardView.cs:888` | `new Color(0, 0, 0, 0.7f)` | `Scrim` |
| `BoardView.cs:890` | `#161B27` | `Modal` |
| `BoardView.cs:891` | `Color.white` | `Text` |
| `BoardView.cs:912` | `#2E3A55` | `RowHere` |
| `BoardView.cs:912` | `#1E2535` | `Heading` |
| `BoardView.cs:930` | `Color.white` | `Text` |
| `BoardView.cs:1083` | `#14171F` | `Ground` |
| `BoardView.cs:1089` | `#1B1F2A` | `Side` |
| `BoardView.cs:1093` | `#0F1117` | `Header` |
| `BoardView.cs:1094` | `Color.white` | `Text` |
| `BoardView.cs:1126` | `new Color(0.03f, 0.06f, 0.14f, 1)` | `PhaseCore` |
| `BoardView.cs:1135` | `Color.white` | `Text` |
| `BoardView.cs:1142` | `new Color(0.06f, 0.08f, 0.13f, 0.9f)` | `Pane` |
| `BoardView.cs:1146` | `Color.white` | `Text` |
| `BoardView.cs:1148` | `new Color(0.78f, 0.82f, 0.9f)` | `TextSoft` |
| `BoardView.cs:1156` | `new Color(0.06f, 0.08f, 0.13f, 0.9f)` | `Pane` |
| `BoardView.cs:1160` | `Color.white` | `Text` |
| `BoardView.cs:1162` | `new Color(0.78f, 0.82f, 0.9f)` | `TextSoft` |
| `BoardView.cs:1167` | `new Color(0.85f, 0.88f, 0.95f)` | `TextWaiting` |
| `BoardView.cs:1185` | `#161A23` | `TitleStrip` |
| `BoardView.cs:1195` | `new Color(0.05f, 0.06f, 0.1f, 0)` | `Details` |
| `BoardView.cs:1209` | `new Color(0.16f, 0.22f, 0.34f, 0.95f)` | `ChipFill` |
| `BoardView.cs:1210` | `Color.white` | `Text` |
| `BoardView.cs:1218` | `new Color(0.16f, 0.22f, 0.34f, 0.95f)` | `ChipFill` |
| `BoardView.cs:1219` | `Color.white` | `Text` |
| `BoardView.cs:1225` | `new Color(0.05f, 0.07f, 0.12f, 0.95f)` | `Compare` |
| `BoardView.cs:1261` | `#11141B` | `Log` |
| `BoardView.cs:1265` | `new Color(0.78f, 0.8f, 0.84f)` | `LogText` |
| `BoardView.cs:1274` | `new Color(0, 0, 0, 0.8f)` | `Scrim` |
| `BoardView.cs:1276` | `Color.white` | `Text` |
| `BoardView.cs:1387` | `Color.white` | `Text` |
| `BoardView.cs:1394` | `#161A23` | `TitleStrip` |
| `BoardView.cs:1419` | `Color.white` | `Text` |
| `BoardView.cs:1551` | `#1B1F2A` | `Side` |
| `BoardView.cs:1552` | `new Color(0.05f, 0.06f, 0.1f, _playLayout ? 0.95f : 0)` | `Details` |
| `BoardView.cs:1553` | `new Color(0.06f, 0.08f, 0.13f, 0.94f)` | `Pane` |
| `BoardView.cs:1553` | `#161A23` | `TitleStrip` |
| `BoardView.cs:1845` | `new Color(0.03f, 0.04f, 0.08f, 0.88f)` | `LabelPlate` |
| `BoardView.cs:1973` | `new Color(0, 0, 0, 0.78f)` | `Scrim` |
| `BoardView.cs:1975` | `Color.white` | `Text` |
| `BoardView.cs:2086` | `new Color(0, 0, 0, 0.78f)` | `Scrim` |
| `BoardView.cs:2089` | `Color.white` | `Text` |
| `BoardView.cs:2379` | `Color.white` | `Text` |
| `BoardView.cs:2640` | `new Color(0.16f, 0.22f, 0.34f, 0.95f)` | `ChipFill` |
| `BoardView.cs:2732` | `#13203A` | `Disc` |
| `BoardFx.cs:1212` | `new Color(0.04f, 0.06f, 0.1f, 0.88f)` | `Callout` |
| `BoardFx.cs:1436` | `new Color(0, 0, 0, 0)` | `Scrim` |
| `BoardFx.cs:1439` | `new Color(0.05f, 0.07f, 0.12f, 0)` | `Compare` |
| `BoardFx.cs:1470` | `new Color(0, 0, 0, 0.6f * a)` | `Scrim` |
| `BoardFx.cs:1471` | `new Color(0.05f, 0.07f, 0.12f, 0.92f * a)` | `Compare` |
| `BoardFx.cs:1919` | `new Color(0, 0, 0, 0)` | `Scrim` |
| `BoardFx.cs:1928` | `Color.white` | `Text` |
| `BoardFx.cs:1941` | `new Color(0, 0, 0, 0.45f * Mathf.Min(travel, 1 - leave))` | `Scrim` |
| `BoardFx.cs:1944` | `Color.white` | `Text` |
| `BoardFx.cs:2326` | `new Color(0.9f, 0.1f, 0.1f)` | `DamageFlash` |
| `AttackArrow.cs:85` | `new Color(0.04f, 0.06f, 0.1f, 0.92f)` | `Callout` |

- `Tray.cs:298` is a rich-text tag: use `Text`'s hex.
- `BoardView.cs:1487` reads `UiTheme.BackAlley` directly for the alley's top bar. It must read
  `UiTheme.Resolve(UiTheme.Palette, Place.BackAlley)`. `_barButtons` (1481) keeps old fills: clear it on a palette change.
- `Tray.cs:32-34` are `static readonly`. They must become properties, or they keep the first palette.
- `DuelController.RevealCheck.cs:797` compares with `TrayTag`'s literal. It is right under Classic only.

### Stays a literal

| Reason | Total | Per file |
|---|---|---|
| seat-frame art, portrait and life-point readout | 93 | Defeat.cs 11, Panel.cs 76, BoardView.cs 6 |
| effects whose colour is content (summons, hits, banners, floaters) | 88 | BoardFx.cs 88 |
| gameplay colours (you, them, act, changed) and their marks | 80 | Callouts.cs 2, CheckField.cs 1, Columns.cs 3, Concede.cs 1, Display.cs 9, Phase.cs 1, Play.cs 9, Pointer.cs 1, Reader.cs 2, Skip.cs 5, Tray.cs 7, BoardView.cs 35, BoardFx.cs 2, AttackArrow.cs 2 |
| mat art, motes, zone neutral, Field Spell shade | 49 | Playmat.cs 49 |
| meaning colours (won, lost, negated, fate tags, pinned) | 33 | Callouts.cs 1, Play.cs 5, Tray.cs 8, BoardView.cs 18, BoardFx.cs 1 |
| a colour already held in a variable, given an alpha | 29 | Callouts.cs 1, Columns.cs 2, Panel.cs 7, Phase.cs 2, Tray.cs 3, BoardView.cs 7, BoardFx.cs 2, AttackArrow.cs 5 |
| invisible (raycast catchers, starts at alpha 0) | 25 | Display.cs 1, Panel.cs 1, Phase.cs 1, Play.cs 4, Pointer.cs 2, Reader.cs 1, Tray.cs 4, BoardView.cs 8, BoardFx.cs 3 |
| white at low alpha (hint words, hairlines, tracks): passes on both grounds | 22 | Columns.cs 2, Concede.cs 1, Phase.cs 3, Play.cs 4, Skip.cs 3, Tray.cs 1, BoardView.cs 8 |
| single-use cool grey words: pass in both, under 16:1 | 18 | Play.cs 1, Tray.cs 11, BoardView.cs 6 |
| drawn on a card (level, ATK/DEF, badges) | 12 | BoardView.cs 12 |
| fill tinted on purpose (lesson green, checking blue, concede wine, resolving gold, changed teal) | 5 | CheckField.cs 1, Concede.cs 1, BoardView.cs 3 |
| white art tints, icon marks and card back words | 4 | CheckField.cs 1, Play.cs 1, Tray.cs 1, BoardView.cs 1 |
| dark ink on gold tags | 4 | Tray.cs 1, BoardView.cs 3 |
| outlines and bands under words on art | 3 | Play.cs 2, BoardFx.cs 1 |
| the speech bubble (light paper, dark ink) | 3 | BoardView.cs 3 |
| drawn on a card or a zone slot over the mat | 1 | BoardView.cs 1 |

- **White at low alpha** stays because it already works. White at 0.15 on #0C0D10 is about #303132, close to the decided edge.
- **Grey words** already pass in both palettes (section 5). They keep a faint blue tint in Ink black.
- **Tinted fills** say what the pane is: green for a lesson, blue for checking the field, wine for Concede.
- **Seat frames** keep white names and life points on their own dark art, above 16:1. The art rule wins.

### On the board, outside part B's files

Same roles where the value is the same. The four new names are for these files only.

| File:line | Literal | Role | Ink black |
|---|---|---|---|
| `Ui.cs:82` | `new Color(0.22f, 0.25f, 0.32f)` | `Button` | #1C1F26 |
| `Ui.cs:86` | `Color.white` (its label) | `Text` | #E0E0E0 |
| `Ui.cs:374` | `HintPlateColor` | `Tray` at 0.85 | #08090B |
| `PromptPanel.cs:66` | `#161A23` | `TitleStrip` | #0C0D10 |
| `PromptPanel.cs:68`, `83`, `526` | `Color.white` | `Text` | #E0E0E0 |
| `PromptPanel.cs:19`, `PromptDialogs.cs:627` | `#2A3140` | `DialogButton` (new) | #1C1F26 |
| `PromptPanel.cs:522` | `#22324A` | `DialogSmall` (new) | #1C1F26 |
| `PromptDialogs.cs:26` | `new Color(0.05f, 0.07f, 0.12f, 0.96f)` | `Compare` | #0C0D10 |
| `PromptDialogs.cs:27`, `612` | `#13203A` | `Disc` | #15171C |
| `PromptDialogs.cs:531` | `#13304F` (tab not picked) | `DialogTab` (new) | #15171C |
| `PromptDialogs.cs:539` | `#0F2236` | `DialogBody` (new) | #08090B |
| `PromptDialogs.cs:198`, `244`, `266`, `312`, `318`, `348`, `352`, `371`, `385`, `479`, `534`, `546`, `575`, `630` | `Color.white` | `Text` | #E0E0E0 |
| `TermHelp.cs:71` | `new Color(0.05f, 0.07f, 0.12f, 0.97f)` | `Compare` | #0C0D10 |
| `CardDetail.cs:82` | `new Color(0.07f, 0.08f, 0.12f, 0.97f)` | shared with the deck editor: `UiTheme`, not `BoardTheme` | #0C0D10 |

`PromptDialogs.cs:28` (blue chain header), the green tabs and the green confirm button stay. `CardDetail`'s bars tinted by
the card's frame stay.

`Ui.Button` is also used by screens that stay navy. It needs the scope rule in section 8.

## 5. Contrast pairs

Text needs 4.5:1, marks 3:1, and Ink black `Text` at most 16:1. **No Ink black pair is out of range.** "Exempt" marks a
Classic pair under its threshold; Classic can't change, so the check must name it.

The pairs come from a scan of the screens' code plus reading. "Seen at" is one place, not all of them. A pair built
through a helper or a variable may be missing.

### Main Street, text

| Role | On | Min | Classic | Ink black | Seen at |
|---|---|---|---|---|---|
| `Text` | `Base` | 4.5 | 18.08 | 15.91 | ShopScreen.cs:289 |
| `Text` | `Deep` | 4.5 | 19.03 | 15.91 | BoardView.Show.cs:110 |
| `Text` | `Panel` | 4.5 | 16.47 | 14.72 | ArrowNav.cs:465 |
| `Text` | `PanelDeep` | 4.5 | 17.21 | 15.09 | CampaignScenes.cs:541 |
| `Text` | `Well` | 4.5 | 18.88 | 15.91 | Picker.cs:389 |
| `Text` | `Inset` | 4.5 | 14.39 | 13.58 | BracketScreen.cs:493 |
| `Text` | `RowA` | 4.5 | 14.86 | 14.40 | BracketScreen.cs:707 |
| `Text` | `RowB` | 4.5 | 15.86 | 14.91 | BracketScreen.cs:707 |
| `Text` | `RowSelected` | 4.5 | 11.34 | 11.53 | BracketScreen.cs:707 |
| `Text` | `RowWon` | 4.5 | 14.63 | 13.73 | CampaignScreen.cs:1216 |
| `Text` | `RowChampion` | 4.5 | 14.82 | 13.70 | CampaignScreen.cs:2540 |
| `Text` | `RowPlayable` | 4.5 | 14.95 | 13.42 | CampaignScreen.cs:2790 |
| `Text` | `GoldWash` | 4.5 | 12.67 | 11.91 | CampaignScreen.cs:941 |
| `Text` | `Button` | 4.5 | 12.48 | 12.49 | Ui.cs:128 |
| `Text` | `ButtonOff` | 4.5 | 15.70 | 13.96 | DeckEditor.Filters.cs:187 |
| `Text` | `TabOn` | 4.5 | 8.93 | 9.20 | AlbumScreen.Book.cs:469 |
| `Text` | `Primary` | 4.5 | 5.41 | 5.01 | Picker.cs:443 |
| `Text` | `Chip` | 4.5 | 5.07 | 5.08 | DeckEditor.cs:1247 |
| `Text` | `ImportChip` | 4.5 | 4.00 **exempt** | 5.04 | TraderScreen.cs:242 |
| `Text` | `NoticeBar` | 4.5 | 12.41 | 12.47 | DeckEditor.Names.cs:428 |
| `Text` | `WarnBar` | 4.5 | 10.63 | 11.36 | DeckEditor.cs:2541 |
| `Text` | `Glass` | 4.5 | 19.76 | 15.91 | ShopScreen.cs:1545 |
| `TextBright` | `PanelDeep` | 4.5 | 13.71 | 12.83 | CampaignScenes.cs:524 |
| `TextBright` | `GlassSoft` | 4.5 | 14.64 | 12.52 | ShopScreen.cs:1535 |
| `TextBody` | `Panel` | 4.5 | 12.21 | 11.87 | Picker.cs:434 |
| `TextBody` | `RowA` | 4.5 | 11.02 | 11.62 | CampaignScreen.Alley.cs:539 |
| `TextBody` | `RowB` | 4.5 | 11.76 | 12.03 | SellSpares.cs:128 |
| `TextBody` | `RowWon` | 4.5 | 10.84 | 11.07 | CampaignScreen.Alley.cs:539 |
| `TextSoft` | `Base` | 4.5 | 12.13 | 11.68 | AlbumScreen.cs:335 |
| `TextSoft` | `Panel` | 4.5 | 11.05 | 10.81 | BracketScreen.cs:734 |
| `TextSoft` | `PanelDeep` | 4.5 | 11.54 | 11.08 | CampaignScenes.cs:889 |
| `TextSoft` | `Well` | 4.5 | 12.67 | 11.68 | Picker.cs:140 |
| `TextSoft` | `Inset` | 4.5 | 9.65 | 9.97 | FindPacksPanel.cs:507 |
| `TextSoft` | `GoldWash` | 4.5 | 8.50 | 8.74 | CampaignScreen.cs:860 |
| `TextSoft` | `RowA` | 4.5 | 9.97 | 10.57 | CampaignScreen.Alley.cs:685 |
| `TextSoft` | `RowB` | 4.5 | 10.64 | 10.94 | CampaignScenes.cs:579 |
| `TextSoft` | `RowSelected` | 4.5 | 7.60 | 8.46 | CampaignScreen.Alley.cs:352 |
| `TextMuted` | `Base` | 4.5 | 10.68 | 10.24 | AlbumScreen.cs:333 |
| `TextMuted` | `Deep` | 4.5 | 11.24 | 10.24 | AboutScreen.cs:168 |
| `TextMuted` | `Panel` | 4.5 | 9.73 | 9.47 | BracketScreen.cs:683 |
| `TextMuted` | `PanelDeep` | 4.5 | 10.17 | 9.71 | CampaignScenes.cs:955 |
| `TextMuted` | `Well` | 4.5 | 11.16 | 10.24 | BracketScreen.cs:490 |
| `TextMuted` | `Placeholder` | 4.5 | 9.58 | 8.49 | BracketScreen.cs:490 |
| `TextMuted` | `Locked` | 4.5 | 6.12 | 7.10 | AlbumScreen.Sets.cs:217 |
| `TextMuted` | `RowA` | 4.5 | 8.78 | 9.27 | WeekendScreen.cs:761 |
| `TextMuted` | `RowB` | 4.5 | 9.37 | 9.59 | Picker.cs:611 |
| `TextMuted` | `RowSelected` | 4.5 | 6.70 | 7.42 | Picker.cs:611 |
| `TextFaint` | `PanelDeep` | 4.5 | 9.08 | 8.48 | FindPacksPanel.cs:223 |
| `TextFaint` | `Inset` | 4.5 | 7.59 | 7.63 | CampaignScenes.cs:1607 |
| `TextFaint` | `GoldWash` | 4.5 | 6.69 | 6.69 | CampaignScreen.cs:1031 |
| `TextFaint` | `RowA` | 4.5 | 7.84 | 8.09 | BracketScreen.cs:712 |
| `TextFaint` | `RowB` | 4.5 | 8.37 | 8.38 | BracketScreen.cs:712 |
| `TextFaint` | `RowSelected` | 4.5 | 5.98 | 6.48 | BracketScreen.cs:712 |
| `TextFaint` | `RowWon` | 4.5 | 7.72 | 7.71 | CampaignScreen.Alley.cs:516 |
| `TextFaint` | `RowChampion` | 4.5 | 7.82 | 7.70 | CampaignScreen.cs:2546 |
| `TextFaint` | `RowPlayable` | 4.5 | 7.89 | 7.54 | CampaignScreen.Ladder.cs:175 |
| `TextQuiet` | `Panel` | 4.5 | 7.11 | 7.25 | BracketScreen.cs:718 |
| `TextQuiet` | `PanelDeep` | 4.5 | 7.43 | 7.43 | CampaignScenes.cs:1051 |
| `TextQuiet` | `Well` | 4.5 | 8.16 | 7.83 | BracketScreen.cs:463 |
| `TextQuiet` | `Inset` | 4.5 | 6.21 | 6.69 | WeekendScreen.cs:1089 |
| `TextQuiet` | `Locked` | 4.5 | 4.47 **exempt** | 5.43 | AlbumScreen.Sets.cs:218 |
| `TextQuiet` | `RowA` | 4.5 | 6.42 | 7.09 | BracketScreen.cs:716 |
| `TextQuiet` | `RowB` | 4.5 | 6.85 | 7.34 | BracketScreen.cs:716 |
| `TextQuiet` | `RowSelected` | 4.5 | 4.90 | 5.67 | BracketScreen.cs:716 |
| `TextQuiet` | `RowWon` | 4.5 | 6.32 | 6.76 | CampaignScreen.Alley.cs:546 |
| `TextDim` | `Base` | 4.5 | 5.86 | 6.83 | AlbumScreen.cs:337 |
| `TextDim` | `Deep` | 4.5 | 6.17 | 6.83 | BoardView.Show.cs:146 |
| `TextDim` | `Panel` | 4.5 | 5.34 | 6.32 | CampaignScreen.Alley.cs:341 |
| `TextDim` | `PanelDeep` | 4.5 | 5.58 | 6.48 | Picker.cs:375 |
| `TextDim` | `Well` | 4.5 | 6.12 | 6.83 | VanScreen.cs:527 |
| `TextDim` | `ButtonOff` | 4.5 | 5.09 | 5.99 | ShopScreen.cs:1030 |
| `TextDim` | `RowA` | 4.5 | 4.82 | 6.18 | CampaignScreen.Alley.cs:774 |
| `TextDim` | `RowB` | 4.5 | 5.14 | 6.40 | CampaignScreen.Alley.cs:774 |
| `TextDim` | `RowSelected` | 4.5 | 3.67 **exempt** | 4.95 | CampaignScreen.Alley.cs:774 |
| `TextDim` | `RowWon` | 4.5 | 4.74 | 5.89 | CampaignScreen.Alley.cs:553 |
| `TextDim` | `RowPlayable` | 4.5 | 4.84 | 5.76 | CampaignScreen.cs:2806 |
| `Caption` | `Base` | 4.5 | 5.27 | 6.15 | AlbumScreen.cs:336 |
| `Caption` | `Panel` | 4.5 | 5.09 | 6.07 | BracketScreen.cs:688 |
| `Caption` | `PanelDeep` | 4.5 | 5.18 | 6.10 | CampaignScenes.cs:1566 |
| `Caption` | `Inset` | 4.5 | 4.76 | 5.88 | CampaignScenes.cs:1654 |
| `OnAccent` | `Highlight` | 4.5 | 11.21 | 12.66 | CampaignScreen.cs:440 |
| `OnAccent` | `Gold` | 4.5 | 11.21 | 12.66 | AlbumScreen.Book.cs:490 |
| `Deep` | `Gold` | 4.5 | 12.40 | 13.68 | CampaignScenes.cs:1664 |
| `Deep` | `Good` | 4.5 | 10.93 | 12.06 | CampaignScenes.cs:1638 |
| `Quote` | `Deep` | 4.5 | 15.21 | 14.84 | BoardView.Show.cs:74 |
| `Quote` | `PanelDeep` | 4.5 | 13.76 | 14.07 | CampaignScenes.cs:965 |
| `Intro` | `RowA` | 4.5 | 10.26 | 11.93 | CampaignScreen.cs:1850 |
| `Intro` | `RowWon` | 4.5 | 10.09 | 11.37 | CampaignScreen.cs:1850 |
| `Intro` | `RowChampion` | 4.5 | 10.23 | 11.35 | CampaignScreen.cs:2549 |
| `Sign` | `Base` | 4.5 | 11.78 | 13.68 | AlbumScreen.cs:320 |
| `Sign` | `Deep` | 4.5 | 12.40 | 13.68 | AboutScreen.cs:166 |
| `Sign` | `Panel` | 4.5 | 10.73 | 12.66 | BracketScreen.cs:845 |
| `Sign` | `PanelDeep` | 4.5 | 11.21 | 12.98 | CampaignScenes.cs:906 |
| `Sign` | `RowA` | 4.5 | 9.68 | 12.39 | VanScreen.cs:349 |
| `Sign` | `RowB` | 4.5 | 10.33 | 12.82 | CampaignScreen.Alley.cs:519 |
| `Sign` | `RowSelected` | 4.5 | 7.38 | 9.91 | VanScreen.cs:349 |
| `Sign` | `RowWon` | 4.5 | 9.53 | 11.80 | CampaignScreen.Alley.cs:519 |
| `Gold` | `Base` | 4.5 | 11.78 | 13.68 | CampaignScreen.Road.cs:254 |
| `Gold` | `Deep` | 4.5 | 12.40 | 13.68 | BoardView.Show.cs:171 |
| `Gold` | `Panel` | 4.5 | 10.73 | 12.66 | BracketScreen.cs:745 |
| `Gold` | `PanelDeep` | 4.5 | 11.21 | 12.98 | CampaignScenes.cs:521 |
| `Gold` | `Well` | 4.5 | 12.30 | 13.68 | VanScreen.cs:629 |
| `Gold` | `Inset` | 4.5 | 9.37 | 11.68 | BracketScreen.cs:587 |
| `Gold` | `RowA` | 4.5 | 9.68 | 12.39 | BracketScreen.cs:706 |
| `Gold` | `RowB` | 4.5 | 10.33 | 12.82 | BracketScreen.cs:706 |
| `Gold` | `RowSelected` | 4.5 | 7.38 | 9.91 | BracketScreen.cs:706 |
| `Gold` | `RowWon` | 4.5 | 9.53 | 11.80 | CampaignScreen.cs:1218 |
| `Gold` | `RowChampion` | 4.5 | 9.66 | 11.78 | CampaignScreen.cs:2553 |
| `Gold` | `RowPlayable` | 4.5 | 9.74 | 11.54 | CampaignScreen.cs:2806 |
| `Gold` | `GoldWash` | 4.5 | 8.26 | 10.24 | BracketScreen.cs:919 |
| `Gold` | `Placeholder` | 4.5 | 10.56 | 11.34 | CampaignScenes.cs:1043 |
| `GoldSoft` | `Base` | 4.5 | 13.16 | 15.29 | AlbumScreen.cs:321 |
| `GoldSoft` | `Panel` | 4.5 | 11.99 | 14.15 | BracketScreen.cs:929 |
| `GoldSoft` | `GlassSoft` | 4.5 | 13.37 | 14.15 | CardDetail.cs:754 |
| `GoldSoft` | `Unlock` | 4.5 | 9.58 | 12.28 | CampaignScenes.cs:1530 |
| `LibraryGold` | `Panel` | 4.5 | 9.70 | 11.44 | BracketScreen.cs:681 |
| `LibraryGold` | `Base` | 4.5 | 10.64 | 12.36 | CampaignScreen.Road.cs:403 |
| `Good` | `Panel` | 4.5 | 9.46 | 11.16 | CampaignScreen.Alley.cs:346 |
| `Good` | `PanelDeep` | 4.5 | 9.88 | 11.44 | CampaignScenes.cs:1052 |
| `Good` | `PipOn` | 4.5 | 4.58 | 6.22 | CampaignScenes.cs:1607 |
| `Good` | `ButtonDone` | 4.5 | 6.54 | 8.95 | CampaignScreen.cs:2664 |
| `Good` | `RowA` | 4.5 | 8.54 | 10.92 | CampaignScreen.Alley.cs:547 |
| `Good` | `RowB` | 4.5 | 9.11 | 11.30 | CampaignScreen.Alley.cs:547 |
| `Good` | `RowSelected` | 4.5 | 6.51 | 8.74 | Picker.cs:595 |
| `Good` | `RowWon` | 4.5 | 8.40 | 10.41 | CampaignScreen.Alley.cs:547 |
| `Good` | `RowPlayable` | 4.5 | 8.59 | 10.18 | CampaignScreen.Ladder.cs:200 |
| `Warn` | `Panel` | 4.5 | 7.41 | 8.74 | CampaignScenes.cs:2378 |
| `Warn` | `WarnBar` | 4.5 | 4.78 | 6.75 | AlbumScreen.Shelf.cs:196 |
| `Warn` | `RowA` | 4.5 | 6.69 | 8.55 | WeekendScreen.cs:880 |
| `Warn` | `RowB` | 4.5 | 7.14 | 8.85 | WeekendScreen.cs:880 |
| `Warn` | `RowSelected` | 4.5 | 5.10 | 6.85 | WeekendScreen.cs:880 |
| `Bad` | `Deep` | 4.5 | 8.39 | 9.25 | BoardView.Show.cs:154 |
| `Bad` | `Panel` | 4.5 | 7.26 | 8.56 | BracketScreen.cs:755 |
| `BadStrong` | `Base` | 4.5 | 4.15 **exempt** | 6.81 | DeckEditor.Search.cs:449 |
| `BadStrong` | `RowA` | 4.5 | 3.42 **exempt** | 6.17 | WeekendScreen.cs:607 |
| `BadStrong` | `RowB` | 4.5 | 3.64 **exempt** | 6.38 | WeekendScreen.cs:607 |
| `BadStrong` | `RowSelected` | 4.5 | 2.60 **exempt** | 4.93 | WeekendScreen.cs:607 |
| `BadWarm` | `Deep` | 4.5 | 8.24 | 9.10 | CampaignScenes.cs:1155 |
| `Info` | `PanelDeep` | 4.5 | 7.96 | 9.21 | CampaignScenes.cs:533 |
| `InfoSoft` | `Base` | 4.5 | 11.83 | 13.74 | DeckEditor.Search.cs:447 |
| `InfoSoft` | `Inset` | 4.5 | 9.41 | 11.73 | WeekendScreen.cs:485 |
| `Violet` | `RowA` | 4.5 | 5.85 | 7.48 | CampaignScreen.Alley.cs:1004 |
| `Violet` | `RowChampion` | 4.5 | 5.83 | 7.11 | CampaignScreen.cs:2539 |
| `VioletSoft` | `PanelDeep` | 4.5 | 8.84 | 10.23 | CampaignScenes.cs:546 |
| `Import` | `RowA` | 4.5 | 7.33 | 9.38 | ShopScreen.cs:1142 |
| `Import` | `RowB` | 4.5 | 7.82 | 9.70 | ShopScreen.cs:1142 |

### Main Street, marks

| Role | On | Min | Classic | Ink black | Seen at |
|---|---|---|---|---|---|
| `Highlight` | `Base` | 3 | 11.78 | 13.68 | selection frames |
| `Highlight` | `Panel` | 3 | 10.73 | 12.66 | selection frames |
| `Highlight` | `RowSelected` | 3 | 7.38 | 9.91 | VanScreen.cs:490 |
| `Focus` | `Base` | 3 | 3.09 | 3.14 | Picker.cs:368 |
| `Focus` | `Panel` | 3 | 2.97 **exempt** | 3.14 | DeckEditor.cs:823 |
| `CardFocus` | `Base` | 3 | 18.08 | 15.91 | DeckEditor.Focus.cs:198 |
| `Brass` | `PanelDeep` | 3 | 5.31 | 6.15 | CampaignScenes.cs:1032 |
| `GoodStripe` | `PanelDeep` | 3 | 5.58 | 6.46 | CampaignScenes.cs:1103 |
| `Meter` | `Well` | 3 | 6.88 | 7.65 | CampaignScenes.cs:1618 |
| `Meter` | `PanelDeep` | 3 | 6.27 | 7.25 | CampaignScenes.cs:1618 |
| `Primary` | `Base` | 3 | 3.34 | 3.17 | Picker.cs:443 |
| `Primary` | `PanelDeep` | 3 | 3.18 | 3.01 | Picker.cs:443 |

### Back Alley, text

| Role | On | Min | Classic | Ink black | Seen at |
|---|---|---|---|---|---|
| `Text` | `Base` | 4.5 | 15.83 | 15.40 | ShopScreen.cs:289 |
| `Text` | `Deep` | 4.5 | 16.23 | 15.40 | BoardView.Show.cs:110 |
| `Text` | `Panel` | 4.5 | 14.49 | 14.25 | ArrowNav.cs:465 |
| `Text` | `PanelDeep` | 4.5 | 15.01 | 14.61 | CampaignScenes.cs:541 |
| `Text` | `Well` | 4.5 | 16.13 | 15.40 | Picker.cs:389 |
| `Text` | `Inset` | 4.5 | 13.27 | 13.15 | BracketScreen.cs:493 |
| `Text` | `RowA` | 4.5 | 13.57 | 13.95 | BracketScreen.cs:707 |
| `Text` | `RowB` | 4.5 | 14.32 | 14.44 | BracketScreen.cs:707 |
| `Text` | `RowSelected` | 4.5 | 10.48 | 11.16 | BracketScreen.cs:707 |
| `Text` | `RowWon` | 4.5 | 12.55 | 13.29 | CampaignScreen.cs:1216 |
| `Text` | `RowChampion` | 4.5 | 12.72 | 13.35 | CampaignScreen.cs:2540 |
| `Text` | `RowPlayable` | 4.5 | 12.36 | 12.96 | CampaignScreen.cs:2790 |
| `Text` | `GoldWash` | 4.5 | 10.56 | 11.52 | CampaignScreen.cs:941 |
| `Text` | `Button` | 4.5 | 11.95 | 12.17 | Ui.cs:128 |
| `Text` | `ButtonOff` | 4.5 | 14.50 | 13.71 | DeckEditor.Filters.cs:187 |
| `Text` | `TabOn` | 4.5 | 8.73 | 9.42 | AlbumScreen.Book.cs:469 |
| `Text` | `Primary` | 4.5 | 4.36 **exempt** | 4.85 | Picker.cs:443 |
| `Text` | `Chip` | 4.5 | 5.00 | 5.97 | DeckEditor.cs:1247 |
| `Text` | `ImportChip` | 4.5 | 3.23 **exempt** | 4.88 | TraderScreen.cs:242 |
| `Text` | `NoticeBar` | 4.5 | 11.37 | 11.93 | DeckEditor.Names.cs:428 |
| `Text` | `WarnBar` | 4.5 | 8.87 | 11.10 | DeckEditor.cs:2541 |
| `Text` | `Glass` | 4.5 | 16.32 | 15.40 | ShopScreen.cs:1545 |
| `TextBright` | `PanelDeep` | 4.5 | 13.95 | 12.48 | CampaignScenes.cs:524 |
| `TextBright` | `GlassSoft` | 4.5 | 14.51 | 12.18 | ShopScreen.cs:1535 |
| `TextBody` | `Panel` | 4.5 | 12.34 | 11.21 | Picker.cs:434 |
| `TextBody` | `RowA` | 4.5 | 11.57 | 10.96 | CampaignScreen.Alley.cs:539 |
| `TextBody` | `RowB` | 4.5 | 12.20 | 11.35 | SellSpares.cs:128 |
| `TextBody` | `RowWon` | 4.5 | 10.69 | 10.45 | CampaignScreen.Alley.cs:539 |
| `TextSoft` | `Base` | 4.5 | 11.73 | 10.77 | AlbumScreen.cs:335 |
| `TextSoft` | `Panel` | 4.5 | 10.73 | 9.96 | BracketScreen.cs:734 |
| `TextSoft` | `PanelDeep` | 4.5 | 11.12 | 10.21 | CampaignScenes.cs:889 |
| `TextSoft` | `Well` | 4.5 | 11.95 | 10.77 | Picker.cs:140 |
| `TextSoft` | `Inset` | 4.5 | 9.83 | 9.19 | FindPacksPanel.cs:507 |
| `TextSoft` | `GoldWash` | 4.5 | 7.82 | 8.06 | CampaignScreen.cs:860 |
| `TextSoft` | `RowA` | 4.5 | 10.06 | 9.75 | CampaignScreen.Alley.cs:685 |
| `TextSoft` | `RowB` | 4.5 | 10.61 | 10.09 | CampaignScenes.cs:579 |
| `TextSoft` | `RowSelected` | 4.5 | 7.76 | 7.80 | CampaignScreen.Alley.cs:352 |
| `TextMuted` | `Base` | 4.5 | 10.02 | 9.34 | AlbumScreen.cs:333 |
| `TextMuted` | `Deep` | 4.5 | 10.27 | 9.34 | AboutScreen.cs:168 |
| `TextMuted` | `Panel` | 4.5 | 9.17 | 8.64 | BracketScreen.cs:683 |
| `TextMuted` | `PanelDeep` | 4.5 | 9.50 | 8.86 | CampaignScenes.cs:955 |
| `TextMuted` | `Well` | 4.5 | 10.21 | 9.34 | BracketScreen.cs:490 |
| `TextMuted` | `Placeholder` | 4.5 | 8.12 | 7.87 | BracketScreen.cs:490 |
| `TextMuted` | `Locked` | 4.5 | 6.33 | 6.67 | AlbumScreen.Sets.cs:217 |
| `TextMuted` | `RowA` | 4.5 | 8.59 | 8.45 | WeekendScreen.cs:761 |
| `TextMuted` | `RowB` | 4.5 | 9.07 | 8.75 | Picker.cs:611 |
| `TextMuted` | `RowSelected` | 4.5 | 6.63 | 6.76 | Picker.cs:611 |
| `TextFaint` | `PanelDeep` | 4.5 | 8.02 | 7.78 | FindPacksPanel.cs:223 |
| `TextFaint` | `Inset` | 4.5 | 7.10 | 7.01 | CampaignScenes.cs:1607 |
| `TextFaint` | `GoldWash` | 4.5 | 5.65 | 6.14 | CampaignScreen.cs:1031 |
| `TextFaint` | `RowA` | 4.5 | 7.26 | 7.43 | BracketScreen.cs:712 |
| `TextFaint` | `RowB` | 4.5 | 7.66 | 7.69 | BracketScreen.cs:712 |
| `TextFaint` | `RowSelected` | 4.5 | 5.60 | 5.95 | BracketScreen.cs:712 |
| `TextFaint` | `RowWon` | 4.5 | 6.71 | 7.08 | CampaignScreen.Alley.cs:516 |
| `TextFaint` | `RowChampion` | 4.5 | 6.80 | 7.11 | CampaignScreen.cs:2546 |
| `TextFaint` | `RowPlayable` | 4.5 | 6.61 | 6.90 | CampaignScreen.Ladder.cs:175 |
| `TextQuiet` | `Panel` | 4.5 | 6.18 | 6.64 | BracketScreen.cs:718 |
| `TextQuiet` | `PanelDeep` | 4.5 | 6.40 | 6.81 | CampaignScenes.cs:1051 |
| `TextQuiet` | `Well` | 4.5 | 6.88 | 7.18 | BracketScreen.cs:463 |
| `TextQuiet` | `Inset` | 4.5 | 5.66 | 6.13 | WeekendScreen.cs:1089 |
| `TextQuiet` | `Locked` | 4.5 | 4.27 **exempt** | 5.13 | AlbumScreen.Sets.cs:218 |
| `TextQuiet` | `RowA` | 4.5 | 5.79 | 6.50 | BracketScreen.cs:716 |
| `TextQuiet` | `RowB` | 4.5 | 6.11 | 6.73 | BracketScreen.cs:716 |
| `TextQuiet` | `RowSelected` | 4.5 | 4.47 **exempt** | 5.20 | BracketScreen.cs:716 |
| `TextQuiet` | `RowWon` | 4.5 | 5.35 | 6.19 | CampaignScreen.Alley.cs:546 |
| `TextDim` | `Base` | 4.5 | 5.34 | 6.42 | AlbumScreen.cs:337 |
| `TextDim` | `Deep` | 4.5 | 5.47 | 6.42 | BoardView.Show.cs:146 |
| `TextDim` | `Panel` | 4.5 | 4.89 | 5.94 | CampaignScreen.Alley.cs:341 |
| `TextDim` | `PanelDeep` | 4.5 | 5.06 | 6.09 | Picker.cs:375 |
| `TextDim` | `Well` | 4.5 | 5.44 | 6.42 | VanScreen.cs:527 |
| `TextDim` | `ButtonOff` | 4.5 | 4.89 | 5.71 | ShopScreen.cs:1030 |
| `TextDim` | `RowA` | 4.5 | 4.58 | 5.81 | CampaignScreen.Alley.cs:774 |
| `TextDim` | `RowB` | 4.5 | 4.83 | 6.01 | CampaignScreen.Alley.cs:774 |
| `TextDim` | `RowSelected` | 4.5 | 3.53 **exempt** | 4.65 | CampaignScreen.Alley.cs:774 |
| `TextDim` | `RowWon` | 4.5 | 4.23 **exempt** | 5.54 | CampaignScreen.Alley.cs:553 |
| `TextDim` | `RowPlayable` | 4.5 | 4.17 **exempt** | 5.40 | CampaignScreen.cs:2806 |
| `Caption` | `Base` | 4.5 | 5.25 | 5.99 | AlbumScreen.cs:336 |
| `Caption` | `Panel` | 4.5 | 5.14 | 5.91 | BracketScreen.cs:688 |
| `Caption` | `PanelDeep` | 4.5 | 5.20 | 5.94 | CampaignScenes.cs:1566 |
| `Caption` | `Inset` | 4.5 | 4.95 | 5.72 | CampaignScenes.cs:1654 |
| `OnAccent` | `Highlight` | 4.5 | 12.44 | 12.79 | CampaignScreen.cs:440 |
| `OnAccent` | `Gold` | 4.5 | 12.44 | 12.79 | AlbumScreen.Book.cs:490 |
| `Deep` | `Gold` | 4.5 | 13.11 | 13.68 | CampaignScenes.cs:1664 |
| `Deep` | `Good` | 4.5 | 11.56 | 12.06 | CampaignScenes.cs:1638 |
| `Quote` | `Deep` | 4.5 | 16.09 | 14.84 | BoardView.Show.cs:74 |
| `Quote` | `PanelDeep` | 4.5 | 14.88 | 14.07 | CampaignScenes.cs:965 |
| `Intro` | `RowA` | 4.5 | 11.06 | 11.30 | CampaignScreen.cs:1850 |
| `Intro` | `RowWon` | 4.5 | 10.22 | 10.77 | CampaignScreen.cs:1850 |
| `Intro` | `RowChampion` | 4.5 | 10.37 | 10.82 | CampaignScreen.cs:2549 |
| `Sign` | `Base` | 4.5 | 6.45 | 6.90 | AlbumScreen.cs:320 |
| `Sign` | `Deep` | 4.5 | 6.61 | 6.90 | AboutScreen.cs:166 |
| `Sign` | `Panel` | 4.5 | 5.90 | 6.38 | BracketScreen.cs:845 |
| `Sign` | `PanelDeep` | 4.5 | 6.12 | 6.54 | CampaignScenes.cs:906 |
| `Sign` | `RowA` | 4.5 | 5.53 | 6.25 | VanScreen.cs:349 |
| `Sign` | `RowB` | 4.5 | 5.84 | 6.47 | CampaignScreen.Alley.cs:519 |
| `Sign` | `RowSelected` | 4.5 | 4.27 **exempt** | 5.00 | VanScreen.cs:349 |
| `Sign` | `RowWon` | 4.5 | 5.11 | 5.95 | CampaignScreen.Alley.cs:519 |
| `Gold` | `Base` | 4.5 | 12.79 | 13.68 | CampaignScreen.Road.cs:254 |
| `Gold` | `Deep` | 4.5 | 13.11 | 13.68 | BoardView.Show.cs:171 |
| `Gold` | `Panel` | 4.5 | 11.71 | 12.66 | BracketScreen.cs:745 |
| `Gold` | `PanelDeep` | 4.5 | 12.13 | 12.98 | CampaignScenes.cs:521 |
| `Gold` | `Well` | 4.5 | 13.04 | 13.68 | VanScreen.cs:629 |
| `Gold` | `Inset` | 4.5 | 10.72 | 11.68 | BracketScreen.cs:587 |
| `Gold` | `RowA` | 4.5 | 10.97 | 12.39 | BracketScreen.cs:706 |
| `Gold` | `RowB` | 4.5 | 11.57 | 12.82 | BracketScreen.cs:706 |
| `Gold` | `RowSelected` | 4.5 | 8.47 | 9.91 | BracketScreen.cs:706 |
| `Gold` | `RowWon` | 4.5 | 10.14 | 11.80 | CampaignScreen.cs:1218 |
| `Gold` | `RowChampion` | 4.5 | 10.28 | 11.86 | CampaignScreen.cs:2553 |
| `Gold` | `RowPlayable` | 4.5 | 9.99 | 11.51 | CampaignScreen.cs:2806 |
| `Gold` | `GoldWash` | 4.5 | 8.53 | 10.23 | BracketScreen.cs:919 |
| `Gold` | `Placeholder` | 4.5 | 10.36 | 11.53 | CampaignScenes.cs:1043 |
| `GoldSoft` | `Base` | 4.5 | 14.30 | 15.29 | AlbumScreen.cs:321 |
| `GoldSoft` | `Panel` | 4.5 | 13.08 | 14.15 | BracketScreen.cs:929 |
| `GoldSoft` | `GlassSoft` | 4.5 | 14.10 | 14.15 | CardDetail.cs:754 |
| `GoldSoft` | `Unlock` | 4.5 | 9.88 | 12.28 | CampaignScenes.cs:1530 |
| `LibraryGold` | `Panel` | 4.5 | 10.58 | 11.44 | BracketScreen.cs:681 |
| `LibraryGold` | `Base` | 4.5 | 11.56 | 12.36 | CampaignScreen.Road.cs:403 |
| `Good` | `Panel` | 4.5 | 10.32 | 11.16 | CampaignScreen.Alley.cs:346 |
| `Good` | `PanelDeep` | 4.5 | 10.69 | 11.44 | CampaignScenes.cs:1052 |
| `Good` | `PipOn` | 4.5 | 5.10 | 6.22 | CampaignScenes.cs:1607 |
| `Good` | `ButtonDone` | 4.5 | 7.29 | 8.99 | CampaignScreen.cs:2664 |
| `Good` | `RowA` | 4.5 | 9.67 | 10.92 | CampaignScreen.Alley.cs:547 |
| `Good` | `RowB` | 4.5 | 10.20 | 11.30 | CampaignScreen.Alley.cs:547 |
| `Good` | `RowSelected` | 4.5 | 7.46 | 8.74 | Picker.cs:595 |
| `Good` | `RowWon` | 4.5 | 8.94 | 10.41 | CampaignScreen.Alley.cs:547 |
| `Good` | `RowPlayable` | 4.5 | 8.81 | 10.15 | CampaignScreen.Ladder.cs:200 |
| `Warn` | `Panel` | 4.5 | 8.08 | 8.74 | CampaignScenes.cs:2378 |
| `Warn` | `WarnBar` | 4.5 | 4.95 | 6.81 | AlbumScreen.Shelf.cs:196 |
| `Warn` | `RowA` | 4.5 | 7.58 | 8.55 | WeekendScreen.cs:880 |
| `Warn` | `RowB` | 4.5 | 7.99 | 8.85 | WeekendScreen.cs:880 |
| `Warn` | `RowSelected` | 4.5 | 5.85 | 6.85 | WeekendScreen.cs:880 |
| `Bad` | `Deep` | 4.5 | 8.87 | 9.25 | BoardView.Show.cs:154 |
| `Bad` | `Panel` | 4.5 | 7.92 | 8.56 | BracketScreen.cs:755 |
| `BadStrong` | `Base` | 4.5 | 4.51 | 6.81 | DeckEditor.Search.cs:449 |
| `BadStrong` | `RowA` | 4.5 | 3.87 **exempt** | 6.17 | WeekendScreen.cs:607 |
| `BadStrong` | `RowB` | 4.5 | 4.08 **exempt** | 6.38 | WeekendScreen.cs:607 |
| `BadStrong` | `RowSelected` | 4.5 | 2.99 **exempt** | 4.93 | WeekendScreen.cs:607 |
| `BadWarm` | `Deep` | 4.5 | 8.72 | 9.10 | CampaignScenes.cs:1155 |
| `Info` | `PanelDeep` | 4.5 | 8.61 | 9.21 | CampaignScenes.cs:533 |
| `InfoSoft` | `Base` | 4.5 | 12.85 | 13.74 | DeckEditor.Search.cs:447 |
| `InfoSoft` | `Inset` | 4.5 | 10.77 | 11.73 | WeekendScreen.cs:485 |
| `Violet` | `RowA` | 4.5 | 6.62 | 7.48 | CampaignScreen.Alley.cs:1004 |
| `Violet` | `RowChampion` | 4.5 | 6.21 | 7.16 | CampaignScreen.cs:2539 |
| `VioletSoft` | `PanelDeep` | 4.5 | 9.56 | 10.23 | CampaignScenes.cs:546 |
| `Import` | `RowA` | 4.5 | 8.30 | 9.38 | ShopScreen.cs:1142 |
| `Import` | `RowB` | 4.5 | 8.76 | 9.70 | ShopScreen.cs:1142 |

### Back Alley, marks

| Role | On | Min | Classic | Ink black | Seen at |
|---|---|---|---|---|---|
| `Highlight` | `Base` | 3 | 12.79 | 13.68 | selection frames |
| `Highlight` | `Panel` | 3 | 11.71 | 12.66 | selection frames |
| `Highlight` | `RowSelected` | 3 | 8.47 | 9.91 | VanScreen.cs:490 |
| `Focus` | `Base` | 3 | 4.15 | 4.15 | Picker.cs:368 |
| `Focus` | `Panel` | 3 | 4.05 | 4.13 | DeckEditor.cs:823 |
| `CardFocus` | `Base` | 3 | 15.83 | 15.40 | DeckEditor.Focus.cs:198 |
| `Brass` | `PanelDeep` | 3 | 5.75 | 6.15 | CampaignScenes.cs:1032 |
| `GoodStripe` | `PanelDeep` | 3 | 6.03 | 6.46 | CampaignScenes.cs:1103 |
| `Meter` | `Well` | 3 | 7.29 | 7.65 | CampaignScenes.cs:1618 |
| `Meter` | `PanelDeep` | 3 | 6.78 | 7.25 | CampaignScenes.cs:1618 |
| `Primary` | `Base` | 3 | 3.63 | 3.17 | Picker.cs:443 |
| `Primary` | `PanelDeep` | 3 | 3.44 | 3.01 | Picker.cs:443 |

### The board

See-through panes are computed twice: over the ground, and over a white picture mat (#BFBFBF, white at the mat's 0.75
grey), the worst case. The threshold applies to the lower number.

| Mark or words | On (alpha) | Min | Classic: ground / bright mat | Ink black: ground / bright mat |
|---|---|---|---|---|
| `LogText` | `Log` 1 | 4.5 | 11.44 | 10.46 |
| `Text` | `Header` 1 | 4.5 | 18.87 | 15.91 |
| `Text` | `TitleStrip` 1 | 4.5 | 17.41 | 14.72 |
| `Text` | `Pane` 0.9 | 4.5 | 18.29 / 15.23 | 14.84 / 12.51 |
| `Text` | `Pane` 0.97 | 4.5 | 18.32 / 17.47 | 14.76 / 14.15 |
| `TextSoft` | `Pane` 0.9 | 4.5 | 11.92 / 9.93 | 10.90 / 9.19 |
| `TextWaiting` | `Pane` 0.97 | 4.5 | 13.90 / 13.25 | 12.55 / 12.03 |
| `TextWaiting` | `Tray` 0.85 | 4.5 | 14.51 / 11.13 | 12.93 / 9.97 |
| `Text` | `Callout` 0.95 | 4.5 | 19.08 / 17.76 | 14.78 / 13.72 |
| `TextOwner` | `Callout` 1 | 4.5 | 13.12 | 10.81 |
| `TextBody` | `Callout` 1 | 4.5 | 14.84 | 12.52 |
| `Text` | `Callout` 1 | 4.5 | 19.13 | 14.72 |
| `TextSoft` | `Raised` 1 | 4.5 | 10.46 | 9.97 |
| `TextOwner` | `Raised` 1 | 4.5 | 11.00 | 9.97 |
| `Text` | `Raised` 1 | 4.5 | 16.04 | 13.58 |
| `Text` | `Details` 0.94 | 4.5 | 19.01 / 17.37 | 14.80 / 13.49 |
| `Text` | `Drawer` 0.97 | 4.5 | 18.74 / 17.94 | 15.11 / 14.58 |
| `Text` | `Recap` 0.94 | 4.5 | 18.74 / 17.05 | 14.80 / 13.49 |
| `TextRecap` | `Recap` 0.95 | 4.5 | 15.62 / 14.47 | 12.57 / 11.67 |
| `Text` | `PhasePanel` 0.96 | 4.5 | 17.94 / 16.76 | 14.77 / 13.94 |
| `Text` | `Modal` 1 | 4.5 | 17.21 | 14.72 |
| `Text` | `Scrim` 0.8 | 4.5 | 20.43 / 15.09 | 15.91 / 11.43 |
| `Text` | `Scrim` 0.78 | 4.5 | 20.38 / 14.35 | 15.91 / 10.87 |
| `Text` | `Tray` 0.85 | 4.5 | 19.13 / 14.67 | 15.21 / 11.72 |
| `Text` | `PhaseCore` 1 | 4.5 | 19.00 | 14.72 |
| `Text` | `Badge` 0.9 | 4.5 | 18.33 / 15.27 | 14.84 / 12.51 |
| `Text` | `StripTile` 1 | 4.5 | 16.49 | 13.58 |
| `Text` | `Disc` 1 | 4.5 | 16.21 | 13.58 |
| `Text` | `ChipFill` 0.95 | 4.5 | 11.98 / 10.56 | 13.73 / 12.43 |
| `Text` | `SkipFill` 0.95 | 4.5 | 12.86 / 11.39 | 13.73 / 12.43 |
| `Text` | `ControlOn` 1 | 4.5 | 8.93 | 9.20 |
| `Text` | `LabelPlate` 0.88 | 4.5 | 19.55 / 16.26 | 15.91 / 13.59 |
| gold title #FFC940 | `TitleStrip` 1 | 4.5 | 11.34 | 12.66 |
| gold link number #FFC940 | `Callout` 1 | 4.5 | 12.46 | 12.66 |
| gold heading #FFC940 | `Drawer` 0.97 | 4.5 | 12.21 / 11.69 | 13.00 / 12.54 |
| gold turn row #FFC940 | `Heading` 1 | 4.5 | 9.98 | 11.68 |
| gold current row #FFC940 | `RowHere` 1 | 4.5 | 7.38 | 9.91 |
| gold AUTO #FFC940 | `Pane` 0.9 | 4.5 | 11.91 / 9.92 | 12.77 / 10.76 |
| cyan hands word #5FE1FF | `Pane` 0.9 | 4.5 | 11.93 / 9.94 | 12.78 / 10.78 |
| pale blue effect line #9FD8FF | `Callout` 1 | 4.5 | 12.52 | 12.71 |
| grey CHAIN hint #8A93A6 | `Callout` 1 | 4.5 | 6.20 | 6.30 |
| grey waiting #8A93A6 | `Raised` 1 | 4.5 | 5.20 | 5.81 |
| red negated #FF7070 | `Raised` 1 | 4.5 | 5.96 | 6.66 |
| green done #7BD88F | `Raised` 1 | 4.5 | 9.21 | 10.30 |
| tray header #CCD4E6 | `Tray` 0.85 | 4.5 | 12.87 / 9.87 | 13.51 / 10.41 |
| form card name #E1E5F2 | `Tray` 1 | 4.5 | 15.35 | 15.83 |
| form position word #9EABC4 | `Tray` 1 | 4.5 | 8.35 | 8.61 |
| grey not picked #8A93A6 | `ControlOff` 1 | 4.5 | 5.09 | 5.97 |
| form chip #E1E5F2 | `ControlOff` 1 | 4.5 | 12.48 | 14.64 |
| history owner #9AA3B5 | `Drawer` 0.97 | 4.5 | 7.39 / 7.07 | 7.87 / 7.59 |
| moments hint #BFC6D6 | `Modal` 1 | 4.5 | 10.05 | 11.35 |
| result quote #D9DEE6 | `Scrim` 0.8 | 4.5 | 15.12 / 11.17 | 15.54 / 11.17 |
| matchup style #BFC7D6 | `TitleStrip` 1 | 4.5 | 10.24 | 11.43 |
| your name #4FA3FF | `TitleStrip` 1 | 4.5 | 6.65 | 7.42 |
| their name #FF5A5A | `TitleStrip` 1 | 4.5 | 5.69 | 6.35 |
| recap title #8CC8FF | `Recap` 0.95 | 4.5 | 10.55 / 9.78 | 10.98 / 10.19 |
| form problem #FF8A8A | `Tray` 0.85 | 4.5 | 8.43 / 6.46 | 8.85 / 6.82 |
| phase keys, white @ 0.5 | `PhasePanel` 0.96 | 4.5 | 5.24 / 5.11 | 5.34 / 5.30 |
| recap earlier line, white @ 0.5 | `Recap` 0.95 | 4.5 | 5.30 / 5.19 | 5.34 / 5.28 |
| recap close, white @ 0.7 | `Recap` 0.95 | 4.5 | 9.42 / 8.97 | 9.65 / 9.24 |
| pile viewer hint, white @ 0.55 | `Scrim` 0.78 | 4.5 | 6.26 / 5.43 | 6.27 / 5.43 |
| Empty., white @ 0.6 | `Scrim` 0.78 | 4.5 | 7.33 / 6.16 | 7.37 / 6.16 |
| MATCHUP, white @ 0.45 | `TitleStrip` 1 | 4.5 | 4.47 **exempt** | 4.52 |
| you, blue #4FA3FF | `Ground` 1 | 3 | 6.84 | 8.02 |
| them, red #FF5A5A | `Ground` 1 | 3 | 5.85 | 6.86 |
| can act, gold #FFC940 | `Ground` 1 | 3 | 11.67 | 13.68 |
| you, Versus blue #4C8DFF | `Ground` 1 | 3 | 5.60 | 6.56 |
| phase ring, your turn #3D7FE0 | `Ground` 1 | 3 | 4.53 | 5.31 |
| phase ring, their turn #D2424A | `Ground` 1 | 3 | 3.94 | 4.62 |
| phase ring, can advance #7CC4FF | `Ground` 1 | 3 | 9.55 | 11.20 |
| your attack arrow #7FD3FF | `Ground` 1 | 3 | 10.80 | 12.66 |
| their attack arrow #FF6A5A | `Ground` 1 | 3 | 6.37 | 7.46 |
| changed #5FE1FF | `Ground` 1 | 3 | 11.69 | 13.70 |
| zone frame #8C96A8 | `Ground` 1 | 3 | 6.01 | 7.04 |
| extra zone frame #B899FF | `Ground` 1 | 3 | 7.71 | 9.04 |
| owner mark #4FA3FF | `Raised` 1 | 3 | 6.12 | 6.84 |
| owner mark #FF5A5A | `Raised` 1 | 3 | 5.24 | 5.86 |
| owner mark #4FA3FF | `Callout` 1 | 3 | 7.30 | 7.42 |
| owner mark #FF5A5A | `Callout` 1 | 3 | 6.25 | 6.35 |
| owner mark #4FA3FF | `Drawer` 1 | 3 | 7.16 | 7.60 |
| owner mark #FF5A5A | `Drawer` 1 | 3 | 6.13 | 6.51 |
| owner mark #4FA3FF | `Tray` 1 | 3 | 7.37 | 7.60 |
| owner mark #FF5A5A | `Tray` 1 | 3 | 6.31 | 6.51 |
| owner mark #4FA3FF | `PhaseCore` 1 | 3 | 7.25 | 7.42 |
| owner mark #D2424A | `PhaseCore` 1 | 3 | 4.18 | 4.27 |

Marks on the mat itself (arrows, zone frames) are not in the check: the mat can be any picture.

### Classic exemptions

The check lists exactly these and fails if one is missing, or if one starts to pass.

| Where | Role or mark | On | Classic | Min |
|---|---|---|---|---|
| Main Street | `Text` | `ImportChip` | 4.00 | 4.5 |
| Main Street | `TextQuiet` | `Locked` | 4.47 | 4.5 |
| Main Street | `TextDim` | `RowSelected` | 3.67 | 4.5 |
| Main Street | `BadStrong` | `Base` | 4.15 | 4.5 |
| Main Street | `BadStrong` | `RowA` | 3.42 | 4.5 |
| Main Street | `BadStrong` | `RowB` | 3.64 | 4.5 |
| Main Street | `BadStrong` | `RowSelected` | 2.60 | 4.5 |
| Main Street | `Focus` | `Panel` | 2.97 | 3 |
| Back Alley | `Text` | `Primary` | 4.36 | 4.5 |
| Back Alley | `Text` | `ImportChip` | 3.23 | 4.5 |
| Back Alley | `TextQuiet` | `Locked` | 4.27 | 4.5 |
| Back Alley | `TextQuiet` | `RowSelected` | 4.47 | 4.5 |
| Back Alley | `TextDim` | `RowSelected` | 3.53 | 4.5 |
| Back Alley | `TextDim` | `RowWon` | 4.23 | 4.5 |
| Back Alley | `TextDim` | `RowPlayable` | 4.17 | 4.5 |
| Back Alley | `Sign` | `RowSelected` | 4.27 | 4.5 |
| Back Alley | `BadStrong` | `RowA` | 3.87 | 4.5 |
| Back Alley | `BadStrong` | `RowB` | 4.08 | 4.5 |
| Back Alley | `BadStrong` | `RowSelected` | 2.99 | 4.5 |
| Board | `MATCHUP, white @ 0.45` | `TitleStrip` | 4.47 | 4.5 |

## 6. Flash tints

The flash fades from its peak alpha to 0. The Bold damage flash runs from 0.15 to 0.45; Gentle stops at 0.25.

| Tint | Palette | Alpha | Over #000000 | R/(R+G+B), sRGB | R/(R+G+B), linear light |
|---|---|---|---|---|---|
| DamageFlash #E61A1A | Classic | 0.15 | #220404 | 0.818 | 0.876 |
| DamageFlash #E61A1A | Classic | 0.25 | #390606 | 0.818 | 0.915 |
| DamageFlash #E61A1A | Classic | 0.45 | #670B0B | 0.818 | 0.951 |
| DamageFlash #ED5E5E | Ink black | 0.15 | #240E0E | 0.558 | 0.661 |
| DamageFlash #ED5E5E | Ink black | 0.25 | #3B1818 | 0.558 | 0.714 |
| DamageFlash #ED5E5E | Ink black | 0.45 | #6B2A2A | 0.558 | 0.757 |
| PlateHitFlash #FF3838 | Classic | 0.25 | #400E0E | 0.694 | 0.853 |
| PlateHitFlash #FF3838 | Classic | 0.5 | #801C1C | 0.694 | 0.902 |
| PlateHitFlash #FF6A6A | Ink black | 0.25 | #401B1B | 0.546 | 0.705 |
| PlateHitFlash #FF6A6A | Ink black | 0.5 | #803535 | 0.546 | 0.750 |
| HealFlash #4DFFD9 | both | 0.25 | #134036 | 0.140 | 0.069 |
| HealFlash #4DFFD9 | both | 0.5 | #26806C | 0.140 | 0.051 |
| final blow, white (literal) #FFFFFF | both | 0.25 | #404040 | 0.333 | 0.333 |
| final blow, white (literal) #FFFFFF | both | 0.45 | #737373 | 0.333 | 0.333 |
| PlateDangerPulse #FF1A1A | Classic | 0.12 | #1F0303 | 0.833 | 0.878 |
| PlateDangerPulse #FF1A1A | Classic | 0.32 | #520808 | 0.833 | 0.944 |
| PlateDangerPulse #FF6A6A | Ink black | 0.12 | #1F0D0D | 0.546 | 0.631 |
| PlateDangerPulse #FF6A6A | Ink black | 0.32 | #522222 | 0.546 | 0.724 |
| PlateHurtGlow #FF2626 | Classic | 0.45 | #731111 | 0.769 | 0.937 |
| PlateHurtGlow #FF6A6A | Ink black | 0.45 | #733030 | 0.546 | 0.745 |

- **`DamageFlash`** is today's red mixed 30% toward white. At 0.45 over black it is #6B2A2A. It is a little brighter than
  Classic (luminance 0.050 against 0.032).
- **Check in linear light** at alpha 0.45, the worst case. The spec's mutant can put the Classic colour back: it fails
  both counts.
- **There is no full-field heal flash** in the game, only the teal glow on the plate. `HealFlash` is that glow, unchanged.
- **The final blow** stays white at 0.45. It has no red, but it is the largest jump in light: #737373 from black. The
  limit of 3 flashes a second still covers it.
- **The three plate glows** sit on the seat frame, not on black. Their "over #000000" numbers are the worst case.
- **Not changed:** the red corner light at low life points (`BoardView.Panel.cs:424-429`) is part of the frame art.
- Flash colours are read when the flash starts, so a palette change needs no extra work.

## 7. The Colors row

In `SettingsScreen.Refresh` (`MenuScreens.cs`), after `PadSoundRows(soundFirst)` and before the Window row at line 1025.
It uses the same `Row(...)` call: 1700 x 94, name at (30, 8), help at (30, 50), value button at (1260, 19), 400 x 56.

| Part | Classic | Ink black |
|---|---|---|
| Label | Colors | Colors |
| Value | Classic | Ink black |
| Help | The game's own colors. | Black background for OLED screens; uses less light. Some screens keep classic colors for now. |

- **Steps:** click, A, Left and Right all switch between the two (`change` with no `back`).
- **The note** shows only on Ink black, where it is true. Remove it when every screen is covered.
- **During a duel,** if the board can't change at once, both help lines end "The duel on screen changes at the next duel."

**Swatches.** Two strips in the gap between the help text (ends at x 1130) and the button (starts at x 1260):

| | x | y | Size |
|---|---|---|---|
| Classic strip | 1140 | 20 | five 20 x 22 swatches, 2 apart: 108 x 22 |
| Ink black strip | 1140 | 52 | the same |

| Order | 1 ground | 2 panel | 3 text | 4 you | 5 them |
|---|---|---|---|---|---|
| Classic | #121620 | #1A1F2B | #FFFFFF | #4FA3FF | #FF5A5A |
| Ink black | #000000 | #0C0D10 | #E0E0E0 | #4FA3FF | #FF5A5A |

- Each swatch has a 1 px #5A606B edge inside it, in both palettes, so black shows on a near-black row.
- The current strip has a 2 px `Highlight` frame, 4 px outside it (116 x 30). The button's words say the same, so
  colour is not the only sign.
- Strips take no clicks and hold no `Text`: `DebugRowValue` reads the last `Text` in a row as its value.
- Swatch colours are read from both themes, never from `Current`.

**Settings' own colours.** They are literals, and most match no `UiTheme` role exactly. Mapping #0B0E15 to `Deep` would
move Classic pixels. Keep each Classic literal and choose the Ink black role:

| Literal | Where | Ink black role |
|---|---|---|
| `#0B0E15` | `MenuScreens.cs:870`, `889` (the fade texture: rebuild it) | `Deep` |
| `#1A2030` | `MenuScreens.cs:939`, `SettingsSound.cs:59` | `Panel` + `PanelEdge` |
| `#151A27` | `MenuScreens.cs:958` | `PanelDeep` + `PanelEdge` |
| `new Color(0.72f, 0.76f, 0.86f)` | `MenuScreens.cs:941`, `960`, `SettingsSound.cs:61` | `TextMuted` |
| `Color.white` (words) | `MenuScreens.cs:940`, `950`, `959`, `SettingsSound.cs:60`, `122` | `Text` |
| `#2A3245` | `SettingsSound.cs:85` (slider track) | `Inset` + `ControlEdge` |
| `#6878A0` | `MenuScreens.cs:1110` (sub-row rule) | `ControlEdge` |
| `#FFC940` | headings, slider fill | `Gold`, `Highlight` (same value) |

`SettingsSound.cs` is not in the spec's part A list. It draws rows on this screen, so it has to be.

## 8. Screens that stay navy

**Stay Classic in stage 1:** title screen, main menu, story scenes, Grading Desk, the map's frame, loading screen, Replays,
Tag Duel setup, Recipe Book, structure decks, and the free-duel board chooser.

| Seam | Looks broken? | Cheapest rule |
|---|---|---|
| **A navy screen with a few theme colours.** `Ui.BoxButton` and `UiHover` read `UiTheme.Current`, so near-black buttons land on navy panels. Recipe Book, Grading Desk, main menu | **Yes, the worst one** | Build an uncovered screen inside a Classic scope: `using (UiTheme.Hold(Palette.Classic))`. `Current` answers Classic until it closes. `UiHover` keeps the theme it was built with and skips palette changes for those buttons |
| **`Ui.Button` on navy screens** (Replays) | Yes, the same way | The same scope decides whether it takes `BoardTheme.Button` |
| **Decision dialogs over a black board** | Yes | Convert them in part B (section 4) |
| **Black top bar over a navy screen** | It would | Never mix: a bar takes the palette of the screen under it. No bar is shared between screens today, so the scope covers it |
| **The map's frame inside the covered Campaign screen** | A little: a navy border round the map on black | Draw a 1 px `PanelEdge` round it, so it reads as a picture frame |
| **Replays over the board** (black dim at 0.7, navy window) | No: a window over a dim | None |
| **Main menu to Settings, a story scene to Campaign** | No: full-screen cuts, never side by side | None |
| **Letterbox bars** | No: `Letterbox` copies each screen's own background | None. It follows the palette by itself |
| **Camera clear** (.08, .09, .12, equal to #14171F) | Navy could flash between screens | Set it to `BoardTheme.Current.Ground` on `Changed` |

`RecipeBookScreen.cs:61-62` and `StructureScreen.cs:34-35` use exactly `Base` and `Deep`'s Classic values. They are the
cheapest screens to convert next.

## 9. Open points for the owner

Recommendation first. The build can go ahead on the recommendation.

1. **Decision dialogs in stage 1.** Recommended: add `PromptDialogs.cs`, `PromptPanel.cs`, `TermHelp.cs`, `CardDetail.cs`'s
   backing and `Ui.Button` to part B. Otherwise the pane used most in a duel stays navy on black. Alternative: leave them for
   stage 2 and accept the seam.
2. **The number of board roles.** Recommended: 45 exact roles plus the three in section 3. Classic stays identical and
   the literals leave the code. Alternative: about 20 roles, with Classic's near-equal navies merged. That moves some Classic
   pixels by a few steps out of 255, which breaks "Classic changes no pixel".
3. **The mat in Ink black.** Recommended: leave it, as decided. The mat still fills most of the duel screen, so Ink black
   saves less light there than on the other screens. Alternative, later: a separate "Dim mat" switch.

## How to recompute

`/private/tmp/claude-501/s/117498721440/scratchpad/jak214-design/gen.py` (values, pairs, flashes), with `map.py` (the board
map), `lits.py` (the literal count) and `calc0.py` (luminance) beside it. It is a scratch folder and may be cleared.
