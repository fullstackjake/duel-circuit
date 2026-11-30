# The Album, next round: spec (2026-11-29)

Linear: **JAK-40** (front page, Champion's shelf, slab case), **JAK-41** (stamps and covers), **JAK-44** (themed
spreads, split from JAK-41), **JAK-42** (Gus's keepsake card), **JAK-45** (the Road page, split from JAK-42; waits for
JAK-26), **JAK-43** (polish). Written against `main` d7efac2. The code wins over every doc; this spec wins over the
design docs below where they disagree.

Detail lives in the design set (read the parts your ticket names):

| Doc | What it holds |
|---|---|
| [ALBUM-NEXT-FACTS](ALBUM-NEXT-FACTS-2026-11-29.md) | Code facts with file:line (save format, ledger, slabs, foil, Sfx, Find in packs) |
| [ALBUM-NEXT-RESEARCH](ALBUM-NEXT-RESEARCH-2026-11-29.md) | Other games and real albums |
| [ALBUM-NEXT-DESIGN](ALBUM-NEXT-DESIGN-2026-11-29.md) | Rules, data formats, edge cases, tests, sizes (Game Designer) |
| [ALBUM-NEXT-ECONOMY](ALBUM-NEXT-ECONOMY-2026-11-29.md) | Prices, ledger kinds, the keepsake flag, every DP path, LedgerCheck and `--arbitrage` checks (Economy Designer) |
| [ALBUM-NEXT-ART](ALBUM-NEXT-ART-2026-11-29.md) | How covers, stands, slab pages, stamps, the foil sweep and mystery pockets are drawn (Technical Artist) |
| [ALBUM-NEXT-AUDIO](ALBUM-NEXT-AUDIO-2026-11-29.md) | `pageturn` (3 variants), `pageturn_fast` (2), `stamp`: exact Sfx code and baseline rows (Game Audio Engineer) |
| [ALBUM-NEXT-LINES](ALBUM-NEXT-LINES-2026-11-29.md) | Every line, scene and UI text; cover names (Narrative Designer) |
| [ALBUM-NEXT-UI](ALBUM-NEXT-UI-2026-11-29.md) | Layout boxes at 1280x720, states, keys, app-check screenshots (UI Designer) |

## Changes to the design docs (owner decisions and my reconciliation)

Where the docs disagree, this list wins:

1. **The Champion's shelf is all free** (owner). Showcase (1 hero + 9 pockets), all 10 stands, brass plates (text from a
   fixed list) and the slab case (every slab, 4 per page) cost nothing. Drop `Ledger.AlbumCase`, `Ledger.AlbumPlate`,
   `albumcase`, every stand/plate purchase confirm, and the economy doc's case-page prices. The only new DP sink is the
   5 premium covers: 2,500 / 4,000 / 5,500 / 7,500 / 10,000 DP, `Ledger.AlbumCover = "album.cover"`, on sale once
   `profile.LibraryOpen`, bought in the Album's cover drawer with a confirm showing price and DP.
2. **The keepsake flag follows the economy doc** (§5.1): `CardCopy.Keepsake` string ("" = ordinary), ids `gus-album`
   and later `road:0`..`road:10`, saved as the optional 15th `copy` field (also on `rail`/`anteyours` lines through
   `ReadCopy`), granted by a new public `CardUnlocks.GiveKeepsake(...)` once per save through the `Seen` key
   `keepsake:<id>`. Not the design doc's `keep gus` word.
3. **Keepsakes never go to the Grading Desk** (owner: Road cards "can't be sold, staked or graded"): submit, crack and
   resubmit refuse every keepsake, Raw or slab. This replaces the economy doc's row 4 option for Raw keepsakes.
4. **The Road's 11 cards are keepsakes** (owner), `road:<rank>`. The Road page finds each rank's copy by its keepsake
   id, so the design doc's separate `roadcard` save line is not needed. ENDGAME's "selling all 11 returns less than the
   fares" becomes "returns 0" (economy doc A4). Record this change in ENDGAME-SPEC's decisions when JAK-26 is specced.
5. **Gus's keepsake goal: Gus's first ten** booster sets the shop sells, all complete (owner).
6. **Search tags start with `#`** (`#slab`, `#missing MRD`; design §4.2) (owner).
7. **The front-page hero on the duel plate is later**, as a Locker poster choice (owner). Not in these tickets.
8. **Spreads fill by themselves** (owner); a finished spread stays finished.
9. **Sounds as the audio doc designs them** (owner listened to the prototypes: "Good, use them").
10. **`spreads-6`** replaces `spreads-8` (only 7 spreads count; 8 would mean "every one").
11. **Cover names are the Narrative Designer's**: earned Green Baize, Waxed Canvas, Gilt Edge, Archive Board, Frosted
    Acrylic, Patchwork, Library Buckram; premium Zip Folio, Brass-Cornered Ledger, Tooled Leather, Night Lacquer, Gold
    Leaf; default Gus's Old Album (leather).
12. **Story triggers** use the Narrative Designer's names: `albumcover:<id>`, `albumcovers`, `albumstamp:<id>`,
    `firstspread:<id>`. Each needs `Story.cs` and `CampaignTest.TriggerOk`. Never gate them `after: album-gift`;
    fire them only on an open where `album-gift` is seen or plays first in the same batch.
13. **Slab glass:** the art doc's shared static `SlabGlass` material (one live glass on the selected slab), not
    `Rim`/`RimGlass` only, because those draw no label. Measure frame time first.
14. Defaults (not asked): closed cover shows on the first open per session and after wearing a new cover; the book
    grows 4 px each side; the Road reveal reuses `prize_glint`; showcase and stand copies are skipped by Sell spares
    and Orvel's picker, and a single sale warns once; grid pages, the layout toggle and the Sets shelf keep `flip`.

