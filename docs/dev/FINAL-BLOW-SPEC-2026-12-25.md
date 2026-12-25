# Final blow: the plate shatters (JAK-23, 2026-12-25)

When a hit takes a duelist's LP to 0, their portrait plate breaks like glass. A shockwave starts where the hit lands.
Cracks run out from it, the portrait and the frame lose their colour, glass chips fall, and a DEFEATED tag takes the
last damage chip's place. The broken glass and the grey portrait stay until the duel resets. The owner approved it,
DEFEATED tag included.

This builds on JAK-163's neon frames (`docs/dev/DUEL-FRAMES-SPEC-2026-12-24.md`), which are finished but not merged.
Every `file:line` below is in the JAK-163 worktree (`YgoCampaign-jak163`, branch `jak-163-duel-frames`, at c2caf5c:
JAK-163's commit 72aa3f1 with main 88eabbf merged in) unless it says "main".

**The design** is in `build/jak23-design/` (outside the repository, not committed): `Unity-notes.md`,
`Duel-Circuit-handoff.md`, `fracture.js` (the animation reference), `Shatter.png`, `Reduced.png`, `Comparison.png`,
`Broken-glass.png` and `Final-Blow.mp4`. Only `Broken-glass.png` becomes a game asset. The video was not read.

## Terms

- **Contact**: the moment the lethal hit's damage number is born on the plate. In code, the `AtTime` callback in
  `BoardFx.LifePoints` that calls `BoardView.StartHit` (`BoardFx.cs:1829`). The effect's clock starts here.
- **Lethal hit**: a `Damage` event that is the last LP event (Damage, Cost or Recover) for its seat in its batch, when
  that seat's LP on the board is 0 or less (exact rule in "Triggers").
- **Transient**: the moving part (shockwave, crack reveal, colour drain, chips, the tag fading in). Lasts 2.05 s x scale.
- **Still state**: what stays until reset: the whole broken glass, grey portrait and frames, LP 0, the DEFEATED tag.
- **Scale** (`s`): how the effect's times stretch with the duel's speed: `s = max(Tempo, 0.43)`, read at contact.
  `Tempo` is `BoardFx.Tempo` (`BoardFx.cs:29`, set by `DuelController.UpdateControls`, `DuelController.cs:7426`:
  1 up to 4 events a second, `4 / (speed + 2.5)` above, 0 at 60). The floor 0.43 is the final blow banner's own
  (`Mathf.Max(1.4f * Tempo, 0.6f)`, `BoardFx.cs:1276`).
- **Look**: which version plays, chosen at contact: **Reduced** when `FxSettings.ReducedMotion`; else **Gentle** when
  `BoardDisplay.GentleHits`; else **Bold**.
- **Plate units**: `plate.js`/`fracture.js` coordinates, top-left origin, 400 x 400. `BoardView.L(x, y)` converts them
  (`BoardView.Panel.cs:50`).

## What exists today (checked in code)

1. **Bold and Gentle already exist as a setting.** Settings > Board display > Custom has "Hit effects: Bold / Gentle"
   (`MenuScreens.cs:960`, key `boardGentleHits`, `BoardDisplay.cs:48`). `BoardDisplay.GentleHits` is true for Gentle and
   always under Reduced motion (`BoardDisplay.cs:58`). Today Gentle only drops the hit's board shake and screen flash
   (`BoardFx.cs:1831-1833`, `1295-1297`; `BOARD-STAGE3-SPEC-2026-12-19.md:225-227`). JAK-98 designs the rest of both
   (`BOARD-STAGE3-SPEC:333-334`). This ticket reads that switch; it adds no setting.
2. **Reduced motion** is `FxSettings.ReducedMotion` (saved key `fxReducedMotion`), with a launch override
   `-reducedmotion` (`FxSettings.cs:18-21`, `DuelController.cs:846`). The panels hold still under it (`PanelCalm`,
   `BoardView.Panel.cs:131`).
3. **Defeat today** (JAK-163): when `_lpTarget <= 0 && _lpShown <= 0.5` (`BoardView.Panel.cs:1224`), `DrawPanel` shows a
   `Crack` object (five white strokes, built at `BoardView.Panel.cs:538-543`, drawn **above** the words) and draws the
   portrait with `UiSaturation.For(0)` and a 0.55 tint (`:1226-1231`, `DefeatDim` `:1235`). Only a character portrait
   greys: your poster, the emblem and a tag partner's badge keep their colour (the code only touches `_portraitBase`,
   which is null for them, `BoardView.cs:121-136`). The frames keep their colour. Mutant `colourdefeat` breaks row F-9.
4. **The LP roll starts at the redraw, not at the hit.** `SetLifePoints` starts the roll and the plate's jolt when
   `Render` runs (`BoardView.cs:3048-3073`), before `Fx.Play` (`DuelController.cs:3284-3287`). The roll runs at
   `max(400, change / LifePointRollTime)` LP a second (`BoardView.cs:3061`), with `LifePointRollTime = 0.7 x Tempo`
   (`DuelController.cs:7434`): about 0.7 x Tempo for big hits, longer for small ones. At 60 events a second the roll
   time is 0 and LP snaps at the redraw (`BoardView.cs:3058`). The jolt starts at 0.4 to 1.0 and decays at 2.2 a
   second, so it lasts 0.18 to 0.45 s (`BoardView.cs:3065`, `3123-3131`). Moving these is JAK-98's
   (`BOARD-STAGE1-SPEC-2026-12-17.md:282-284`, decided). `-boardcheck` runs at speed index 5, 16 events a second
   (`DuelController.cs:5000`): Tempo 0.216 and a roll time of 0.151 s, not the game's 0.7 s at normal speed.
5. **The final blow banner fires per Damage event, not per defeat.** `BoardFx.LifePoints` tests the batch-end LP
   (`_board.LifePoints(e.Player) <= 0`, `BoardFx.cs:1834`; `BoardView.cs:747`), so a lethal batch with two Damage
   events for one seat plays "FINAL BLOW!" twice. `Started?.Invoke("finalblow")` runs at `Play` time, not at contact
   (`BoardFx.cs:1277`).
6. **The hurt face is a chance, not a rule.** `Reactions.Read` gives the hit player "hit" 60% of the time for 1500 or
   more, with a 6 s cooldown (`Reactions.cs:66-90`), only for roster characters and never at Tempo 0
   (`DuelController.cs:7413-7422`). `ReactLater` swaps the texture in the same rect (`BoardView.cs:517-531`), and
   `UpdateMood` puts the resting face back after 2.8 s; at 0 LP the resting face is the normal one (`BoardView.cs:680-718`,
   `danger` needs LP above 0). Main (dbe334a) has `_hurt` art for 21 characters; all 21 match their base picture's size
   (checked with `sips`). The JAK-163 worktree has only `vera_hurt.png`. `Portraits.Get` reads from disk on first use
   (`Portraits.cs:62-72`).
7. **The result screen does not wait on animations.** `AnnounceResult` runs right after the engine step, before the
   redraw and `Fx.Play` (`DuelController.cs:3282-3283`); results show 2 s later on a realtime coroutine
   (`DuelController.Results.cs:32-41`). Once the runner is finished, the duel loop stops (`DuelController.cs:3237`), so
   `Fx.Busy` holds nothing after a lethal batch.

## 1. What the player sees

All times are seconds from contact at scale 1. Multiply every time by `s`. The game adds no lead-in and never delays
the result screen or the duel.

### Bold (the default: Hit effects is Bold unless the player chose Gentle)

