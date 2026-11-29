# Deck editor: trade Card Tokens for a card, and the duel behind Find in packs (spec, 2026-11-29)

Owner request (2026-11-29):
- "When you are on the deck edit screen and go from looking at a card to the purchase part, there's a visible duel in
  the background." A bug.
- "I also want to be able to buy a card with a token right from the deck edit screen if I have any and enough tokens."

Written against `main` b56df4b. The code wins.

## 1. The bug: the duel board shows behind the editor's buy flow

Path: deck editor (campaign) → look at a card (the reading view, or the selected card's panel) → Find in packs (P or
the button) → buy a pack (`BuyPackFromEditor` → `ShopScreen.BuyAndOpenOver`, which hides the shop's own parts and its
background fill and shows only the opening over the editor). Somewhere on this path the duel board is visible behind.
Reproduce it in the app first, with a screenshot at each step (reading view, Find panel, buy confirm, the opening,
Another, Done, back in the editor), name the step and the cause, then fix it at the cause. Nothing behind the editor's
screens may show the board at any step, at 1280x720 and 1920x1080.

## 2. The feature: trade Card Tokens from the deck editor

**What the player gets.** In the editor's **Find in packs** panel (campaign only, where the panel exists), a **Card
Trader** row sits above the packs whenever the player has **at least one Card Token**:
- Enough tokens and the card can be traded: a primary button "Trade 2 Card Tokens for it" with "You have 5." beside it.
- Can't trade: the same row, disabled, with the Trader's reason in its words (`TraderScreen.Reworded`): "It costs 3 Card
  Tokens and you have 1", "Enough for a deck", "First printed in 2008; the shop's era is up to 2004", etc.
- No tokens at all: no row (the owner's "if I have any").

Pressing it (or its key) asks the Trader's own confirm: "Trade 2 Card Tokens for **Dark Magician**?" (Trade / Not now).
On Trade: the same rules and effects as the Card Trader screen, nothing new:
- `CardTrader.Trade(code, profile, shopYear, printings, cards, pool)`; one copy at its least rare printing, Source Shop,
  Paid 0, the `token` sound; save; `CampaignState.CheckSets()` (sets, posters, Album stamps) and its status clause.
- The panel rebuilds in place: the own line, the row (fewer tokens, or "Enough for a deck"), the cursor kept.
- The editor's card list and counts refresh, so the new copy can go in the deck at once.

**Rules.**
- Same gate as the Trader: `CardTrader.Blocked`. Pool: the deck's Library cup pool when the editor is editing a cup deck
  (as the Library's Card Trader does), else none; shop year: `Circuits.ShopYear(profile)`.
- No DP moves (tokens only). No new ledger kind. `--arbitrage` unchanged.
- Free play (no campaign): no Find in packs panel, so no row.

**Keys and pad.** `T` trades from the panel (opens the confirm); Enter on the row does the same; the confirm takes
Enter / Esc like the Trader's. On a pad, the row is a focusable stop above the packs (A presses it). Add the key to the
panel's hint line and to docs/PLAYING.md.

**Interface** (Unity only; no engine change):
- `DeckEditor` gets `public Func<int>? CardTokens;` and `public Func<uint, string?>? TokenBlocked;`,
  `public Func<uint, int>? TokenCost;`, `public Func<uint, bool>? TradeToken;` wired in `DuelController` (next to
  `PacksWithCard` and `BuyPackFromEditor`, DuelController.cs ~347) to `CardTrader` with the right shop year and pool;
  `TradeToken` also saves, runs `CheckSets` and returns the status clause through `SetStatus`.
- Or an equivalent single delegate; the builder may choose, but keep the editor free of campaign types it doesn't use
  today.

## 3. How to verify
- `-editorcheck` rows: (a) the board isn't visible at any step of the buy path (assert the board's canvas or root is
  hidden or fully covered, plus a screenshot per step); (b) no row with 0 tokens; (c) the row enabled with enough tokens,
  trade → tokens fall by the cost, one copy added at the commonest rarity, DP unchanged, the panel refreshed; (d) disabled
  with too few tokens and at 3 copies, with the Trader's words; (e) the confirm's Esc trades nothing; (f) a cup deck uses
  the cup pool. Each fails without its code.
- Rerun `-editorcheck`, `-shopcheck`, `-copiescheck`, `-albumcheck`, `-layoutcheck`, `-focuscheck`; harness
  `--campaign-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage`.

## Owner decisions

Defaults chosen (not asked; say if one should change):
1. **Where:** in the Find in packs panel (the editor's "purchase part"), above the packs. Not a second button on the
   card panel.
2. **With no tokens, no row; with some but too few, a disabled row with the reason.**
3. **Key `T`** in the panel.

Decided (owner, 2026-11-29), through a form:
- **The bug was in the Album**, not the editor: buying from the Album's Find in packs showed the duel behind the buy
  question. Fixed at the cause (`ShopScreen.BuyAndOpenOver(..., screenBehind)`; the Album passes false).
- **The Album's Find in packs gets the same Card Trader row**, same rules: "can only buy the worst possible copy with
  tokens and cannot pick the variant" — the Trader's least rare printing, the printing picked by the game, condition
  rolled like any shop copy. No rarity or printing choice in either screen.

## As built (2026-11-29)

The code wins. Differences from the text above:

- **The bug was in the Album.** `ShopScreen.BuyAndOpenOver(set, done, screenBehind = true)`; the deck editor keeps the
  default, the Album passes `false`, so the shop's background fill stays and the question's dim never shows the duel
  board. The editor's path was not at fault.
- **Delegates.** The editor has `CardTokens`, `TokenCost`, `TokenBlocked(code, pool)` and `TradeToken(code, pool)`
  (wired in `DuelController`; `TradeToken` returns the set-completion words, or null when refused). The pool is the
  Library cup's when the editor opened under a cup's format, else "".
- **Shared row.** `FindTraderRow` (in `DeckEditor.FindTrader.cs`) draws the row and holds the words for both panels.
  The Album calls `CardTrader` directly: no pool, shop year from the campaign.
- **Row, keys, pad.** The row shows with at least one Card Token. T anywhere in the panel, or Enter on the row, asks
  "Trade 2 Card Tokens for X?" (Trade / Not now; Enter, Esc). Up (or Page Up, or the d-pad) from the first pack reaches
  the row; Down goes back. The hint line gains "T trade" only while the row shows.
- **Trade.** `CardTrader.Trade`: the least rare printing, chosen by the game; Source Shop, Paid 0; the `token` sound; save;
  set completion. No DP, no new ledger kind. The panel rebuilds in place with the cursor on the row; the editor's lists
  and counts (or the Album's index) refresh.
- **Own line.** Both panels count Grading Desk copies as the Trader does: "You own 3 (1 at the Grading Desk): enough for
  a deck, so the Trader won't trade more."
- **Checks.** `-editorcheck` rows (a) to (g) and `-albumcheck` rows `(trader b)` to `(trader g)`.
- **Not tested:** real mouse and pad outside the checks, Windows, audio.
