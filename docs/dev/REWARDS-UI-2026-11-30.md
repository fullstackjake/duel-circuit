# Rewards that feel like rewards: results, unlock cards, pack reveal, the Trader button (UI design, 2026-11-30)

Linear: **JAK-34** (results count-up, a celebration that scales, proper unlock cards, a pack reveal with visible
rarity), planned with **JAK-9** (one unlock at a time with its own button; Card Trader on the campaign bar). This is
design only. No code was changed. A spec (`docs/dev/REWARDS-SPEC-<date>.md`) turns it into parts and signatures.

Read first, and the source of every "today" statement here: `CampaignScenes.cs` (results, lines 857-993),
`DuelController.cs` (`ShowCampaignResults` 6176-6256, `ShowTagResults` 1199-1246, the Library and final results
1480-1610), `DuelController.Results.cs` (the 2 s wait, the story queue), `DuelController.Unlocks.cs`,
`CampaignState.cs` (`AfterDuel`, the stamp row), `CardUnlocks.cs` (`GrantKind`, `Grant`), `Leveling.cs`, `Profile.cs`
(`DuelReward`), `DuelTally.cs`, `ShopScreen.cs` (the opening, 796-1600), `PackSounds.cs`, `CardFoil.cs` (prize channel,
`Glint`, `PrizeKind.Sweep`), `Sounds.cs` (throttling, the log, `-mute`), `Sfx*.cs`, `FxSettings.cs`,
`AlbumScreen.Cover.cs` (moments and input), `CampaignScreen.cs` (the bar, `PackNav`, `FitWallet`), `TraderScreen.cs`,
`RecipeBookScreen.cs` (recipe packs), `ControllerSupport.cs`, `UiTheme.cs` / `Typography.cs`. Findings it answers:
PRODUCTION-REVIEW-UI-2026-11-20 finding 3 and items M4/M5; PERSONA-WALKTHROUGH-2026-10-30 finding 3.

---

## 0. Conventions

- **Boxes** are `x, y, w, h` in layout px of the 1920x1080 root. At 1280x720 everything scales by 0.667.
- **Type roles** (`UiTheme.RoleSizes`): Caption 14, Small 16, Body 18, Label 20, Subhead 22, Heading 26, Title 34,
  Display 60. Faces (`Typography.FaceOf`): Caption and Subhead Barlow SemiBold; Small and Body Barlow Regular; Label and
  Heading Barlow Condensed SemiBold; Title and Display Barlow Condensed Bold. Floor 14 (Caption) for chips and pills.
- **Measured** widths below come from the game's own font files (advance widths, no kerning). Examples: "Spend token"
  at Label 88 px; "Quarter Century Secret Rare" at Label 199 px; "BEGINNER BAND CLEARED" at Display 545 px.
- **Colours** are theme roles (`T.Gold`, `T.Unlock`, `T.Good`...). Rarity colours are not theme: they are
  `CardFoil.ColoredName`'s hexes (`RarityColor`, to be made public as `CardFoil.RarityHex(r)`).
- **A moment** is an animation that only decorates. The Album's rules apply to every moment here, unchanged:
  1. Nothing blocks input. Buttons are live from the first frame.
  2. An input (any key, mouse button, or pad button; `AlbumScreen.AnyInputThisFrame`) finishes the moments already
     running this frame, drawn at their end. Then the input acts.
  3. A moment that started this frame (because the input finished the one before it) is left to play its frames.
  4. Reduced motion (`FxSettings.ReducedMotion`) draws every end state at once.
- **Checks** skip moments unless a step asks for them (`DebugSkipCeremony`, default on in every `-*check`), as the Album
  does with its closed cover. Fast runs keep their speed (owner rule: checks run fast; normal speed only for animation
  shots).

---

## 1. The results screen

### 1.1 What it is today

- The board shows its result for 2 s, then `ShowResults` draws everything at its final state.
- Headline "Victory!" / "Defeat" / "Draw" (Display), the circuit line, the opponent's quote.
- Left panel "DUEL POINTS": earning rows and "You have N DP". Right panel: progress chips, the record, the EXP bar
  drawn at its final fill, "120 / 450 EXP to level 7".
- Under the panels, every unlock as an identical olive strip (`T.Unlock`) in gold text, shrinking to Small when many.
- Sounds: `dp` at 0.4 s, then `level_up` (or `rare`) at 0.9 s, then `token` at 1.8 s, whatever is on screen.
- Buttons: Continue (primary), Rematch, Card Shop; a bracket passes its own.
- Continue plays the queued story scenes, then opens the campaign screen. Rematch and Card Shop requeue the story.
- A plain win leaves the space under the panels empty. A loss leaves the DP panel nearly empty.

### 1.2 The new layout (1920x1080)

| Element | Box | Role, colour | Words |
|---|---|---|---|
| Headline | `0, 40, 1920, 96` | Display, `T.Gold` (win) / `T.Text` (loss, draw); outline as today | "Victory!" · "Defeat" · "Draw" |
| Ribbon (tiers Standout, Clear, Crown) | `560, 138, 800, 44` | Subhead; Standout: `T.Unlock` fill, `T.GoldSoft` text; Clear and Crown: `T.Gold` fill, `T.Deep` text | see 1.4 |
| Circuit line | `0, 188, 1920, 30` | Label, `T.TextMuted` | as today ("Beginner Circuit · Match 4 against Vera") |
| Portrait | `80, 232, 340, 560` | `Portraits.Place(box, id)`; no portrait: `T.PanelDeep` plate with the name in Title, centred | the opponent (the lead, in a tag duel) |
| Quote | `460, 232, 1380, 56` | Heading, italic, `T.Quote`; best fit down to Body | "Vera: “...”" as today |
| DP panel | `460, 300, 660, 400` | `T.PanelDeep`; inside as today, 40 px narrower (rows `30, 64+i*44, 420, 40`, amounts `450, ., 180, 40`, divider at 320, total at 334) | "DUEL POINTS" / "STAKES" |
| Progress panel | `1180, 300, 660, 400` | `T.PanelDeep`; chips at y 60 (h 90), record at 170, "LEVEL n" at 270, bar `30, 306, 600, 22`, EXP line at 336 | as today |
| Facts strip | `460, 716, 1380, 64` | four chips `330 x 64`, gap 20, `T.Inset`; label Caption `T.Caption` at `16, 6, 298, 20`; value Subhead `T.Text` at `16, 26, 298, 32`, best fit down to Small | see 1.5 |
| Next line | `460, 792, 1380, 34` | Subhead, `T.Text`, left | see 1.5 |
| Notes | `460, 830, 1380, 30` (a second at 860) | Small, `T.TextSoft` (warnings `T.Warn`) | lines that are not unlocks (1.5) |
| Unlock tray | `460, 892, 1380, 44` | 44x44 kind tiles, gap 8, from the left; text Small `T.GoldSoft` after the last tile | "5 unlocks next" / "1 unlock next" |
| Buttons | y `952`, h `70` | Continue `750, 280` (primary); Rematch `1050, 240`; Card Shop `1310, 240` | unchanged labels |

