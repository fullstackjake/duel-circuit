# The Road page (JAK-45): build spec, 2026-11-30

The Album's Road spread: 11 pockets, one per Road Rank (0 to 10). A pocket is a locked slip until the save holds the
keepsake copy `road:<rank>`; then it shows that copy through the Album's own card view, with a one-time reveal. Earned
pockets survive quitting and reloading because they are read from the save's copies and `Seen` keys, both already saved.

Design sources (read these, they hold the exact look and words): ALBUM-NEXT-DESIGN-2026-11-29.md 3.2,
ALBUM-NEXT-ART-2026-11-29.md 6, ALBUM-NEXT-UI-2026-11-29.md 9 (the Road spine) and 9.6, ALBUM-NEXT-LINES-2026-11-29.md
4.2 and 6, ALBUM-NEXT-ECONOMY-2026-11-29.md 5.3, ALBUM-NEXT-SPEC-2026-11-29.md decisions 2-4 and 20. Where they
disagree, the SPEC's decisions win (Road cards are keepsakes: no "Sold" and no "Not the Road's own copy" state).

## What already exists (don't rebuild)

- `CardCopy.Keepsake` and its save field (the optional 15th `copy` field), ids `road:0`..`road:10` (`Keepsakes.ValidId`).
- `CardUnlocks.GiveKeepsake(profile, code, rarity, slab, "road:<rank>")`: once per save (`Seen` `keepsake:road:<rank>`).
- Refusals for Road keepsakes at the Sell desk, van, Orvel, trades and the Grading Desk; the panel's Road keepsake line.
- The spread engine: the `road:<rank>` slot rule parses and matches a copy by its keepsake id (`Compiled.CopyFits`); the
  `opens: road` condition reads `SpreadContext.RoadOpen` (false today, `CampaignState.SpreadContextFor`).
- Unity: `KitInk`, the `kit` curator, spines, the note card, the stamp landing, `SpreadSlotPlaces(11)` = 5 left, 6 right.

## What this build adds

### Part E: engine and harness (general-purpose)

Files owned: `campaign/spreads.txt`, `src/Ygo.Engine/Campaign/Spreads.cs`, new `src/Ygo.Engine/Campaign/AlbumRoad.cs`
(and its `.meta`, same form as `Keepsakes.cs.meta`, a new 32-hex guid), `src/Ygo.Harness/AlbumTest.cs`,
`src/Ygo.Harness/Arbitrage.Album.cs`, and `src/Ygo.Harness/LedgerCheck.cs` / `CampaignTest.cs` only if a check there
must change.

```csharp
namespace Ygo.Engine.Campaign
{
    public sealed class SpreadPocket
    {
        // existing: Slot, Copy, Sealed, Text, NamedCode
        public int RoadRank = -1;   // the slot's road:<rank>, else -1
        public bool Gone;           // a road slot whose keepsake was given and whose copy is no longer in the collection
    }

    /// The Album's Road page (JAK-45). Moves no DP, writes no ledger line, gives no card.
    public static class AlbumRoad
    {
        public const string SpreadId = "the-road";
        public const string InviteScene = "road-invite";       // ENDGAME-SPEC: the Road's invite scene id (not written yet)
        public const string RevealPrefix = "album-road:";      // Seen "album-road:<rank>": that pocket's reveal has played
        public const string FirstTip = "album-tip:road-first"; // Seen: Kit's first-reveal status line was shown
        public const string FirstTipLine = "First one's open. That's yours, from the road. Ten to go, partner.";

        public static string KeepsakeId(int rank);             // "road:<rank>"
        public static bool IsOpen(Profile p);                  // Seen has InviteScene, or any road keepsake was given
        public static bool Earned(Profile p, int rank);        // Keepsakes.Given(p, KeepsakeId(rank))
        public static CardCopy? CopyOf(Profile p, int rank);   // Keepsakes.Find(p, KeepsakeId(rank))
        public static int Filled(Profile p);                   // ranks whose copy is in the collection (0-11)
        public static string RevealKey(int rank);              // RevealPrefix + rank
        public static IReadOnlyList<int> ToReveal(Profile p);  // ranks with a copy and no reveal key, ascending
        public static bool MarkRevealed(Profile p, int rank);  // adds the key; false when it was there or no copy
        public static string LipWords(int rank);               // "Road Rank {n}"
        public static string SealedWords(int rank);            // "Road Rank {n} · ?????"
        public static string GoneWords(int rank, string? cardName); // "{card} · Gone"; with no name "Road Rank {n} · Gone"
    }
}
```

