# Rewards that feel like rewards (spec, 2026-11-30, Linear JAK-34 with JAK-9's unlock cards and Trader button)

Design: [REWARDS-UI-2026-11-30.md](REWARDS-UI-2026-11-30.md) (UI Designer). This spec fixes the owner's decisions and
how the build is split. Written against `main` bb8127f. The code wins.

## Owner decisions

Decided (owner, 2026-11-30), through a form:
1. **Pack reveal: the grid, rarest last** (as today), Ultra Rare and up get the spotlight, every Rare+ a foil sweep and
   a rarity pill.
2. **The wrapper tears by itself** after 0.35 s; any input tears it at once.
3. **Losses: the Quiet tier with Rematch as the primary button** (DP and EXP still count, softer and shorter).
4. **No speed setting:** short fixed times; any input finishes the whole count-up.

Defaults taken (the design's recommendations; say if one should change):
5. One input finishes the **whole** count-up (the Album's moment rule); no button has focus until it ends.
6. **Unlock cards first, then the story scenes**, then the campaign screen.
7. **Recipe Book packs open on the pack screen** like shop packs.
8. **"Trader (n)" is its own campaign-bar button** after Card Shop, key T; the wallet drops its token count.
9. **The Crown moment** (full screen) for a band clear, the Every Era final and the ladder's top.
10. The three crown lines in the design are placeholders a Narrative Designer may reword.

## Build split (two Unity agents on files that don't overlap)

- **Part R, results and unlock cards (Unity Architect):** CampaignScenes.cs (results screen, count-up, tiers, fact
  chips, unlock cards), CampaignState.cs (typed unlock cards beside `Results.Unlocks`, which keeps its strings),
  CampaignScreen.cs (the Trader button, pending cards on the next campaign open), TraderScreen.cs (only if the button
  needs a hook), DuelController.cs (wiring), a new DuelController.RewardsCheck.cs called from `-campaigncheck`.
  Design sections 1, 2, 4, 5 (R and U and B rows).
- **Part P, the pack reveal (Unity Architect):** ShopScreen.cs (the opening: wrapper, paced reveal, rarity pills,
  spotlight, tags, info panel on the odds), CardFoil.cs (the pack key range `0xA1C00000`, `RarityHex` if needed),
  RecipeBookScreen.cs (its packs open on the pack screen), a new DuelController.PackCheck.cs called from
  `-shopcheck` (DuelController.Shop.cs for the hook). Design sections 3 and 5 (P rows).
- **Shared Unity:** only one Unity process or app check may run at a time. Before any Unity batch build or app run,
  take the lock: `mkdir /Users/jeykjoseph/Games/YgoCampaign/build/.unity-lock` (retry every 30 s until it succeeds);
  remove it with `rmdir` right after. Never hold it while editing.

## How to verify
The design's 44 check rows (R1-R14, U1-U13, P1-P13, B1-B4), each failing without its feature; reruns of
`-campaigncheck`, `-shopcheck`, `-layoutcheck`, `-focuscheck`, `-albumcheck`, `-editorcheck`, `-copiescheck`; the
harness `--campaign-test`, `--texts-check`, `--audio-check`. Screenshots of the count-up mid-way and the pack reveal at
normal speed for the owner's look at the feel.

## As built (2026-11-30)

Written from the code after the build. Where this differs from the design or the spec above, the code wins.

**Owner decisions, as built.** The pack reveal is the grid with the rarest last; Ultra Rare and up get the spotlight, every
Rare and up a sweep and a pill. The wrapper tears by itself after 0.35 s. A loss uses the Quiet tier with Rematch (or the
ladder's or alley's own try-again button) as the main button. There is no speed setting: any input finishes the whole
count-up.

**Results (`CampaignScenes.cs`).** `RewardTier { Quiet, Win, Standout, Clear, Crown }`. `TierOf` reads the builder's tier
(Clear, Crown), else the tally: no damage taken or a lowest LP of 1,000 or less is Standout. The count-up runs in steps (in,
portrait, chips and ribbon, DP rows, total, EXP with up to three level wraps, facts, tray). A loss runs at 0.7x; nothing
runs past 4.5 s. The crown moment lasts 1.8 s. Facts are four chips from the `DuelTally` (`FactsOf`); a comeback swaps
"DAMAGE TAKEN" for "LOWEST LP". No button has focus until the count-up ends. Reduced motion and `DebugSkipCeremony` draw
the end state on the first frame with one sound (`level_up`, else the final `dp`).

**Unlock cards.** `UnlockKind { Gift, TradeOffer, Bounty, Level, Tokens, Recipe, Circuit, Shop, Place, SetComplete,
Poster, Stamp, News }` and `UnlockAction { None, Trader, RecipeBook, Shop, Album, Deck, Poster }` in `CampaignState.cs`.
`Results.Cards` sits beside `Results.Unlocks`, which keeps its strings. `CampaignState.MergeUnlocks` joins the cards of
several results into one Level card and one Card Tokens card, and orders them. `PendingUnlocks` holds the cards a Rematch or
Card Shop left; memory only, a quit drops them. Only the first button (Continue) shows the cards. A card's action opens its
screen over the results; that screen's close calls `CampaignScenes.ResumeUnlocks()`. The shop and the deck editor hide the
results while they are up; the Poster action works in place. Keys: Enter or Space is Next; Left and Right move between
buttons; Esc is Skip all; the test pad's Y is the action and B is Skip all.

**Trader button.** `CampaignScreen` has "Trader" after "Card Shop" ("Trader (n)" with tokens), key T, a tooltip, and it sits
in the arrow-key order. The wallet no longer shows the token count. `TraderClicked` closes the campaign screen and opens the
Trader; its Back returns to the campaign screen.

**Pack reveal (`ShopScreen.cs`, `CardFoil.cs`).** A drawn wrapper in one of 8 hues picked by an FNV-1a hash of the set
code (the alley's Contraband Pack uses the alley theme), with the odds on it. It holds 0.35 s, tears (0.25 s), and the cards
slide out (0.3 s, 0.04 s apart). Reveal all turns cards below Super Rare 0.08 s apart, waits 0.4 s, then turns a Super Rare
0.35 s apart and an Ultra Rare or better over its 0.9 s spotlight. Any input while it runs fast-forwards: all faces, no
spotlight, only the best card's sounds. Rare and up get a pill (`CardFoil.RarityHex`) and a 0.48 s sweep keyed in the pack
range `0xA1C00000`. A copy that earns a prize (a sealed Gem Mint Secret) gets the full prized moment. `OpenOnNewArrivals`
serves the Shop card. `RecipeBookScreen` buys a recipe pack and opens it on the pack screen (no pack is sold for a complete
recipe); `AlbumScreen.OpenOnCard` serves the gift card's "See it in the Album".

**Checks.** `DuelController.RewardsCheck.cs` (R1-R14, U1-U13, B1-B4; `-rewardscheck <folder>`, also the end of
`-campaigncheck`, B1 at the end of `-layoutcheck`) and `DuelController.PackCheck.cs` (P1-P13, run from `-shopcheck`). The
switches `DebugSkipCeremony`, `DebugSkipUnlockCards` and `ShopScreen.DebugSkipMoments` default on only for `-*check`
launches.

**Known, not tested.** The sounds were never heard (checks run muted; `Sounds.Log` is asserted). A real gamepad was not
used (a test pad was). Windows was not run. The feel of the timings is the owner's to judge.
