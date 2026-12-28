# Hit-effect looks (JAK-192), 2026-12-27

Three look fixes left open when the hit effects (JAK-98, `BOARD-REDESIGN` stage 5) merged. All three were decided by
the owner on 2026-12-27. Read first: the JAK-98 spec in `docs/dev/` (the hit-effects stage: its HE-3 size table,
S1-2b, HE-10 and HE-18 rows), `BoardFx.cs`, the board check's HE- and FB- rows, and JAK-187's fix (the FINAL BLOW
strips clearing the name plates).

## What the player gets

1. **The big damage number no longer covers the character's face.** Decided (owner, 2026-12-27): it is born lower on
   the portrait plate (plate y about 175 to 180) and its largest size is capped near 84 (was 110; smallest stays 44).
   The size still grows with the damage; HE-3's table and S1-2b get the new values. At 3000 damage the number must
   leave the face readable: state the rule the check measures (for example: the number's box does not overlap the
   upper part of the portrait where the face sits, at 1280x720 and 1920x1080) and measure it.
2. **FINAL BLOW is one horizontal banner.** Decided (owner, 2026-12-27): it replaces the two side strips. It must not
   cover the name plates (JAK-187 stays true), either Banished pile, the turn/phase badge, or, in the developer
   layout, Deck, GY and Extra. It keeps the strips' colours, timing, reduced-motion and Gentle behaviour. Choose the
   place and size from the board's real geometry and say what you chose; if no horizontal place clears everything at
   both window sizes, stop and report the measurements instead of guessing.
3. **The "-600 ATK" label no longer sits over the returning attacker's card name** after the lethal hit (seen on the
   Gentle and Reduced final-blow shots). Decided (owner, 2026-12-27): fix it in this change. Move the label or hold
   it back until the card has landed; the name must be readable in every motion setting.

Also (check only): the `finalblow-stop` effect shot is taken late because the "defeat" shot is queued before it in
`FxShots`. Queue it in order.

## Files

`unity/Assets/Scripts/BoardFx*.cs`, the board view files that place the damage number, the banner and the ATK label,
the board check and its mutants (`DuelController.BoardCheck*.cs` or wherever the HE-/FB- rows live), `FxShots`, and
the JAK-98 spec's tables plus `docs/DEVELOPING.md` where they list these rows. Nothing else. `DuelController.cs` is
being edited by another agent on another branch: do not touch it.

## Verification

- `-boardcheck` with `-boardrows "HE-,FB-"`: 0 FAIL. Rows HE-3, HE-10, HE-18 (and any other row that encoded the old
  place or size) are rewritten to the new truth, each with a `-boardmutant` that fails only its own row: one that puts
  the number back over the face, one that restores a strip over a Banished pile, one that leaves the ATK label over
  the name.
- The full `-boardcheck` once: 0 FAIL. `--board-words-test` passes.
- New effect shots at 1280x720 and 1920x1080, normal, Reduced and Gentle; look at every one. Shots can show the
  owner's private card pictures: never put one in a doc or ticket; describe in words.

## Owner decisions

All three are decided (above). Default taken without asking: the number's smallest size stays 44.

## As built (JAK-192 and its fix round)

1. **The number.** Born centred at plate (196, 180); sizes `round(44 + 40 x W)`, 44 to 84 (3000: 78). The rule HE-3
   measures: the number's drawn box (glyphs, outline, shadow) stays out of the face zone, plate x 20-380, y 4-135, at
   the pop's peak (1.2) and at rest, at 1920x1080, 1280x720 and 1280x800 in both layouts. A 3000 number clears it by
   5.4-6.0 units at its peak and 12.0-12.5 at rest.
   - With a title worn, the number is born on the title's strip and covers most of it while big. By decision it is
     not moved for the title. HE-3 measures the overlap; the hit-effects spec, 3.3, has the numbers.
   - The number's foot crosses the portrait's slanted divider (plate (16, 207) to (345, 231)): at 3000 by about 2
     units at rest and 10-11 at the peak, at 4000 and above by up to 6 at rest and 15 at the peak. The allowed fixes
     (a slightly smaller peak, a move of 2-4) cannot clear both the divider and the face zone. HE-3 reports it without
     failing; it is open for the owner (hit-effects spec, owner decision 13).
2. **The banner.** One horizontal band, 900 x 70, centred on the field's centre line. Its clearance in px:

   | Window | Banished piles | Turn ring | Plates (play) | Developer layout: GY | Developer layout: Deck, Extra |
   |---|---|---|---|---|---|
   | 1920x1080 | 42-43 | 52 | 108 | 42-43 | 182-183 |
   | 1280x720 | 28-29 | 35 | 69-72 | 28-29 | 121-122 |

   It fades in over the first 0.1 of its time, holds, and fades out over 0.5 to 0.6. FINISHED (unchanged) starts at
   0.6, so the two never show together. HE-10 measures this on every frame, in Bold, Gentle and Reduced: the bar is
   last seen about 25 ms before FINISHED is first drawn. The banner's time (H x s) still ends at 1.0; HE-7 and HE-12
   time that.
   - On a lethal direct attack, the band's first frame removes a DIRECT ATTACK still showing (second fix round). In
     Bold it has already faded by then; in Gentle and Reduced its fade used to run under the yellow band, readable
     through it. HE-10 measures every frame in all three looks: DIRECT ATTACK is last drawn one frame (8 to 17 ms)
     before the bar.
3. **The stat label** ("-600 ATK") sits on its card's picture: between the name bar and the stat line (the Large plate
   over the face's text box), at the picture's centre.
   - It is placed on every frame just before the canvases draw, so it rides the card through its lunge, stop and
     return.
   - It turns with the card's face, half-turned where it would read upside down: upright on the opponent's cards,
     along the long side on a sideways card (as its name reads), leaning with an attacker.
   - It fits inside the picture: shrunk to the picture's width and to its row's height (ATK over DEF when both change,
     in two rows), never below 9 px on screen (`BoardFx.LabelFloorPx`). It uses the condensed bold face. At 1280x720
     the smallest measured are 11.1 px (two rows) and 11.5 px ("+2500 ATK", developer layout): the floor is not
     reached and nothing spills. A value long enough to hit the floor (5 digits) would spill past the picture's
     sides; HE-18 reports it.
   - Its edge is a near-opaque dark outline, so it reads over the impact's white glow and the final blow's flash
     (Bold: about 400 ms of white behind it on a lethal direct attack, so a fix, not a 1 or 2 frame wash).
   - It is drawn on the effects' own top layer, so DIRECT ATTACK, the banner and FINISHED never cover it. On the
     centre line (an Extra Monster Zone card under the banner), no position alone could keep it clear.
   - If its card's view goes away, or another card is summoned into its zone (a different card code), it stays where
     it was last drawn.
   - Why there: the picture is the only part of the card that is neither its name nor its stats. A place above the
     card meets DIRECT ATTACK and the banner on the centre line and the opponent's row above it.
4. **The shots' order.** The game raises `finalblow-stop` before `defeat`, and `-fxshots` takes them in that order.

Second fix round's mutants: `hedirectover` (HE-10's DIRECT ATTACK line), `helabelhome` and `helabelunder` (HE-18's
riding and draw-order lines).

New mutants: `hepeak` (HE-3's face-zone line), `hefinishedover` (HE-10's hand-over), `hestoplate` (HE-15's order),
besides `heface`, `hebannerover` and `heatkname`. `heface` is kept: it guards the birth point. HE-3's birth-point line
catches it before the face-zone line.