Rules:

1. `spreads.txt` gains `the-road` (after the 8 launch spreads): `spread: the-road | The Road | kit`, `opens: road`,
   `count: no`, the `note:` and `done:` lines from LINES 4.2, and 11 slots `slot: road:0` .. `slot: road:10` in rank order.
2. `AlbumSpreads.Holds("road")` is `ctx.RoadOpen || AlbumRoad.IsOpen(p)` (as `library` does), so the harness and the app
   agree with no extra wiring. Once open it stays open (`album-spread:the-road`), like every spread.
3. A road slot is matched **by keepsake id, before and outside the "every slot a different card" rule** (its copy is
   fixed by id; two ranks paying the same card still fill two pockets).
4. `Match` fills a road pocket's fields: `RoadRank` always; with the copy: `Copy`, `Sealed = false`, `Text = LipWords`,
   `NamedCode = copy.Code`; not earned: `Sealed = true`, `Text = SealedWords`, `NamedCode = 0`, no card data of any kind;
   earned and the copy missing: `Gone = true`, `Sealed = false`, `Text = GoneWords(rank, null)`, `NamedCode = 0`.
5. The stamp `spread:the-road` is recorded by the existing `Check` when all 11 are filled. It never counts for
   `spread-1` / `spreads-6` and never sets a `firstspread:` key (`count: no` already does this; test it).
6. `--album-test`'s "every slot has a way to get it" rule treats a `road:` slot as a gift still to earn.

Tests (`--album-test`, a new section 15, each line must fail if its rule is broken; the test picks its card codes from
its own fixtures or the first cards in the card data, never a hard-wired list of rewards):

- the file parses: 9 spreads, no problems, the two that don't count are `first-pages` and `the-road`;
- shut on a fresh save and on a post-Gauntlet save without the invite; open with `road-invite` seen; open with one road
  keepsake and no invite; stays open after the invite key is removed (its own seen key);
- 11 sealed pockets: each `Sealed`, `RoadRank` 0..10 in order, `NamedCode == 0`, `Copy == null`, text exactly
  `SealedWords(rank)`;
- `GiveKeepsake(..., "road:4")` fills pocket 4 and only pocket 4; an ordinary copy of the same card fills nothing;
- **save, load from the file, match again: the same pockets are filled with the same copy ids; reveal keys and the stamp
  survive; a save with no road data re-saves byte-identical**;
