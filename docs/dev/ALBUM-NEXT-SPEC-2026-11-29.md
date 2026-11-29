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