- Buttons centre on the content column (x 460 to 1840), not the screen.
- With no tally (a replay, a win a check recorded) the facts strip is not drawn. The Next line, notes and tray move up
  80 px. No empty box ever shows.
- With nothing after the panels (no facts, no next, no notes, no unlocks), the buttons move up to y 740.
- The alley's results use the same boxes in the alley theme. Stakes rows replace DP rows, as today.

### 1.3 The count-up

One moment, in steps. Durations are at normal speed. A step with nothing to show is skipped, with no wait.

| Step | Starts | Lasts | What moves | Sound |
|---|---|---|---|---|
| 0. In | 0.00 | 0.25 s | Headline scales 1.15 to 1 and fades in; panels fade in (0.2 s) | none (the board already played `win` or `lose`) |
| 1. Portrait and quote | 0.15 | 0.30 s | Portrait slides 40 px in from the left and fades in; quote fades in | none |
| 2. Clear (tiers Clear and Crown) | 0.40 | 0.12 s a chip, then 0.35 s | Chips not yet lit light one by one; the chip for this match lands last (scale 1.5 to 1); then the ribbon wipes in from the left | `place` 0.5 a chip; `stamp` on the last; `rare` 0.7 with the ribbon |
| 2b. Ribbon (tier Standout) | 0.40 | 0.30 s | Ribbon wipes in | `rare` 0.6 |
| 3. DP rows | after 2 | per row: 0.15 s in, then counts 0 to its amount | Row slides 16 px up and fades; its amount counts | `lp_tick` (`PlayExact`, volume 0.25) every 70 ms, pitch 1.0 rising to 1.25 across the row; `dp` 0.8 at the row's end |
| 4. Total | after 3 | 0.50 s | "You have" counts from `TotalDp - sum(Earnings)` to `TotalDp` | `lp_tick` every 70 ms; `dp` 1.0 at the end |
| 5. EXP | after 4 | 0.60 s fill (ease out); "+N EXP" counts 0.40 s | The bar fills from the EXP before the duel to now | `lp_tick` 0.2 every 90 ms while filling |
| 5b. Level-up (each level, up to 3) | inside 5 | 0.35 s | Bar fills to 100 %, flashes `T.Gold` 0.15 s, "LEVEL n" becomes n+1 with a "LEVEL UP!" chip (scale 1.4 to 1, `T.Good`) beside it; the bar refills from 0 | `level_up` once, on the first wrap only |
| 6. Facts, next, notes | after 5 | 0.20 s | Fade in | none |
| 7. Tray | after 6 | 0.08 s a tile | Tiles pop (scale 0.6 to 1) | `place` 0.35 a tile (`Sounds` already fades repeats) |

- **Row time.** Each DP row counts for `min(0.45, 1.8 / rows)` s, so a long list stays short.
- **Four or more levels at once** animate three wraps, then draw the final level.
- **Totals.** A plain win (two DP rows, no level) runs about 3.0 s. With a level-up, about 3.6 s. A Clear adds about
  0.9 s. The whole count-up is never longer than 4.5 s. A loss runs at 0.7x these times.
- **The EXP before** is `ExpTotal - Exp.earned` through `Leveling.Progress`. `Results` needs `ExpTotal` (the profile's
  EXP after the duel); the builders already have it.
- The `lp_tick` gaps (70 and 90 ms) stay over `Sounds`' 50 ms repeat drop, and `lp_tick` is in `NoRepeatFade`.

**Input during the count-up** (the moment rules in section 0):

| Input | What it does |
|---|---|
| Any key, mouse click on empty space, any pad button | Finishes the whole count-up: every step drawn at its end this frame. Then it acts, and it has nothing to act on (no button has focus during the count-up). |
| Click on Continue, Rematch or Card Shop | Finishes the count-up, then that button acts. |
| Pad A with the virtual cursor on a button | As a click on that button. |

- **Focus.** No button has the keyboard or pad highlight while the count-up runs, so Enter or A finishes it without
  leaving the screen. The highlight lands on the primary button the frame the count-up ends (played out or finished).
- **The sound of a finished count-up.** When an input finishes it, the one most important sound not yet played plays
  once: `level_up` if a level was gained, else `dp`. A finished reward is still heard (the Album plays `prize_glint`
  once under Reduced motion the same way).
- One input finishes all steps, not one step (owner decision 1).

### 1.4 How the celebration scales

The builders already have everything the tiers need: `DuelReward` (`ClearedCircuit`, `UnlockedCircuit`, `Tokens`,
`RoundOpened`, `StampedCup`, `TableCup`), the circuit list (bands), the `DuelTally` (`DamageTaken`, `LowestLp`,
`Turns`, `BiggestHit`, `FinisherCode`; null in a replay or a recorded win), and the screen's own lines (ladder top,
bracket title, alley first clear). Each builder sets `Results.Tier` and `Results.Ribbon`. Nothing is worked out from
the unlock strings.

