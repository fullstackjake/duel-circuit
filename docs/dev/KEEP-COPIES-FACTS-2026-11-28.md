# Keep extra copies (JAK-38): code facts (2026-11-28)

A read-only fact sheet (Explore agent, Sonnet) for [KEEP-COPIES-SPEC-2026-11-28.md](KEEP-COPIES-SPEC-2026-11-28.md),
written against `main` 849ea98. The code wins where this page is stale. Paths: E = src/Ygo.Engine/Campaign,
H = src/Ygo.Harness, U = unity/Assets/Scripts.

## Core model (Profile.cs)
- `Collection.MaxCopies = 3` (E/Profile.cs:292). Class doc 283-289 says decks and replays point at copies by id: stale
  (decks store codes; replays store looks).
- `_cards: Dictionary<uint, List<CardCopy>>` (313), best-first by `Compare` (value, slab, lower Id; 366-372).
- `Owned(code)` (536) counts desk copies; `Count(code)` (528) / `Count(code,text)` (531) don't.
- `Take` (506-519): inserts if `Owned < MaxCopies`; else `Outgoing` (489-499) picks the lowest-value Raw non-desk copy
  (with `KeepLoneText`, 332, only among texts held twice); returns `Added(kept, replacedRarity, SellPrice, copy)`;
  callers pay `Added.Dp` under their own refund kind. `WouldKeep` (504). `AddPulled` (473-481). `Added` 38-56.
- `Assign(deck, cards)` (562-588): Main then Extra (Side ignored), five passes (asked text, GOAT, current text, any,
  rest), deck order, best first; null where too few or at desk; alt artworks via `Banlist.BaseCode`.