- `ToReveal` / `MarkRevealed`: once per rank, ascending, nothing for a sealed rank, survives the reload;
- all 11 given: `Complete`, `spread:the-road` recorded once, `FinishedCount` unchanged, no `firstspread:` key;
- Gone: the copy removed by hand with its `keepsake:road:<n>` key kept gives `Gone`, not `Sealed`, and can't be re-given;
- the same card code at two ranks fills both;
- New Game+ (the profile's own reset) keeps the pockets and the keys;
- timing stays inside the existing matching budget.

`--arbitrage` A4 (the comment at `Arbitrage.Album.cs:21` says it waits): 11 road keepsakes on a save, every sell,
stake, trade and desk route returns 0 DP and moves no copy.

Verify with (build into `build/bin/road-page`, never over the default output):

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/road-page
dotnet build/bin/road-page/Ygo.Harness.dll --album-test
dotnet build/bin/road-page/Ygo.Harness.dll --campaign-test
dotnet build/bin/road-page/Ygo.Harness.dll --texts-check
dotnet build/bin/road-page/Ygo.Harness.dll --arbitrage
```

### Part U: Unity (Unity Architect)

Files owned: `unity/Assets/Scripts/AlbumScreen.Book.cs`, `AlbumScreen.Spreads.cs`, `AlbumScreen.Panel.cs`,
`AlbumScreen.Keys.cs`, `AlbumMaterials.cs`, new `AlbumScreen.Road.cs`, `CampaignState.cs` (the `RoadOpen` line only),
`DuelController.AlbumCheck.cs` (new rows; a new partial file `DuelController.AlbumRoadCheck.cs` is fine).

1. `CampaignState.SpreadContextFor`: `RoadOpen = AlbumRoad.IsOpen(profile)`.
2. **The Road spine** on the Spreads shelf (UI 9): absent until the spread is open; `KitInk` fill, a dashed route, plaque
   "RR", title "The Road", second line "Kit · 11 pockets", count "{filled} of 11", the stamp in Kit's ink when finished.
3. **The page** (UI 9.6): 5 pockets left (ranks 0-4) under Kit's note card, 6 right (ranks 5-10), a dashed route on the
   page stock linking them in rank order (ART 6).
4. **`PocketKind.Mystery`** (ART 6): the locked slip (dark sleeve, sheen band, brass escutcheon with a keyhole),
   "?????" above the lock, the lip "Road Rank {n}". It requests **no face and no picture** and holds no card data.
   Panel: name `AlbumRoad.SealedWords(rank)`, no actions.
5. **A filled pocket is the Album's ordinary card pocket** for that copy: same face, lip ("Road Rank {n}" + count),
   cursor, and the owned-card panel with the Road keepsake line that is already there. Nothing new draws a card.
6. **The reveal** (ART 6 timings, `AlbumScreen.Road.cs`): when the spread shows and `AlbumRoad.ToReveal` is not empty,
   each of those pockets plays keyhole turn, escutcheon fade, slip slide, sweep, sound `prize_glint`, staggered 0.3 s;
   `MarkRevealed` and the save happen when the reveal starts, so quitting mid-reveal never replays or loses it. Any
   input jumps to the end. Reduced motion: revealed at once with the calm luster and the sound. The first reveal ever
   shows `AlbumRoad.FirstTipLine` from Kit as the status line, once (`AlbumRoad.FirstTip`).
7. **Gone** (UI R4): a ghost pocket with `pocket.Text`, the ghost panel. Reachable only by a mod or an edited save.
8. **The finished stamp** lands with the existing spread landing, after the last reveal has ended, never during one.
9. `-albumcheck` rows "JAK-45: ..." on their own test saves, through the test keyboard, each row failing if its rule is
   broken. The check grants with the real call, `Unlocks.GiveKeepsake(profile, code, rarity, 0, "road:<n>")`, with codes
   it takes from the card data at run time:
   - no Road spine before the Road opens; the spine with "0 of 11" once `road-invite` is seen;
   - 11 sealed pockets whose only words are "?????" and the rank, that asked for no face; the sealed panel;
   - grant rank 4, open the page: the reveal plays once (a mid shot at 0.3 s), pocket 4 shows the copy, the panel shows
     the Road keepsake line, Kit's tip shows once, the spine says "1 of 11";
   - **save, reload the campaign from the file, open the page again: pocket 4 is still filled, no reveal, no tip**;
   - a key during a reveal ends it; reduced motion has no frame between sealed and revealed;
   - all 11 granted: the stamp lands after the reveals, saved landed, spread-1 and spreads-6 untouched;
   - Gone; no DP or ledger line moved by any row.
   Screenshots: `album-road-spine.png`, `album-road-sealed.png`, `album-road-reveal.png`, `album-road-revealed.png`,
   `album-road-reloaded.png`, `album-road-full.png`, each under the text rule.

## Rules every part keeps

- No commit, stash, reset or branch switch. LF line endings. No card pictures anywhere; tests make their own filler.
- Nothing here moves DP or writes a ledger line. Old saves load and re-save unchanged.
- Nothing here names, picks or lists the Road's reward cards. The page is filled only by keepsake id.

## Owner decisions

1. **The page opens when the `road-invite` scene is seen, or when the save holds a Road keepsake.** (Chosen; the design's
   rule, plus a fallback so an earned card can never be hidden.) The Road isn't built, so today no save opens it in
   normal play and players see no change until the Road ships.
2. **The reward list is not in the repo** (`campaign/road.txt` doesn't exist; JAK-26 is in the backlog). The unlock rule
   is: the first clear of Road Rank n grants `road:<n>` through `GiveKeepsake` (ECONOMY 5.3). The page needs no list: it
   shows whichever copy carries the id. (Chosen: build it list-free.)
3. **"Gone" has no card name until a list exists.** (Chosen: "Road Rank {n} · Gone". JAK-26 can pass the name later.)
4. **Road pockets ignore the different-card rule.** (Chosen; a rank's copy is fixed by its id.)
5. **The spine counts filled pockets**, including one whose reveal hasn't played yet. (Chosen; it's the cue to open it.)
6. **No developer button that grants a Road keepsake.** (Chosen.) A grant sets the once-per-save key, so on a real save it
   would stop the Road from paying that rank later. The checks grant on scratch saves only.
7. **The reveal sound is `prize_glint`** until the Audio Engineer's own exists (ART's interim).

## As built (2026-11-30)

Built as specified, with these differences and additions.

**Engine.**
- `AlbumRoad.IsOpen` reads Seen keys only (the invite and the 11 `keepsake:road:<n>` keys), never the collection: the
  cheap stamp check asks it after every shop, trader, van, desk and duel result. A hand-edited save holding a Road copy
  with no key doesn't open the page by itself.
- `Filled` and `ToReveal` make one pass over the collection.
- The page cache key also holds which Road keys are given, so a key added on the same context is seen.
- The tests are `--album-test` section 16 (15 was taken). `--arbitrage` A4: 11 Road keepsakes return 0 DP by every route.

**Unity.**
- A shut Road is absent from the shelf: it is not counted as a sealed spread, so the shelf and its "+N more later" read
  as they did before this build.
- A reveal plays, and is recorded, only for a pocket drawn on the pages at that moment. A pocket hidden by Missing only
  or the grid waits, unmarked.
- Until its reveal starts, an earned pocket reads as sealed in the docked panel, the grid tile and the note card's list,
  and its card keys (W, P, L, A, D, pad X) do nothing.
- The key that ends a reveal does nothing else that frame. Leaving the pages ends a reveal silently.
- The spine's stamp is Kit's ink lifted toward white (Kit's ink on Kit's ink can't be read). Kit's tip shows when the
  first reveal starts.
- `-albumcheck` has 39 "JAK-45" rows. `-roadsavecheck <folder> -mods <scratch copy>` runs on a copy of a real save: it
  walks every existing Album page, then earns rank 4, saves and reloads. It refuses the game's own mods folder.

**Left as it is.**
- A mouse click that ends a reveal still acts in the same frame (the EventSystem runs before the Album's update).
- If the page finishes while a filled pocket is hidden by a filter, the stamp can land before that pocket's reveal.
- The Cards tab shows an earned Road card under its name before the Road page's reveal (the ordinary collection view).
- Mod-only: a `road:` slot past slot 31, or a `road:` slot with extra card rules.

**Not tested.** Audio by ear, a real gamepad, Windows, window sizes other than 1280x720, the save check's refusal path.
Nothing in the campaign can pay a Road keepsake until the Road is built (JAK-26, JAK-27).