| Tier | When | Headline | Ribbon words | What it adds |
|---|---|---|---|---|
| **Quiet** | Any loss or draw | "Defeat" / "Draw" in `T.Text` | none | Count-up at 0.7x, ticks at 0.15, the `dp` chimes at 0.5. Facts show what you did. Rematch is the primary (owner decision 2). |
| **Win** | A win with no tier above | "Victory!" in `T.Gold` | none | The full count-up. Facts and the next line fill the page. |
| **Standout** | A win where the tally says **Flawless** (`DamageTaken == 0`) or **Comeback** (`LowestLp <= 1000`); Flawless wins if both | "Victory!" | "FLAWLESS · You took no damage" (320 px) · "COMEBACK · Won from {LowestLp:N0} LP" (305 px) | The ribbon (step 2b). The fact chip that earned it is drawn in `T.Good`. |
| **Clear** | A circuit cleared (`ClearedCircuit`); a Tag Cup cleared; a Library cup cleared or its first Format Master stamp; a bracket title; an alley table's first clear; a ladder rung won | "Victory!" | "CIRCUIT CLEARED · {circuit}" · "TAG CUP CLEARED · {cup}" · "CUP CLEARED · {cup}" · "STAMP EARNED · {cup}" · "TITLE WON · {bracket}" · "TABLE CLEARED · {table}" · "RUNG {n} TAKEN" | Step 2: the chips light up, the last one stamps. The prize row counts last among the DP rows, with a brighter `dp`. |
| **Crown** | The last circuit of a band cleared (the next circuit's band differs, or there is none); the Every Era final won; the top of the Champion's Ladder | "Victory!" | "BAND CLEARED · {band}" · "THE FINAL WON" · "THE TOP OF THE LADDER" | The crown moment (below) before the results screen, then everything Clear has. |

**The crown moment** (before the results screen; a moment by section 0's rules):

| Element | Box | Role, colour | Words (band clear / final / ladder top) |
|---|---|---|---|
| Scrim | `0, 0, 1920, 1080` | `T.Scrim` at 0.9 | |
| Glow | `0, 140, 1920, 800` | `BoardFx.Textures.Glow`, `T.Gold` at 0 rising to 0.55 | |
| Over-line | `0, 300, 1920, 40` | Subhead caps, `T.TextMuted` | "BEGINNER BAND" / "THE EVERY ERA FINAL" / "THE CHAMPION'S LADDER" |
| Big word | `0, 350, 1920, 150` | Display at scale 1.6, `T.Gold`, outline | "CLEARED" / "WON" / "THE TOP" |
| What opens | `0, 520, 1920, 40` | Heading, `T.Text` | "The Novice band opens: Underdog Open" / "Every era, every list: done." / "No one stands above you." |
| Prize | `0, 576, 1920, 32` | Body, `T.GoldSoft` | "+{prize} DP prize · +{n} Card Token(s)" |

- Timing: glow and over-line 0 to 0.3 s; the big word drops in (scale 2.2 to 1.6, 0.25 s) at 0.3 s; the lines fade in
  at 0.7 s; hold to 1.8 s; then the results screen and its count-up start.
- Sounds: `burst` at 0.3 s; `prize_starlight` at 0.5 s (tuned to the music, as every prize chime is).
- Any input finishes it. The results screen then starts, and its count-up plays (rule 3).
- Under Reduced motion there is no crown moment. The results ribbon carries its words.

### 1.5 Filling a plain win

A plain win had two DP rows and nothing else. Now it has, from data the screen already has:

1. **The opponent's portrait** (1.2). 127 portraits ship in `art/portraits`.
2. **The facts strip**, from the `DuelTally`:

| Result | Chip 1 | Chip 2 | Chip 3 | Chip 4 |
|---|---|---|---|---|
| Win | "TURNS" · `Turns` | "BIGGEST HIT" · `BiggestHit:N0` | "FINISHER" · the finisher card's name; "Burn: {name}" for `Finish.Effect`; with no finisher, "MOST IN ONE TURN" · `MostDamageInATurn:N0` | "DAMAGE TAKEN" · `DamageTaken:N0` (`T.Good` at 0) |
| Loss or draw | "TURNS" | "YOUR BIGGEST HIT" | "MOST IN ONE TURN" | "LOWEST LP" · `LowestLp:N0` |

   A tag duel's tally is your team's, so the chips read the same.
3. **The next line** (Subhead):
   - A circuit with matches left: "Next: Match {n} against {name}".
   - Just cleared: "Next: {circuit}, match 1 against {name}".
   - Every match here already won: "Every match here is won. Rematches pay {RepeatWinDp} DP."
   - A loss: "Stuck? The versus screen's Scout button has tips for this deck."
   - The ladder's, the final's and the Library's "next" lines move here from the unlock strips: "Next: rung 4,
     {name}", "Round 3 is next: ...", "Back to the climb: rung {n}, {name}".
4. **Notes** (Small): lines that inform but give nothing. Today they are unlock strips. They become notes:
   "A loss keeps your rung: try again when you're ready", "A lost round is just played again: your other rounds stay
   won", "This win doesn't count toward the {cup} stamp: ...", the bracket's outcome, cap and call lines, "A draw: the
   seat is played again, stakes back", "The night's over: ...", and Moth's rail warning (in `T.Warn`).
5. **The EXP bar moving.** Every duel earns EXP, so every results screen has at least one moment.

### 1.6 Reduced motion and -mute

- **Reduced motion:** no crown moment; the results screen opens at its end state on the first frame (every count,
  the bar, the ribbon, the tray). One sound plays: `level_up` if a level was gained, else `dp`. No `lp_tick`.
  The ribbon and the "LEVEL UP!" chip are drawn (they are text, not motion).
- **-mute:** nothing changes on screen. Every step is timed by the clock, never by a clip's length. `Sounds` still
  logs each request as played (`-mute` zeroes the output after the limiter), so checks assert the sounds by name from
  `Sounds.Log`. Audio itself is never heard in checks; say so in reports.

---

## 2. Unlocks, one at a time

### 2.1 The flow

```
duel ends -> board 2 s -> [crown moment] -> results + count-up -> Continue
          -> unlock card 1 -> ... -> unlock card n -> story scenes (queued, as today) -> campaign screen
```

- The cards come **after** the results screen and **before** the story (owner decision 3). The story's scenes are
  character moments; the cards are what you got.
- **One card at a time.** Each card has its own button(s). Next (primary) goes to the next card. Skip all goes to the
  story.
- **A card's action** (Spend token, Open Recipe Book, Visit the shop, Open the Album, Open my deck) opens that screen
  over the results. Its Back or Close comes back to the **next** card. The results root hides while the shop is up
  (the shop shares its sort order, 14); the Trader, Recipe Book and Album (15) draw over it. Each of those screens'
  `Closed` handler asks `CampaignScenes.ResumeUnlocks()` first and opens the campaign screen only when nothing waits.
- **Rematch or Card Shop on the results screen** with cards waiting: the cards are kept in memory
  (`PendingUnlocks`) with the requeued story, and the next campaign screen shows them before its queued story. A quit
  drops them: they are only announcements; the bar's counts (Trader, Recipe Book, Album, Locker) still show the news.
- **The end.** After the last card (Next) or Skip all: the story plays (`PlayResultStory`), then
  `_campaignScreen.Open(reward.Summary)`, exactly as Continue does today.
- `Results.Unlocks` (the strings) stays filled exactly as today, so the existing checks and logs keep their words.
  The cards are built beside it, typed (`Results.Cards`, a list of `UnlockCard { Kind, Title, Lines, Action, Code,
  Rarity, Count }`).

### 2.2 The card (layout)

The results stay behind, under `T.Scrim` at 0.72.

| Element | Box (screen) | Box (card-local) | Role, colour |
|---|---|---|---|
| Card | `560, 170, 800, 680` | | `T.Panel`, 2 px border in the kind's colour |
| Kind chip | | `40, 24, auto, 32` (text + 24) | Caption caps, `T.Deep` text on the kind's colour |
| Pager | | `600, 24, 160, 32` | Small, `T.TextMuted`, right: "2 of 5" |
| Picture | | `0, 72, 800, 300` | the kind's picture, centred (2.4) |
| Title | | `40, 388, 720, 52` | Title, `T.Text` (a card's name: its rarity colour); best fit down to Heading |
| Lines | | `60, 448, 680, 132` | first line Subhead `T.Text`, the rest Body `T.TextSoft`; up to 4 lines, centred |
| Buttons | | y `596`, h `60` | two: action `120, 270` + Next `410, 270`; one: Next `265, 270` |
| Dots | `560, 864, 800, 16` | | one 10 px dot a card, 8 gap, centred; this one `T.Gold`, others `T.Inset` |
| Skip all | `860, 892, 200, 48` | | Label, `T.Button`; hidden on the last card |

- Next reads "Next" (88 px with "(2 of 5)": the pager already says it, so the label stays "Next"). On the last card
  it reads "Continue".
- Longest titles fit: "Expert Series: Shadows and Storms" is 438 px at Title, inside 720.
- At 1280x720: Title 22.7 px, Body 12 px, chip 9.3 px (the floor).

**Motion.** A card slides up 24 px and fades in over 0.25 s, with its sound (2.4). A gift or bounty card arrives face
down and turns over at 0.25 s (the pack's turn: squash 0.12 s, swap, unsquash 0.14 s), with `PackSounds.Turned`. The
card's face gets `CardFoil.Glint()` and the pack sweep (3.3) at its rarity. Any input finishes the entrance (rule 2),
then acts. Under Reduced motion a card appears at its end state.

### 2.3 The order

1. Gifts from the opponent: rival gift, bond gift, a spare (drop), a bond trade offer.
2. A bounty claimed.
3. Level up (all levels of this result on one card).
4. Card Tokens (every token of this result on one card: levels, the clear's prize, a bounty, a stamp).
5. Recipe unlocked (and a loaner unlocked).
6. New circuit (a new Tag Cup, a new band and a ban list ahead fold into it).
7. New in the Card Shop (sets on sale; the OCG import shelf folds into it).
8. Places that open: the Format Library, the Every Era final, the Back Alley, a new alley table, a guest who can partner.
9. Set complete and its poster; any other new poster.
10. Album stamp(s).
11. Anything else (a generic News card with the old line).

A circuit, cup, title or table **cleared** is not a card: it is the results screen's own celebration (1.4), and its
tokens go on the Card Tokens card. The first circuit's five banners (JAK-9) become five cards: Level 3, Card Tokens
(+2), Recipe, New circuit, New in the Card Shop.

### 2.4 Every card: words, picture, buttons, sound

`{}` are values from the grant or the result. Kind colours are theme roles.

**Level up** (chip "LEVEL UP", `T.Good`). Sound `rare` 0.6 (the count-up already played `level_up`).
- Picture: a 200 px disc (`AlbumMaterials.Disc`) in `T.Gold` with the level in Display, `T.Deep`. Two or more levels:
  a "+{n}" chip on its rim.
- Title: "Level {n}".
- Lines: "+{dp:N0} DP" (the sum of the levels' DP; no line when 0) · "Two levels at once: Level {a} and Level {b}." /
  "{k} levels at once: Level {a} to Level {b}." · "Level {n+1} pays {dp} DP" + " and a Card Token" when it does. At the
  cap: "Max level. Your EXP keeps counting."
- Buttons: [Next].

**Card Tokens** (chip "CARD TOKEN" / "CARD TOKENS", `T.GoldSoft`). Sound `token`.
- Picture: a 180 px gold coin (`AlbumMaterials.Disc`, `T.Gold`, a ★ in `T.Deep`), "×{n}" beside it in Display.
- Title: "+1 Card Token" / "+{n} Card Tokens".
- Lines: "From {sources}." with sources joined by commas and "and": "Level 2", "the {circuit} prize", "Gus's bounty",
  "the {cup} stamp", "the top of the ladder" · "Trade a token at the Card Trader for one copy of any card." (445 px) ·
  "Most cards cost 1 token. Cards printed only as Super or Ultra cost 2, only Secret or rarer 3." · "You have {T}
  token(s)."
- Buttons: [Spend token] / [Spend tokens] (opens the Card Trader over the results; Back returns to the next card) ·
  [Next].

**Recipe unlocked** (chip "RECIPE", `T.Info`). Sound `pageturn`.
- Picture: the recipe's three showcase cards (`CampaignScenes.ShowcaseOf`), 150x218, fanned at -8°, 0°, 8°.
- Title: "{Owner}'s {Deck}".
- Lines: "You beat it, so you can build it." · "The Recipe Book lists its cards and sells recipe packs of them." ·
  owned all: "You already own every card in it."
- Buttons: [Open Recipe Book] (on this recipe, selected) · [Next]. A loaner unlocked: title "Loaner: {Owner}'s
  {Deck}", line "Borrow it with the arrows on any versus screen. Loaners pay half DP.", [Next] only.

**New circuit** (chip "NEW CIRCUIT"; "NEW BAND" when the band changes; `T.Gold`). Sound `rare` 0.7.
- Picture: the first match's portrait, 220x300; no portrait: a plaque in `T.PanelDeep` with the band name in Title.
- Title: "{circuit}".
- Lines: "{band} band · {m} matches · prize {prize:N0} DP" · "First up: {name}." · band change: "A new band: harder
  decks, bigger prizes." · Tag Cup: "Also open: the {cup}. Team up with a duelist you've beaten." · ban list, in
  `T.Warn`: "New ban list ahead: {list}." + " {k} card(s) in your deck must go."
- Buttons: [Next]; with cards that must go: [Open my deck] (the deck editor on your deck) · [Next].

**New in the Card Shop** (chip "CARD SHOP", `T.Info`). Sound `rare` 0.6.
- Picture: a sign plate `T.PanelDeep` with "NEW ARRIVALS" in Title and the year in Display, `T.Gold`.
- Title: "Sets up to {year} are on sale".
- Lines: "{k} new set(s) on the New arrivals shelf." · OCG shelf: "The OCG import shelf is open: packs of cards the TCG
  never printed."
- Buttons: [Visit the shop] (the shop on New arrivals; Back to shop returns to the next card) · [Next].

**A place opens** (chip "NEW PLACE", `T.Info`). Sound `pageturn_2`.
- Picture: a plaque with the place's name in Title.
- Title and lines, by place:
  - "The Format Library is open" · "{n} historic cups, each under its year's list." · "Find it under Library on the
    circuit map."
  - "The Every Era final is open" · "Every cup cleared. Duchess Ilse's six rounds wait on the Library shelf."
  - "The Back Alley" · "A new district, beside the Library on the map."
  - "New table: {table}" · (no second line).
  - "{name} can partner you" · "Pick them for tag duels."
- Buttons: [Next].

**Gift** (chip "GIFT" / "BOND GIFT" / "A SPARE", in the card's rarity colour). Sound: the turn (`PackSounds.Turned`).
- Picture: the card face, 196x286 (`CardView`, the player's picture or the plain card), foil at its copy's rarity,
  condition chip and "NEW" tag as in a pack.
- Title: the card's name, in its rarity colour.
- Lines: rival gift "{Name}'s gift for your first win: their signature card." · bond gift "{Name} trusts you with
  their signature card, at its rarest printing." · drop "{Name} had a spare." · then "{Rarity} · {Condition}". Owed:
  "Gus holds it at the counter until the shop's era reaches it." (no face: a card back with a gold ribbon "HELD").
- Buttons: [See it in the Album] (the Album on that card, `AlbumScreen.Open(null, code)`) · [Next].
- Bond trade offer (chip "TRADE OFFER", `T.GoldSoft`): picture the partner's portrait; title "{Name} will trade";
  lines "Bond 3: one trade for a card from their decks." · "Find Trade beside the partner picker on a Tag Cup."
  [Next].

**Bounty** (chip "BOUNTY", `T.GoldSoft`). Sound: the turn for a card, `token` for a token.
- Picture: the card face (a Recipe card), or the coin (a token), or a card back with "OWED" (no Recipe set).
- Title: "{bounty}" (the bounty's own text).
- Lines: card "Gus pays a card your Recipe still needs: {card}." · token "No Recipe set, so Gus paid a Card Token." ·
  owed "Set a Recipe and Gus pays it from there."
- Buttons: [Next] (the token itself is on the Card Tokens card).

**Set complete** (chip "SET COMPLETE", `T.Gold`). Sound `burst` 0.8, then the framed card's turn.
- Picture: the framed card face (left, 196x286) and the poster's thumbnail (right, 200x286, as the Locker draws it).
- Title: "{set} complete!"
- Lines: "Gus framed a {card} for you · {Rarity} · {Condition}." · "Its poster is in your Locker."
- Buttons: [Hang it on my plate] (sets the poster now, no screen change; the label becomes "On your plate", disabled) ·
  [Next]. Another poster (the final, the ladder, a Combo Breaker): title "New poster: {title}", the same buttons.

**Album stamp** (chip "ALBUM STAMP", `#D9433F` Gus ink). Sound `stamp`.
- Picture: an ink stamp disc in Gus red with a "?" (the Album shows which; nothing is spoiled here).
- Title: "A new stamp waits in your Album." / "{n} new stamps wait in your Album." (the LINES 2.3 words).
- Lines: "Open the Album to watch it land."
- Buttons: [Open the Album] (the Album opens and the stamp lands; Close returns to the next card) · [Next].

**News** (chip "NEWS", `T.TextMuted`). Sound none.
- Picture: none (the title moves up 150 px).
- Title: the old line, best fit down to Heading.
- Buttons: [Next].

### 2.5 Keys on a card

The card's buttons use the shop's keyboard highlight (`ArrowNav`), so the d-pad drives it and A answers it.

| Input | Does |
|---|---|
| Enter, Space, pad A | The highlighted button (Next, when the card opens) |
| Left, Right, d-pad | Moves the highlight between the card's buttons; Down reaches Skip all |
| Pad Y | The card's action, if it has one |
| Esc, pad B | Skip all (on the last card, Continue) |
| Any input during the entrance | Finishes it (rule 2), then acts |
| Mouse | Click any button |

---

## 3. The pack reveal

### 3.1 What exists today

- **Where packs open:** the Card Shop (a pack, "Buy 5", a box), Find in packs over the deck editor and the Album
  (`BuyAndOpenOver`: the same screen, Another/Done), a bracket's Prize Packs and the alley's Contraband Packs
  (`OpenPrizes`). Recipe Book packs have **no** opening: a status line lists the names and plays `rare`.
- **Order:** already rarest last. `Packs.Open` returns least rare first, best last. A box shows its 10 best with the
  promised card last. A Prize Pack shows the slab last (`PrizePacks.RevealOrder`).
- **Layout:** two rows (5, then the rest) of face-down backs, left of a 420 px info panel ("Hover a revealed card to
  read it."). A Prize Pack is one row of five. Cards deal in (scale 0.6 to 1, 0.05 s apart) with `pack_tear` and
  rising `draw` ticks.
- **Cues:** hits (Super Rare and up, `PackOdds.IsHit`) glow through their backs (blue, gold, purple, pink). Click a
  card or Reveal all (0.16 s apart, 0.7 s after an Ultra or better). An Ultra or better wobbles while its glow swells,
  then turns. Sounds: `flip`; a hit adds `rare`; an Ultra or better adds `burst` and its prize chime
  (`prize_secret` / `prize_ghost` / `prize_starlight`). The face gets `CardFoil.Glint()`.
- **After the turn:** the rarity as a coloured 16 px word under the card; the name; a "why" line; the condition chip
  (top left); a tag top right: "NEW" (red), "NEW VERSION" (green), "+{dp} DP" or "4TH COPY" (gold); the original-text
  band. Once all are up: one summary line and maybe Gus's or Kit's line.
- **Buttons:** Reveal all · Next pack / "Another · {price} DP" · Back to shop (or Done). These stay as they are.
- **Gaps:** no pack, no wrapper (Moth's "The odds are on the wrapper" has no wrapper); an Ultra Rare looks like a
  Common once turned except for the word and the fading glow; no Reduced motion handling in the shop's reveal; the
  info panel is empty at the start.

### 3.2 The pacing

- **Keep the grid and rarest last** (owner decision 4). All the cards are visible at once, you choose what to turn,
  and the existing keys work. Reveal all goes in pack order, so the rarest is last.
- **The wrapper first** (owner decision 5). A drawn pack, `680, 300, 300, 480`, in the set's colour (a hue picked from
  the set code, from a fixed list of 8; the alley's Contraband Pack in the alley theme), with the set's name (Heading,
  wrapped to 2 lines), its code (Label) and "9 cards" (Small). Its back prints the odds:
  "{rarity} · {PackOdds.Text}" lines (Moth's line now true).
  - It holds 0.35 s, then tears: the top strip slides off up and to the right (0.25 s) with `pack_tear` (moved here
    from the deal). The cards slide out of it to their slots (0.3 s, 0.04 s apart) with the `draw` ticks.
  - Any input finishes the wrapper and the deal at once: the cards are in their slots, face down.
- **Reveal all, paced by rarity.** Cards below Super Rare turn 0.08 s apart. Then a 0.4 s beat. Then each hit turns on
  its own: 0.35 s apart for Super Rare, 0.9 s for Ultra and up (the spotlight's length).
- **Fast-forward.** An input while Reveal all runs (Reveal all again, Enter, a click, a pad button) finishes every
  reveal at once: all faces drawn, glows settled, no spotlight. Only the best card's sound plays, once.
- **One card's reveal** is a moment too. An input during its anticipation or turn finishes it, then acts (an arrow
  moves the highlight; Enter turns the next one).

### 3.3 The rarity cue

| Rarity | Through the back | On the turn | After (stays) | Sound (unchanged `PackSounds`) |
|---|---|---|---|---|
| Common, Short Print | nothing | the turn | the name; no pill | `flip` |
| Rare | nothing | the turn | pill, silver `#E6EAF2` | `flip` |
| Super Rare (and the Parallel, Starfoil, Mosaic, Shatterfoil kinds) | blue glow (today) | glow flares (today) | pill in its colour; a soft halo at 0.25 | `flip`, `rare` |
| Ultra Rare and up | gold, purple or pink glow (today); wobble (today) | **spotlight** (below) | pill; halo at 0.35 | `flip`, `burst`, its chime at Secret and up |

- **The pill** replaces the 16 px word. Box: under the card, `card.w + 16` wide, 26 tall, at the word's place. Fill:
  the rarity's colour. Text: `#101418`, Label (Barlow Condensed SemiBold 20), best fit down to 16. "Quarter Century
  Secret Rare" is 199 px at 20 and 159 px at 16: it fits a 172 px card's 188 px pill. Dark text on these light hues is
  above 7:1. The name under it moves down 2 px.
- **The halo** is the reveal glow left on at a low alpha, so the hits still read when you look back at the pack.
- **The sweep.** Every Rare-or-better face gets `PrizeKind.Sweep` (the Album's arrival band) at
  `CardFoil.SweepStrength` (Rare and Super 0.18, Ultra to Secret 0.28, Ghost, Quarter Century, Starlight 0.35), once,
  as it turns. The pack reserves its own key range (`0xA1C00000 | slot`, beside the Album's `0xA1B00000`) and clears
  it on Next pack, Another, Back and Done. A copy whose look earns a prized moment (`CardFoil.PrizeOf`: a sealed Gem
  Mint Secret in a Prize Pack) plays `Full` instead, with `prize_ping`.
- **The spotlight** (Ultra and up): the card lifts (scale 1.18, 0.2 s); every other card dims to 60 % (0.2 s); the
  rarity's name shows big above the pack, `0, 128, 1660, 44`, Title, in its colour ("ULTRA RARE", 149 px); hold
  0.5 s; all settles back (0.2 s). The name stays until the next card turns.
- **Tags.** "NEW" and "NEW VERSION" keep their words, colours and place. They pop as the face shows (scale 1.3 to 1,
  0.15 s). No extra sound: nine NEW pops early in the game would be noise.
- **The info panel** starts with the pack's odds instead of "Hover a revealed card to read it.": "In a pack of {set}:"
  then one line per rarity, "{rarity} · {PackOdds.Text}". The first card turned replaces it (as today).
- **The summary** counts the set progress up: "Set 42/60 (+3)" from the old count to the new over 0.4 s, `lp_tick`
  0.2 each.

### 3.4 Where it applies

| Opening | Change |
|---|---|
| Card Shop pack, "Buy 5" | All of 3.2 and 3.3. Next pack skips nothing: each pack has its wrapper. |
| Booster box | No wrapper (the box's summary is up from the start, as today); its 10 best get 3.2's pacing and 3.3's cues. |
| Find in packs (editor, Album) | The same as a shop pack; Another/Done unchanged. |
| Prize Packs (brackets) | Wrapper reads "Prize Pack {i} of {n}". The slab stays last; its turn uses the spotlight and, at Gem Mint Secret and up, the `Full` prize moment. |
| Contraband Packs (alley) | Wrapper in the alley theme with the odds on its back. The cards' rarity look is the same (rarity colours are not theme). |
| Recipe Book packs | **New:** the opening screen over the Recipe Book (owner decision 7), with the 9 cards in rarity order. Buttons: Reveal all · "Another · {price} DP" · Done (back to the Recipe Book, its status line as today). |

### 3.5 Reduced motion and -mute

- Reduced motion: no wrapper (the cards are in their slots; `pack_tear` still plays), no deal-in, no wobble, no squash,
  no spotlight lift or dim, no sweep, no pops. A turn swaps the back for the face in one frame. The pill, the halo and
  the big rarity name still show. The sounds play.
- -mute: as 1.6.

---

## 4. The Card Trader on the campaign bar

- **Where:** right of Card Shop, the last button before Menu. Order: Guests · Lessons · Bounties · Recipe Book ·
  Album · Locker · Card Shop · **Trader** · Menu. `PackNav` packs it like the others; hidden before a campaign starts.
- **Label:** "Trader" with no tokens; "Trader <color=Good>({n})</color>" with `n` tokens (the bar's count style).
  "Trader (12)" is 77 px at Label.
- **Click / key:** opens the shop's Card Trader (`TraderScreen.Open()`); Back returns to the campaign screen (its
  `Closed` handler already does). Key **T**, as B opens the Album: only when nothing covers the button and no text
  field has focus. Pad: the d-pad reaches it; A clicks.
- **Tooltip:** "Card Trader · trade Card Tokens for any card".
- **Room.** Today the buttons take 1,096 px and leave the wallet 316 px. Narrower boxes make room for the new button
  (each still at least its widest label plus 2x16 px):

| Button | Today | New | Widest label (measured) |
|---|---|---|---|
| Guests | 112 | 100 | 48 |
| Lessons | 142 | 124 | "Lessons (3)" 82 |
| Bounties | 176 | 176 | "Bounties (2 open)" 124 |
| Recipe Book | 178 | 152 | "Recipe Book (2)" 111 |
| Album | 120 | 120 | "Album (12)" 73 |
| Locker | 120 | 112 | "Locker (1)" 70 |
| Card Shop | 150 | 132 | 72 |
| Trader | none | 124 | "Trader (12)" 77 |
| Menu | 160 at x 1720 | 120 at x 1760 | 37 |

  The row then ends at x 1746 and starts at 594: the wallet keeps 300 px. Its longest line ("1,234 cards (567
  different) · 89 packs opened", 304 px at 16) draws at about 15 px, above the floor. Before Gus's bounties open, the
  wallet keeps 490 px.
- **The wallet** drops "   {n} tokens" from its first line: the button shows them (owner decision 8).

---

## 5. Keys, states and checks

### 5.1 Keys and pad

| Screen, state | Keyboard | Mouse | Pad |
|---|---|---|---|
| Crown moment | Any key: finish | Any click: finish | Any button: finish |
| Results, count-up | Any key: finish the count-up (no button has focus) | Click empty: finish; click a button: finish, then it acts | Any button: finish; A on a button: as a click |
| Results, settled | Enter/Space: Continue (highlighted); Left/Right: Continue, Rematch, Card Shop; Esc: nothing | Click | d-pad moves the highlight; A acts; B nothing |
| Unlock card, entrance | Any key: finish, then acts | Any click: finish, then acts | Any button: finish, then acts |
| Unlock card | 2.5 | Click | 2.5 (A, Y, B) |
| Target screen over a card (Trader, Recipe Book, shop, Album, editor) | that screen's keys; its Back returns to the next card | | its B returns to the next card |
| Pack wrapper and deal | Any key: finish | Any click: finish | Any button: finish |
| Pack, revealing | Arrows: highlight; Enter/Space: turn it (today); **R**: Reveal all; any key during a reveal: finish it, then acts | Click a card: turn it; Reveal all | d-pad: highlight; A: turn; **Y**: Reveal all |
| Pack, Reveal all running | Any key (R again included): fast-forward | Any click: fast-forward | Any button: fast-forward |
| Pack, summed up | as today (Another, Done stay clicks) | | |
| Campaign screen | **T**: Card Trader (beside B: Album) | Trader button | d-pad to Trader, A |

### 5.2 Every state

| State | Enters | Leaves | Drawn |
|---|---|---|---|
| R0 Board wait | the duel ends | 2 s (`ShowResultsSoon`) | the board, as today |
| R1 Crown | tier Crown, motion on | 1.8 s or input | 1.4 |
| R2 Count-up | the results open | played out, input, or a button | 1.3 |
| R3 Settled | R2 ends | Continue (to U, or S with no cards), Rematch, Card Shop | final values; the primary highlighted |
| U1 Card entrance | Continue, Next, or a return | 0.25 s or input | 2.2 |
| U2 Card | U1 ends | Next (U1 of the next, or S), Skip all (S), an action (U3) | 2.2 |
| U3 Away | a card's action | that screen's Back/Close (U1 of the next card, or S after the last) | the target screen |
| U4 Held | Rematch or Card Shop from R2/R3 with cards | the next campaign screen open (U1 of the first) | nothing |
| S Story | the cards end | its scenes end | the story screen, as today |
| C Campaign | S ends | | `Open(reward.Summary)` |
| P0 Wrapper | a pack opens | 0.35 s hold + 0.25 s tear, or input | 3.2 |
| P1 Deal | P0 ends | 0.3 s + 0.04 s a card, or input | 3.2 |
| P2 Face down | P1 ends | a turn | backs, glows through hits |
| P3 Turning (per card) | a click, Enter, Reveal all | its end, or input | 3.3 |
| P4 Spotlight | an Ultra or better turns | 0.9 s, or input | 3.3 |
| P5 Summed up | the last card turned | Another / Next pack / Done / Back to shop | the summary, the voice line |

### 5.3 Check rows

Each row names the check, its shot, and what it asserts. Each would fail if its feature broke. The new steps turn
`DebugSkipCeremony` off and run at normal speed; every other step keeps it on.

**Results (`-campaigncheck`)**

| # | Step | Shot | Asserts |
|---|---|---|---|
| R1 | A plain win's results, 0.3 s in | `results-count-0` | "You have" reads `TotalDp - sum(Earnings)`; the bar's fill is the EXP before the duel |
| R2 | 1.2 s in | `results-count-mid` | the DP shown is strictly between before and after |
| R3 | played out | `results-count-end` | DP reads `TotalDp`; the fill and `ExpLine` are final; Continue highlighted |
| R4 | a key at 0.5 s | | the next frame every value is final; `DebugCeremoniesFinished` +1; the screen is still open (the key pressed nothing) |
| R5 | a click on Continue at 0.5 s | | the count-up finished and the first card (or the story) is up |
| R6 | under -mute | | `Sounds.Log` has 3 or more `lp_tick`, at least one `dp`, and `level_up` exactly once when a level was gained |
| R7 | Reduced motion on | `results-reduced` | final values on the first frame; no `lp_tick` in the log; one `level_up` or `dp` |
| R8 | tally Flawless, then Comeback | `results-flawless` | `Tier == Standout`; the ribbon's words; the earning chip in `T.Good` |
| R9 | the last Beginner circuit cleared (the existing `results-unlock` step) | `crown-0`, `crown-end`, `results-clear` | `Tier == Crown`; the crown moment showed "BEGINNER BAND" / "CLEARED"; the ribbon "BAND CLEARED · Beginner" |
| R10 | a circuit cleared mid-band | `results-circuit-clear` | `Tier == Clear`; every chip lit; the ribbon "CIRCUIT CLEARED · {name}" |
| R11 | a loss | `results-loss` | `Tier == Quiet`; the headline in `T.Text`; Rematch is the primary (if decision 2 holds); the facts' four loss chips |
| R12 | a plain win with a tally | `results-plain` | four fact chips with the tally's values; the next line "Next: Match {n} against {name}"; the portrait drawn when `Portraits.Has` |
| R13 | a win with no tally | `results-no-tally` | no facts box; the next line at y 716; nothing overlaps (rects) |
| R14 | a ladder loss | | "A loss keeps your rung: ..." is a note, not a card (`Cards.Count == 0`) |

**Unlock cards (`-campaigncheck`)**

| # | Step | Shot | Asserts |
|---|---|---|---|
| U1 | the Beginner clear's Continue | `unlock-1` ... `unlock-n` | `DebugUnlockKinds` is in the 2.3 order: Level, Card Tokens, Recipe, New circuit, New in the Card Shop (gifts first when the boss's first win pays one); exactly one card shown at a time |
| U2 | the Card Tokens card | | "+{n}" equals the levels' tokens plus `reward.Tokens`; "You have {T} tokens." equals `profile.Tokens` |
| U3 | Spend token | `unlock-trader` | the Trader is open over the results; its Back shows the next card (pager "4 of 5"); the campaign screen is closed |
| U4 | Open Recipe Book | | the Recipe Book is open on that recipe (`DebugSelected` is its deck); Close shows the next card |
| U5 | Visit the shop | | the shop is open on New arrivals; Back to shop shows the next card |
| U6 | Skip all | | the story plays, then the campaign screen with `reward.Summary`; the queue is empty |
| U7 | Next on the last card | | the label read "Continue"; then as U6 |
| U8 | Rematch with cards waiting | | the versus shows; `PendingUnlocks` keeps them; the next campaign screen open shows card 1 first |
| U9 | the set-complete card (the poster step) | `unlock-set` | Hang it sets `profile.Poster` to the set's poster; the button reads "On your plate" |
| U10 | the Album stamp card | | Open the Album opens it and the stamp lands; Close shows the next card |
| U11 | a rival gift card | `unlock-gift` | the face shows the gift's code; `flip` in the log; the rarity line equals `Rarities.Name` |
| U12 | keys | | Enter = Next; Right then Enter = the action; Esc = Skip all; pad Y = the action (`ControllerSupport` debug press) |
| U13 | `LastResults.Unlocks` | | the same strings as before this change (the old asserts still pass unchanged) |

**Pack reveal (`-shopcheck`)**

| # | Step | Shot | Asserts |
|---|---|---|---|
| P1 | a bought pack, 0.2 s in | `pack-wrapper` | the wrapper shows the set's name and code and its odds lines |
| P2 | after the deal | `pack-closed` | 9 backs; a glow on each hit, none on the rest |
| P3 | Reveal all | | turn order matches the pack's order; rarities never go down; the last turned is the rarest |
| P4 | all turned | `pack-revealed` | each Rare-or-better has a pill whose text is `Rarities.Name` and whose fill is its rarity colour; Commons have none |
| P5 | an Ultra Rare turning (a seeded pack) | `pack-spotlight` | the other cards dimmed (alpha 0.6); the big name "ULTRA RARE" in its colour |
| P6 | sweeps | | one pack-range `CardFoil.Prizes` run per Rare-or-better turned; 0 left after Next pack and after Back |
| P7 | Reveal all, then R at once | | every face drawn in the next frame; one chime (the best card's) in the log after the press |
| P8 | tags | | NEW tags equal the pulls marked new; NEW VERSION tags equal the new versions |
| P9 | buttons | | `DebugOpeningButtons` reads as before at each stage (Reveal all, Next pack / Another, Back to shop / Done) |
| P10 | a Recipe Book pack | `recipe-pack-open` | the opening screen with 9 cards over the Recipe Book; Done returns to it; the status line as today |
| P11 | a Prize Pack with a Gem Mint Secret slab (the copies check's) | `prize-pack-slab` | the slab is last; the `Full` prized moment ran |
| P12 | Reduced motion | `pack-reduced` | no wrapper; slot scale stays 1 through a turn; no sweeps; the pills drawn |
| P13 | the info panel before a turn | | it lists the pack's odds lines |

**Campaign bar (`-layoutcheck`, `-campaigncheck`)**

| # | Check | Asserts |
|---|---|---|
| B1 | `-layoutcheck` | `DebugNavLabels` ends "... Card Shop, Trader"; no button is narrower than its label plus 32; `DebugLongWallet` fits at a size of 14 or more |
| B2 | `-campaigncheck` | the Trader label reads "Trader ({n})" for `profile.Tokens = n`, "Trader" at 0 |
| B3 | `-campaigncheck` | T opens the Trader; Back returns to the campaign screen; T does nothing while a text field has focus |
| B4 | `-campaigncheck` | the wallet's first line has no "tokens" (if decision 8 holds) |

---

## 6. Research (pages read, nothing downloaded)

From search summaries; not checked in the games themselves.

- **Hearthstone:** face-down cards glow by rarity before they turn (rare blue, epic purple, legendary orange; commons
  none). We keep the glow-through-back, as today. ([hearthstone.wiki.gg, Card packs](https://hearthstone.wiki.gg/wiki/Card_packs))
- **MTG Arena (2023):** players choose to reveal each rare one by one or press Reveal All. That is our grid with
  Reveal all and fast-forward. ([MTG Arena Zone, 2023.29.0 patch notes](https://mtgazone.com/2023-29-0-patch-notes/))
- **Pokémon TCG Pocket:** the tear follows the finger; a rare pack gets its own light animation. That is our wrapper
  and the spotlight; we auto-tear (decision 5). ([dotesports](https://dotesports.com/?p=1316626), [Game8](https://game8.co/games/Pokemon-TCG-Pocket/archives/474500))
- **Marvel Snap:** rarity shows in the border's colour, with more motion at each tier. That is our pill colour and
  the halo and spotlight growing with rarity. ([Pro Game Guides](https://progameguides.com/marvel-snap/marvel-snap-card-levels-explained/))
- **Balatro:** the payout is a fast tally that "clinks", and the size of the effect tells the size of the number. That
  is our count-up: short, ticking, with tiers that grow. ([AV Club](https://www.avclub.com/balatro-hones-the-art-of-making-numbers-go-up), [design analysis](https://blakecrosley.com/guides/design/balatro))

---

## 7. Owner decisions

Only questions that change what gets built. Recommendation first. The build can start on the recommendations.

1. **What one input skips in the count-up.**
   - **(a) Recommended:** the whole count-up (the Album's rule: everything running finishes). One sound plays so the
     reward is heard.
   - (b) The current step only (two or three presses to skip all).
   - (c) Nothing skips; inputs wait (breaks "nothing blocks input").
2. **Losses.**
   - **(a) Recommended:** the Quiet tier: a shorter, softer count-up, the facts, and Rematch as the primary.
   - (b) The Quiet tier with Continue still primary.
   - (c) No count-up on a loss (final values at once).
3. **Cards or story first.**
   - **(a) Recommended:** unlock cards, then the story scenes.
   - (b) Story scenes, then the cards.
   - (c) Cards on the campaign screen, after the story.
4. **Pack pacing.**
   - **(a) Recommended:** the grid, rarest last (as today), with the spotlight for Ultra and up.
   - (b) One card at a time from a stack (tap through), rarest last.
   - (c) The grid in printed pack order (the rare slot where the set prints it).
5. **The wrapper.**
   - **(a) Recommended:** it tears by itself after 0.35 s; any input tears it at once.
   - (b) Click (or Enter, or A) to tear.
   - (c) No wrapper.
6. **A speed setting.**
   - **(a) Recommended:** none. Fixed short times; any input finishes; Reduced motion draws final states.
   - (b) Settings > Effects gets "Rewards: Full / Quick" (Quick halves every time and skips the crown moment).
7. **Recipe Book packs.**
   - **(a) Recommended:** open them on the pack screen (wrapper, reveal, Another/Done).
   - (b) Keep the status line.
8. **The Trader button and the wallet.**
   - **(a) Recommended:** its own "Trader ({n})" button after Card Shop, the other buttons narrower (section 4), and
     the tokens off the wallet line.
   - (b) The same button, and the wallet keeps its tokens.
   - (c) No new button: the wallet's token count becomes a button.
9. **The crown moment.**
   - **(a) Recommended:** a full-screen moment for a band clear, the final and the ladder's top.
   - (b) Those get the Clear tier's ribbon and chips only.

Not decided here, with the default this doc uses: Standout thresholds (no damage taken; 1,000 LP or less); cards
kept in memory only, not in the save; the gift card's Album button; T as the Trader's key.

---

## 8. What was not done

- No code was run or changed. Nothing was seen in the app.
- Widths were measured from the font files' advance widths, without kerning. Unity's text may differ by a few px.
- Timings are designed, not felt. The Evidence pass should shoot R1-R3 and P1-P5 at normal speed and judge them.
- Sounds are named from `Sfx*.cs`. None was heard: checks run muted.
