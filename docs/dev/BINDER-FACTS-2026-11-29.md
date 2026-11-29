# Card binder (JAK-39): code facts (2026-11-29)

Read-only fact sheet (Explore agent, Sonnet) against `main` cdd5219. The code wins. E = src/Ygo.Engine, U = unity/Assets/Scripts.

## A. Collection data
- `CardCopy` (E:Campaign/Profile.cs:95-132): Code (base), Rarity, Grade 1-10, Seed, Id, Source, Paid, Slab, Floor,
  Submissions, ReadyAt (desk), Text (0 = current), Set ("MRD-EN069", "" on old saves), Printed ("yyyy-mm"); `Shown`
  (:128, slab grade or min(Grade, 9)), `Look`.
- `Collection` (~292-800): keyed by base code, best-first. `Codes`, `Total`, `Distinct`, `Owns`, `Owned` (desk incl.),
  `Count`, `Best`, `CopiesOf`, `All`, `Copies`; `Value(copy)` :415; JAK-38: `KeyOf` :563, `Versions(code)` :581 ("for the
  binder later"), `Spares` :653, `Assign`.
- Value `Pricing.V` (E:Campaign/GradeEconomy.cs:14): basis = commonest printing's price or `Unit(rarity)`; raw grade bands
  9-10 ×1.3 … 1-2 ×0.25; slabs ×0.2 … ×6 (Gem Mint); Starlight Gem Mint slab = 15,000. `Value()` is not cheap (LINQ over
  printings): precompute once per open for sorting.
- `Grades` (Profile.cs:138-280): Word, Glyph (✦ ★ ◆ ● ▲ ✕), Color, Label, Describe. Raw 9 and 10 both "Mint": sort by
  `Shown`, never `Grade`.
- Slabs: `SlabView.Create(parent, center, Size.Full|Compact|Reveal, copy, info, setCode, ...)` (U:SlabView.cs:86; Full
  360x586, Reveal 184x268, Compact 121x176); tiles use `SlabView.Rim`/`RimGlass`.
- Rarity enum (E:Data/Printings.cs:13-41): 27 values, Common … Starlight, roughly plain → rare (not price order).
- Per-copy printing words: `CardDetail.PrintingTag/VersionWords/PrintingLine/OriginalBand` (U:CardDetail.cs:689-755).
- Counts: cards.bin 15,363 entries; editor search 14,415; printings.bin 14,296 ids, 47,920 printings, ~650 sets; shop
  catalog ~229 booster sets. No "collectible total" exists yet (needs a harness count).

## B. Sets
- `PrintingIndex` (E:Data/Printings.cs:237): Sets (prefix → SetInfo {Code, Name, Date, CardCount}), `All`, `Of`,
  `Commonest`, `SetPrefix`. No set → cards index: build checklists by scanning, as PackCatalog does (Packs.cs:101-130).
- `PackCatalog`/`PackSet` (E:Campaign/Packs.cs): Pool rarity → ids (base codes, aliases excluded, one set name per
  prefix); private `Number()` (:136) strips regions ("MRD-EN069" → "069"): model for set-number order. MRD: 144 numbers,
  3 region codes each (set table's CardCount 432 is region-inflated).
- Set completion today: `CardUnlocks.Progress` (:748) = distinct cards owned (any copy, any source, desk incl.) over the
  set's cards; `CheckSets` (:778) pays once when all are owned (rarest card as a Reward copy, `Profile.SetsDone`, the
  set's poster, story `setcomplete[:CODE]`; story.txt:276 Gus frames the first set). Shop rows show "MRD · 2002 · 41/144"
  (ShopScreen.cs:454-460, 570). `CampaignState.SetProgress` :935, `OwnedFromSet` :655.
- Where to get: `CampaignState.WhereToGet` :636; `PackFinder.WithCard` (JAK-37) with odds and OnSale/Locked/Later. Shop
  era `Circuits.ShopYear`.
- House packs ("SP-", no year), OCG imports ("OCG-", Expert band on), structure decks (not in PackCatalog; copies stamped
  via `#set`). Pack pulls stamp the earliest printing at that rarity.
- Reward-only cards: no list exists (rival gifts, bond gifts, drops, bounties, set rewards: Paid 0; Prize Packs
  (tournament sets), Contraband/No Limits packs, Alley stakes, van, used market, Trader). New data if wanted.

## C. Rendering
- Plain cards: `CardFace.Draw/Picture/Tag` (U:CardFace.cs), layouts Thumb <60 / Compact <140 / Standard <280 / Full;
  textures cached (96 MB LRU), 6 ms/frame draw budget (blank kind-colour then fills in). Width ladder 64…972.
- `CardFoil.Apply(RawImage, info, rarity, strength, look, cover)` (U:CardFoil.cs:292); RarityMark on plain faces (Rare
  and up); foil setting Off/On/Showcase. `CardWear` (U:CardWear.cs) draws wear from the copy seed (grade ≤ 8).
- TRAP: `CardView.Create(offField:true)` stamps your BEST copy's look; to show a specific copy re-apply
  `CardFoil.Apply(... copy.Look)` on each RawImage, as GradingDeskScreen.Thumb does (:314-322, with SlabView.Rim).
- Real pictures (`-pics`, `-hdpics`): synchronous decode on first view (a page can hitch), MaxCached 300.
- Grids today: editor 5x5 = 25, cell 100x150 (rebuilt per page: 25 is the proven range); used market 6x4 at 130x170;
  pack reveal 172x250. No shared pager component: each screen hand-rolls `_page` + Prev/Next + `ArrowNav.Step/PageRow`.

## D. Screens and navigation
- Campaign header `_nav` (U:CampaignScreen.cs:251-273, `PackNav` packs right to left): Guests, Lessons, Bounties,
  Recipe Book, Locker, Card Shop, New game, Menu. Screens built in DuelController.cs:265-310 (`Init`, `Closed`,
  `MainStreetTheme()`); the shop opens sub-screens by events, so the binder could also open from the shop or the editor.
- TRAP: new screens must join DuelController's lists: `KeysElsewhere` :145, `UpdateMusic` :2401, the duel-resume gate
  :2460, controller `Page` :566 / `ControllerBack` :6246 (LB/RB paging needs a branch).
- NAME CLASHES: "binder" already means Alley stake binders (`Profile.Binders`, save key `binder`, Ante.cs:31), Hollis's
  Unlisted binder (Unlisted.cs, CampaignScreen.Alley.cs:961-1180), the Library's engraved cup binders, "Past the binders"
  (the Ladder plaque), Orvel "looks through your binder". "Shelves" = shop/featured/van/Library shelves. Use a new save
  key such as `cardbinder`; unknown keys are ignored by old builds.
- Screen patterns: RecipeBookScreen (simplest), GradingDeskScreen (tabs, search, chips, pages), VanScreen, ShopScreen,
  TraderScreen. Overlay orders: Campaign 12, Shop 14, desk/recipe/trader 15. Ui.cs helpers; UiTheme tokens and TextRole
  sizes (Caption 14 … Display 60; floor 14). Sounds: `flip`, `shuffle`, `rare`, `burst`, `click`; no page-turn sound yet.
- F12 dev panel has no card-giving tool; checks insert copies directly.

## E. Cosmetics and rewards hooks
- `Cosmetics` (era mats 8,000 DP, cup-binder engravings 2,500 DP; no card backs: the back is the player's own file).
- `Posters` (E:Campaign/Posters.cs; set posters `Posters.SetNames`; the Locker). Story triggers in campaign/story.txt.
- Favorites: the editor's ☆ is a global favorites.txt (not in the save). Wishlist: `Profile.Wishlist` (saved `wish`).
- `CopyPins` (deck #pins) are deck picks, not binder pockets.

## F. Checks
- Pattern: `-copiescheck <folder> -mods <fresh folder>` (U:DuelController.CopiesCheck.cs): start a campaign, insert
  copies, drive the screen with test devices, `Report`, `Shot` (+ text rule), quit. New `-bindercheck` needs the
  dispatch (~:726), the `checks` array (:744) and a DEVELOPING.md row. `FaceAudit` on no-pictures runs.

## Traps
1. Set progress semantics (distinct cards, any source) vs a per-rarity/per-printing checklist: decide, and keep
   CheckSets' reward logic. 2. A copy's `Set` ≠ a checklist slot: match by (prefix, normalized number, base code);
   many copies (shop, trader, rewards, old saves) map to no pack set. 3. Printings quirks (shared prefixes, region
   duplicates, alt-art ids). 4. Hidden grade: use `Shown`. 5. Precompute values. 6. Build only a page of tiles.
7. Slabs are their own versions. 8. Desk copies: show "at the desk". 9. Screen/controller lists. 10. Picture hitch.
11. Spoilers: empty pockets name cards; respect the shop era gate. 12. No card pictures in docs/issues. 13. Any card or
DP reward goes through the ledger; `--arbitrage` stays at 0.