| Seconds | What changes | Changed from the design? |
|---|---|---|
| 0 | The portrait swaps to the hurt face when there is `_hurt` art, in the same rect (head registered). No face shake from now until reset. A shockwave ring and a white star flare start at plate (288, 176); a hot glow sits under them | The design's pre-contact streak (t < 0) is dropped: the game starts at contact and adds no lead-in |
| ≤ 0 to about 0.70 | LP rolls to 0 and the white trail drains after it | The game's roll starts at the redraw (fact 4), so it may already be under way at contact. Not moved here (JAK-98) |
| ≤ 0 to 0.18-0.45 | The plate jolts | It is the existing hit jolt (fact 4), which starts at the redraw. No second jolt is added |
| 0.045 to 0.55 | The cracks appear outward from (288, 176), nearest first (0.045 + 0.00125 x distance in plate units). Freshly revealed cracks glow white for 0.23 s, then cool | Drawn as a reveal of `Broken-glass.png` (section 4), so each crack's order is by distance, without fracture.js's per-spoke jitter (0 to 0.042 s) |
| 0 to 0.57 | The ring grows from radius 14 to 257 and fades out by 0.57 (fracture.js `shock`: `ease(t / .57)`); the star flare and hot glow (alpha 0.89) fade by 0.50 | As designed |
| 0 to 0.51 | A soft hot light of radius 161 at (288, 176), alpha 0.24, fading by 0.51 | As designed (fracture.js `drawDuelist`) |
| 0.05 to 0.66 | A faint flare (radius 43, alpha 0.086, the side's light) sweeps along the seam from (345, 228) to (19, 199) | As designed |
| 0.07 to 2.05 | 102 glass chips fly out with drag, gravity and spin in depth, and fade; 156 spark streaks (no chips' fill) fly out and fade. Chips over the readout fade; sparks skip it | As designed (fracture.js `debris`, `dust`, same seed) |
| about 0.11 to 0.43 | The small breaks in the rails show | Baked into the PNG, so revealed by distance with the cracks (the ten breaks lie 53 to 312 units from the impact). The design times them 0.38 to 0.75 |
| 0.32 to 1.04 | The portrait, both frame layers and the partner badge lose their colour (smooth step). The portrait ends at saturation 0 and brightness 0.55, the frames at 0 and 0.73. Words stay as they are | Portrait brightness 0.55 is JAK-163's approved value (`BoardView.Panel.cs:1235`), not the design's 0.73. The design keeps some colour (0.24) in the readout's rails; the game greys the whole front frame |
| 0.70 to 0.90 | The big damage number fades out where it stands instead of shrinking into the chip | New: the design shows the amount until 0.72; the game's number has its own clock (`HitHold`, `HitEnd`, `BoardView.Panel.cs:733`, x Tempo) |
| 0.72 to 0.98 | DEFEATED fades in where the chip sits. The chip never shows for this hit | As designed |
| 2.05 | The last chips have gone. Still state from here | As designed |

### Gentle (Hit effects is Gentle)

Same as Bold except:

| Seconds | What changes |
|---|---|
| ≤ 0 | No board shake and no screen flash (already true for Gentle, `BoardFx.cs:1295-1297`). No plate jolt for the lethal hit: `ArmFinalBlow` (at `Play` time, the same frame as the redraw that started it) cancels that plate's jolt movement; its red `HitGlow` flash stays. Other hits keep today's jolt in Gentle (JAK-98's) |
| 0 to 0.57 | A smaller ring: radius 14 to 132, at 0.36 of Bold's alpha; the star flare 48 instead of 166, the hot glow at alpha 0.22 (Bold 0.89) |
| 0.07 to 2.05 | Every fourth chip only (26), a third of Bold's travel and size; no sparks |

Cracks, the 161-unit light, the seam flare, colour drain, number fade and the tag are Bold's.

### Reduced motion

| Seconds | What changes | Changed from the design? |
|---|---|---|
| 0 | The hurt face (when there is art), the whole broken glass, the portrait and frames grey, LP shown 0 and the bar empty, all at once. No ring, flare, glow, chips, jolt, fade or pulse | LP is snapped to 0 at contact (the roll would otherwise travel for 0.7 s) |
| 0 to 0.90 x Tempo | The damage number shows, still (as Reduced motion shows every hit today) | New: the design shows DEFEATED at once. The game keeps one number per hit (JAK-94) and row S3-10, which requires the same number in Bold, Gentle and Reduced motion (`DuelController.BoardCheck.Stage3c.cs:851-854`) |
| 0.90 x Tempo | The number goes; DEFEATED appears at once (no fade) in the chip's place | Moved from 0 to here so the number and the tag never overlap |

### The still state (every look, and every way of reaching LP 0)

- `Broken-glass.png` drawn whole on the plate, with the plain UI material.
- Portrait (character, poster, emblem or "?"), mood light, both frame layers and the tag partner's face at saturation 0;
  portrait brightness 0.55, frames and partner 0.73.
- The hurt face when the character has `_hurt` art, else their normal face. It stays through reactions and mood.
- LP "0" in JAK-163's grey; "LP" tag grey; the bar empty.
- DEFEATED in the chip's place; the change chip hidden.
- On a defeated plate: no turn badge, glint, seam line, active light or corner flares.
- The name, the deck, the title and the partner's name drawn as before, above the glass.

### The DEFEATED tag (plate units, from `fracture.js` `deadLabel`)

| Part | Where | Look |
|---|---|---|
| Back | polygon (188, 284), (354, 284), (340, 316), (174, 316) | `#1C293E` |
| Edge | (178, 315) to (191, 284) to (353, 284) | 1 unit, `#7A94B4` |
| Slashes | (197, 289), (203, 289), (193, 311), (187, 311) and the same 11 to the right | `#FF5567` |
| Word | "DEFEATED", centred at x 273, baseline 309 | Barlow Condensed Bold 26, `#EDF3FF`, via `PlateSize(26)` (26 in both layouts: the floor is 24) |
| Seam | (73, 334) ... (330, 331), fracture.js's polyline | 1 unit, `#8198B7` at 0.27, over the empty bar |

The tag sits inside the foreground's face (`Foreground`, `BoardView.Panel.cs:69-70`: at y 284 to 316 its right edge is
x 369). The number at 0 LP is always "0", so the tag's place is fixed; it does not follow the chip's x.

## 2. Triggers and state

### The trigger

In `BoardFx.Play` (`BoardFx.cs:192`), after the Tempo-0 return (`BoardFx.cs:201-229`: nothing is armed when
fast-forwarding) and before the event loop, compute for each seat `FinalBlowTiming.LethalIndex(events, seat)`: the
index of the last Damage, Cost or Recover event with `Amount > 0` for that seat if it is a Damage, else -1. Events
with `Amount <= 0` are skipped, as `LifePoints` (`BoardFx.cs:1816`) and `LandHitsNow` (`BoardView.Panel.cs:834`)
skip them. In the `Damage` case, an event is lethal when its index equals its seat's lethal index **and**
`_board.LifePoints(seat) <= 0`. Then `BoardFx.LifePoints` (`BoardFx.cs:1814`):

1. at `Play` time, calls `_board.ArmFinalBlow(seat)`;
2. inside the existing `AtTime(delay, ...)` callback, after `StartHit`, calls `_board.FinalBlowContact(seat, Tempo)`
   and raises `Started?.Invoke("defeat")`;
3. plays `FinalBlow` only for the lethal event (owner decision 4), not for every Damage event at batch-end LP 0.

`LifePoints`'s return value (the batch's hold) does not change. Nothing new calls `Hold`.

### Per-seat state (`DefeatPhase`)

| From | Event | To |
|---|---|---|
| None | `ArmFinalBlow` | Pending: the still state is held off (so LP shown reaching 0 before contact doesn't grey the plate early) |
| Pending, Shattering or Still | `ArmFinalBlow` | ignored (Still stays Still: no second shatter) |
| None or Pending | `FinalBlowContact` | Shattering (Bold or Gentle) or Still (Reduced, tag waiting for the number's end). Raises `FinalBlowLanded(seat)` once |
| Still entered this frame with no contact | `FinalBlowContact` | Shattering (a check that renders with a roll time of 0) |
| Still entered earlier | `FinalBlowContact` | ignored (no second shatter) |
| None | `DrawPanel` sees `_lpTarget <= 0 && _lpShown <= 0.5` | Still, tag shown at once |
| Shattering | 2.05 x s after contact | Still |
| Pending or Shattering | `Fx.Clear` (via `DropHitsInFlight`, `BoardView.Panel.cs:701`) | None, then `DrawLifePoints` decides again (Still at once if LP is 0) |
| any | `SetPlayers` (`BoardView.cs:2110`: new duel, rematch, replay start, replay jump) | None, everything off |
| any | `SetLifePoints` raises `_lpTarget` from 0 or less to above 0 (a reset, a jump back) | None, everything off |
| Pending or Shattering | `DrawPanel` with `_lpTarget > 0` (a deferred `Render`: the target has not dropped yet) | unchanged: the shatter keeps running |
| None or Still | `DrawPanel` with `_lpTarget > 0` | None, everything off (as above; this is the safety net) |

### Every case

| Case | What the code does | Result |
|---|---|---|
| Battle or effect damage to 0 | One lethal Damage event | Transient, then still |
| Two Damage events to 0 in one batch (burn, then more) | Only the last LP event can be lethal | One transient, at the last hit; one final blow banner |
| A Damage that leaves LP above 0, then a Cost pays it to 0, in one batch | The seat's last LP event is a Cost: not lethal (decisions 2 and 4) | Still state when LP shown reaches 0; no FINAL BLOW banner, no transient (before this ticket the batch played FINAL BLOW once) |
| LP paid to 0 as a cost | Last LP event is a Cost: not lethal | Still state when LP shown reaches 0; no transient, no contact event |
| LP set to 0 by an effect | `MSG_LPUPDATE` gives no `DuelEvent` (`DuelEvents.cs:135-140`; `BoardState.cs:126-131`) | Still state when LP shown reaches 0; no transient |
| A Damage that leaves LP above 0, then an LP set to 0 in the same batch | The Damage is the seat's last LP event and the batch-end LP is 0, so it counts as lethal (the board can't tell the two apart) | Transient at that Damage's number, then still. Accepted: the plate breaks on the last hit the player saw |
| Both reach 0 in one batch (a draw, Winner 2, `BoardState.cs:133`) | Each seat has its own lethal index; each lethal event returns `0.55 x T + max(1.4 x T, 0.6)` (`BoardFx.cs:1274-1276`, `1834`) | Two transients, each at its own hit: seat 1's contact comes 1.95 s after seat 0's at Tempo 1. Two FINAL BLOW banners, one per defeated seat |
| Surrender (`Concede`, `DuelController.cs:162`; a replay's concession, `:3249-3253`) | No LP change | Nothing |
| Deck-out, Yata-lock (`DuelRunner.ReasonYataLock`), a special win | LP above 0 | Nothing |
| Turn cap (`DuelRunner.ReasonTurnCap`, `DuelRunner.cs:120`) | LP above 0 | Nothing |
| Time-outs | None found (grep for time limits in `DuelController.cs` and `DuelRunner.cs`) | Nothing |
| Fast-forward (Tempo 0, 60 events a second) | `LifePointRollTime` is 0, so `SetLifePoints` snaps LP shown to 0 inside `Render` (`BoardView.cs:3058`) and `DrawPanel` enters Still there, before `Play`. `Play` then returns before the loop (`BoardFx.cs:201-229`); `LandHitsNow` (`BoardView.Panel.cs:825`) lands the hit, but the chip is hidden in Still | No transient, no contact. The chip never shows "-N" for the final blow: DEFEATED is there from the redraw |
| Faster speeds (Tempo 0 to 1) | `s = max(Tempo, 0.43)` | Transient, shorter |
| Skip to my turn (`DuelController.Skip.cs:43-110`) | No `Play`; `ShowBoardNow` clears and redraws | Still state |
| Replay watched | Same events as live | Transient, as live |
| Seek or jump into a finished duel (`WatchReplay(replay, tick)`, `DuelController.cs:2930`; `ShowJumped`, `:3088`) | `SetPlayers` resets, LP snaps to 0 | Still at once, tag shown, no transient |
| Next turn in a replay (`SkipToNextTurn`, `:3131`) | `Fx.Clear`, redraw | Still state if it ends at 0 |
| Rewind (a replay jump backward) | `WatchReplay` calls `SetPlayers` (`:2970`) | Reset; plays again when the replay reaches the hit |
| A jump while the transient runs | `Fx.Clear` | Transient stops on that frame; still state if LP is 0 |
| Rematch, new duel, title attract duel | `NewDuel` then `SetPlayers` | Reset |
| Results screen | Independent 2 s timer (fact 7) | Not delayed; it covers the board as before. At slow tempos or with two transients it can cover the end of the shatter; the still state is applied under it all the same (owner decision 7) |
| A card held down at the redraw (`Render` deferred, `BoardView.cs:2210-2216`) | `Play` still runs on `_lastBoard`; the later `Render` lowers `_lpTarget` | Pending or Shattering is kept through the deferred draws (state table); the transient runs while LP shown waits for release. Accepted (rare) |

### Determinism

The effect reads only presentation state (LP shown, the board snapshot `BoardFx` already reads). Its random numbers
come from its own LCG, seeded with fracture.js's constant 9193, run once when the plates are built. It never touches
`UnityEngine.Random`, `System.Random` instances of the duel, the response log or the message queue. It adds no hold.
Both plates use the same seed (the same chips, unmirrored, as `Broken-glass.png` serves either team).

### The sound hook (for JAK-180)

```csharp
/// <summary>A lethal hit has landed on <c>seat</c>'s plate (contact). Raised once per seat per playthrough, in every look,
/// never for a still state reached without a hit (a cost, a jump, fast-forward).</summary>
public event Action<int>? FinalBlowLanded;   // BoardView
```

No sound calls are added. JAK-180 subscribes to play `final_shatter` and cut the music.

## 3. Layers

The plate's children after this ticket, back to front (JAK-163's list, `DUEL-FRAMES-SPEC` "Layer tree"; new rows in
bold):

| # | Child | Notes |
|---|---|---|
| **0** | **`GlassChipsBack`** | Own canvas and a `RectMask2D` exactly the plate's 400 x 400, like `ShatterClip`. Child `GlassChips` (Back): the chips whose depth is behind the plate (fracture.js `behind`). Inactive outside Bold/Gentle transients |
| 1 | `FrameRear` | Gets the driven saturation material (below) |
| 2 | `ActiveGlow` | Off on a defeated plate |
| 3 | `PortraitClip` / `Portrait` | `SetPortrait` clears `Portrait`'s children (`BoardView.cs:119`). Nothing new lives inside it |
| 4 | `HitGlow` | Unchanged |
| 5 | `Partner` | The badge (accent ring and face) stays here, under the glass, and greys with the plate. Its `Name` child (`BoardView.Panel.cs:391`) moves out: see row 10 |
| 6 | `FrameFront` | Driven saturation material |
| 7 | `Foreground` | Unchanged |
| 8 | `SeamLine`, `Glint`, `FlareTop`, `FlareFoot` | Off on a defeated plate (flares fade with the colour drain) |
| 9 | `LowGlow` | Off at 0 already (`_lpTarget > 0` required) |
| **9a** | **`Glass`** | RawImage, `broken-glass` texture, 400 x 400 at (0, 0), the whole texture, not mirrored. Reveal material while shattering, plain UI material when still. Child **`Fallback`**: the old `Crack` strokes, shown instead when the texture is missing |
| **9b** | **`ShatterClip`** | A `RectMask2D` exactly the plate's 400 x 400 (constrains the glow and the chips to the plate). Inactive outside transients. Own canvas. Children: **`Shock`** (ring, flare, hot glow; UiAdditive), **`GlassChips`** (front chips; UI default), **`GlassDust`** (sparks; UiAdditive) |
| 10 | `Name`, `TurnTag`, `LPTag`, `LP`, `Change`, **`DefeatTag`**, **`PartnerName`** | `DefeatTag` right after `Change`; a `CanvasGroup` for its fade; made inactive when hidden (not alpha 0), so `DebugPanelWords` and the dump skip it. `PartnerName` is the partner's name, re-parented from `Partner/Name` to the plate at the same place (plate units: badge at (328, 178) plus the old offset), with the same text, outline and `FitPartnerName`; `SetPartner` turns it on and off with the badge |
| 11 | `Segment0`-`Segment7`, **`DefeatSeam`**, `DeckIcon`, `Deck` | `DefeatSeam` right after `Segment7` |
| 12 | `TitleRoot` | `Crack` is gone from here (it drew over the words) |
| last | `LpHit{p}` | The big numbers, added at `StartHit` (`BoardView.Panel.cs:786-787`) |

- Every new graphic has `raycastTarget = false`. No new `GraphicRaycaster`. The plate's `CanvasGroup` already blocks
  no raycasts (`BoardView.Panel.cs:361-363`).
- New canvases use `OwnCanvas` (`BoardView.Panel.cs:267`): no sorting override (row F-8b checks every canvas in the plate).
- The plate canvas adds `AdditionalCanvasShaderChannels.TexCoord1` to what it copies from the root (`BoardView.Panel.cs:360`), for the
  driven saturation.
- Names avoid "Glow"/"Glint" except where the layer animates every frame (`DebugDump` skips those, JAK-163 note).
  `Shock`, `GlassChips` and `GlassDust` are inactive on a still board, so the dump is stable.
- **Developer layout.** The plate is scaled 0.6 (`BoardView.cs:1500-1503`). Everything above is a child, so it scales.
  The tag's 26 is above the floor 24 (`ApplyPanelFloor`); at 1080 it draws at 15.6. The `RectMask2D` clips in plate
  space, so the chips stay on the smaller plate.

### The driven saturation (how the colour drains without new materials per frame)

`UiSaturation.For(k)` caches one material per hundredth (`PanelEffects.cs:110-132`). Swapping materials every frame on
the masked portrait would make Unity build a new stencil copy each time (allocations). Instead:

- `UiSaturation.shader` gains `_VertexLevels` (0 by default: today's behaviour). At 1, saturation is `uv1.x` and
  brightness `uv1.y`, per vertex: `c.rgb = lerp(grey, c.rgb, uv1.x) * uv1.y` before the tint.
- `UiSaturation.Driven` is one shared material with `_VertexLevels = 1`.
- `UiSaturationLevel : BaseMeshEffect` writes `(Saturation, Brightness)` into `uv1` (zero allocations: a static vertex
  list, as `UiGradient`, `PanelEffects.cs:15`).
- `SetPortrait` and `SetPartner` put `Driven` and a `UiSaturationLevel` (1, 1) on every `Graphic` they create in the
  portrait container and the partner badge (its accent ring `BoardView.Panel.cs:385` and its face); `BuildPanels` does
  the same for `FrameRear` and `FrameFront`, and for their plain fallbacks (`BoardView.Panel.cs:227`, `243`) and `Glass/Fallback`'s
  strokes (white already; levels set so every fallback follows the same rule). At (1, 1) the
  shader's result equals UI/Default's. The material never changes after that, so the stencil copy is made once.
- The drain sets the levels each frame (quantised to 1/64, so unchanged frames dirty nothing).
- Shader missing (`Driven` null): today's fallback, the 0.42/0.42/0.46 tint on the portrait only (`:1230`).
  `colourdefeat` keeps its meaning (the old dark tint, no saturation), so F-9 still fails under it.

## 4. How the cracks are drawn

| | A: port fracture.js's seeded paths to a mesh | B: radial reveal over `Broken-glass.png` (recommended) |
|---|---|---|
| Work | Port `buildGlass`, `paneCracks`, `sever`; a stroke mesh with three passes per segment (shadow, halo, core), facets and hub fills; per-segment reveal | One shader (`UiGlassReveal`), one float per frame |
| Per frame | Rebuild ~1,000 segments' quads (3 passes) for 1.3 s, or bake reveal times into vertices and animate in a shader | `material.SetFloat("_T", t)`; no mesh rebuild |
| Look | Exact to the reference, including per-spoke jitter and per-break timing | Same cracks (the PNG is the settled frame); order by distance only; glow approximated |
| Still state | The mesh would have to equal the PNG pixel for pixel, or swap with a visible pop | The same texture with the plain material: no pop by construction |
| Risk | Two sources of truth (mesh and PNG); line widths at 0.6 scale need care | The PNG must be the settled frame of the same seed (not verifiable: see risks) |

**B is recommended.** The design's own reveal rule is by distance (`start = delay + d x 0.00125`, fracture.js
`segment()`), so a radial reveal reproduces it closely. The still state is the PNG, as the design asks
("Use it directly for the settled pose and reduced motion").

`UiGlassReveal` (`YgoCampaign/UiGlassReveal`, in `Resources`, stencil- and clip-rect-aware like `UiSaturation`):

- Plate position from UV: `x = u x 400`, `y = (1 - v) x 400`. `d = distance((x, y), (288, 176))`.
- Reveal time `r = 0.045 + d x 0.00125`. Alpha x `saturate((_T - r) / 0.03)`.
- Fresh glow `g = saturate(1 - (_T - r) x 4.3)` (`_Calm` = 1 forces 0): `rgb = lerp(rgb, #FFFDF8, g)`.
- Heat `h = 1 - smoothstep(0.33, 1.28, _T)`: `rgb = lerp(rgb, _Lens.rgb, 0.35 x h x a)` (the side's lens colour).
- Properties: `_MainTex`, `_T` (design seconds), `_Lens` (colour), `_Calm`; the stencil block as `UiSaturation.shader`.
- One material per plate, made in `BuildPanels`. Still state: `Glass.material = null`.

**Chips and sparks.** `ShatterDebris` ports fracture.js's RNG (`seed = 1664525 x seed + 1013904223`, uint, `/ 2^32`)
and calls it in `buildGlass`'s exact order (spokes, branches, cross-links, facets, then debris and dust), keeping only
the 102 chips and 156 sparks. It runs once (static, on first use, at `BuildPanels`). `GlassChips : MaskableGraphic`
builds every live chip as one quad (four projected corners, fracture.js `project`) with two-tone vertex colours, in
one mesh; `GlassDust` builds sparks as thin quads. They rebuild only while the transient runs.

**Budget per plate.**

| | Transient (Bold) | Still |
|---|---|---|
| Extra draw calls | ≤ 6: Glass, Shock, GlassChips, GlassDust, GlassChipsBack, DefeatTag | ≤ 2: Glass, DefeatTag |
| Managed allocations per frame | 0 B after warm-up | 0 B |
| At contact | 0 B (materials, meshes and components exist from `BuildPanels`, `SetPortrait`, `SetPartner`) | |
| Vertices rebuilt per frame | about 1,600-2,800 a plate at the peak (each chip 17 vertices, plus sparks), in their own canvas | 0 |
| Warm-up (once per plate) | 2 reveal materials total, `ShatterDebris` tables (258 structs), the hurt face's texture (preloaded in `SetPortrait`) | |

Pooling: there is nothing to pool per hit. Each plate owns one fixed set of objects, built once, shown and hidden.

## 5. Files and interfaces

**The build starts after JAK-163 merges into main** (main already has dbe334a's expressions). Files marked "JAK-163"
are committed on `jak-163-duel-frames` (72aa3f1), not yet on main.

| File | New or changed | Owner (builder) | What |
|---|---|---|---|
| `art/duel-frames/broken-glass.png` | new | A | `build/jak23-design/Broken-glass.png`, byte for byte, renamed lower case (800 x 800 RGBA, checked with `file`) |
| `unity/Assets/Scripts/FinalBlowTiming.cs` | new | A | Enums, the timeline constants, `Scale`, `LookNow`, `LethalIndex` |
| `unity/Assets/Scripts/BoardView.Defeat.cs` | new | A | The per-seat state, the tag, the drain, the face, the hook, debug |
| `unity/Assets/Scripts/BoardView.Panel.cs` | changed (JAK-163) | A | `BuildPanels` calls; `Crack` moved into `Glass/Fallback`; `DrawPanel`'s defeat branch; `ShowChange` guard; `StepHit`/`UpdateHits` lethal fade; `UpdatePanels` defeated plate; `DropHitsInFlight` calls `SettleDefeat`; `SetPartner` look |
| `unity/Assets/Scripts/BoardView.cs` | changed (JAK-163) | A | `SetPortrait` preloads `_hurt` and applies the look; `ReactLater`, `UpdateMood` keep the defeat face, no face shake; `Update` calls `UpdateDefeat`; `SetPlayers` resets; `SetLifePoints` resets the defeat when `_lpTarget` rises above 0 |
| `unity/Assets/Scripts/BoardFx.cs` | changed (not touched by JAK-163) | A | `Play` lethal indexes; `LifePoints(e, delay, inBattle, lethal)`; arm, contact, `Started("defeat")`; `FinalBlow` for the lethal event only |
| `unity/Assets/Scripts/PanelEffects.cs` | changed (JAK-163) | A | `UiSaturation.Driven`, `UiSaturationLevel` |
| `unity/Assets/Resources/UiSaturation.shader` | changed (JAK-163) | A | `_VertexLevels` |
| `unity/Assets/Scripts/DuelFrames.cs` | changed (JAK-163) | A | `GlassName`, `Glass` |
| `unity/Assets/Editor/ProjectSetup.cs` | changed (JAK-163) | A | `MissingFrames` includes `broken-glass` (checked before the build); the copy takes the five named PNGs only |
| `unity/Assets/Scripts/PlateShatter.cs` | new | B | The plate's transient layers: Glass, ShatterClip, GlassChipsBack; `Begin`, `Step`, `ShowStill`, `Hide` |
| `unity/Assets/Scripts/ShatterDebris.cs` | new | B | The seeded port; `GlassChips` graphic |
| `unity/Assets/Resources/UiGlassReveal.shader` (+ `.meta`) | new | B | The reveal |
| `unity/Assets/Scripts/DuelController.BoardCheck.Defeat.cs` | new | C | Rows FB-1 to FB-15, `BoardDefeatMutantNames` |
| `unity/Assets/Scripts/DuelController.cs` | changed (JAK-163) | C | `yield return BoardDefeatRows(folder, Report);` after `BoardFrameRows` (`DuelController.cs:5267`); `-fxshots` adds `"defeat"` (delay 0.45 x max(pace, 0.43)) |
| `unity/Assets/Scripts/DuelController.BoardCheck.Stage1.cs` | changed (JAK-163) | C | `.Concat(BoardDefeatMutantNames)` in the mutant list (`:49`) |
| `unity/Assets/Scripts/DuelController.BoardCheck.Frames.cs` | changed (JAK-163) | C | F-9's screen sampler (inline at `:619-631`) becomes a private method, `ScreenSaturation(Texture2D cap, int seat, IReadOnlyList<Vector2> platePoints)` returning `(median, mean, n)`; F-9 calls it unchanged; FB-3, FB-8 and FB-9 reuse it |
| `.meta` files for the five new `.cs` files and `UiGlassReveal.shader` | new | the file's builder | Made by Unity on import; commit them with their file |
| `unity/Assets/Scripts/MenuScreens.cs` | optional | A | The "Hit effects" row (`:960-961`): its description can mention the final blow. Words only; skip if JAK-98 rewrites it |
| `docs/DEVELOPING.md` | changed (JAK-163) | Technical Writer | The FB rows and mutants, after the F rows |

Builder A and B can work at once: B's files are new and only A calls them, through the interface below. C needs A's
and B's debug members only (stubs compile first). Mutants live in the file that owns the behaviour.

### `FinalBlowTiming.cs` (A)

```csharp
namespace YgoCampaign.Game
{
    public enum DefeatLook { Bold, Gentle, Reduced }
    public enum DefeatPhase { None, Pending, Shattering, Still }

    /// <summary>JAK-23's timeline in design seconds from contact (multiply by Scale), and the lethal-hit rule.</summary>
    public static class FinalBlowTiming
    {
        public const float CrackStart = 0.045f, CrackPerUnit = 0.00125f, CrackGlow = 4.3f;
        public const float ShockEnd = 0.57f, FlareEnd = 0.50f, LightEnd = 0.51f, HeatEnd = 1.28f;
        public const float SeamFlareStart = 0.05f, SeamFlareEnd = 0.66f;   // (345, 228) to (19, 199)
        public const float HotAlpha = 0.89f, GentleHotAlpha = 0.22f, LightRadius = 161f, LightAlpha = 0.24f;
        public const float GreyStart = 0.32f, GreyEnd = 1.04f;
        public const float TagStart = 0.72f, TagEnd = 0.98f;
        public const float End = 2.05f;
        public const float MinScale = 0.43f;
        /// <summary>The plate unit the hit lands at (fracture.js X, Y).</summary>
        public static readonly Vector2 Impact = new Vector2(288, 176);
        public const float PortraitBrightness = 0.55f, FrameBrightness = 0.73f;

        public static float Scale(float tempo) => Mathf.Max(tempo, MinScale);
        /// <summary>Reduced when Reduced motion; Gentle when Hit effects is Gentle; else Bold.</summary>
        public static DefeatLook LookNow();
        /// <summary>fracture.js ramp(): smooth step of t from a to b, clamped.</summary>
        public static float Ramp(float a, float b, float t);
        /// <summary>The index of the last Damage, Cost or Recover event for <paramref name="seat"/> if it is a Damage, else -1.</summary>
        public static int LethalIndex(IReadOnlyList<DuelEvent> events, int seat);
    }
}
```

### `BoardView.Defeat.cs` (A): public and shared members

```csharp
public sealed partial class BoardView
{
    public event Action<int>? FinalBlowLanded;

    /// <summary>BoardFx, at Play time: a lethal hit for <paramref name="seat"/> is scheduled; hold the still state off.
    /// Under Gentle it also zeroes that plate's jolt (`_jolt[seat] = 0`; HitGlow's flash stays). Ignored unless None.</summary>
    public void ArmFinalBlow(int seat);
    /// <summary>BoardFx, at contact (right after StartHit for the same hit): start the look for <paramref name="seat"/>.</summary>
    public void FinalBlowContact(int seat, float tempo);
    public DefeatPhase DefeatPhaseOf(int seat);

    // Called from BoardView.Panel.cs / BoardView.cs (private, same class):
    private void BuildDefeatBack(int p, RectTransform plate);                        // first thing in the plate loop
    private void BuildDefeatFront(int p, RectTransform plate, FramePalette pal);     // right after LowGlow
    private void BuildDefeatTag(int p, RectTransform plate);                         // right after Change
    private void BuildDefeatSeam(int p, RectTransform plate);                        // right after Segment7
    private void UpdateDefeat();                                                     // each frame, after UpdatePanels
    private void DefeatFromLp(int p);                 // DrawPanel, replacing lines 1222-1232
    private void SettleDefeat();                      // DropHitsInFlight
    private void ResetDefeat(int p);                  // SetPlayers, LP above 0
    private void ApplyDefeatLook(int p);              // end of SetPortrait and SetPartner, and on phase change
    private bool DefeatShown(int p);                  // Still or Shattering: ShowChange returns, UpdatePanels hides the active marks
    private Texture? DefeatFace(int p);               // Portraits.Get(id + "_hurt") ?? Portraits.Get(id)
    private void MarkLethalHit(int p);                // FinalBlowContact: the newest LpHit of p fades instead of landing

    // Checks (C reads these):
    public int DebugDefeatContacts(int seat);         // FinalBlowLanded raised for seat since the app started
    public DefeatDebug DebugDefeat(int seat);
    /// <summary>Puts seat's transient at <paramref name="designSeconds"/> from contact (for exact-time shots).</summary>
    public void DebugDefeatAt(int seat, float designSeconds);
    public float DebugPlateSaturation(int seat);      // the drain's level now (1 colour .. 0 grey)
}

public readonly struct DefeatDebug
{
    public readonly DefeatPhase Phase;
    public readonly DefeatLook Look;
    public readonly bool GlassShown, GlassFallback, GlassPlain;   // plain: the UI default material (still state)
    public readonly Texture? GlassTexture;
    public readonly bool Transient;                               // any of GlassChipsBack, ShatterClip active
    public readonly float TagAlpha;                               // 0 hidden
    public readonly string FaceTexture;                           // the portrait's texture name, "" none
    public readonly Rect TagRect;                                 // DefeatTag's word glyphs on screen
    public readonly float DesignSeconds;                          // since contact, unscaled by s; -1 before contact
    public readonly int LiveChips, LiveSparks;                    // drawn this frame, all three chip layers
    public readonly Vector2 PlateOffset;                          // the plate's jolt offset now (0 at home)
    public DefeatDebug(/* all fields */);
}
```

### `PlateShatter.cs` (B)

```csharp
/// <summary>One plate's broken-glass layers (JAK-23): built once, shown and hidden, never rebuilt per hit.</summary>
internal sealed class PlateShatter
{
    internal readonly struct Colours
    {
        public readonly Color Hot, Light, Lens, Deep, Edge;
        public Colours(Color hot, Color light, Color lens, Color deep, Color edge);
    }

    internal PlateShatter(int seat, Colours colours);
    /// <summary>GlassChipsBack, as the plate's first child (behind FrameRear).</summary>
    internal void BuildBack(RectTransform plate);
    /// <summary>Glass (with its Fallback: <paramref name="fallback"/> builds the old crack strokes under it) and ShatterClip.</summary>
    internal void BuildFront(RectTransform plate, Texture? glass, Action<RectTransform> fallback);
    /// <summary>Starts the transient at <paramref name="now"/> (unscaled seconds). Reduced is never passed (A goes to Still).</summary>
    internal void Begin(DefeatLook look, float scale, float now);
    /// <summary>Advances to <paramref name="now"/>. Returns false once the transient is over (A then calls ShowStill).</summary>
    internal bool Step(float now);
    /// <summary>Design seconds since Begin.</summary>
    internal float Elapsed(float now);
    internal void ShowStill();   // Glass whole, plain material; transient layers inactive
    internal void Hide();        // everything off
    internal bool TransientActive { get; }
    internal RawImage Glass { get; }
    internal Transform? Fallback { get; }
    // Checks
    internal void DebugSetElapsed(float designSeconds, float now);
    internal int DebugChipHash();   // FNV-1a of the live chips' vertex positions (rounded to 0.01) this frame
}
```

### `ShatterDebris.cs` (B)

```csharp
public static class ShatterDebris
{
    public const uint Seed = 9193;
    public struct Chip { public Vector2 At, Velocity; public float Z, Spin, Rz, Ry, Tilt, Delay, Life, Size, Ratio, Bright; public bool Rim; }
    public struct Spark { public Vector2 At, Velocity; public float Delay, Life, Width; }
    public static IReadOnlyList<Chip> Chips { get; }    // 102, fracture.js order
    public static IReadOnlyList<Spark> Sparks { get; }  // 156
    // Callers index these with `for` (never `foreach`: an IReadOnlyList enumerator boxes, which FB-14 would catch).
}

/// <summary>Live chips (or sparks) as one mesh, plate units. Rebuilt only when T changes.</summary>
public sealed class GlassChips : MaskableGraphic
{
    public enum Layer { Back, Front, Sparks }
    public Layer Which;
    public bool Gentle;
    public float T;                  // design seconds since contact; set by PlateShatter, marks the mesh dirty
    internal PlateShatter.Colours Colours;
    protected override void OnPopulateMesh(VertexHelper vh);
}
```

### `PanelEffects.cs` additions (A)

```csharp
public static class UiSaturation
{
    public static Material? For(float saturation);   // unchanged
    /// <summary>One shared material that reads saturation and brightness per vertex (uv1), set by UiSaturationLevel.</summary>
    public static Material? Driven { get; }
}

public sealed class UiSaturationLevel : BaseMeshEffect
{
    /// <summary>Sets both (1, 1: as drawn). Marks the mesh dirty only when a value changes by 1/64 or more.</summary>
    public void Set(float saturation, float brightness);
    public (float saturation, float brightness) Levels { get; }
    public override void ModifyMesh(VertexHelper vh);
}
```

### `DuelFrames.cs` additions (A)

```csharp
public const string GlassName = "broken-glass";
/// <summary>The still state's broken glass (JAK-23): same folder, loading, bleed and fallback as the frames.</summary>
public static Texture2D? Glass => Get(GlassName);
```

### Asset path and build check

- Source: `art/duel-frames/broken-glass.png`. Copied by the existing line `CopyFiles(art/duel-frames, StreamingAssets/duel-frames, "*.png")`
  (`ProjectSetup.cs:231`); the editor reads `art/duel-frames/` (`DuelFrames.cs:36-40`).
- `MissingFrames` (`ProjectSetup.cs:198-205`) lists `broken-glass` with the four frames. It runs before the player
  build (`:142-147`), so a missing or empty PNG stops the build before anything is written; `CopyData` runs after
  `BuildPipeline.BuildPlayer` (`:106`, `:122`), so a check there would come too late to protect the output path. The
  copy-time recheck (`:226-230`) stays as is.
- The copy changes from `"*.png"` (`:231`) to the five named files only: `red-rear`, `red-front`, `blue-rear`,
  `blue-front`, `broken-glass` (`.png`), copied one by one. A stray preview image dropped in `art/duel-frames` is
  never shipped, and nothing has to be checked after the copy.
- `Shatter.png`, `Reduced.png`, `Comparison.png`, the HTML, the JS and the video stay in `build/jak23-design/` (not
  committed). No card pictures anywhere; the checks stage boards with no cards.

## 6. Checks

New rows in `DuelController.BoardCheck.Defeat.cs`, after the F rows, on staged boards (the check's duel paused), as
`BoardFrameRows` does: they put back the window, layout, Reduced motion, Board display override, tempo, names,
portraits and partners on every exit path. Staging a lethal hit:

```csharp
yield return Begin(turnPlayer: 1, lp0: 2400, lp1: 8000);
_view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400) });
```

Default line-up: Ryo (`rookie-ryo`, has hurt art on main) on seat 0, Vera (`vera`) on seat 1, Tempo 1, Bold, play
layout, 1920 x 1080, unless the row says otherwise. Every mutant name below is new (checked against the S1, F and S3
lists read).

- **Roll time.** `-boardcheck` runs at speed index 5 (`DuelController.cs:5000`), which leaves `LifePointRollTime` at
  0.151 s. Each row sets `_view.LifePointRollTime = 0.7f * Tempo` after setting Tempo (0 for FB-11a), as the game does
  at that tempo (`DuelController.cs:7434`), and puts it back on exit.
- **Build-time mutants.** `fbabove`, `fbinportrait`, `fbraycast` and `fbrandom` change what `BuildPanels` and the
  static debris tables build, which happens before the check sets `DebugStage1Mutant`. They read
  `BoardView.BuildMutant` (`BoardView.Panel.cs:156-170`), as `frameorder` and `smallframes` do. The others read
  `DebugStage1Mutant`.

| Row | Checks | Mutant (must fail it) |
|---|---|---|
| FB-1 | Each plate has exactly one `Glass`, one `ShatterClip`, one `GlassChipsBack`, one `DefeatTag`, one `DefeatSeam`. Order: `GlassChipsBack` < `FrameRear`; `FrameFront` < `LowGlow` < `Glass` < `ShatterClip` < `Name`; `Change` < `DefeatTag`; `Segment7` < `DefeatSeam` < `Deck`. No `Crack` child. After `SetPortrait` (twice, a character then "you") the same `Glass` instance (instance id) is there and the portrait container holds no glass | `fbabove` (Glass built after `Name`); `fbinportrait` (Glass built inside the portrait container, so `SetPortrait` destroys it) |
| FB-2 | `Glass` texture `duel frame broken-glass`, 800 x 800, bilinear, clamped, mipmapped, with alpha; drawn 400 x 400 at (0, 0), x scale +1 on both seats, no raycast, `Fallback` off. With the PNG hidden (`DebugFramesMissing(true)`, extended to the glass): `Fallback` on, never a white quad | `fbraycast` (raycast on); `smallframes` also fails it |
| FB-3 | Bold lethal hit on seat 0: at 0.30 s the transient is active and `Glass` has the reveal material; at 2.5 s: phase Still, `GlassPlain`, `Transient` false, tag alpha 1, chip hidden (`ChangeChip(0) == ""`), face texture `rookie-ryo_hurt`, screen saturation of the face (`ScreenSaturation`) median < 0.05, and of the rear frame's rim median < 0.08. The rim points: the check loads `art/duel-frames/blue-rear.png` (seat 0's rear frame; `red-rear.png` for seat 1) and `broken-glass.png` from disk with `File.ReadAllBytes` + `ImageConversion.LoadImage`, and keeps plate points where the frame's alpha is 0.8 or more and the glass's is 0.1 or less (at least 40 points, else the row fails as "no sample points"). Contacts +1 | `fbnotag` (the tag never shows) |
| FB-4 | A non-lethal hit (8000 to 5500): no contact, phase None, `Glass` off, chip "−2500". A Cost to 0 (Cost event, board LP 0): no contact, no transient ever active; Still once LP shown reaches 0; tag shown. An LP set to 0 (render only, no event): same as the cost | `fbanyhit` (every Damage counts as lethal); `fbcost` (a Cost counts) |
| FB-5 | Reduced motion lethal hit, sampled every frame from contact to 2.5 s: `Transient` never true; `GlassPlain` from the first frame; phase Still from contact; LP shown 0 from contact; plate at its home position every frame; face at its home position and scale; the big number's scale 1; tag alpha 0 until the number's end, then 1 within one frame, never between 0 and 1 | `fbcalm` (Reduced plays the Bold transient) |
| FB-6 | Reset. (a) After a still state, `SetPlayers` + render at 8000: phase None, Glass, tag, seam off, every saturation level (1, 1), face the normal texture, the active marks back. (b) Mid-transient (0.4 s) `fx.Clear()` then render at 8000: all off on that frame. (c) Mid-transient `fx.Clear()` then render at 0: Still on that frame, no transient. (d) `DebugResetLp(8000, 8000)` after a still: all off | `fbkeep` (`SetPlayers` doesn't reset) |
| FB-7 | Both seats: a lethal hit on seat 1 alone (same checks as FB-3 on seat 1, face `vera_hurt`), then both in one batch (seat 0 then seat 1, board LP 0/0): exactly one contact each; seat 1's contact comes `0.55 x T + max(1.4 x T, 0.6)` after seat 0's (1.95 s at Tempo 1, within two frames + 0.02 s); `Started("finalblow")` raised twice (one per defeated seat); both Still at 2.05 s after their own contact | `fbfirstseat` (only the first lethal seat of a batch is handled) |
| FB-8 | Tag partners: seat 0 with partner Vera's badge up, lethal hit: the partner face's and accent ring's screen saturation < 0.08 at the end; `PartnerName` is a child of the plate after `ShatterClip` (not under `Partner`), active, and drawn whole; then `SetPortrait(0, "tink")` (a swap redraw) while Still: the new face is grey at once, no transient | `fbpartner` (the partner face keeps its colour) |
| FB-9 | No hurt art and no portrait: `adamancipator` (no `_hurt` file on main): Still with its base texture, no error logged, no missing texture. `"you"` with the emblem, then with a test poster the check makes (a flat-colour picture, never a card picture): the container's graphics all at saturation 0 (levels) and the screen saturation < 0.08 | `fbposter` (only `_portraitBase` greys, as today) |
| FB-10 | Timing, at Tempo 1: the lethal batch's hold (first frame `fx.Busy` is false) equals `0.55 x T + max(1.4 x T, 0.6)` = 1.95 s within two frames + 0.02 s, the same as before this ticket; at that frame the phase is Shattering and `DesignSeconds` is 1.95 ± 0.05, below `End` (2.05): the effect never holds the duel. (Not at Tempo 0.5: the margin there is 0.05 s, under two frames' noise) | `fbhold` (the effect holds the batch for its whole length) |
| FB-11 | No double fire. (a) Tempo 0 (roll time 0) lethal batch: 0 contacts; Still on the render's frame, before `Play`; `ChangeChip(0)` never "-2400"; then Tempo 1 and an empty `Play` and a render at 0: still 0 contacts. (b) One batch with Damage 500 then Damage 1900 to 0: one contact, at the second event's time; `Started("finalblow")` raised once. (c) `SetPlayers` and the same staged lethal again: one more contact (one per playthrough). (d) The batch of (b) with `LifePointRollTime` 0.1: LP shown reads 0 at about 0.1 s, contact at 0.55 s; on every frame between, phase Pending, `DebugPlateSaturation` 1, tag hidden, `Glass` off | `fbdouble` (contact per Damage event at batch-end LP 0, as `FinalBlow` was); `fbnopending` (`ArmFinalBlow` does nothing: (d) greys the plate before contact) |
| FB-12 | Readability over the glass, still state, 1920 x 1080, 1280 x 720, 1280 x 800, both layouts, with "Commander Alma Sotelo" as the name, a long deck name and your title: every word (`DebugPanelWords`, now including DEFEATED and the partner's name with a partner up) inside the foreground's face (F-4's test); DEFEATED's glyph rect's four corners inside the back polygon (188, 284), (354, 284), (340, 316), (174, 316), mapped to the screen with `DebugPlatePoint` (`BoardView.Panel.cs:1121`); its rect not overlapping the LP number's | `fbtagout` (the tag placed at the chip's x, over the "0") |
| FB-13 | Developer layout, 1920 x 1080: DEFEATED drawn at 14 or more; at 0.4 s every drawn vertex of all three chip layers (`GlassChipsBack`'s, front `GlassChips`, `GlassDust`), after clipping, inside the plate's screen rect; `ShatterClip`'s and `GlassChipsBack`'s rects equal the plate's | `fbfloor` (tag at size 18, under the floor) |
| FB-14 | Allocations: a Bold transient run once (warm-up), then a second; `ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame")` summed over the second transient's frames ≤ that of the same number of idle frames + 256 B. If the recorder is not `Valid`, the row logs "not measurable in this build" as a note (not a pass) and the tester runs it in the editor | `fballoc` (a new vertex list each frame) |
| FB-15 | Seeded: the tables equal fixed values from seed 9193 (± 0.001): the LCG's first three outputs 0.798837, 0.118280, 0.342681; `Chips[0]` At (288, 176), Velocity (93.240, -134.266), Z 120.371, Spin -4.250, Delay 0.075, Life 1.133, Size 9.340, Ratio 0.436, Bright 0.023; `Chips[44]` (the first rim chip) At (302, 225), Delay 0.414; `Sparks[0]` At (13, 104), Velocity (-256.221, -484.597), Delay 0.665. `DebugChipHash` at 0.5 s is the same on both seats and after a reset and a second contact, and not 0 | `fbrandom` (debris seeded from the time) |
| FB-16 | Gentle (Hit effects Gentle, Reduced motion off), lethal hit on seat 0: the chip set is 26 (indexes 0, 4, ..., 100); `LiveChips` ≤ 26 on every frame and > 0 at 0.45 s; `LiveSparks` 0 on every frame; `PlateOffset` (0, 0) on every frame from the redraw (no jolt); no board shake. Still at 2.05 s as Bold | `fbgentlebold` (Gentle plays Bold) |

**Screenshots** (`board-defeat-<look>-<moment>-<w>x<h>.png`, at 1920 x 1080, 1280 x 720 and 1280 x 800, play layout,
Ryo defeated on seat 0 against Vera, taken with `DebugDefeatAt` for exact moments):

| Shot | Compare with |
|---|---|
| `bold-contact` (0.10 s), `bold-mid` (0.45 s) | `Shatter.png` (the ring, cracks reaching the frame, chips leaving, colour still in) |
| `bold-still`, `gentle-still` (2.5 s) | `Comparison.png`, right half (grey portrait and frame, cracks, DEFEATED) |
| `gentle-mid` (0.45 s) | `Shatter.png`: a smaller ring, fewer chips, no sparks |
| `reduced-still` (at the number's end + 0.1 s) | `Reduced.png` (the bottom plate) |
| `still-dev-1920x1080`, `still-tag-1920x1080`, `still-nohurt-1920x1080`, `still-emblem-1920x1080` | Each other and `Comparison.png`: the same layers on the smaller plate, a grey partner badge, a normal face, a grey emblem |

Also: F-6's `board-frames-defeat-*` shots now show the glass and the tag. Compare them with `Comparison.png`. Each
shot must be on disk and not blank (F-6's test). A person must look at them: no row judges the look.

**Existing checks that must still pass** (each with its mutants still failing their rows):

- `-boardcheck` in full: S1 rows (S1-2a to S1-2f: one number per hit). S1-2e (fast-forward, 300 to 0,
  `DuelController.BoardCheck.Stage1.cs:369-401`) passes unchanged: it sets `fx.Tempo = 0` but keeps the check's 0.151 s
  roll, so LP shown is still above 0 when it reads "−1200" right after `Play`. In the game at 60 events a second the
  roll is 0 and that chip never shows (section 2, fast-forward). S1-2e is not edited. S2, S3 (S3-9 the same `ResponseLog` with any
  display; S3-10 the same number, chip and hold in Bold, Gentle and Reduced: the chip is now "" in all three for the
  final blow), F-1 to F-9 (F-9 now samples a face with cracks over it: it must still read under 0.05). Mutants
  `colourdefeat`, `smallframes`, `whiteframes`, `oversort`, `calmmoves`, `gentleshake`, `twonumbers`, `keephits`,
  `lpdelta` re-run.
- `-fxshots` (now with `fx-defeat.png`), `-replaycheck` (a replay ends exactly like the duel), `-tagcheck`,
  `-matcheck` (the face rows), `-portraitcheck`, `-layoutcheck`, `-revealcheck`, `-rewardscheck` (the results after a
  duel), each muted, one at a time, with a fresh `-mods`.
- No engine or harness file changes, so the harness tests are not needed; run `--board-words-test` anyway if
  `BoardFx.cs`'s words change (they shouldn't).

## 7. Stages

| Stage | Ships | Rows |
|---|---|---|
| 1. The still state | The asset and build check; the trigger and state machine (Pending included); DEFEATED; the driven saturation on portrait, poster, emblem, frames and partner; `PartnerName` moved; the hurt face kept; Reduced motion complete; the hook; reset; `FinalBlow` once; `Crack` replaced by `Glass`; Gentle's lethal jolt off | FB-1, 2, 4, 5, 6, 7 (still), 8, 9, 10, 11, 12, 13 (tag) |
| 2. The transient | `UiGlassReveal`, the shock, the light, the seam flare, chips and sparks, the colour drain over time, the number's fade, the tag's fade, Gentle's differences | FB-3, 7 (times), 13 (chips), 14, 15, 16, the shots |

Stage 1 alone is a correct game: every path ends in the right still state; Bold and Gentle jump to it at contact
(the tag at 0.72 s) until stage 2 lands. In stage 1, builder B can already write stage 2's new files against the
interface.

## 8. Risks and what can't be verified

- **Nobody watches the animation in an automated check.** Checks run muted and read state and frames. Smoothness, the
  feel of the jolt and how the cracks spread can only be judged by a person watching the game at normal speed.
  Shots are taken at exact moments with `DebugDefeatAt`, which skips the real frame pacing.
- **The PNG is assumed to be fracture.js's settled frame for seed 9193.** I couldn't render the JS (I must not run it),
  and the PNG has no stated seed. If it isn't, the reveal (by distance) still works, but the chips (from the port)
  may leave from places that don't match a rim break. Look at `bold-mid` against `Shatter.png`.
- **The reveal approximates.** No per-spoke jitter, rail breaks by distance, glow by a tint. Compare `bold-mid` with
  `Shatter.png`; if it reads wrong, option A is the fallback (more work, section 4).
- **The LP roll starts before contact** (fact 4). In a batch where the lethal damage comes late (after a long
  animation in the same batch), LP may show 0 for a moment before the plate breaks. The Pending state keeps the plate
  in colour until contact, so the order is right, but the number leads. JAK-98 moves the roll.
- **F-9 with cracks on the face.** The glass's light rims and its facets are pale blue (`#ceebff`, HSV saturation
  0.19) and are not greyed (the glass keeps its look). F-9's sample box (plate x 135-210, y 40-140) may cross some.
  The median should hold; if F-9 fails only from this, skip points where the glass's alpha is above 0.1 (the same
  mask FB-3 uses) rather than lighten the PNG.
- **Plate canvas rebuilds during the drain.** The portrait, frames and partner face are in the plate's canvas (the
  portrait can't leave it: its mask). For 0.72 s their vertices change each frame, so the plate's batch rebuilds.
  Measured nowhere yet; watch the frame time on the Steam Deck (1280 x 800).
- **FB-14's counter** ("GC Allocated In Frame") should be valid in the editor and in players; if a build reports it
  not valid, the row says so and the tester runs it in the editor.
- **Tag duels on main with more partners** were not run; FB-8 uses one partner badge.
- **The two final blow banners** (fact 5) are fixed by owner decision 4; any row that counted two banners for a
  two-hit lethal batch would change. None found among the rows read (S1, S3c, F).
- **Licensing:** the PNG comes with the same outside design as JAK-163's frames; it gets the same treatment
  (`art/`, CC BY-SA 4.0). Not checked further.

## Owner decisions

Building can start on these defaults. Each changes what gets built.

1. **Which setting picks Bold or Gentle.** Recommend the existing Board display switch "Hit effects: Bold / Gentle"
   (`MenuScreens.cs:960`), with Reduced motion above it. It is the same switch JAK-98 will finish, so this effect
   plugs in with no new setting. Offered: Bold only until JAK-98. Default: the existing switch.
2. **A defeat without a hit** (LP paid as a cost, or set to 0). Recommend the full still state (glass, grey, DEFEATED)
   with no transient: the plate always looks the same at 0 LP, as JAK-163's crack already does. Offered: grey and
   DEFEATED, no glass. Default: full still state.
3. **DEFEATED under Reduced motion.** Recommend showing it when the damage number ends (0.9 x Tempo after contact),
   not at contact as the design does, so the number and the tag never overlap and S3-10 holds. Default: at the
   number's end.
4. **"FINAL BLOW!" once per defeat.** Recommend using the same lethal rule for the banner, so a two-hit lethal batch
   plays it once, not twice (fact 5). It makes such batches shorter, never longer. Default: once.
5. **The tag partner's badge greys with the plate.** Recommend yes: the team lost together. Default: greys.
6. **Surrender and non-LP losses show nothing.** Recommend no DEFEATED tag and no glass when LP is above 0
   (surrender, deck-out, Yata-lock, turn cap): the look means "LP hit 0". Default: nothing.
7. **The results screen may cover the shatter.** Recommend leaving the results timer as it is (2 s, fact 7): the
   duel never waits on the effect, and the still state is applied under the results all the same. At slow tempos or
   in a draw the last part of the shatter can be hidden. Offered: delay the results until the transient ends (up to
   2.05 s x s after the last contact). Default: not delayed.

## As built

- **FB-14 in a player** (C, 2026-12-25, fix round): the profiler's "GC Allocated In Frame" is not valid in a release player, so the row there is coarse: after a warm-up transient and a forced collection, the managed heap's used size may grow at most 1.5 MB from the frame after contact to the end of one Bold transient (about 240 frames; the staging, the hit's new objects and the banner's start are before the window). Clean runs grow 644-768 KB; `fballoc` 2.7-4.8 MB. A collection inside the window (`GC.CollectionCount`) spoils the reading: it measures again, and fails after three spoiled tries. It catches buffer churn of roughly 6 KB a frame or more, not single small allocations.
- **Why 256 B is editor-only:** the heap counter moves in 4 KB blocks and the board itself allocates 2-5 KB a frame at rest, varying run to run, so an "idle + 256 B" bound can only be judged with the per-frame recorder. Where it is valid (the editor, a development build) the row is the spec's: the transient's frames from 1.0 s after contact (before that the LP roll redraws its number's words each frame, the board's own strings) against as many idle frames + 256 B.
- **Driven grey (A):** `UiSaturation.Driven` greys the whole colour, the graphic's vertex tint included (texture x tint, then
  saturation uv1.x, then brightness uv1.y). The first cut greyed the texture before the tint, so tinted graphics (the
  partner's ring, the poster's ink, the emblem) kept their colour (FB-8, FB-9). `_VertexLevels 0` draws as before (JAK-163).
- **Pending from a fresh still (A):** `ArmFinalBlow` on a plate that entered Still this frame with no contact (LP snapped
  to 0 inside the same render) goes to Pending, so the contact 0.55 s later still breaks the plate. The state table lists
  only `FinalBlowContact` for that row; without this the contact would find a Still "entered earlier" and be ignored.
- **A held card past the transient (A):** the safety net (Still at `_lpTarget > 0` goes to None) is skipped while a held
  redraw (`_renderPending`) has that seat at 0 LP, so a shatter that ends before the card is released stays still instead of
  going back to colour until release.
- **Reduced motion's tag (A):** DEFEATED waits while the lethal number is up and is shown by `UpdateHits` on the frame it
  removes the number (its own clock otherwise), so a long frame can't show both (FB-5).
- **Lethal number's fade (A):** through a `CanvasGroup` on the hit (`LpHit.Fade`), not the text's colour, so no text
  rebuild per frame.
- **The seam flare (B):** fracture.js's `flare(345 - f x 326, 228 - f x 29, p.light, 43, .086)`: the fifth argument is
  `flare()`'s tilt (the shock's flares pass -0.5 and 0.95, which can't be alphas), and 0.086 rad is the seam's own slope.
  So it is drawn tilted 0.086 rad at the flare's own alphas (halo 0.6, star 0.67, core 1), shown while 0 < t < 0.7, not at
  alpha 0.086 as section 1 says. It and the 161 light sit in `ShatterLight`, right after `LowGlow` and under `Glass`
  (fracture.js draws them before `paneCracks`), with their own canvas and a plate-sized clip: the 161 light reaches x 449.
- **The ring's ease (B):** fracture.js's `ease()` is defined outside fracture.js; the ring uses an ease-out cubic,
  `1 - (1 - t)^3` of `t / 0.57` clamped, so it reaches radius 257 (Gentle 132) and alpha 0 at 0.57.
- **The impact's heat (B):** `paneCracks`' `light(X, Y, 45, p.hot, .55 x heat)` is drawn too (in `Shock`, normal blend),
  cooling with `heat = 1 - ramp(.33, 1.28, t)`; section 1 doesn't list it.
- **Bright chips' glow dropped (B):** fracture.js's `light(x, y, d x 1.3, p.hot, .58)` on face-on chips with `bright > .57`
  is not drawn (it would need a glow texture in the chips' mesh, or a graphic per chip).
- **Reduced motion with a card held at the redraw (A):** contact goes to Still at once while LP still shows the old number
  (the deferred Render holds `_lpTarget`); the number rolls down on release, under the still plate. Accepted (rare), no code.
- **DEFEATED follows the floor (A):** `SizeDefeatWord` (BuildDefeatTag, ApplyPanelFloor) sets its size and baseline from
  `PlateSize(26)`, as the panel's other words do; `fbfloor` (18) reads `BuildMutant`, as `fbtagout` does: both are built in
  BuildPanels, before the check sets `DebugStage1Mutant`.
- **A new duel's plate waits for its LP (A):** from `SetPlayers` to the seat's first `SetLifePoints`, `DefeatFromLp` does
  nothing, so a redraw in between (ApplyPanelFloor, a name refit) can't put the new duel's plate back into Still from the
  old duel's target of 0.
- **Mutants for the resets (A):** `fbnosettle` (Fx.Clear leaves a Pending or Shattering plate as it is) and `fbnolpreset` (LP
  back above 0 does not reset: neither SetLifePoints nor DrawPanel's safety net). Both read `DebugStage1Mutant` at run time.
- **FinalBlowLanded (A):** raised inside a tween callback, so it is wrapped in try/catch with `Debug.LogException`: a throwing
  listener can't stop the board's tweens.
- **Row parts with no mutant of their own (C):** each of these passes on the real code, and no switch breaks it alone
  (review item 6: no more mutants than `fbnosettle` and `fbnolpreset`):
  - FB-2's fallback when broken-glass.png is missing (the failbuild proof covers the build side; the drawn fallback isn't mutated).
  - FB-4's "an LP set to 0" part (`fbcost` breaks the cost part, `fbanyhit` the hit part).
  - FB-3a, the transient at 0.30 s (`fbinportrait` breaks it with many other rows, as a side effect).
  - FB-8's partner name above the glass (`fbpartner` breaks the badge's grey, not the name's place).
  - FB-9's no-hurt-art face (`fbposter` breaks the emblem and poster parts).
  - FB-11a, fast-forward: Still at the redraw with no contact.
  - FB-1's check that the 161 light and the seam flare sit in `ShatterLight` under the glass (review item 7).
  - Found by the test pass (2026-12-25): FB-3b's and FB-7a's hurt-face texture (no mutant changes which face is
    shown; `colourdefeat` breaks only their grey parts); FB-5's "plate at home", "face at home and scale" and
    "number scale 1" (`fbcalm` fails FB-5 through its transient, glass, phase, LP and tag parts); FB-15's
    `DebugChipHash` equal on both seats and after a reset (`fbrandom` fails only the table's values).
- **FB-13b's clip, by pixels (C, fix round):** in the developer layout a Bold transient is held at 0.95 design s (`DebugDefeatAt` every frame) until 2.6 s after contact, when the board's flash and the FINAL BLOW banner are over. Then four frames are captured: chips hidden (`GlassChips.DebugHidden`), hidden, drawn, hidden. In a 64 px band outside the plate (3 px of the plate's edge excluded), pixels where the hidden frames differ by more than 12 are masked as moving. A pixel counts when the drawn frame differs from both neighbouring hidden frames by more than 30. The row passes at 60 or fewer counted pixels. It fails as "nothing to compare" when more than 10% of the band is masked. Without the clip (`fbnoclip`) chips 150 or more units out land in the band.
- **FB-11e, contact when the hit's start throws (C, test pass):** this stuck state was found by reading the code, not seen in play. In BoardFx's lethal-hit callback, FinalBlowContact ran after StartHit. BoardFx.Run drops a tween whose callback throws a NullReference or MissingReference exception, so a throwing StartHit would leave the plate Pending for good: colour kept, LP 0, no DEFEATED. Contact now runs in a finally. The row stages a lethal hit with the test-only switch `BoardView.DebugHitThrows` set: the next StartHit throws a NullReferenceException once, then the switch clears itself, and the row clears it again on every exit path. The row runs twice: once with the lethal hit alone, as its batch's first event (delay 0, so the callback runs inside BoardFx.Play), and once as a batch's second hit (500 then 1900, run later by BoardFx.Run). Each time it wants: no exception out of Play, one contact (DebugDefeatContacts +1), Shattering after contact, Still at the transient's end, DEFEATED shown and LP 0. The row's first version found that at delay 0 the throw left BoardFx.Play. Since then the callback catches NullReference and MissingReference exceptions from StartHit, then makes contact. The run-time mutant `fbnofinally` restores the old order and fails the row with the plate left Pending.