From the UI doc's conflict list (its section 18); the UI doc wins on layout and words:
15. **Layout boxes are in 1920x1080 canvas px** (the code's canvas), checked at 720p. Four tabs: Front, Cards, Sets,
    Appraisal. The Front tab runs bookplate + hero, 9 showcase pockets, the shelf (5+5 stands, drawn as
    max(5, min(10, slabs))), case pages (2x2, only for slabs past 10), then Gus's page.
16. **Odile's ledger sits in the docked panel's header** on shelf and case spreads, not on a page (UI decision 1,
    default taken). **The bookplate reads "This album belongs to you"**, no name box (UI decision 2, default taken).
17. **Stamp sounds follow the audio doc:** `stamp` per stamp, the chime once per batch.
18. **Covers:** the art doc's `look:` rows must be renamed to the LINES names (Green Baize, Waxed Canvas, Frosted
    Acrylic needing a new acrylic material, Library Buckram replace Shop Cloth, Stitched Leather, Gauge & Gilt,
    Hollis's Bookplate). Premium order and prices follow LINES' price order. Premium covers are **not listed** before
    the Library opens (the design's rule, not the economy doc's teaser line).
19. **`spreads-6` text:** LINES' stamp line 22, the stamp face, the requirement line, Patchwork's drawer line and its
    scene change from eight to six.
20. **The Road's keepsake rule** makes the design's "Sold" / "Not the Road's own copy" states and LINES' `road.sold`,
    `road.not-own`, `road.cleared-old` unreachable: drop them. Add a Grading Desk refusal line for Road keepsakes
    (JAK-45 / JAK-26).
21. **Text fixes** as the UI doc proposes: "A Road keepsake. …"; plates shorten the month; stamp requirement and date
    lines move to the panel; the shortened search placeholder.
22. **New words** the UI doc wrote (its section 16, flag 4: Gus's page after the keepsake, place/take-off/bought-cover
    status lines, "No plate", drawer statuses, spread rule words, the editor tooltip) are accepted; the Narrative
    Designer may reword them during the build.
23. **Undesigned sounds use stand-ins:** the closed-cover swing `pageturn`, the stand seat `click`, the reveal
    `prize_glint`.
24. **The editor's "Open in Album"** goes on the reading view's tab bar (plus `A`), not the third row (the Ban Pass
    pair is there). The Album opens on that card; Back reads "Back to deck" and Esc returns to the editor as it was.

## Build order and parts

Each ticket is its own build round (pipeline in CLAUDE.md: build in parallel on files that don't overlap, Code
Reviewer, one fix round, Evidence Collector, Technical Writer). Sizes are agent build days from the design doc.

| Order | Ticket | Needs | Size |
|---|---|---|---|
| 1 | JAK-40 front page, shelf, slab case | v1 | ~4 |
| 2 | JAK-41 stamps and covers, with JAK-42 Gus's keepsake | JAK-40 (bookplate, Gus's back page) | ~3.5 + ~2.5 |
| 3 | JAK-44 spreads | JAK-41 (stamp drawing) | ~3.5 |
| any | JAK-43 polish | v1 (`#front` needs JAK-40) | ~2 |
| last | JAK-45 the Road page | JAK-26 (Road grants `road:<rank>` keepsakes), JAK-44 | ~1 |

### JAK-40: front page, Champion's shelf, slab case
- **Engine (general-purpose):** `Profile` save lines for the showcase (hero + 9 slots: copy id + card code, so a missing
  copy can be named), the 10 stands and their plates (copy id + plate text id); prune dead ids when the Album opens and
  report what left. Odile's picks (most valuable copies) fill empty showcase slots for display only. Sell spares,
  Orvel's `Stakeable` and bond trades skip shown copies; `SellDesk` warns once on a single sale. Harness: `--album-test`
  rows for old saves, dead ids, cracks keeping their stand, no ledger entry.
- **Unity (Unity Architect):** the Front tab (opens first), the bookplate, the hero easel, the 9 pockets, the shelf of
  stands and plates, the slab case pages (pool of 12, shared static glass), the panel's "Put on front page", "Put on a
  stand", "Choose plate"; `-albumcheck` rows per the UI doc.

