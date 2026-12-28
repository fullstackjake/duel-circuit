# Hit effects (JAK-98, board redesign 5, 2026-12-25)

A hit should land like a hit. The attacker freezes for a moment at impact, the damage number appears on the plate in
that same moment, and it is sized by the damage. The final blow pauses longest, and it grows with the damage and the
length of the duel. "Hit effects: Bold / Gentle" gets its full design. Reduced motion keeps the hit clear with no
flashes and no pulses. The owner approved the ticket's design on 2026-12-05.

Every `file:line` below is in this worktree (`YgoCampaign-jak98`, branch `jak-98-hit-effects`, cut from main
`3f96263`), which has JAK-23 (final blow shatter), JAK-163 (neon frames) and board stages 1 to 3 merged.

## Terms

- **Contact**: the moment a Damage event's number is born on its plate: the `AtTime` callback in `BoardFx.LifePoints`
  that calls `BoardView.StartHit` (`BoardFx.cs:1840-1867`). JAK-23's contact for the lethal hit is the same moment.
- **Strike**: the attacker's lunge in `BoardFx.Attack` (`BoardFx.cs:1727-1783`). Its **impact** is the frame the
  lunge reaches the target (today `t >= 0.5`, `BoardFx.cs:1772`).
- **Hit-stop**: a pause on impact. The attacker holds its impact pose and every Fx tween already running holds where
  it is. The hit's own effects (its number, its flash, its shake, the plate's jolt, JAK-23's shatter) run through it.
- **T**: `BoardFx.Tempo` (`BoardFx.cs:29`): 1 up to 4 events a second, `4 / (speed + 2.5)` above, 0 at 60
  (`DuelController.cs:7464-7470`). **s**: `FinalBlowTiming.Scale(T) = max(T, 0.43)` (`FinalBlowTiming.cs:29`), the
  final blow's own scale since JAK-23.
- **Look**: `FinalBlowTiming.LookNow()` (`FinalBlowTiming.cs:33-37`): **Reduced** when `FxSettings.ReducedMotion`; else
  **Gentle** when `BoardDisplay.GentleHits`; else **Bold**. This spec reuses it and its enum `DefeatLook` for every hit.
- **W(a)**: the damage weight, `sqrt(clamp01((a - 100) / 3900))`: 0 at 100 or less, 1 at 4000 or more.
- **Plate units**: `plate.js` coordinates, top-left origin, 400 x 400 (`BoardView.L`, `BoardView.Panel.cs:52`). In
  the play layout the plate is drawn at scale 1, so a plate unit is a pixel at 1920 x 1080 (`BoardView.cs:1512`).

## 1. What the player gets

**In every look.** When an attack strikes, the attacker stops dead at the target for a beat: 0.06 s for a small hit
up to 0.14 s for 3000 or more, and 0.25 s for the final blow. The damage number appears on the struck player's plate
in that same frame, not a third of a second later. Its size says how hard the hit was: 44 for a scratch, 110 for
4000 or more. It is born big over the lower half of the portrait, then flies into the plate's change chip. The LP
starts to roll down when the number appears. A final blow pauses and holds longer for big damage and long duels:
a 200-damage finish on turn 2 is short, a 3200 finish after 27 turns is the longest.

**Bold** (the default). Hits of 2000 or more shake the board a little (6 px). The red board flash is soft for small
hits (15%) and strong at 4000 (45%). The final blow's last lunge slows down for 0.4 s before it lands, the board
shakes hard (12 to 22 px by damage), and the hold runs 1.0 to 1.8 s.

**Gentle.** Flashes are never stronger than 25% and never come two within 0.4 s. Only the final blow shakes (10 px).
No slow-down. The final blow holds 1.0 to 1.6 s and the plate cracks and breaks as JAK-23 built it for Gentle (fewer,
smaller chips, no sparks).

**Reduced motion** (always Gentle's timing). Nothing flashes and nothing pulses. The hit still reads: the pause, a
large number that does not move or grow, and the LP number turning the hit's colour while the number is up. The
FINAL BLOW banner fades in and out where it stands.

**At any speed** no more than three flashes come in one second, also at 16 events a second with hits chained.

**Two bugs go** (owner decision 2): the FINAL BLOW banner no longer crosses the name plates or shows through a
defeated plate (JAK-187), and the damage number no longer runs into the rolling LP number (JAK-188).

Presentation only: the duel, the CPU, saves and DP are untouched. The setting exists already, so old settings load
as they are (no new key).

## 2. Today's facts (checked in code)

### Timings, sizes, alphas and shakes the ticket names

| What | Today | Where | Ticket's claim |
|---|---|---|---|
| The strike | 0.6 x T after a 0.35 x T arrow lead: wind-up 0-0.25, strike 0.25-0.5, held 0.5-0.58, return 0.58-1.0 | `BoardFx.cs:1739`, `1744`, `1757-1761` | |
| "Beat on impact" | 0.08 x 0.6 x T = **0.048 s** at T 1 (`t < 0.58f ? 0.8f`) | `BoardFx.cs:1760` | 0.048 s at `BoardFx.cs:1266`: the value matches, the line has moved |
| The attack batch's hold | 0.95 x T; impact at 0.65 x T | `BoardFx.cs:1772`, `1782` | |
| The number's delay after impact | The number comes in the next step's batch (an attack, its damage and its end are one batch each, `DuelController.BoardCheck.Stage1.cs:212-213`). The duel steps when the batch is over **and** the speed's timer has run (`DuelController.cs:3266-3271`). So the delay is `max(0.30 x T, 1/speed - 0.65 x T)` plus one frame: 1.35 s at 0.5 events a second, 0.35 s at 1, 0.30 s at 2 and 4, 0.11 s at 8, 0.065 s at 16 | read, not measured | "2 to 3 frames (0.24 to 0.36 s)": right for 1 to 4 events a second; much longer at 0.5 |
| The damage number's size | **44 to 62** plate units, `lerp(44, 62, amount / 4000)`; Cost and Recover 44. Pops 1.5 to 1 in 0.12 x T, holds to 0.70, shrinks onto the chip by 0.90 | `BoardView.Panel.cs:817`, `762`, `942-985` | "54 to 92": that is the old mid-field floater, kept only for the `twonumbers` mutant (`BoardFx.cs:1916`) |
| Where the number sits | At the chip's x (6 units right of the LP number), y -104, read each frame as the LP number's width changes | `BoardView.Panel.cs:1268`, `979-984` | |
| `FinalBlow` | `max(1.4 x T, 0.6)`, starts 0.3 x T after contact; the lethal batch holds `0.55 x T + max(1.4 x T, 0.6)` = 1.95 s at T 1 | `BoardFx.cs:1282`, `1874-1876` | "a fixed 1.4 s": yes (with a 0.6 s floor) |
| Red board flash | Fixed alpha **0.45** for every flash, fading over the duration; a Damage flashes when it hits you or is 2000 or more; 0.5 x T | `BoardFx.cs:1212`, `1871` | "fixed 45%": yes |
| Final blow flash | White, 0.45, at 0.2 of the banner, for 0.4 of it | `BoardFx.cs:1302` | |
| Damage shake | 1000 or more: `min(18, amount / 250)` px (4 to 18), 0.35 x T | `BoardFx.cs:1870` | |
| Strike shake | Every impact: `lerp(5, 14, ATK / 3000)` px, 0.28 x T, Gentle too | `BoardFx.cs:1811`; stage 3 kept it (`BOARD-STAGE3-SPEC-2026-12-19.md:325`) | not named |
| Final blow shake | 22 px for 0.5 of the banner | `BoardFx.cs:1303` | |
| Impact glow | White core, alpha 1 (0.35 when flashes are off, so also under Reduced motion), plus a yellow ray burst at alpha 1 that grows and turns, in every look | `BoardFx.cs:1788-1798` | "impact glow at 0.35 alpha" under Reduced: yes, and the burst too |
| Gentle today | No damage shake, no board flash, no final blow shake or flash; same holds | `BoardFx.cs:1952-1953`, `1301-1303`, `1869-1871` | |
| The plate's jolt and red HitGlow | Jolt `0.4 + 0.6 x clamp01(change / 3000)`, decays at 2.2 a second; HitGlow alpha `0.5 x jolt`. Both start at the redraw, not at contact | `BoardView.cs:3083`, `3141-3149`; `BoardView.Panel.cs:1420-1422` | |
| The LP roll | Starts at the redraw: `max(400, change / LifePointRollTime)` LP a second, red `#FF6B6B` digits while falling | `BoardView.cs:3080`, `3098` | |

### Reduced motion today

| The ticket says Reduced motion still shows | Code | Verdict |
|---|---|---|
| The plate flashing red on a hit | `float hit = calm ? 0 : _jolt[p]` (`BoardView.Panel.cs:1421`): HitGlow is 0 under Reduced motion since JAK-163 (row F-3c, mutant `calmmoves`) | **Stale**: already off |
| The portrait's danger pulse | `UpdateMood` holds the danger light at a steady 0.12 (`BoardView.cs:718-719`); the LP beat, the segments' pulse and the low glow's pulse are off (`BoardView.cs:3155`, `BoardView.Panel.cs:1372`, `1418`) | **Stale**: steady, not pulsing |
| The impact glow at 0.35 alpha | `BoardFx.cs:1794` | **True**. The ray burst (`BoardFx.cs:1789`, `1795-1797`) also grows and turns at full alpha |
| (not named) | The FINAL BLOW strips slide 300 units (`BoardFx.cs:1298`); FINISHED pops 1.6 to 1 (`BoardFx.cs:1200`) | **True**: motion under Reduced |

So under Reduced motion the work is the strike (glow and burst), the final blow banner and FINISHED, and the
colour change on the plate. The plate and portrait are already still.

### The bugs

- **JAK-187.** The FINAL BLOW strips are 70 wide at x = ±640 in the effects layer (`BoardFx.cs:1287`). The plates are
  400 wide centred at x -760 in the play layout (`BoardView.cs:1514`), so they span -960 to -560 and the left strip
  (-675 to -605) lies over the plate's right side. The plates are drawn above the effects layer (the number is put on
  the plate because "under the field's effects layer the plate's pane would dim it", `BoardView.Panel.cs:818-819`), so
  the strip shows through the plate's see-through parts, the broken glass included. In the developer layout the plates
  span -691 to -451 (scale 0.6) and the strip at -640 is inside them too.