## A. Uses assuming "at most 3 owned"
- `Owned >= MaxCopies` gates (desk counted): Leveling.cs:102 `CardTrader.Blocked` ("you already have 3"; `Trade`
  125-136 uses `Collection.Add`, no Take); CardUnlocks.cs:521 RivalGift (rarest printing "upgrades your least rare
  copy"), :550 Drop candidates, :571 BountyCard, :700 TradeOffers.
- `CardUnlocks.Give` (423-430) via `Take(copy).Kept`; displaced DP dropped; "(a 4th copy: you keep your three)" (433).
- Set progress/CheckSets (744-790) and `CampaignState.SetProgress` (U:604) use `Owns`: cap-independent.
- Wishlist `Wanted()` (Profile.cs:1020) `Count < want` (wants capped by deck count/list, AutoDeck.cs:~145).
- Recipe shop: DeckAccess.cs:190-191 `Missing` (`Owned < want`), `Complete` (203-224, `Collection.Add`), `OpenPack`
  (229-253, refund min(sold, price/2) to RecipeRefund); RecipeBook.OwnsAll (RecipeBook.cs:51).
- Deck-side uses of MaxCopies that must STAY 3: AutoDeck.Allowed (AutoDeck.cs:62), BanPasses.cs:53, DeckAccess.cs:60/94
  (loaner top-ups), CampaignState.Alley.cs:486, DeckEditor.cs:290.
- Loaners: `DeckAccess.Borrowed` (74-96) clones copies (same Ids) + Common top-ups; duel start assigns from
  `Profile.Collection` (U/DuelController.cs:1689), not Borrowed.
- `Profile.New` starter (Profile.cs:1045) `Count < MaxCopies`.
- Deck-need guards `Count(code) - 1 < NeededByDecks(code)`: GradeEconomy.cs:92/160/172 (grade, sell), Ante.cs:379/392,
  CardUnlocks.cs:711/727. `NeededByDecks` (U/CampaignState.cs:360-369) = max over saved non-loaner decks.
- Other `Take` callers: Profile.cs:959 OpenPack (PackRefund min(sold, price/2), 969-970); BoosterBox.cs:73-81
  (BoxRefundShare, ShopPrices.cs:91); Profile.cs:1010 BuyStructureDeck (StructureRefund, 1019); PrizePacks.cs:282 and
  ContrabandPacks.cs:127 (Paid 0); Ante.cs:489 (ante win, refund dropped), :549 rail (AlleyRefund);
  GradeEconomy.cs:274/305 used market and orders (UsedRefund/OrderRefund); MothsVan.cs:280 (AlleyRefund);
  CardUnlocks.cs:429.
- `WouldKeep` refusals "You have 3 copies worth more already.": GradeEconomy.cs:258/303, MothsVan.cs:249, Ante.cs:539.
- Orvel stake return Ante.cs:483 uses `Insert`. Direct uncapped `Add`/`Insert`: Profile.cs:1046, DeckAccess.cs:221,
  Leveling.cs:134, Ante.cs:483.
- `Added.Replaced/Kept` consumed by U/ShopScreen.cs:939-948, 1144-1146, 1236, 1348, 1755-1779, 1881.

## B. DP flows
- Ledger (Profile.cs:618-643) sources tied to 4th copies: PackRefund, RecipeRefund, StructureRefund, UsedRefund,
  OrderRefund (630-632), AlleyRefund (639); Sell (633).
- `SellValue(Rarity)` (298) legacy price; `SellPrice = min(Value/4, Paid/2)` (361) is both the 4th-copy refund and the
  Sell desk price. Grading adds the fee to Paid (GradeEconomy.cs ~92-94).
- SellDesk (GradeEconomy.cs:146-175): blocked at desk, Paid <= 0, needed by decks. Moth's Sell (MothsVan.cs:289).
- LedgerCheck (H/LedgerCheck.cs): wantSources 247-252, wantSinks 254-259, notInMix 265, every kind listed 266-272;
  phase B 129-150 forces a van 4th copy; 319-332 "own 3 + 1 at desk: trader refuses a 4th"; 336-345 structure refund.
- Arbitrage (H/Arbitrage.cs): fills to MaxCopies (71, 129, 463); booster/selection/box/recipe/stake 4th-copy loops
  (117-145, 153, 167, 181, 450-481). Also AlleyProbe.cs:484-491/541, PackEv.cs (KeepLoneText on/off, Fourths 81),
  ShopProbe.cs:337.

## C. References to copies
- `.ydk` decks store codes only (Deck.cs, DeckCodes.ToYdk 14-28; `Deck.NoteKeys` Deck.cs:27; unknown `#` lines
  dropped by ParseYdk 41-78). Text choice is by card code (Pre-Errata/GOAT alias → `AskedText`, Profile.cs:420-433).
- Replays store `CopyLook`s (Replay.cs:55, 168-205, 262-270; Version 6), not ids.
- `Assign` callers: U/DuelController.cs:1689 (yours), 1696 (partner, same collection: a copy can be assigned twice in tag),
  1699 looks; U/CampaignState.cs:525; checks. The editor shows `CopiesOf(key)[0]` (DeckEditor.cs:1078,
  DuelController.cs:262). `CollectionRules.Validate` (Profile.cs:2023-2040) and `TextShortfalls` (2052-2090).
- Desk: `ReadyAt` (GradeEconomy.cs ~85-100); at-desk copies excluded from Count/Assign/sell/stake.
- Copies held by object/id elsewhere: AnteLive.Yours (`anteyours`), RailEntry.Copy (`rail`), Grant/Listing/PrizePull.
- A per-slot pick could live in a new `Deck.NoteKeys` entry keyed by (base code, k-th occurrence in Main+Extra);
  must survive sort/Undo/rename/copy/delete.

## D. Save format
- `copies <salt> <nextId>` + one `copy` line per copy (Profile.cs:1108-1110; CopyFields 1343-1345; reader 1222-1240
  tolerates missing trailing fields). No per-card count in the save: more than 3 copies already round-trips.
  Legacy `card` lines → `AddOld` (597-610, no cap). `version` line ignored (no gate). Old saves need no migration for
  a higher cap; only the sale-on-4th behaviour changes.

## E. Unity UI
- Editor reading view own lines DeckEditor.cs:1111-1121 (room for a per-copy "play this one" control); Add refusals
  1596-1621 (limit min(3, own, list)); tiles 3051-3095 (max 2 extra plates); detail 3228-3243; `OwnCopiesLine`
  (DeckEditor.Versions.cs:67-82); CARD TEXT gating 26-40; FindPacks 4th-copy note (DeckEditor.FindPacks.cs:87-119).
- CardDetail.cs:638-648 `copies.Take(3)` hard cap.
- Trader "You own X of 3" (TraderScreen.cs:213/280/301); CampaignScreen.cs:829; RecipeBookScreen*.cs; Scouting.cs:36.
- Shop: footer ShopScreen.cs:618 ("You keep up to 3 of a card: extra copies turn into DP"); summaries 835-843,
  937-948, 1236-1237; badges "+N DP", "4TH COPY", "UPGRADE" 1144-1146; StructureScreen.cs:117;
  DuelController.Alley.cs:507.
- Sell/Grading: GradingDeskScreen.cs (tabs 26, CopiesFor 136-142, rows 157-200, pays 185); VanScreen.cs:575-653.

## F. Tests to update
- H/CampaignTest.cs:587-609, 1151-1172; H/CopiesTest.Versions.cs:280-357, 367-403; H/LedgerCheck.cs (above);
  H/AlleyTest.cs:532-546, 1072-1094, 1157-1176, 1524-1558; H/Arbitrage.cs; AlleyProbe, BracketStudy.cs:609-610,
  PackEv, ShopProbe.cs:291/337, CampaignSim.cs:291.
- App checks: DuelController.cs:2771; DuelController.Shop.cs:333/341; DuelController.Brackets.cs:909;
  DuelController.Qa.cs:461; DuelController.AlleyCheck.cs:73/163/458-461/633-641/1273-1278/1568;
  DuelController.FocusCheck.cs:299-312; DeckEditor.Versions.cs checks 111-253; ShopScreen.cs:1755-1779.
- Player docs: docs/CAMPAIGN.md:177, 250; docs/PLAYING.md:213, 334, 351.

## Traps
1. `Owned` (desk included) vs `Count` (not). 2. MaxCopies is both the ownership cap and the deck cap: split them.
3. RivalGift relies on the 4th-copy swap. 4. `Collection.Add` paths (Trader, Make it yours, starter) bypass `Take`.
5. `Added` is also the UI protocol (badges, summaries, Prize `Kept/Replaced`). 6. `Outgoing`/`KeepLoneText` become
dead or above-cap only. 7. `SellPrice` doubles as refund and Sell desk price. 8. A pinned copy is a new constraint the
sell/stake/trade/grade guards (count-based) don't know. 9. Tag duels assign the same collection twice.
10. Pins must respect `Assign`'s text passes. 11. CardDetail `Take(3)`. 12. No save version gate: new lines must be
tolerant. 13. Replays use looks: unaffected. 14. Stale comments. 15. Desk/van lists unsorted by card: longer lists.
16. Player docs state the 3-copy rule.