### JAK-41: stamps and covers (with JAK-42, Gus's keepsake)
- **Engine:** `campaign/covers.txt` (art doc's `look:` rows); stamp table (design §2.2, `spreads-6`); stamps recorded
  once with a date, back-dated for old saves; checked where `CheckSets` and duel results run; `Ledger.AlbumCover`,
  `CoverBlocked`/`BuyCover`/`WearCover` (copy `Cosmetics.BuyMat`); the keepsake flag and `GiveKeepsake`; every path in
  economy doc §5.2 refuses or skips keepsakes; LedgerCheck and `--arbitrage` additions from economy §8 minus the case
  and plate checks; SourceGuard.
- **Audio:** `Sfx.Album.cs` with `stamp` (and the page turns, if JAK-43 hasn't landed); baseline rows.
- **Unity:** `CoverView.Build` and `AlbumPrint` shader; the cover drawer; stamp landing on the bookplate, spine seals;
  Gus's sealed back page and the keepsake reveal; scenes from the LINES doc in `campaign/story.txt`.

### JAK-44: themed spreads
- `campaign/spreads.txt` (design §2.5 format), 8 spreads; a harness check that every slot has a way to get it; sealed
  pockets for cards not on sale or rivals not met; the spreads shelf and spread pages; `firstspread:<id>` scenes.

### JAK-43: polish
- `pageturn` / `pageturn_fast` and `TurnSound(dir)` (audio doc); the foil sweep (art doc §5, sweep kind 3); view memory
  in an `albumview key=value` line (design §4.1); `#` search tags (design §4.2); "Open in Album" from the deck editor
  and a way back (UI doc); one shared Find in packs panel for the editor and the Album (keep the Album's spoiler-safe
  "arrives later" line). Then a real gamepad, mouse hover and scrubber drag, frame times, Windows: owner-run checks.

### JAK-45: the Road page (after JAK-26)
- 11 mystery pockets ("?????" and the rank); each fills from the copy with keepsake `road:<rank>`; reveal per the art
  doc. JAK-26 grants each first clear with `GiveKeepsake(..., "road:<rank>")`.

## Rules every part keeps
- Old saves load and re-save byte-identical when nothing new is set; new lines are written only when not default.
- No DP path except the cover buy. `--arbitrage` 0 DP-positive; LedgerCheck lists `album.cover`.
- Spoilers: sealed and unreached things never name a card, set or rival (v1 owner decisions 4 and 6, "As built").
- Reduced motion has a drawn final state for every animation; nothing blocks input; sounds go through `Sounds.Play`.
- No card pictures anywhere; tests use flat-colour fillers.

## How to verify
Per ticket: `--album-test`, `--campaign-test`, `--copies-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage`,
`--audio-check` (sound tickets), and `-albumcheck` with the UI doc's screenshot list, all from a `--no-incremental`
build. The owner's save, copied to a scratch folder: opens with its 6 slabs on stands and in the case, gets its
back-dated stamps, and loses nothing on re-save.

## Owner decisions

Decided (owner, 2026-11-29), through two forms:
1. **Champion's shelf: all free.** Stands, plates and the slab case cost nothing; premium covers are the only sink.
2. **Gus's keepsake: Gus's first ten sets** complete.
3. **Search tags: `#slab`, `#missing MRD`.**
4. **Hero on the duel plate: later**, as a Locker choice.
5. **Spreads fill by themselves.**
6. **The Road's 11 cards are keepsakes** (can't be sold, staked or graded). Changes ENDGAME's earlier "sellable".
7. **Sounds: use the prototypes** as designed.

Defaults I chose (not asked; say if one should change): premium covers sold in the Album's cover drawer; 4 slabs per
case page; the cover names above; `spreads-6`; the closed cover on first open per session; reuse `prize_glint` for the
Road reveal; keepsakes never at the Grading Desk; shown copies skipped by Sell spares and Orvel.

## JAK-40 build interfaces (fixed for the parallel build)

Everything is free: no stand count, no buys, no ledger kind. 10 showcase slots (0 = hero), 10 stands, plates from a
fixed list. Stands drawn: max(5, min(10, slabs)) (UI doc 3.1); case pages only for slabs not on a stand.

**Engine (general-purpose agent): `src/Ygo.Engine/Campaign/AlbumFront.cs` (new) and edits to Profile.cs, Ante.cs,
GradeEconomy.cs (SellDesk), Leveling.cs / CardUnlocks (trade), the harness.**

```csharp
namespace Ygo.Engine.Campaign
{
    public enum PlateKind { Name, Grade, Printing, Date }
    public sealed class ShownSlot { public int CopyId; public uint Code; }          // code only names a vanished copy
    public sealed class Plate { public PlateKind Kind; public string Date = ""; }  // Date "yyyy-mm-dd" when engraved

    // Profile (new fields; save lines written only when set; old saves byte-identical):
    //   public ShownSlot?[] Front = new ShownSlot?[AlbumFront.Slots];    line: front <slot> <copyId> <code>
    //   public ShownSlot?[] Shelf = new ShownSlot?[AlbumFront.Stands];   line: shelf <slot> <copyId> <code>
    //   public Dictionary<int, Plate> Plates = new();                    line: plate <copyId> <kind> <yyyy-mm-dd>

    public sealed class ShownCopy { public int Slot; public CardCopy? Copy; public bool Pick; public bool AtDesk; }

    public static class AlbumFront
    {
        public const int Slots = 10, Stands = 10;
        // Clears dead slots (copy gone, card missing from data; a stand whose copy is no longer a slab and not at the
        // desk) and plates whose copy is gone. Returns one note per clear, in UI-doc words, e.g.
        // "Dark Magician left your front page." Called by the Album on open; the caller saves when non-empty.
        public static IReadOnlyList<string> Prune(Profile profile, ICardDataProvider cards);
        // 10 entries; unfilled slots take Odile's picks (index.Top order, distinct cards, never a placed copy).
        public static IReadOnlyList<ShownCopy> Showcase(Profile profile, AlbumIndex index);
        // Stands(): Stands entries; unfilled stands take the best slabs not on a stand (grade, value, set number).
        public static IReadOnlyList<ShownCopy> StandsView(Profile profile, AlbumIndex index);
        public static int StandsDrawn(Profile profile);                 // max(5, min(10, slab count))
        // Slabs not on a stand (placed or picked), grade high-low, then value, then set number.
        public static IReadOnlyList<CardCopy> Case(Profile profile, AlbumIndex index);
        // Place / move / hero / take off. A copy sits in at most one showcase slot (placing it elsewhere swaps).
        // Returns null on success or a refusal reason ("Only slabs go on a stand.").
        public static string? PlaceFront(Profile profile, int slot, CardCopy copy);
        public static string? PlaceStand(Profile profile, int stand, CardCopy copy);
        public static void TakeOffFront(Profile profile, int slot);
        public static void TakeOffStand(Profile profile, int stand);
        public static void SwapFront(Profile profile, int a, int b);    // Make hero = SwapFront(p, slot, 0)
        public static void SwapStand(Profile profile, int a, int b);
        public static void SetPlate(Profile profile, int copyId, PlateKind? kind, DateTime today);  // null = No plate
        public static string PlateText(Profile profile, CardCopy copy, string cardName);            // "" if none
        public static bool IsShown(Profile profile, int copyId);        // placed on the front page or a stand
        public static string? ShownWarning(Profile profile, int copyId); // "It's on your front page." / "It's on the shelf (with a plate)."
    }
}
```

Protections (engine): Sell spares skips shown copies; `Ante.Stakeable` leaves them out and `Ante.Blocked` refuses one
with Orvel's line; the bond trade never gives one. Picks are display only: they are not "shown" and get no protection.

**Unity (Unity Architect): new `AlbumScreen.Front.cs`, `AlbumScreen.Shelf.cs`; edits to AlbumScreen.cs, .Panel.cs,
.Keys.cs, .Book.cs, SlabView.cs (a `Shelf` and a `Case` size, the shared static glass), DuelController.AlbumCheck.cs,
the DuelController lists, and the sale confirms (shop Sell tab, the van) for `ShownWarning`.** UI doc sections 1-5,
8.1-8.2, 13-17 (JAK-40 parts only: the bookplate shows the counts line, no stamps; default cover only; Gus's page
sealed).

## As built: JAK-40 (2026-11-29)

**Shipped.** The Album's Front tab: the bookplate with its hero on an easel, 9 showcase pockets, the Champion's shelf
(10 stands, 5 to a page, drawn as max(5, min(10, slabs))) with brass plates, slab case pages (4 a page) and Gus's page. The
engine is `Campaign/AlbumFront.cs` plus the `front`, `shelf` and `plate` save lines; the screen is `AlbumScreen.Front.cs`,
`AlbumScreen.Shelf.cs` and the keys in `AlbumScreen.Keys.cs`. Everything is free: no DP moves and no ledger kind. The
checks are `--album-test` (section 12) and the new `-albumcheck` rows. Docs: CAMPAIGN.md, PLAYING.md, DEVELOPING.md.

**Keys.** A put on front page (place mode), D put on a stand (slabs only), H make hero, M move, N choose plate,
Delete / Backspace take off. The pad has no letter equivalents: the panel's rows do the same. Tab cycles four tabs.

**Deviations from the design:**
- The Album opens on Front on the first open of each app session. A shop link opens where it points, and the next open
  still lands on Front.
- The slab hero uses `SlabView.Size.Full` at scale 0.64. The UI doc's Reveal at 1.4 clipped at 720p.
- Case labels drop "GAUGE & GILT" when it does not fit.
- Gus's page shows only his note and the sealed pocket until JAK-42. There are no covers, stamps or spine pips until
  JAK-41.
- Odile's "No slabs yet" line shows once per save (`Seen` key `album-tip:case-empty`). The script doc wanted it on every
  visit.
- Protection: Sell spares, Orvel's stake picker and bond trades skip copies on the front page or a stand. A single sale at
  the Grading Desk or the van warns (`ShownWarning`) and goes ahead. Odile's picks are display only and not protected. The
  Album's Spares filter now leaves out shown copies too.
- Removal notes: up to 3 are joined in the status line, then "...and N more left the front page and shelf."
- Older builds drop the `front`, `shelf` and `plate` lines on their next save.

**Not tested** (see TODO.md, Album): a real gamepad, real mouse hover and clicks on Front, Windows, audio, the app on the
owner's real save, reduced-motion and foil-off screenshots, a no-pictures run, the sale-warning screenshot.

**Small polish left** (also filed under JAK-43): stand labels at 720p lose the word space ("GEMMINT"); the shelf key hints
are fixed per spread, so they offer keys that do nothing on a pick or with 0 slabs; with 0 slabs the panel shows Gus's
pocket, not the empty-case text; the check's test slabs carry a 2002 printed date for modern sets.

## JAK-41 + JAK-42 build interfaces (fixed for the parallel build)

Scope: stamps (15, design 2.2 with `spreads-6`; `spread-1`/`spreads-6` stay unearnable until JAK-44 ships spreads),
covers (default, 7 earned, 5 premium; the Narrative names, change 11 and 18), the cover drawer, the closed cover, spine
pips, Gus's back page with progress, the keepsake flag and Gus's keepsake, the `stamp` sound. Not in scope: spreads
(JAK-44), page-turn wiring and the foil sweep (JAK-43), the Road (JAK-45).

**Engine (general-purpose): new `Campaign/Covers.cs`, `Campaign/AlbumStamps.cs`, `Campaign/Keepsakes.cs`,
`campaign/covers.txt`; edits to Profile.cs, Ledger, CardUnlocks.cs, GradeEconomy.cs (SellDesk, GradingDesk), Ante.cs,
Story.cs (triggers), DeckAccess.cs (clone the flag), `campaign/story.txt` (the LINES scenes for covers, stamps and the
keepsake), harness AlbumTest.cs, LedgerCheck.cs, the arbitrage code, CampaignTest.cs (TriggerOk).**

```csharp
namespace Ygo.Engine.Campaign
{
    public enum CoverTier { Default, Earned, Premium }
    public sealed class Cover
    {
        public string Id = "", Name = "", Look = "", Unlock = "", Drawer = "";  // Unlock: a stamp id (earned) or ""
        public CoverTier Tier; public int Price;                                 // Price: premium only
    }
    public sealed class CoverCatalog
    {
        public static CoverCatalog Load(string path);       // blocks like story.txt; unknown keys ignored
        public IReadOnlyList<Cover> All { get; }             // file order
        public Cover Default { get; }                        // tier default (gus-old)
        public Cover? Get(string id);
    }
    public static class AlbumCovers
    {
        public static bool Owns(Profile p, CoverCatalog cat, string id);           // default always; earned = its stamp recorded; premium = bought
        public static IReadOnlyList<Cover> Listed(Profile p, CoverCatalog cat);    // premium hidden before p.LibraryOpen
        public static string? CoverBlocked(Profile p, CoverCatalog cat, string id); // null = can buy; else "You own it." / not listed / "It costs N DP; you have M."
        public static bool BuyCover(Profile p, CoverCatalog cat, string id);       // Spend(Ledger.AlbumCover, price), own, wear
        public static string? WearCover(Profile p, CoverCatalog cat, string id);   // free; refuses an unowned cover
        public static Cover Worn(Profile p, CoverCatalog cat);                     // falls back to Default
    }
    // Ledger: public const string AlbumCover = "album.cover";  (a sink only; nothing ever Earns it)

    public enum StampMeasure { Cards, Sets, MasterSets, Slabs, GemSlabs, Spreads, GusTen }
    public sealed class StampDef
    {
        public string Id = "", Voice = "", Face = "", Requirement = "", CoverId = "";
        public StampMeasure Measure; public int Step;
    }
    public sealed class StampRecord { public string Id = ""; public string Date = ""; public bool Landed; }
    public static class AlbumStamps
    {
        public static IReadOnlyList<StampDef> All { get; }   // the 15, in bookplate order
        // Records every stamp whose measure now meets its step (once; never re-tested). index == null: cheap measures
        // only (cards, sets, slabs, gem slabs, Gus's ten); with an index also master sets (and spreads later).
        // Returns the ids recorded by this call. Writes no ledger line.
        public static IReadOnlyList<string> Check(Profile p, AlbumIndex? index, PackCatalog catalog, DateTime today);
        public static IReadOnlyList<StampRecord> Waiting(Profile p);   // recorded, not landed, oldest first
        public static void Land(Profile p, string id);
        public static (int have, int need) Progress(Profile p, AlbumIndex? index, PackCatalog catalog, string id);
    }
    // Profile: Dictionary<string, StampRecord> Stamps   line: albumstamp <id> <yyyy-mm-dd> <0|1 landed>
    //          HashSet<string> CoversBought              line: albumcover <id>
    //          string CoverWorn = ""                     line: albumwear <id>   (absent = default)

    public static class Keepsakes
    {
        public const string GusAlbum = "gus-album";          // later "road:<rank>"
        // The first ten booster sets the shop sells, by release date (computed from the catalog, printed by the test).
        public static IReadOnlyList<PackSet> GusTen(PackCatalog catalog);
        public static (int done, int of) GusProgress(Profile p, PackCatalog catalog);
        public static uint GusCard { get; }                  // one fixed code; the build picks it per design 3.3
    }
    // CardCopy: public string Keepsake = ""; public bool IsKeepsake => Keepsake.Length > 0;
    //   saved as the optional 15th `copy` field (and in ReadCopy/CopyFields for rail and stake lines); economy doc 5.1.
    // CardUnlocks: public CardCopy? GiveKeepsake(Profile profile, uint code, Rarity rarity, int slab, string id);
    //   once per save via Seen "keepsake:<id>"; Source Reward, Paid 0, no ledger line. Gus's: slab 9, floor 9,
    //   the card's rarest printing in Gus's ten sets.
}
```

Every path in economy doc 5.2 refuses or skips keepsakes, **including the Grading Desk** (submit, crack, resubmit;
change 3); LINES' refusal words. Story triggers `albumcover:<id>`, `albumcovers`, `albumstamp:<id>` (change 12).
Checks: LedgerCheck and `--arbitrage` from economy doc section 8, minus case and plate rows; each fails without its
code. Stamp steps printed against the owner's save copy and a `--campaign-sim` run (design 2.2).

**Audio (general-purpose): `src/Ygo.Engine/Audio/Sfx.cs` (the `Noise` seed parameter), new `Sfx.Album.cs` (all six
effects from the audio doc: `pageturn`, `_2`, `_3`, `pageturn_fast`, `_2`, `stamp`), the Effects list,
`src/Ygo.Harness/fixtures/audio-baseline.txt`, and the `--audio-check` rules.** Old WAVs byte-identical. Unity uses only
`stamp` in this round.

**Unity (Unity Architect): new `AlbumCovers.cs` (`CoverLook.Parse`, `CoverView.Build(RectTransform parent, CoverLook
look, CoverFace face)`), `AlbumMaterials.cs`, `AlbumScreen.Cover.cs` (drawer, closed cover, pips),
`Resources/AlbumPrint.shader`; edits to AlbumScreen*.cs (stamps on the bookplate, Gus's page progress and keepsake
reveal, the keepsake panel line), CampaignState.cs and the duel results (call `AlbumStamps.Check` where `CheckSets` runs;
the results row; the Album button's stamp mark), the Grading Desk, van and Alley screens (keepsake refusals),
DuelController.AlbumCheck.cs and the lists.** UI doc sections 2.3, 2.7-2.9, 6, 7, 8.4, 13-17; art doc sections 1, 4, 6.

## As built: JAK-41 + JAK-42 (2026-11-29)

**Shipped.** The Album's 15 milestone stamps, 13 covers drawn in code, the cover drawer, five premium covers bought with
DP, the closed cover, spine pips, six new sounds, Gus's back page, the keepsake flag and Gus's keepsake card. The engine
is `Campaign/AlbumStamps.cs`, `Campaign/Covers.cs`, `Campaign/Keepsakes.cs` and `campaign/covers.txt`, plus the `albumstamp`,
`albumcover` and `albumwear` save lines and the optional 15th `copy` field. The screen is `AlbumScreen.Cover.cs`,
`AlbumCovers.cs` (`CoverLook`, `CoverView`) and `AlbumMaterials.cs`. The sounds are `Audio/Sfx.Album.cs`. The checks are
`--album-test` (section 13), the keepsake and cover checks in LedgerCheck, `--arbitrage` A1-A3 and A5, `--audio-check` rows,
the `--album-stamps <save|folder>` flag and the new `-albumcheck` rows. Docs: CAMPAIGN.md, PLAYING.md, DEVELOPING.md,
MODDING.md, README.md, TODO.md.

**Keys.** C opens the cover drawer on Front (the pad's X on the Front pages). In the drawer: arrows move, Enter wears (or
opens the Buy confirm for a premium cover), Esc, C or X close. Esc closes the buy confirm first, then the drawer.

**Stamps.**
- 15 stamps. `spread-1`, `spreads-6` and the Library Buckram cover (unlock `spread:lecture`) can't be earned until JAK-44
  (spreads). Patchwork (`spreads-6`) waits with them.
- A stamp is recorded once with a date and never re-tested. An old save gets its stamps on the first check (the owner's
  save: cards-100, 250, 500 and slab-1).
- Keepsakes don't count toward `slab-1` or `gem-1`. `slab-1` reads "Own a slab".
- An unknown stamp id in a save loads and stays, but never waits.
- Told in three places: a status-line clause after shop, trader, van, Recipe Book and Grading Desk actions; a
  display-only row on duel results (never a story batch); the Album button's mark. They land on the bookplate at the next
  Album open: a `stamp` sound for each, the chime once. At most 2 cover scenes play per open.

**Covers.**
- Gus's Old Album (default); 7 earned (Green Baize, Waxed Canvas, Gilt Edge, Archive Board, Frosted Acrylic, Patchwork,
  Library Buckram); 5 premium at 2,500 / 4,000 / 5,500 / 7,500 / 10,000 DP (Zip Folio, Brass-Cornered Ledger, Tooled
  Leather, Night Lacquer, Gold Leaf).
- Premium covers are hidden until the Library opens. They are bought in the Album's cover drawer (ledger `album.cover`),
  never refunded or sold back. Wearing is free.
- The closed cover shows on a session's first open and after wearing a different cover.
- A cover never changes a card, its text or its rarity colours.
- `covers.txt` has one block per cover with a `look:` row of tokens. A new cover is data. A new material word is code. The
  `acrylic` material was added for Frosted Acrylic.

**Gus's keepsake.**
- Gus's first ten, computed from the catalog: LOB, MRD, MRL, SRL, PSV, LON, LOD, PGD, MFC, DCR.
- When all ten are complete: the stamp, then Gus's scene, then the keepsake: Gaia The Fierce Knight, Ultra Rare
  (LOB-006), a grade 9 slab, label "FROM GUS'S ALBUM". Given once per save (`Seen` key `keepsake:gus-album`). An old save
  that was already done gets the stamp, the card and the scene on the same Album open.
- Keepsakes (`gus-album`; later `road:0`..`road:10`) are refused at the Sell desk, Sell spares, the van, Orvel's stake,
  bond trades and the Grading Desk (submit, crack and resubmit; Collect returns one unchanged). They are never counted by
  the 3-copy arrival rule. The Appraisal says "sells for 0". Odile's picks and the slab case skip them; a player may still
  place one.
- Saved as the optional 15th `copy` field. A build before JAK-42 drops it on re-save: the card becomes an ordinary Paid 0
  slab (not DP-positive), and it can't be granted again.

**Sounds.** Six new synthesized effects: `pageturn` (3 variants), `pageturn_fast` (2) and `stamp`. Only `stamp` and the
closed cover's swing (`pageturn`) are used this round. Wiring the page turns is JAK-43. Old effects are byte-identical.

**Checks.**
- `--album-test` section 13 (covers.txt, the drawer rules, stamps, Gus's ten and card, the keepsake, save lines, story events).
- LedgerCheck: keepsake and cover checks. A fix: `failures += AcrossSaves(...)` and `SourceGuard(...)` used to drop their
  failures; they are now added.
- `--arbitrage`: A1-A3 and A5, and the Album's 5 actions in the shop's exhaustive search (7,239 sequences). A4 (the Road)
  waits for JAK-26.
- `--audio-check` rows for the six sounds, and the baseline file.
- `--album-stamps <save|folder>` prints each save's stamp steps, read only.

**Deviations from the design:**
- Spreads aren't built, so two stamps and two covers can't be earned yet (above).
- Premium covers are hidden before the Library opens (no silhouette teaser; `AlbumCovers.ForChampions` is unused).
- The Grading Desk's grade and crack buttons still look enabled for a keepsake. Pressing one refuses.
- The Road's keepsake words (`road:<rank>`) exist (`Keepsakes.SellRoad`, `DeskRoad`) but nothing grants one until JAK-26.

**Not tested / left** (see TODO.md, Album):
- The reveal has no foil sweep (needs `SlabView`).
- Tile painting takes 153 ms on a worker thread (budget 60 ms).
- Cover colour delta E is up to 9.9 (target 8).
- The drawer's thumbs use about 59 elements (target 30).
- Audio was never heard.
- A real gamepad, a real mouse, Windows.
- The real save was not opened in the app.
- The `DebugRevealLog` switch is left in (off).
- Filed outside this round: JAK-46 (seen-line order), JAK-47 (shop DB1 tag at 1080p).

## JAK-44 build interfaces (fixed for the parallel build)

Scope: `campaign/spreads.txt` with the 8 launch spreads (design 2.4 table; LINES' notes, done lines and names, "First
Rivals" for `rivals`); the Spreads shelf on the Sets tab and each spread's two pages (UI doc 9.1-9.5); matching; spread
stamps (`spread:<id>`) and the bookplate's `spread-1` / `spreads-6`; Library Buckram (unlock `spread:lecture`) becomes
earnable; the `firstspread:<id>` scenes (LINES). Not in scope: `the-road` spread (JAK-45; leave it out of the file,
keep the `road:<rank>` rule word parsed and inert).

**Engine (general-purpose): new `Campaign/Spreads.cs`, `campaign/spreads.txt`; edits to AlbumStamps.cs (the Spreads
measure, a new overload), Story.cs (`firstspread:` in AlbumOpenEvents), campaign/story.txt (the LINES scenes),
harness AlbumTest.cs and CampaignTest.cs.**

```csharp
namespace Ygo.Engine.Campaign
{
    public enum SpreadRuleKind { Card, Sig, Set, Rarity, Slab, Printed, Race, Type, Attr, Starter, Road }
    public sealed class SpreadRule { public SpreadRuleKind Kind; public string Arg = ""; public bool Plus; }
    public sealed class SpreadSlot { public List<SpreadRule> Rules = new(); public string Text = ""; } // Text: the rule in words
    public sealed class Spread
    {
        public string Id = "", Title = "", Curator = "", Note = "", Done = "", PaysCover = "";
        public bool Counts = true; public List<string> Opens = new(); public List<SpreadSlot> Slots = new();
    }
    public sealed class SpreadCatalog
    {
        public static SpreadCatalog Load(string path);       // missing file → empty catalog
        public IReadOnlyList<Spread> All { get; }
        public IReadOnlyList<string> Problems { get; }        // unknown words, slot counts outside 8-12, bad covers...
        public Spread? Get(string id);
    }
    // Everything the rules need that isn't in the profile or the index (CampaignState fills it).
    public sealed class SpreadContext
    {
        public int Level, ShopYear; public bool LibraryOpen, RoadOpen;
        public ISet<uint> StarterCodes = new HashSet<uint>();
        public Func<string, uint> SignatureOf = _ => 0;            // character id → base code (0: none)
        public Func<string, bool> RivalMet = _ => false, RivalBeaten = _ => false;
        public Func<uint, bool> OnSale = _ => false;               // a pack on sale has the card
        public ISet<string> ScenesSeen = new HashSet<string>();
    }
    public sealed class SpreadPocket
    {
        public int Slot; public CardCopy? Copy; public bool Sealed; public string Text = ""; public uint NamedCode;
    }
    public sealed class SpreadPage
    {
        public Spread Spread = null!; public List<SpreadPocket> Pockets = new();
        public int Filled; public bool Complete; public string FinishedDate = "";   // "" until its stamp is recorded
    }
    public static class AlbumSpreads
    {
        public static bool IsOpen(Profile p, Spread s, SpreadContext ctx);     // opens: all hold, or Seen "album-spread:<id>"
        public static SpreadPage Match(Profile p, Spread s, AlbumIndex index, SpreadContext ctx); // deterministic bipartite match
        // Marks newly open spreads seen; records "spread:<id>" stamps (date, not landed) for complete open spreads;
        // never re-tests. Returns the spread ids finished by this call. Writes no ledger line.
        public static IReadOnlyList<string> Check(Profile p, SpreadCatalog cat, AlbumIndex index, SpreadContext ctx, DateTime today);
        public static int FinishedCount(Profile p, SpreadCatalog cat);          // recorded and Counts (spreads-6, spread-1)
        public static IReadOnlyList<StampRecord> Waiting(Profile p);            // spread stamps recorded, not landed
    }
    // AlbumStamps: new overload Check(p, index, catalog, today, unlocks, SpreadCatalog? spreads, SpreadContext? ctx):
    // with spreads + ctx + index, runs AlbumSpreads.Check first, then the Spreads measure counts FinishedCount.
}
```

Rules: design 2.4 (fills by itself, different cards per spread, a copy may count in several spreads, best copy shown,
finished stays finished, empty pockets show the rule in words, where-to-get for single-card slots, spoiler rules for
`card:` and `sig:` slots, sealed spines with no name, First Pages finishes on the first visit and doesn't count). The
harness enforces: the file parses with no problems; curators and covers exist; every slot has a path by its `opens:`
(a pack on sale then, a gift still earnable, or the Trader); no `card:` slot names a card before its first shop era;
matching is deterministic and fast (12 slots over 20,000 copies under 5 ms).

**Unity (Unity Architect): `AlbumScreen.Spreads.cs` (new), edits to AlbumScreen*.cs (the Spreads shelf, T cycling
Sets / Themes / Spreads, spread pages, sealed pockets, the note card and COMPLETE stamp landing), CampaignState.cs (build
`SpreadContext`, load the catalog, pass it to the stamp checks), DuelController.AlbumCheck.cs.** UI doc 9.1-9.5 and
16; art doc 4.3 (the COMPLETE stamp); LINES' spread texts.

## As built: JAK-44 (2026-11-29)

**Shipped.** The Album's themed spreads: 8 spreads in `campaign/spreads.txt`, the Spreads shelf on the Sets tab, each
spread's two pages, matching that fills them by itself, `spread:<id>` stamps, the bookplate's `spread-1` and `spreads-6`,
Library Buckram and Patchwork becoming earnable, and one `firstspread:<id>` scene per save. The engine is
`Campaign/Spreads.cs` plus the spreads overloads in `AlbumStamps.cs` and `firstspread:` in `Story.cs`; the screen is
`AlbumScreen.Spreads.cs`, with `CampaignState.SpreadContextFor` filling the context. The checks are `--album-test`
(section 14) and the new `-albumcheck` rows. Docs: CAMPAIGN.md, PLAYING.md, DEVELOPING.md, MODDING.md, README.md, TODO.md.
No DP, token or card moves, no ledger line, and no save format change beyond the existing `Seen` keys and `albumstamp` lines.

**The 8 spreads** (as written in the file):

| Spread | Curator | Opens | Pockets |
|---|---|---|---|
| `first-pages` | Gus | always | 8 starter cards. Doesn't count. |
| `ryos-notebook` | Ryo | always | 12 Commons from the first 12 boosters (LOB to AST), each the copy's own printing |
| `first-box` | Gus | always | 9 named LOB cards |
| `rivals` ("First Rivals") | Vera | always | 9 signature cards (only 9 early rivals have one) |
| `lecture` | Hollis | `after:novice` | 8 era spans, 2002-2004 to 2023-2026. Pays Library Buckram |
| `foil-case` | Odile | `era:2012` | 9 finishes |
| `dragon-shelf` | Kit | `after:intermediate` | 10 Ultra Rare or rarer Dragons |
| `gem-row` | Odile | `library` | 9 Gem Mint slabs |

**Rules.** Spreads fill by themselves. Each pocket shows the best copy. Every pocket in a spread needs a different card. A copy
can count in several spreads. A finished spread stays finished ("Finished {date}"). Empty pockets say the rule in words, and
a single-card pocket says where to get it. Sealed spreads ("A spread for later", "+N more later") and sealed pockets
("Not in the shop yet") name nothing. An unmet rival is never named, even when you own the card. A slot with `set:` and
`rarity:` needs the copy's own printing (a copy with no recorded printing falls back to the card's printing in that set).
Spreads stay open through New Game+, marked open even while the Album is closed. First Pages finishes on the first visit.
The COMPLETE stamp lands once on the note card (`stamp`, then `burst`) and never behind the Find in packs panel: it lands
when that panel closes. `spread-1` and `spreads-6` sit on the bookplate, and Library Buckram can be earned. One first-spread
scene plays ever, on an Album open before the Album shows. No DP, tokens or cards are paid.

**Keys.** **T** / **Shift+T** / the pad's **X** cycle Sets, Themes, Spreads. In a spread, **X** filters Missing / Owned / All,
**G** is the grid, **Esc** goes back to the shelf.

**Deviations from the design and the interfaces:**
- **First Rivals has 9 slots, not 10.** Only 9 early rivals have a signature card; the design's 10 was a count made before
  the roster.
- **The Foil Case's Parallel slot became Ghost/Gold.** No Parallel Rare is in a booster before 2022. The Case opens at shop
  year 2012; the Grading Desk has no gate.
- **Lecture opens `after:novice`** (the Regional Qualifier cleared). The Dragon Shelf opens `after:intermediate`.
- **`StarterCodes`** is the shipped starter deck (or its Historic edition) that best matches the save's starter copies, when
  at least half its cards match. The profile doesn't record which starter it began with. Without a match it falls back to the
  starter copies' own codes.
- **`SpreadContext` has two extra optional fields**, `Cards` (race, type and attribute data) and `NameOf` (a rival's name).
- **Extra engine calls:** `AlbumSpreads.MarkOpen` and `FirstFinished`, and `AlbumStamps.Check(..., out finishedSpreads)`.
- **`road:<rank>` is parsed and inert** until JAK-45. `RoadOpen` is false. No spread uses it.
- **A met rival with a hidden card can't occur** with today's data, so no check covers it.

**Checks.**
- `--album-test` section 14: the file parses (8 spreads, no problems); bad files report their faults; every slot has a way
  to get it by the time its spread opens; no `card:` slot before its card is in the shop; spoilers; matching; timing; opening,
  finishing and the stamps; the base-code check. **Timing: about 2.5 ms for 12 slots over 20,000 copies** (budget 5 ms).
- `-albumcheck` JAK-44 rows: the shelf, First Pages' landing, First Rivals early, the Lecture's sealed spans, a Card Trader
  trade and a Find in packs buy finishing spreads, finished staying finished, spreads-6 and Library Buckram, reduced motion,
  and interrupted landings.
- The owner's save copy (read only): a first check finishes First Pages, First Rivals and Hollis's Lecture; Ryo's Notebook
  is 8 of 12. First Rivals is the first counted spread, so its scene plays first.

**Not tested.** A real gamepad, a real mouse, Windows, audio by ear, and the real save in the app.

## JAK-43 build interfaces (fixed for the parallel build)

Scope (Linear JAK-43): the page-turn sounds wired (audio doc: `TurnSound(dir)`, `pageturn` / `pageturn_fast`, gap
rules); the foil sweep on arriving at a spread (art doc 5, sweep kind 3); view memory (design 4.1); `#` search tags
(design 4.2); "Open in Album" from the deck editor and back (UI doc 11); one shared Find in packs panel for the editor
and the Album (keeping the Album's spoiler line and both panels' Card Trader row); and the small leftovers listed on
JAK-43 (720p stand labels, shelf key hints per stop, the 0-slab panel text, test-slab dates, Grading Desk buttons greyed
for keepsakes with the odds hidden, Gus's reveal sweep if SlabView allows, DebugRevealLog removed, tile painting toward
the 60 ms budget, the trade's "Set complete" line inside the panel, the disabled Trader tooltip, the "Enter trade" hint
on the Trader row, the AlbumCheck summary order). Not in scope: JAK-45, JAK-50.

**Engine (general-purpose): new `Campaign/AlbumSearch.cs`; edits to Album.cs (AlbumQuery copy-level predicates as
needed), Profile.cs (the `albumview` line), harness AlbumTest.cs.**

```csharp
namespace Ygo.Engine.Campaign
{
    public sealed class AlbumView                 // design 4.1; defaults are v1's; unknown keys/values fall back
    {
        public AlbumSort Sort = AlbumSort.SetNumber; public bool Descending, Grid, EveryCopy;
        public string Shelf = "sets", SetSort = "release", ThemeSort = "release";
        public bool IsDefault { get; }
    }
    // Profile: public AlbumView AlbumView = new();   line: albumview sort=Value desc=1 layout=grid every=0 shelf=themes ...
    //          (written only when not default; unknown keys kept? no: ignored and dropped)

    public enum AlbumTagKind { Copy, Card, Rarity, CardType, Missing, Unknown }
    public sealed class AlbumTag { public string Word = ""; public AlbumTagKind Kind; public bool Not; public string Arg = ""; }
    public sealed class AlbumSearchParse
    {
        public List<AlbumTag> Tags = new(); public string Name = "";        // name words joined, as v1
        public string MissingSet = "";                                      // "#missing MRD" → "MRD"
        public string Reading = "";                                         // "Reading: #slab · #secret · name 'dragon'"
        public string Hint = "";                                            // unknown tag → closest tag; "#missing" alone
    }
    public static class AlbumSearch
    {
        public static AlbumSearchParse Parse(string box);
        // Applied by AlbumIndex.Pockets when AlbumQuery.Search contains tags: every tag uses exactly its chip's predicate;
        // rarity tags OR each other, card-type tags OR each other, everything else ANDs; "-" negates; copy tags must all
        // hold on the same copy (per-card mode shows the first passing copy as the face).
        public static bool CopyPasses(AlbumSearchParse p, CardCopy copy, /* the index's per-copy facts */ object facts);
    }
}
```
(The builder may reshape `CopyPasses`' facts argument to whatever AlbumIndex already has per copy; keep `Parse` and the
`AlbumSearchParse` fields as written — Unity reads `Reading`, `Hint` and `MissingSet`.)

**Unity (Unity Architect): AlbumScreen*.cs, DeckEditor*.cs (Open in Album, the shared panel), a new shared
`FindPacksPanel.cs` (both screens use it; DeckEditor.FindPacks.cs / AlbumScreen.FindPacks.cs / DeckEditor.FindTrader.cs
shrink to adapters), GradingDeskScreen.cs, SlabView.cs (only for the reveal sweep if cheap), AlbumMaterials.cs (tile
painting time), CardFoil.cs (sweep kind 3), DuelController.cs (editor ↔ Album wiring), the check files.** Audio doc
"the call" section; art doc 5; UI doc 10-11.

## As built: JAK-43 (2026-11-30)

**Shipped.** The Album's polish round: page-turn sounds, the foil sweep on arriving at a spread, view memory, `#` search tags,
Open in Album from the deck editor, one shared Find in packs panel, and the leftovers. The engine is the new
`Campaign/AlbumSearch.cs` (`AlbumView`, the tag parser and predicates), with edits to `Album.cs` (tags applied in
`Pockets`) and `Profile.cs` (the `albumview` line). The screen is `FindPacksPanel.cs`, `DeckEditor.Album.cs`, `AlbumScreen.Book.cs`
(`TurnSound`, the sweep), `AlbumScreen.Front.cs`, `AlbumScreen.Cards.cs` (tag chips, view memory), `AlbumScreen.cs`,
`CardFoil.cs` (sweep kind 3), `GradingDeskScreen.cs` and `AlbumMaterials.cs`. No DP, token or card moves. The checks are
`--album-test` (section 15) and the new `-albumcheck` and `-editorcheck` rows. Docs: CAMPAIGN.md, PLAYING.md, DEVELOPING.md, TODO.md.

**Page-turn sounds.** A spread turn in pages mode plays one of three `pageturn` variants, never the same twice running. A turn
less than 0.45 s after the last plays a quieter `pageturn_fast` instead, and one less than 0.12 s after it plays nothing. A turn
back is a little lower (pitch 0.94). Grid pages, the layout toggle, the Sets shelf and the cover drawer keep the old `flip`.

**The sweep.** A light band (shader kind 3, 0.48 s) crosses each Rare-or-better card when you arrive at a spread: the book,
the spread pages, and the Front tab's hero, showcase, stands and case. 45 ms a column, 15 ms a row. A spread passed while a
turn key is held gets none; the one you stop on sweeps when the key lets go. None in grid mode, with foils off or under reduced
motion. Gus's keepsake reveal sweeps too. Input never waits on it.

**View memory.** One `albumview` line holds sort, direction, pages or grid, Every copy, the Sets shelf and the set and theme
sorts. It is written only when not default, with every key in a fixed order. Filters, search and the page reset each open; the
first open of a session still lands on Front. A `#missing` jump or a shop link leaves the remembered shelf alone.

**Search tags** (Cards tab):
- Copy: `#slab #raw #gem #mint #foil #spare #picked #desk #original #new #gift #front`. Card: `#wish`. Rarity: any word of a
  rarity's name (`#secret #ultra #gold #ghost`...). Card type: `#monster #spell #trap #normal #effect #ritual #fusion #synchro #xyz
  #link #pendulum`. Set: `#missing CODE`.
- Rarity tags OR, card-type tags OR, everything else ANDs. `-` negates. Copy tags must fit one copy.
- A recognised tag is a chip (× removes the words as typed). A "Reading:" line shows how the box was read. An unknown tag
  gives "No tag #x: did you mean #y?" and is ignored.
- `#missing MRD` plus Enter opens that set's checklist on Missing only. A `#` and a digit ("Luster Dragon #2") and a word ending
  in `-` ("-Assault-") are name text. Typing the whole "I.A.S. -Invasive Alien Species-" still reads "-Invasive" as "not".

**Open in Album.** A button on the deck editor's card view, and key **A**, open the Album on that card. Back reads "Back to
deck". Esc returns to the editor exactly as left. A buy or a trade there refreshes the editor. Off when you own no copy.

**One Find in packs panel.** `FindPacksPanel` serves the editor and the Album with the same rows, keys and Card Trader row. The
Album still hides later packs behind "Also in a pack that arrives later." A trade that completes a set says so in the panel.

**Grading Desk and leftovers.** A keepsake's speed choices, Crack and resubmit and Crack are greyed and its odds hidden; the slab
sits higher so its grade label shows for every copy. Fixed: 720p stand labels, shelf hints per stop, the 0-slab panel text,
the disabled Trader button's tooltip, the "Enter or T trade" hint, test-slab dates, `DebugRevealLog` removed.

**Deviations from the interfaces:**
- `CopyPasses` takes an `AlbumCopyFacts` (spare, picked, new, original, shown), not an object. `AlbumTag` has a `Typed` field
  and `AlbumSearchParse` has `NotWords` and `HasTags`.
- `AlbumView` lives in `AlbumSearch.cs`. The save line writes every key, in a fixed order.
- `#missing` makes no chip, and `-#missing` means `#missing`. A hint beats the Reading line in the summary.
- `#gift` is a keepsake or a copy that cost nothing. `#normal` is the card type, not Normal Parallel Rare.
- The tile painting budget was not met: see Known.

**Checks.**
- `--album-test` section 15: every tag against its chip, how tags combine, names holding tag words, the parse, real card names,
  typed words, the `albumview` line and a tag search on 20,000 copies (budget 60 ms).
- `-albumcheck` JAK-43 rows (`AlbumPolishCheck`): the sounds, the sweep, view memory, the tags, a trade finishing a set, the
  Trader row, and the leftovers. `-editorcheck` JAK-43 rows (`EditorAlbumRows`): Open in Album, Back to deck, and the shared panel.

**Known.** Cover texture painting takes 133 to 141 ms on its worker thread (budget 60 ms). Mono timings are not measured.

**Not tested.** A real gamepad, a real mouse, Windows, audio by ear, and the real save in the app.