- **JAK-188.** The number's left edge sits 6 units after the LP number (`BoardView.Panel.cs:1268`), in nearly the same
  red as the falling LP digits (`#FF4D4D` against `#FF6B6B`, `BoardView.Panel.cs:816`, `BoardView.cs:3098`). At the
  1.5 pop the two read as one number: "2057−2400".

### Other facts this design rests on

1. **The setting exists.** Settings > Board display > Custom, "Hit effects: Bold / Gentle" (`MenuScreens.cs:960-962`),
   key `boardGentleHits` (`BoardDisplay.cs:48`). Classic and Clear are Bold. `BoardDisplay.GentleHits` is true for
   Gentle and always under Reduced motion (`BoardDisplay.cs:58`).
2. **A redraw rebuilds the card views** (`BoardView.cs:2224`: "redrawing now would destroy the pressed card"). The
   attacker the strike moved is a new object after the damage step's redraw, at its zone's place.
3. **The tween clock.** `BoardFx` tweens run on `Time.unscaledTime` (`BoardFx.cs:57-62`, `109-125`). A tween whose
   step throws a NullReference or MissingReference is dropped (`BoardFx.cs:118-123`).
4. **Who flashes.** `FxSettings.Flashes` and `FxSettings.Shake` are off under Reduced motion (`FxSettings.cs:40-41`).
5. **The results screen** shows 2 s after `AnnounceResult` on a realtime coroutine (`DuelController.Results.cs:40`).
   JAK-23 read that `AnnounceResult` runs in the lethal step, before `Fx.Play` (`FINAL-BLOW-SPEC-2026-12-25.md:67-70`).
   Whether `MSG_WIN` arrives in the same core step as the lethal Damage could not be settled by reading
   (`DuelRunner.Step` hands on every message of one `Process` call, `src/Ygo.Engine/DuelRunner.cs:180-186`). The rule
   in section 3.8 works either way.
6. **The win and lose sounds** play inside `AnnounceResult` (`DuelController.cs:6898-6899`), so possibly before the
   final blow lands. The audio plan moves them; this ticket does not.

## 3. The design, in numbers

All times are seconds at T 1. "x T" and "x s" say how each scales. Non-lethal times scale with T and have no floor.
Final blow times scale with s (floor 0.43), as JAK-23's shatter and today's banner floor (`max(1.4 x T, 0.6)` =
`1.4 x max(T, 0.43)`) do.

### 3.1 Hit-stop

`Stop(a) = 0.06 + 0.08 x clamp01((a - 500) / 2500)` for a non-lethal Damage, x T. The lethal Damage: 0.25 x s.

| Damage | 500 or less | 1000 | 1500 | 2000 | 2500 | 3000 or more | lethal, any |
|---|---|---|---|---|---|---|---|
| Stop at T 1 | 0.060 | 0.076 | 0.092 | 0.108 | 0.124 | 0.140 | 0.250 |
| At 16 events a second (T 0.216, s 0.43) | 0.013 | 0.016 | 0.020 | 0.023 | 0.027 | 0.030 | 0.108 |

- Every Damage event with `Amount > 0` gets one, in every look, battle damage and effect damage alike. Cost and
  Recover get none.
- **What freezes.** At contact, every tween that started before contact holds for the stop (its start moves later by
  the stop; it is not stepped meanwhile). Tweens scheduled for contact or later are not moved: the batch's own
  timeline already counts the stop (below). The hit's own effects are created at contact and are not frozen.
- **What runs through it.** The number, the board flash and shake of this hit, the plate's jolt and HitGlow,
  JAK-23's shatter (its own clock in `BoardView.Defeat.cs`), the reveal trays (their own clock, see risks).
- **The batch's time.** `LifePoints` returns `0.55 x T + Stop(a) x T` for a non-lethal Damage (today `0.55 x T`), so
  later events of the batch, a second hit included, come after the stop.
- **Tempo 0**: none (`Play` returns before the loop, `BoardFx.cs:201-229`).

### 3.2 The strike lands with its number

The strike's tween ends at impact. Its return waits for the damage.

| Step | Today | New |
|---|---|---|
| Attack batch | arrow 0.35 x T, wind-up 0.15 x T, strike 0.15 x T, beat 0.048 x T, return 0.252 x T; holds 0.95 x T | arrow, wind-up and strike as today; the tween ends at impact; the batch holds **0.65 x T** (+ 0.40 x s for Bold's predicted final blow, 3.6). `StrikePending` is true from impact until the strike resolves |
| Between the steps | the speed's timer (fact above) | `DuelController.Update` does not wait for the speed's timer while `Fx.StrikePending` (one condition at `DuelController.cs:3268`). The damage step runs on the next frame |
| Damage batch | the attacker is back home | `Play` finds the attacker again (`ViewAt` with the strike's `From`, fact 2) and puts it in the impact pose (`k` 0.8, scale 1.16, the strike's tilt) before the frame draws. At the first Damage's contact the stop begins; the return (0.252 x T, today's curve) starts when the stop ends |
| A batch with no Damage first (an attack into defence, a negation, `AttackOver`) | | the return plays at delay 0 and the batch's own events start after it (`at` begins at 0.252 x T), so these battles look as today |
| No batch within 0.30 x T of impact (a prompt for you, a pause) | | the attacker returns on its own (`Tick`); the damage, when it comes, gets its stop with no attacker pose |
| `Fx.Clear`, a Tempo 0 batch | | the strike ends, the attacker view (if any) is set home on that frame |

The streak and the impact's glow are on the effects layer, which a redraw does not rebuild, so they carry over.

With this, a battle with damage takes `0.65 x T + Stop + 0.55 x T` (1.26 to 1.34 s at T 1) instead of 1.50 s.

### 3.3 The damage number

**Size** (plate units) at rest, for Damage: `N(a) = round(44 + 40 x W(a))` (JAK-192, owner 2026-12-27: capped at 84 so
the face stays readable; JAK-98 shipped `44 + 66 x W`, to 110). Cost and Recover: 44.

| Damage | 100 | 300 | 500 | 1000 | 1500 | 2000 | 2500 | 3000 | 4000 or more |
|---|---|---|---|---|---|---|---|---|---|
| Size | 44 | 53 | 57 | 63 | 68 | 72 | 75 | 78 | 84 |
| JAK-98's size (until JAK-192) | 44 | 59 | 65 | 76 | 84 | 90 | 96 | 101 | 110 |

The curve is a square root so that mid hits (1000 to 2500) already read big. The ticket gave only the ends.

**Fit.** The drawn glyphs are at most 330 plate units wide. A wider number steps its size down by 2
until it fits, never under 44 (at 84 "−10000" fits, so the fit no longer acts).

**Place and path** (owner decision 1; JAK-192). Born centred at plate (196, 180) (JAK-98: y 150), low on the portrait,
under the face, its glyphs above plate y 231 and clear of the name (y 263) and the turn badge (y 242-268). The face zone
is plate x 20-380, y 4-135 (the portrait hangs at y 4; over the portraits the face, brow to chin, sits in it): the
number's drawn box (glyphs, outline, shadow) stays out of it at the pop's peak and at rest.

