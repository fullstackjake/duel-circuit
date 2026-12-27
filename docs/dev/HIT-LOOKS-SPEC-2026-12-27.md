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