What is true at that place, measured by HE-3 (JAK-192's fix round), in plate units:

- **Your title.** When you wear one, its strip (plate x 30 to about 250, y about 166-194: 178-208 wide, 22 tall in
  the play layout, 32 in the developer layout) is where the number is born. The number covers most of it while big
  (0 to 0.70 x T; the title shows again as the number flies): at 3000, 102-131 of its width and all of its height at
  rest, 120-150 at the peak; at 4000 and above, up to 151 at rest and 172 at the peak. By decision the number is not
  moved for the title.
- **The slanted divider** (the portrait's foot, `PortraitClip`, plate (16, 207) to (345, 231)). The drawn box of a big
  number crosses it, the more the bigger: at 3000 by 1.9-2.5 at rest and 10.3-11.0 at the peak, at 4000 and above
  by 4.5-6.1 at rest and 13.4-15.3 at the peak (1000: 1.9 at the peak). Between the face zone's foot and the divider
  at the number's left edge there are about 78 units; an 84-size number draws about 72 at rest and 86 at its 1.2
  peak, so no place and pop of the allowed kind (a slightly smaller peak, a move of 2-4) clears both. HE-3 measures
  and reports the divider; it does not enforce it. Open for the owner (Owner decisions, below).

From contact:

| Design s (x T, the number's clock as today: `HitEnd x max(0.05, T)`) | Bold and Gentle | Reduced |
|---|---|---|
| 0-0.12 | pops 1.2 to 1 (today 1.5), ease-out-back | at rest at once, scale 1 |
| 0.12-0.70 | holds | holds |
| 0.70-0.90 | flies to the chip (eased in and out) and shrinks to the chip's size (24 / N) | holds |
| 0.90 | gone; the chip shows the hit, as today | gone; the chip shows, as today |
| Lethal | fades out where it stands, 0.70-0.90 (JAK-23, unchanged) | holds, then goes; DEFEATED shows that frame (JAK-23) |

The number never sits on the LP row while it is big, so it cannot run into the rolling LP number (JAK-188). Under the
other placement (decision 1, offered) the fix is a gap of `max(14, 0.3 x drawn height)` from the LP number's drawn
right edge and the number held at its first x.

**The LP roll and the jolt start at contact** (owner decision 7). A redraw that lowers a seat's LP during an animated
step records the new target but does not start the roll, the white trail's hold, the jolt or the HitGlow. The seat's
first Damage, Cost or Recover number in the batch starts them (`StartHit`). A seat whose LP changed with no such event
in the batch starts them in `FlushChips`, as its chip does today (`BoardView.Panel.cs:907-920`). Fast-forward
(`FlushChips(null)`), `DropHitsInFlight`, `SetPlayers` and a jump start or snap them at once. A safety net starts a
waiting roll after 2 s. The roll then runs for the whole batch's change, as today; only its start moves.

**Reduced motion's colour change.** From contact to the number's end (0.9 x T), the plate's LP digits and its "LP" tag
take the hit's colour: Damage the low gradient `#FFE6CD` to `#FF5F73` (`BoardView.Panel.cs:1259`), Cost `#FFF1D6` to
`#FFB347`, Recover `#E6FFE9` to `#7CE38B`. One switch on, one switch off: no fade, no pulse. Bold and Gentle keep
today's plate colours.

### 3.4 Flashes

Every flash this ticket touches goes through one limiter: the board flash (`BoardFx.Flash`), the strike's impact glow
and burst, the plate's red HitGlow, and the final blow's white flash.

| | Bold | Gentle | Reduced |
|---|---|---|---|
| Red board flash (a Damage that hits you, or 2000 or more, as today) | `0.15 + 0.30 x clamp01((a - 500) / 3500)`: 0.15 at 500, 0.19 at 1000, 0.28 at 2000, 0.36 at 3000, 0.45 at 4000; 0.5 x T | the same, capped at 0.25 | none |
| The lethal hit | no red flash: one white flash at contact, 0.45, for 0.4 x H x s | white, 0.25 | none |
| Impact glow (the strike) | core alpha 1, burst 1 (as today) | core 0.25, burst 0.5 | no core, no burst, no sparks |
| Plate HitGlow | `0.5 x jolt` (as today) | `min(0.25, 0.5 x jolt)` | none (as today) |

**The limiter** (`FlashLimiter`, real time, not scaled by T, one for the whole board):

- A flash asks for a **slot** when it starts. Flashes that start within 0.05 s of a granted slot ride on it (the
  impact glow, the board flash and the plate's HitGlow of one hit are one flash).
- Bold: a slot is granted when fewer than 3 slots were granted in the last 1.0 s.
- Gentle: also no slot within 0.4 s of the last one.
- A refused flash is not drawn at all (alpha 0 for that hit). The number, the pause and the shake still carry it.
- `Fx.Clear` does not reset it (a jump must not allow a fourth flash); `SetPlayers` does not either.

At 16 events a second, hits chained one per batch come every `0.55 x 0.216 + Stop` = 0.13 to 0.15 s, so about seven
a second: Bold draws the first three of each second, Gentle one every 0.4 s.

### 3.5 Shakes

| | Bold | Gentle | Reduced |
|---|---|---|---|
| Damage under 2000 | none (today 4-8 px from 1000) | none | none |
| Damage 2000 or more | 6 px, 0.35 x T (today up to 18) | none | none |
| Final blow | `12 + 10 x W(a)` px at contact, for 0.35 x H x s (today 22 px at 0.2 of the banner) | 10 px at contact, 0.35 x s | none |
| The strike's own shake (`BoardFx.cs:1811`) | removed: the damage decides (owner decision 5) | removed | none |

The summon and scene shakes are not touched. A lethal hit has one shake (the final blow's), never two.

### 3.6 The final blow

**Hold** `H(a, turn, look) = 1.0 + (Max - 1.0) x K`, with `K = 0.6 x W(a) + 0.4 x clamp01((turn - 2) / 18)` and
`Max` 1.8 in Bold, 1.6 in Gentle and Reduced. `turn` is the board's turn at contact (`BoardState.Turn`; owner
decision 3). H is the FINAL BLOW banner's length, x s.

| Damage, turn | K | Bold H | Gentle H |
|---|---|---|---|
| 200, turn 2 | 0.096 | 1.08 | 1.06 |
| 2400, turn 4 (the FB rows' staging) | 0.505 | 1.40 | 1.30 |
| 3200, turn 2 | 0.535 | 1.43 | 1.32 |
| 200, turn 27 | 0.496 | 1.40 | 1.30 |
| 3200, turn 27 | 0.935 | 1.75 | 1.56 |
| 4000 or more, turn 20 or later | 1 | 1.80 | 1.60 |

**The last lunge's slow-down** (Bold only, owner decision 9). The attack batch cannot know the damage (it comes in the
next step), so it predicts it with the attack arrow's own sums (`BoardView.cs:2537-2558`): a direct attack whose
attacker's ATK is at least the defender's LP, or an attack on a face-up attack-position monster whose ATK difference
is at least the defender's LP. Then the strike segment (wind-up's end to impact) lasts `0.15 x T + 0.40 x s` instead
of `0.15 x T`, eased in. A prediction that misses plays a slow lunge and an ordinary hit; a lethal hit the sums did
not see has no slow-down. Gentle and Reduced: no slow-down.

**The lethal batch's time.** `LifePoints` returns `0.25 x s + H x s + 0.30 x T` for the lethal Damage (today
`0.55 x T + max(1.4 x T, 0.6)`). At T 1 with H 1.40 that is 1.95 s, as today.

**Results** (owner decision 8): shown at `max(AnnounceResult + 2.0 s, the last final blow's hold end + 0.3 s)`,
never later than `AnnounceResult + 4.6 s`. `BoardFx.FinalBlowHoldEndsAt` gives the hold end (-1 when none). Today the
results can cover the banner (FINISHED runs to 2.26 s after contact at T 1, the results come at 2.0 s).

### 3.7 Tempo

| What | Scale | T 1 | T 0.5 | T 0.216 (16 a second) | T 0 (60 a second) |
|---|---|---|---|---|---|
| Hit-stop, non-lethal | x T | 0.06-0.14 | 0.03-0.07 | 0.013-0.030 | none |
| Hit-stop, lethal | x s | 0.25 | 0.125 | 0.108 | none |
| Lunge slow-down | x s | 0.40 | 0.20 | 0.172 | none |
| Final blow hold H | x s | 1.0-1.8 | 0.5-0.9 | 0.43-0.77 | none |
| Lethal batch tail | x T | 0.30 | 0.15 | 0.065 | none |
| Strike return wait | x T | 0.30 | 0.15 | 0.065 | none |
| Number, flash, non-lethal shake | x T (number: `max(0.05, T)`, flash: at least 0.05 s) | as today | | | none |
| Final blow shake | x s | | | | none |
| Flash limiter | real time | 3 a second, Gentle 0.4 s apart | same | same | none |

At T 0 nothing animates: no strike, no stop, no flash, `StrikePending` false; LP snaps and JAK-23's still state shows
at the redraw (FB-11a).

## 4. How it fits JAK-23

JAK-23 is kept as built: its trigger, phases, shatter, timings, DEFEATED tag and hook. Its clock starts at contact
and is not frozen by the hit-stop, so every FB time measured from contact stays. `BoardView.Defeat.cs`,
`PlateShatter.cs`, `ShatterDebris.cs` and `FinalBlowTiming.cs` are not edited.

- **"Gentle: the LP plate cracks"** (ticket) is JAK-23's Gentle look as built: the cracks, a smaller ring, 26 chips,
  no sparks, no lethal jolt (`FINAL-BLOW-SPEC` section 1, FB-16). Nothing new is drawn.
- **The hold** in the ticket was written against the fixed 1.4 s. It becomes section 3.6's H. JAK-23's transient
  (2.05 x s) and the hold are independent: at H 1.5 or more the shatter is already still when the batch ends.

### The final blow's timeline

Seconds from contact at T 1 (s 1); the second column of times is at T 0.216 (s 0.43). H from section 3.6.

**Bold**

| At | At 16/s | What |
|---|---|---|
| -1.05 | -0.31 | The attack arrow (0.35 x T) |
| -0.70 | -0.24 | Wind-up (0.15 x T). `Started("attack")` |
| -0.55 | -0.20 | The slowed last lunge (0.15 x T + 0.40 x s) if the sums predict the kill. `Started("lunge-final")` |
| 0 | 0 | Impact: the impact glow and burst (one flash slot), `impact` sound, `Started("impact")`. The attack batch ends; `StrikePending` |
| 0 + 1 frame | | The damage step's redraw and batch: the attacker back in its impact pose; **contact**: the number (N, over the portrait), the LP roll and jolt start, JAK-23 `FinalBlowContact` (shatter begins, `FinalBlowLanded`), `Started("defeat")`, `HitLanded`, `FinalBlowPlanned`, the white flash (0.45, same slot), the shake (12-22 px). The hit-stop begins |
| 0.045-0.55 | x 0.43 | JAK-23: the cracks spread (unchanged) |
| 0.25 | 0.108 | The stop ends: the attacker returns (0.252 x T); the FINAL BLOW banner starts (H x s), strips clear of the plates. `Started("finalblow-banner")` |
| 0.32-1.04 | x 0.43 | JAK-23: the colour drains |
| 0.70-0.90 | 0.15-0.19 | The lethal number fades where it stands (its own clock, x T) |
| 0.72-0.98 | x 0.43 | JAK-23: DEFEATED fades in at the chip's place, clear of the number (it is over the portrait) |
| 0.25 + 0.5 H | | The banner fades out, gone at 0.6 H (JAK-192: before FINISHED; it fades in over 0.1 H) |
| 0.25 + 0.6 H | | FINISHED appears (0.8 H x s), over no banner |
| 0.25 + H | | The banner's time ends (its band, drawn to 0.6 H, is removed) |
| 2.05 | 0.88 | JAK-23's transient ends: still state |
| 0.55 + H | 0.17 + 0.43 H | The batch's hold ends: `FinalBlowHoldEnded(seat)` |
| results | | `max(AnnounceResult + 2.0, hold end + 0.3)` |

**Gentle**: as Bold except no slowed lunge (the strike reaches impact at -0.15), the white flash at 0.25, the shake 10
px for 0.35 x s, H up to 1.6, JAK-23's Gentle shatter.

**Reduced**: no slowed lunge, no flash, no glow, no burst, no shake. At contact JAK-23 shows the whole still state at
once and snaps LP to 0; the number shows at size N, still; the stop (0.25 x s) holds the attacker; the banner's strips
fade in and out where they stand (no slide); FINISHED appears at its size (no 1.6 pop); DEFEATED shows when the number
goes (0.9 x T). H as Gentle.

**A draw** (both to 0 in one batch): seat 1's contact comes seat 0's lethal time after it (`0.25 x s + H0 x s + 0.30 x
T`). The results wait for the second hold's end.

**A finish with no attack** (burn): no strike and no lunge; contact, stop, banner as above.

### FB rows whose expected values change

| Row | Today's expected value | New |
|---|---|---|
| FB-7b | seat 1's contact `0.55 + max(1.4, 0.6)` = 1.95 s after seat 0's | `0.25 x s + H(2400, 4, Bold) x s + 0.30 x T` = 1.954 s at T 1 (the row computes it from its own copy of the table) |
| FB-10a | hold `0.55 x T + max(1.4 x T, 0.6)` | the same formula as FB-7b (1.954 s) |
| FB-10b | Shattering at about 1.95 design s | unchanged at 2400, turn 4 (1.954 < 2.05). It must not assume Shattering when the expected hold is 2.05 x s or more |
| FB-11b | contact at 0.55 s (the second of 500 then 1900) | `0.55 + Stop(500)` = 0.61 s |
| FB-11d | contact at 0.55 s; LP shown 0 at about 0.1 s | contact at 0.61 s; LP shown 0 at about 0.1 s (the roll starts at the first hit, which is at 0) |
| FB-16a | no board shake in Gentle | one board shake of 10 px at contact (the plate's jolt still off) |

FB-7b and FB-10a land on 1.954 s against today's 1.95 s by chance. They are rewritten to the formula so they track
the new rule; the new row HE-7 uses values that differ from today's.

## 5. Parts

Three parts on files that do not overlap. A and B first write the members listed below with bodies that return
defaults, and say when they compile; C starts then. Only one agent at a time may hold the Unity lock
(`build/.unity-lock`); a compile error in another part's file is not yours: wait and retry.

### Who owns which file

| File | New or changed | Part |
|---|---|---|
| `unity/Assets/Scripts/HitTiming.cs` (+ `.meta`) | new | A |
| `unity/Assets/Scripts/BoardFx.cs` | changed | A |
| `unity/Assets/Scripts/DuelController.cs` | changed | A |
| `unity/Assets/Scripts/DuelController.Results.cs` | changed | A |
| `unity/Assets/Scripts/BoardView.Panel.cs` | changed | B |
| `unity/Assets/Scripts/BoardView.cs` | changed | B |
| `unity/Assets/Scripts/MenuScreens.cs` | changed (words only) | B |
| `unity/Assets/Scripts/DuelController.BoardCheck.Hits.cs` (+ `.meta`) | new | C |
| `unity/Assets/Scripts/DuelController.BoardCheck.Stage1.cs` | changed | C |
| `unity/Assets/Scripts/DuelController.BoardCheck.Stage3a.cs` | changed | C |
| `unity/Assets/Scripts/DuelController.BoardCheck.Stage3c.cs` | changed | C |
| `unity/Assets/Scripts/DuelController.BoardCheck.Defeat.cs` | changed | C |
| `docs/DEVELOPING.md` | changed, after the build | Technical Writer |

Each file has one owner. Untouched: `BoardView.Defeat.cs`, `FinalBlowTiming.cs`, `PlateShatter.cs`, `ShatterDebris.cs`,
`PanelEffects.cs`, `DuelFrames.cs`, `BoardDisplay.cs`, `FxSettings.cs`, every engine and harness file. The one line
that runs the new rows (`DuelController.cs`) is A's; the method it calls is C's. The mutant switches live in the file
that owns the behaviour (A or B); the names and rows list is C's.

### Part A: the timeline (`HitTiming.cs`, `BoardFx.cs`, `DuelController.cs`, `DuelController.Results.cs`)

Builds 3.1, 3.2, 3.4 (the limiter and the board's flashes), 3.5, 3.6, 3.7, JAK-187, the sound hooks, the results wait,
`-hiteffects`, the `-fxshots` keys and the HE stage's call. Test that fails without it: HE-1, HE-2, HE-5, HE-7.

```csharp
namespace YgoCampaign.Game
{
    /// <summary>JAK-98's numbers (docs/dev/HIT-EFFECTS-SPEC-2026-12-25.md): seconds at Tempo 1, sizes in plate units.</summary>
    public static class HitTiming
    {
        public const float StopSmall = 0.06f, StopLarge = 0.14f, StopFinal = 0.25f;
        public const int StopSmallAt = 500, StopLargeAt = 3000;
        public const int NumberMin = 44, NumberMax = 84; // JAK-192 (was 110)
        public const float NumberWidthMax = 330f;
        public const float FlashMin = 0.15f, FlashMax = 0.45f, FlashGentleMax = 0.25f, FinalFlash = 0.45f;
        public const float FlashWindow = 1.0f, FlashGentleGap = 0.4f, FlashSlot = 0.05f;
        public const int FlashesPerWindow = 3;
        public const float ShakeHit = 6f, ShakeFinalMin = 12f, ShakeFinalMax = 22f, ShakeGentleFinal = 10f;
        public const int ShakeHitAt = 2000;
        public const float HoldMin = 1.0f, HoldBoldMax = 1.8f, HoldGentleMax = 1.6f;
        public const float LungeSlow = 0.40f, BannerTail = 0.30f, StrikeWait = 0.30f, StrikeReturn = 0.252f;
        public const float ResultsAfterHold = 0.3f, ResultsLongest = 4.6f;

        /// <summary>sqrt(clamp01((damage - 100) / 3900)).</summary>
        public static float Weight(int damage);
        /// <summary>clamp01((turn - 2) / 18).</summary>
        public static float LengthWeight(int turn);
        /// <summary>Section 3.1, design seconds: x Tempo when not lethal, x FinalBlowTiming.Scale when lethal.</summary>
        public static float Stop(int damage, bool lethal);
        /// <summary>Section 3.3: round(44 + 66 x Weight) for Damage; 44 for Cost and Recover.</summary>
        public static int NumberSize(DuelEventKind kind, int amount);
        /// <summary>Section 3.4: the red board flash's alpha (Gentle capped at 0.25; Reduced 0).</summary>
        public static float FlashAlpha(int damage, DefeatLook look);
        /// <summary>Section 3.5: the board shake in px for this Damage (0: none).</summary>
        public static float Shake(int damage, bool lethal, DefeatLook look);
        /// <summary>Section 3.6: the final blow's hold H in design seconds (x Scale).</summary>
        public static float FinalHold(int damage, int turn, DefeatLook look);
        /// <summary>Section 3.6: the arrow's sums say this attack takes the defender to 0.</summary>
        public static bool PredictLethal(int attack, bool direct, bool defenderFaceUpAttack, int defenderAttack, int defenderLp);
    }

    /// <summary>One for the board: at most 3 flash slots a second (real time), Gentle never two within 0.4 s.</summary>
    public sealed class FlashLimiter
    {
        public static FlashLimiter Shared { get; }
        /// <summary>True: draw it. A flash within FlashSlot of the last granted slot rides on it (true, no new slot).</summary>
        public bool TryStart(float now, DefeatLook look);
        public void Reset();                               // checks only
        public IReadOnlyList<float> DebugSlots { get; }    // the last 64 granted slots' times
        public int DebugRefused { get; }
    }
}
```

`BoardFx` (new public members; everything else private):

```csharp
/// <summary>An attack has struck and waits for its damage step (DuelController steps at once while true).</summary>
public bool StrikePending { get; }
/// <summary>Every Damage at contact (sound hook).</summary>
public event Action<HitMoment>? HitLanded;
/// <summary>The lethal Damage at contact, with its times (sound hook).</summary>
public event Action<FinalBlowPlan>? FinalBlowPlanned;
/// <summary>The lethal batch's hold has ended (sound hook: the win or lose ending).</summary>
public event Action<int>? FinalBlowHoldEnded;
/// <summary>Unscaled time the latest final blow's hold ends; -1 none since the last Clear or new duel.</summary>
public float FinalBlowHoldEndsAt { get; }

// Checks (C reads these)
public IReadOnlyList<(float at, float seconds, int amount)> DebugHitStops { get; }      // last 64
public IReadOnlyList<(float at, float alpha, string what)> DebugFlashLog { get; }       // drawn flashes, last 64: "board", "impact", "final"
public IReadOnlyList<(float at, float strength, float seconds)> DebugShakeLog { get; }  // last 64
public (Rect left, Rect right) DebugBannerRects();      // the FINAL BLOW strips on screen now; zero rects when none
public (float windUpEnd, float impact) DebugLastStrike { get; } // unscaled times of the last strike
public RectTransform? DebugStrikeAttacker { get; }      // the attacker view held in its impact pose, else null

public readonly struct HitMoment
{
    public readonly int Seat, Amount;
    public readonly bool Lethal, Battle;
    public readonly DefeatLook Look;
    public readonly float At, Stop;          // unscaled time of contact; the stop in seconds (scaled)
    public HitMoment(int seat, int amount, bool lethal, bool battle, DefeatLook look, float at, float stop);
}

public readonly struct FinalBlowPlan
{
    public readonly int Seat, Damage, Turn;
    public readonly DefeatLook Look;
    public readonly float Contact, StopEnd, BannerStart, BannerEnd, HoldEnd;   // unscaled times
    public FinalBlowPlan(int seat, int damage, int turn, DefeatLook look, float contact, float stopEnd, float bannerStart, float bannerEnd, float holdEnd);
}
```

What A changes in `BoardFx.cs`:

- `Animate`'s `Tween` gets `float FrozenUntil`; `Run` steps nothing before it. `private void Freeze(float now, float seconds)`
  moves `Start` and sets `FrozenUntil` for tweens with `Start < now` that are not finished.
- `Attack` (3.2, 3.6): the tween ends at impact; `Impact` loses its shake and draws through the limiter; the strike's
  `From`, start, target, tilt and attacker are kept for the damage batch. `Play`: the pose, the return, the wait.
- `LifePoints` (3.1, 3.4, 3.5, 3.6): the stop, the flash alpha, the shake table, the lethal flash and shake at contact,
  `HitLanded`, `FinalBlowPlanned`, the new return values. Contact still runs in the `finally` (FB-11e).
- `Flash(float delay, Color color, float duration, float alpha, string what)`: through `FlashLimiter.Shared`.
- `FinalBlow(float delay, int seat, int damage)`: H x s; strips at `x = ±(plates' right edge + 47)` (A reads it with
  `BoardView.PlatesRightEdgeIn(RectTransform)`, below), so 12 units clear of the plate in both layouts; under Reduced,
  no slide and no FINISHED pop. `BigText` gets a `still` flag.
- `Clear` and the Tempo 0 branch of `Play`: the strike ends, the attacker home, `FinalBlowHoldEndsAt` -1 (on `Clear`).
- Mutants (run time, `BoardView.DebugStage1Mutant`): `henostop` (stop 0), `helatenumber` (the attack batch holds 0.95 x
  T and the strike returns inside it, as today), `heflashfixed` (every board flash 0.45), `henolimit` (the limiter
  grants everything), `heoldshake` (today's shake rules, the strike shake included), `hefixedblow` (H = 1.4,
  `max(1.4 x T, 0.6)` as today), `henoslowmo` (no slow-down), `hecalmflash` (Reduced keeps the 0.35 glow and the
  burst), `hebannerover` (strips at ±640 as today), `hestoptempo` (the stop not scaled by T), `henohooks` (the three
  hook events never raised). `henolimit` is read in `HitTiming.cs`.

What A changes in `DuelController.cs`:

- The step condition (`DuelController.cs:3268`): `&& !_view.Fx.StrikePending` (mutant `hestrikewait` leaves it out).
- `-hiteffects bold|gentle` next to `-reducedmotion` (`DuelController.cs:846`): sets `BoardDisplay.Override` to the
  saved switches with `GentleHits` set. For checks and shots only; never saved.
- `-fxshots` (`DuelController.cs:3302-3350`): new keys `hit-small`, `hit-large` and `finalblow-stop`, raised by
  `Started` as section 6.3 says.
- After the FB stage (`DuelController.cs:5298`): `if (BoardStageOn(rowFilter, "HE")) { ran.Add("HE"); yield return BoardHitRows(folder, Report); }`.

What A changes in `DuelController.Results.cs`: after the 2 s wait (`:40`), wait while
`Time.unscaledTime < _view.Fx.FinalBlowHoldEndsAt + HitTiming.ResultsAfterHold`, at most `ResultsLongest` from the
start. Mutant `heresults` skips the extra wait. For HE-12: `internal float ResultsDueIn(float announcedAt)` returns the
seconds from now the results would show.

### Part B: the plate (`BoardView.Panel.cs`, `BoardView.cs`, `MenuScreens.cs`)

Builds 3.3 (size, fit, place, path, the roll and jolt at contact, Reduced's colour change), the plate's HitGlow through
the limiter with Gentle's cap (3.4), JAK-188, and the words. Test that fails without it: HE-3, HE-9b, HE-13.

```csharp
public sealed partial class BoardView
{
    /// <summary>The latest board's turn (0 before a duel).</summary>
    public int Turn { get; }
    /// <summary>The plates' right edge (the wider of the two) as an x in <paramref name="space"/>'s local units.</summary>
    public float PlatesRightEdgeIn(RectTransform space);

    // StartHit keeps its signature: public void StartHit(int p, DuelEventKind kind, int amount, LpChange why, float tempo)

    // Checks (C reads these)
    /// <summary>Plate p's newest number as born: its size after the fit, its glyphs on screen, the plate point of its centre.</summary>
    public (int size, Rect glyphs, Vector2 platePoint) DebugHitBirth(int p);
    /// <summary>Reduced motion's colour change is on for plate p now.</summary>
    public bool DebugLpHitColour(int p);
    /// <summary>Unscaled time plate p's latest LP roll started; -1 none.</summary>
    public float DebugRollStartedAt(int p);
    /// <summary>Test-only (FB-11d keeps JAK-23's Pending case): the roll and jolt start at the redraw, as before JAK-98.</summary>
    internal static bool DebugRollAtRender;
}
```

What B changes:

- `StartHit` (`BoardView.Panel.cs:809-840`): size from `HitTiming.NumberSize`, the fit, the birth place (196, 150),
  the pop 1.2; it starts the seat's waiting roll, trail hold, jolt and HitGlow (asking `FlashLimiter.Shared` with the
  look, so a refused flash leaves HitGlow at 0 for that hit).
- `StepHit` (`:942-985`): the hold over the portrait, the flight to the chip 0.70-0.90, Reduced still; the lethal fade
  unchanged; the lift (`grazebar`) removed with the old lane.
- `UpdatePanels` (`:1420-1422`): HitGlow capped at 0.25 in Gentle and 0 when its flash was refused.
- `DrawPanel` (`:1219-1270`): Reduced's hit colours on the LP digits and tag while `DebugLpHitColour`.
- `SetLifePoints` (`BoardView.cs:3063-3091`), `FlushChips` (`BoardView.Panel.cs:907-920`), `DropHitsInFlight`
  (`:729-737`), `Update` (`BoardView.cs:3118-3187`): the roll waits for its hit (3.3), with the 2 s safety net.
- `MenuScreens.cs:961`, the row's words: "Bold: big hits shake the board and the final blow holds longest. Gentle:
  softer flashes, never two close together, and only the final blow shakes. Reduced motion always uses Gentle, with no
  flashes."
- Mutants (run time): `helane` (the number born at the chip's place at its new size, as the old lane), `hesmallnumber`
  (sizes 44 to 62 as today), `henocolour` (no colour change under Reduced), `herollrender` (the roll and jolt start at
  the redraw).

### Part C: the checks (`DuelController.BoardCheck.Hits.cs` and the four existing check files)

```csharp
public sealed partial class DuelController
{
    private IEnumerator BoardHitRows(string folder, Action<string, bool> report);          // rows HE-1 to HE-14, the shots
    private static readonly (string name, string rows)[] BoardHitMutantNames;              // section 6.2
}
```

C also: adds `.Concat(BoardHitMutantNames)` to the list in `BoardStage1Mutants` (`DuelController.BoardCheck.Stage1.cs:49`),
removes `grazebar` from `BoardStage1MutantNames` (its code is gone), and edits the rows in section 6.4. C's rows compute
expected values from their own copy of the tables in section 3, never by calling `HitTiming`.

### No two parts share a file

A: `HitTiming.cs`, `BoardFx.cs`, `DuelController.cs`, `DuelController.Results.cs`. B: `BoardView.Panel.cs`,
`BoardView.cs`, `MenuScreens.cs`. C: `DuelController.BoardCheck.Hits.cs`, `.Stage1.cs`, `.Stage3a.cs`, `.Stage3c.cs`,
`.Defeat.cs`. The three lists have no file in common. A calls B's `Turn`, `PlatesRightEdgeIn`, and the existing
`StartHit`, `ViewAt`, `LiveCard`, `LifePoints`, `HumanSeat`. B calls A's `HitTiming` and `FlashLimiter` and the existing
`FinalBlowTiming.LookNow`. C calls the debug members of both.

## 6. Checks

### 6.1 New rows (`-boardcheck`, after the FB rows; `-boardrows HE-` runs them alone)

Staged boards, the check's duel paused, as the FB rows do. Every exit path puts back the window, layout, Reduced
motion, `BoardDisplay.Override`, Tempo, `LifePointRollTime` (`0.7 x T` after each Tempo set, as the FB rows do),
`FlashLimiter.Shared` (reset before each row) and `BoardView.DebugRollAtRender`. A battle is staged as play has it:
`Play([Attack])`, wait until `!fx.Busy`, redraw, `Play([Damage])`. Default: Tempo 1, Bold, play layout, 1920 x 1080,
turn 4. "Frame" means the largest `unscaledDeltaTime` seen in the row; "tol" is 2 frames + 0.02 s.

| Row | Measures | Bounds |
|---|---|---|
| HE-1 | Hit-stop by damage: battle hits of 300, 1000, 2000, 3000, 5000 and a lethal 2400. The stop's length (`DebugHitStops`) and the attacker view's position from contact to stop end, then moving | stop = 3.1's table ± 1 frame; attacker within 0.5 units of its impact pose on every frame of the stop, home within 0.252 s + tol after it |
| HE-2a | The number's delay, staged: Started("impact") to the number's first frame (`DebugLpNumbers` "big"), with the redraw and damage batch on the frame `fx.Busy` goes false | ≤ 1 frame + 0.02 s; `StrikePending` true from impact until the damage batch; the attack batch's hold 0.65 x T ± tol |
| HE-2b | The number's delay in the real duel loop: two bots who don't plan ahead (S3-9's pick, seed 21) at 1 and 4 events a second; the first 3 attacks followed by a Damage step | impact to number ≤ 2 frames + 0.02 s each (today 0.35 s and 0.30 s); at least 3 measured within 120 s, else FAIL "no attacks" |
| HE-3 | The number's size and place for 100, 500, 1000, 2000, 3000, 4000 and 10000, at 1920 x 1080, 1280 x 720, 1280 x 800, both layouts; then a 2400 hit on 4457 LP with a 0.7 s roll: every frame from contact to landing | size = 3.3's table (44 to 84; 10000: the fit, ≤ 330 units wide, 44 to 84); born centred at (196, 180) ± 2 units; glyphs inside the plate and above y 231; the drawn box at the pop's peak (1.2) and at rest out of the face zone (plate x 20-380, y 4-135; JAK-192); its clearance over the slanted divider (plate (16, 207) to (345, 231)) at birth, peak and rest measured and reported, not enforced; with your title worn (1920 x 1080 and 1280 x 720, both layouts) its overlap with the title strip at 3000, 4000 and 10000, peak and rest, in plate units (shot `hit-title-3000-*`); on every frame the number's drawn rect never overlaps the LP number's glyphs (JAK-188) nor the name or turn badge while big |
| HE-4 | Flash alphas: Damage on you of 500, 1000, 2000, 3000, 4000 in Bold and Gentle; the impact glow; the lethal white flash | `DebugFlashLog` alpha = 3.4's table ± 0.005; Gentle ≤ 0.25 every time; the lethal hit logs one "final" and no "board" |
| HE-5 | The limiter at 16 events a second (T 0.216): (a) one batch of 8 Damage events of 2500 on you; (b) 8 battle hits, each its own attack and damage batch back to back; Bold then Gentle | in any 1.0 s window ≤ 3 slots (`DebugSlots`) and every drawn flash (`DebugFlashLog`) within 0.05 s of a slot; Gentle: slots ≥ 0.4 s apart; at least 3 refused in (a) (`DebugRefused`), so the row cannot pass by flashing nothing |
| HE-6 | Shakes (`DebugShakeLog`): Bold 1999, 2000, lethal 200, lethal 4000, an attack into defence with no damage; Gentle 2000 and lethal 2400; Reduced lethal 2400 | Bold: none, 6, 12.0 + 10 x W(200) = 13.6, 22, none; Gentle: none, 10; Reduced: none. Never two shakes for one lethal hit |
| HE-7 | Final blow hold: (200, turn 2), (3200, turn 2), (3200, turn 27) in Bold and Gentle, at T 1 and T 0.5: the banner's length (Started("finalblow-banner") to the end of its time, `DebugFinalBannerUp`: since JAK-192's fix round it is drawn only to 0.6 of it) and the lethal batch's hold | H x s ± tol; hold `0.25 x s + H x s + 0.30 x T` ± tol. (200, 2) Bold holds 1.627 s at T 1, so it differs from today's 1.95 |
| HE-8 | The slowed lunge: Bold direct attack of 2500 into 2400 LP (predicted); Gentle the same; Bold 2500 into 8000 LP | Bold: wind-up end to impact `0.15 + 0.40` ± tol; Gentle and the non-lethal: 0.15 ± tol |
| HE-9a | Reduced motion, every frame of a 3000 battle hit and a lethal 2400 battle hit | no `DebugFlashLog` entry, no shake, no impact glow or burst object alive, HitGlow 0, number scale 1 and its rect still, the banner's centre and its words' centre constant (`DebugFinalBanner` counts the band, bar and words together, while its bar is seen: JAK-192's fix round, after a one-frame false "move" where the words alone were counted on a fade's edge), FINISHED's scale 1; the stop present (3.1's table) |
| HE-9b | Reduced's colour change on that 3000 hit | `DebugLpHitColour(1)` true from contact to the number's end ± 1 frame, false before and after; the LP digits' gradient top `#FFE6CD` |
| HE-10 | JAK-187 and JAK-192: the one horizontal banner (`DebugFinalBanner`: its bar and its words as clipped, on screen) on every frame it is up, 3 sizes, both layouts, with a defeated plate and the other plate jolting from a 3000 hit just before; then every frame of a lethal 2400, Bold, Gentle and Reduced at 1920 x 1080 and 1280 x 720 (`DebugBannerHandOver`); then every frame of a lethal direct 2400 in the same looks and sizes | ≥ 8 px clear of both plates (`DebugFrameRect`), both Banished piles, the turn ring and, in the developer layout, Deck, GY and Extra (`DebugTrayObstacles`, as drawn that frame); inside the field; on no frame the bar's drawn alpha and FINISHED's both above 0.05 (shots `hit-handover-*`, the first frame FINISHED is drawn, and `hit-finished-*`, FINISHED fully up); on no frame DIRECT ATTACK's alpha and the bar's both above 0.05 |
| HE-11 | Tempo: HE-1's 3000 and lethal at T 0.5 and 0.216; T 0 with an attack and a Damage; a `fx.Clear()` while `StrikePending` | stops `Stop x T` and `0.25 x s` ± tol; T 0: no stop, `StrikePending` false, no flash; after Clear: `StrikePending` false and the attacker at home on that frame |
| HE-12 | Hooks: a 1000 battle hit and a lethal 2400 | one `HitLanded` per Damage at contact ± 1 frame with the right `Stop`; one `FinalBlowPlanned` whose `BannerStart`, `BannerEnd` (the band's time, `DebugFinalBannerUp`), `HoldEnd` match the observed ± tol; one `FinalBlowHoldEnded` at `HoldEnd` ± tol; `ResultsDueIn` = `max(2.0, HoldEnd - now + 0.3)` ± 0.02 |
| HE-13 | The roll at contact: a batch of a 0.6 s spotlight then a 2000 Damage on seat 1 | `_lpShown` unchanged and the jolt 0 until contact; `DebugRollStartedAt(1)` = contact ± 1 frame |
| HE-14 | Shots on disk and not blank (section 6.3) | each file exists, over 10 KB, not one colour |
| HE-18 | JAK-192: an attacker drawn at 3000 then 2400 ATK (its "-600 ATK" label up), then its attack: your zone 2 and the opponent's zone 2 directly (lethal), your and their Extra Monster Zone card into a monster; Bold, Gentle and Reduced; a Defense Position card and a card whose ATK and DEF both change (two rows), Bold; at 1920 x 1080 and 1280 x 720; every frame of the label (`DebugFloaters`) from its birth (`Started("floater")`, as the redraw makes it). Then the card's view removed mid-label, and another card summoned into its zone; last the developer layout at 1280 x 720 (reported) | what the label draws, as the quad it is on screen, lies inside the card's picture on all four sides (0.75 px) and never overlaps its name bar, nor its stat line (the Large plate and the face's text box), as the quads drawn that frame (`CardView.DebugFaceQuads`; a leaning attacker turns them); never under DIRECT ATTACK, the banner or FINISHED where they meet (draw order); its centre in the picture's own coordinates moves < 1.5 px (it rides); its baseline within 1 degree of the picture's, half-turned rather than upside down (it turns; the Extra Monster Zone cases lean ≥ 3 degrees); ≥ 9 px on screen (`LabelFloorPx`); seen on at least 3 frames; with the view gone or another card there, its centre moves < 2 units. (JAK-98's fix-round HE-18, the strips and a jolted plate, is in HE-10 now) |

### 6.2 Mutants (each must make its row fail; run each with `-boardrows HE-` and a fresh `-mods`)

| Mutant | Owner file | Breaks | Must fail |
|---|---|---|---|
| `henostop` | `BoardFx.cs` | No hit-stop | HE-1 |
| `helatenumber` | `BoardFx.cs` | The strike returns in its own batch (0.95 x T), as today | HE-2a, HE-2b |
| `hestrikewait` | `DuelController.cs` | The loop waits for the speed's timer after a strike | HE-2b |
| `helane` | `BoardView.Panel.cs` | The number is born at the chip's place, at its new size | HE-3 |
| `hesmallnumber` | `BoardView.Panel.cs` | Sizes 44 to 62 | HE-3 |
| `heface` | `BoardView.Panel.cs` | Born at y 150 (JAK-98's), over the face (JAK-192); the birth-point line catches it first | HE-3 |
| `hepeak` | `BoardView.Panel.cs` | Born at (196, 180) but popping from 1.5: its peak enters the face zone (HE-3's face-zone line) and nears the LP bar (S1-2f's peak) | HE-3, S1-2f |
| `hefinishedover` | `BoardFx.cs` | The banner's old fade (out over 0.8 to 1.0 H), under FINISHED | HE-10 |
| `hedirectover` | `BoardFx.cs` | The banner's start leaves a DIRECT ATTACK still showing (its fade under the band in Gentle and Reduced) | HE-10 |
| `helabelhome` | `BoardFx.cs` | The stat label placed once at its birth, not riding or turning with its card | HE-18 |
| `helabelunder` | `BoardFx.cs` | The labels layer not kept last: DIRECT ATTACK, the banner and FINISHED draw over the label | HE-18 |
| `hestoplate` | `BoardFx.cs` | `finalblow-stop` raised after `defeat` again | HE-15 |
| `heflashfixed` | `BoardFx.cs` | Every board flash at 0.45 | HE-4 |
| `henolimit` | `HitTiming.cs` | The limiter grants every flash | HE-5 |
| `heoldshake` | `BoardFx.cs` | Today's shakes (strike shake, `a / 250`, 22 at the final blow) | HE-6 |
| `hefixedblow` | `BoardFx.cs` | The final blow is 1.4 s as today | HE-7 |
| `henoslowmo` | `BoardFx.cs` | No slowed lunge | HE-8 |
| `hecalmflash` | `BoardFx.cs` | Reduced keeps the 0.35 glow and the burst | HE-9a |
| `henocolour` | `BoardView.Panel.cs` | No colour change under Reduced | HE-9b |
| `hebannerover` | `BoardFx.cs` | JAK-187's left strip again (70 x 1100, 13 units right of the plates), over the top Banished pile (JAK-192; JAK-98's: strips at ±640) | HE-10 |
| `heatkname` | `BoardFx.cs` | The stat label where it was (over the card's top, left at home while the card attacks, under the effects drawn after it) (JAK-192) | HE-18 |
| `hestoptempo` | `BoardFx.cs` | The stop not scaled by Tempo | HE-11 |
| `henohooks` | `BoardFx.cs` | The hooks are never raised | HE-12 |
| `heresults` | `DuelController.Results.cs` | The results never wait for the hold | HE-12 |
| `herollrender` | `BoardView.cs` | The roll and jolt start at the redraw | HE-13 |

All run-time (they read `DebugStage1Mutant` when used, after the check sets it). HE-14 has no mutant.

### 6.3 Shots

**`-boardcheck`**: `board-hit-<look>-<case>-<moment>-<w>x<h>.png`, look `bold`, `gentle`, `reduced`; case `small` (500),
`large` (3000), `final` (2400, turn 4); moment `stop` (contact + half the stop) and `hold` (contact + 0.4 s). At 1920 x
1080 for all 18; the 6 `final` ones also at 1280 x 720. Plus `board-hit-banner-{play,dev}-1920x1080.png` at 0.5 x H
(JAK-187). A person compares small against large (the size and flash differ), Bold against Gentle (softer, no shake
blur), Reduced (still, the LP digits red), and the final blow shots with FB's `board-defeat-*` shots.

**`-fxshots`**: new keys, each the first time in the run: `hit-small` (a non-lethal Damage under 1000, at contact + 0.5
x stop), `hit-large` (a non-lethal Damage of 2000 or more, the same), `finalblow-stop` (the lethal contact + 0.12 x s).
The existing `damage`, `finalblow` and `defeat` stay. Three runs, each with a fresh `-mods` and its own folder: as
saved (Bold), `-hiteffects gentle`, `-reducedmotion`. A run that misses a key logs it in `fx shots done; missing:`, as
today; the 150 s deadline may not see a final blow every run, so a missing `finalblow-stop` is a note, not a failure.

### 6.4 Existing rows

**Edited by C:**

| Row | Change |
|---|---|
| S1-2b | "Inside its plate's pane" (the foreground) becomes: inside the plate and the portrait window above y 231 at 0.56 s (mid-hold), clear of the LP number, the name tab and the turn tag. "−10000" at its fitted size (at most 84 since JAK-192) |
| S1-2f | Its mutant `grazebar` goes (the lift is gone with the old lane). The row keeps its check (no frame of the number touches the LP bar, now over the pop and the flight) and gets `helane` as its mutant |
| S3-9 | Its "holds" comparison skips a batch with a lethal hit (Bold and Gentle final blows hold differently by design). With seed 21 to turn 7 there has been none; the rule keeps the row true if a future seed has one |
| S3-10 | Bold 3000: 1 shake, 1 flash (as today). Bold final blow: 1 shake, 1 flash (today 2, 2). Gentle 3000: 0 shakes, 1 flash of ≤ 0.25 (today 0, 0). Gentle final blow: 1 shake of 10 px, 1 flash ≤ 0.25. Reduced: 0, 0. The same number and chip in all three. Holds equal in all three for the 3000 hit; for the final blow Gentle equals Reduced and Bold is longer by `(0.8 - 0.6) x K(2500, 4) x s` = 0.103 s ± tol. `gentleshake` still fails it |
| FB-7b, FB-10a, FB-10b, FB-11b, FB-11d, FB-16a | Section 4's table. FB-11d also sets `BoardView.DebugRollAtRender = true` so JAK-23's Pending case is still exercised; `fbnopending` still fails it |

**Must still pass unchanged** (with their mutants still failing): S1-2a (the strike's wait for its damage is 0.3 s
there, which is the strike's timeout: the attacker returns on its own, then the number), S1-2c, S1-2d (Reduced: scale 1
and still, now over the portrait), S1-2e (Tempo 0), S1 and S2 rows, S3-0 to S3-8 (S3-7 is the first-run chooser,
which shows no hit), F-1 to F-9 (F-3c: Reduced holds still; `calmmoves`), FB-1 to FB-6, FB-7a, FB-7c, FB-8, FB-9,
FB-11a, FB-11c, FB-11e, FB-12 to FB-15, FB-16b and the FB shots. Mutants re-run: `twonumbers`, `nosword`, `midfield`,
`keepold`, `keephits`, `motion`, `lpdelta`, `gentleshake`, `gentlefast`, `calmmoves`, `colourdefeat`, `fbhold`,
`fbdouble`, `fbnopending`, `fbnofinally`, `fbgentlebold`.

**Other app checks**, each muted, one at a time, fresh `-mods`: `-fxshots` (three runs above), `-replaycheck` (a
replay ends as the duel did), `-rewardscheck` (results after a duel, now possibly later), `-tagcheck`, `-revealcheck`
(the trays beside a hit-stop), `-layoutcheck`. No engine or harness file changes, so no harness tests; run
`--board-words-test` only if `BoardFx.cs`'s log words change (they should not).

## 7. Risks and what a check cannot verify

- **Feel.** Whether 0.06 to 0.14 s reads as weight or as a stutter, whether the slowed lunge feels earned, whether 110
  over the portrait is too much: only a person at normal speed (4 events a second) can say. The checks run fast and
  muted. Play three duels in each look before calling it done.
- **Sound.** Nothing is heard. The hooks are tested for timing (HE-12), not for what a sound stage will do with them.
- **The number over the portrait** covers the character's chin and chest for 0.7 s, and the tag partner's badge
  (328, 178) for wide numbers. JAK-23's impact point (288, 176) lies under it. Look at the `hold` shots.
- **The prediction** for the slowed lunge reads the board as drawn, not the rules: an effect that changes the damage
  (halved, doubled, negated) makes it miss. A miss is a slow lunge and an ordinary hit.
- **Battles get faster**: 1.26 to 1.34 s instead of 1.50 s at T 1, and the damage step comes at once after a strike at
  0.5 and 1 events a second (today 1.35 s and 0.35 s later). Players on the slowest speed may notice.
- **A prompt between the strike and its damage** (a response window for you) was not traced: it is a `IsWaiting`
  state, so the duel loop stops and the strike returns on its own after 0.30 x T. Whether such a prompt shows when you
  have nothing to play could not be read.
- **Frozen tweens.** A long batch with effect damage in the middle freezes what is still running from earlier in the
  batch for up to 0.14 s while later events start on time. The reveal trays keep their own times
  (`BoardView.Tray`, scheduled through `Fx.Schedule`), so a tray may run up to one stop ahead. `-revealcheck` covers
  the trays; look at a burn chain at normal speed.
- **Glyph widths.** The 330-unit fit depends on Barlow Condensed's digit widths, not read here. HE-3 measures it.
- **Flashes outside this ticket.** The card shatter's white flash (`BoardFx.cs:541-542`, alpha 0.9) and summon
  bursts are not limited. They are smaller than the board flash, but a summon right after two hits can make a fourth
  flash in a second. Say so to the owner if HE-5's shots show it.
- **When MSG_WIN arrives** (fact 5) and so exactly when the results start: the results rule works either way; HE-12
  tests the rule, not the core.
- **The win and lose sounds** still play at `AnnounceResult`, possibly before the impact. The audio stage moves them
  to `FinalBlowHoldEnded`.

## Owner decisions

Building can start on these defaults. Each changes what gets built.

1. **Where the big number is born.** Recommend over the lower half of the portrait at (196, 150), then flying into
   the chip: the only place a 110 number fits on the plate, and it fixes JAK-188 by construction. Stage 1 put it at
   the chip's place (its design note A); the ticket's 44 to 110 was written against the old mid-field floater
   (54 to 92). Offered: keep the chip's place, with sizes capped at what fits there (about 44 to 62 at rest, the pop
   up to 1.5) and JAK-188 fixed by a wider gap. Default: over the portrait.
2. **JAK-187 and JAK-188 are fixed here.** Recommend yes: both sit in the code this ticket rewrites. JAK-187: the strips
   move 12 units clear of the plates in both layouts. JAK-188: decision 1. Default: yes, both.
3. **"Duel length" for the final blow** is the board's turn at contact: 0 weight at turn 2, full at turn 20. Recommend
   turns: the player sees them, replays agree, and nothing new is counted. Offered: minutes played (a long think is
   not a long duel), total damage dealt. Default: turns.
4. **Gentle has soft flashes.** The ticket gives Gentle flashes capped at 25%, never two within 0.4 s; stage 3 made
   Gentle flash-free. Recommend the ticket. Offered: Gentle with no flash at all (S3-10 then keeps 0 flashes).
   Default: the ticket.
5. **The strike's own shake goes.** The ticket's table shakes only for damage of 2000 or more; today every strike shakes
   5 to 14 px by ATK, Gentle too (stage 3 kept it). Recommend following the table: a hit's weight comes from its
   damage. Offered: keep the strike shake in Bold only. Default: removed.
6. **The duel steps at once after a strike.** Needed for the number to land on impact at every speed. It makes the
   slowest speeds a little quicker around battles. Default: yes.
7. **The LP roll and the plate's jolt start at contact.** Stage 1 left this for JAK-98 (`BOARD-STAGE1-SPEC-2026-12-17.md:282-284`,
   decided 2026-12-18). Recommend yes: the number, the roll and the jolt then tell one moment. The roll still covers
   the batch's whole change from the seat's first hit. Offered: leave them at the redraw. Default: yes.
8. **The results wait for the final blow's hold** (plus 0.3 s, never under 2 s, never over 4.6 s). JAK-23's decision 7
   defaulted to not delaying the results; the ticket now designs a hold of up to 1.8 s and the audio plan hangs the
   ending on its end, and today the results already cover FINISHED. Recommend waiting. Default: wait.
9. **The slowed last lunge is predicted.** The attack plays before the damage is known; the arrow's sums predict a
   kill. Recommend predicting (right for plain attacks, a harmless slow lunge when wrong). Offered: no slow-down at
   all; or slow the strike only when the damage step is already known (never, today). Default: predict.
10. **One flash for the final blow.** Recommend the lethal hit's white flash replace its red one, so a kill is one bright
    flash, not two. Default: one white flash.
11. **Bold and Gentle final blows hold differently.** Stage 3's rule "the holds are the same in Bold and Gentle"
    (`BOARD-STAGE3-SPEC-2026-12-19.md:225-227`) breaks for the final blow only (Bold up to 0.2 s longer), as the ticket
    asks. Recommend the ticket. Default: different holds; every other hit holds the same in all looks.
12. **Where the ticket and JAK-23 as built meet.** Recommend: (a) "the LP plate cracks" in Gentle is JAK-23's Gentle
    shatter, nothing new; (b) JAK-23's shatter runs through the hit-stop, unfrozen, so every FB time from contact
    stays; (c) the shatter may end before a long hold (H 1.5 or more): the plate rests broken while the banner
    finishes. Default: all three.
13. **The big number crosses the portrait's slanted divider** (open, JAK-192's fix round; 3.3 has the measurements).
    At (196, 180) with sizes up to 84 and the 1.2 pop, a 3000 number's drawn box dips 2-2.5 units past the divider at
    rest and 10-11 at its peak; 4000 and above 4.5-6 at rest and 13-15 at the peak. The allowed fixes (a slightly
    smaller peak, a move of 2-4 units) cannot clear both the divider and the face zone. Options: accept it (in the
    shots the foot rests on the top edge of the name tab, clear of the name's glyphs, the LP number and the turn
    badge, which HE-3 enforces);
    no pop for the plate's number (peak 1.0) and born at about y 174 (3 units each side at size 84, slightly outside
    decision 1's 175-180); or a smaller cap (about 76). Default until decided: accept; HE-3 reports, does not enforce.
