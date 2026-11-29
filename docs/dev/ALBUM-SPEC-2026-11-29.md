# The Album: the player's card album (spec, 2026-11-29)

Linear: **JAK-39**. This page is the build plan; the detail lives in:
- [BINDER-RESEARCH-2026-11-29.md](BINDER-RESEARCH-2026-11-29.md): how other card games and collectors do it (web research,
  Sonnet).
- [BINDER-FACTS-2026-11-29.md](BINDER-FACTS-2026-11-29.md): what the code has and the traps (Explore, Sonnet).
- [BINDER-DESIGN-2026-11-29.md](BINDER-DESIGN-2026-11-29.md): features, goals, rewards, v1 scope (Game Designer, Opus).
- [ALBUM-UI-2026-11-29.md](ALBUM-UI-2026-11-29.md): exact layout, words, states, keys, feel (UI Designer, Opus). It wins
  on layout and wording; the design doc wins on rules; this page wins where they disagree and says so.

Written against `main` cdd5219. The code wins over all of these.

## 1. What the player gets (v1)

**The Album**, Gus's gift ("Binders are for trading, kid. Albums are for keeping."), opened from a campaign bar button,
a key, and an "Open in Album" button on a shop set's detail. A leather album drawn in code, with three tabs:

1. **Cards:** every card you own, one pocket per card (its best copy on show, "×4 · 3 versions" on the pocket's lip),
   two facing 3x3 pages per spread with a quick page turn, or a 5x5 grid. Sort by set number (default), name, rarity,
   condition, value or newest; filters (rarity, type, set, slabs, spares, picked, at desk, original text, new, wanted)
   and search. An "Every copy" switch shows one pocket per copy. A docked panel on the right shows the selected card:
   a big face, every version and copy (rarity, printing, text, condition, slab, value, desk, picked), Find in packs and
   ☆ Wishlist.
2. **Sets:** a shelf of album spines, one per shop set, with "41 of 144" (the same number the shop shows) and an "Every
   rarity" count. Opening a set shows its checklist in set-number order: owned pockets, and ghost pockets for missing
   cards with the number, name, rarity and where to get it (no card text). Sets the shop hasn't reached (by year or by
   level) are sealed spines. Completing a set: Gus's COMPLETE stamp lands once, with `burst`.
3. **Appraisal:** Odile ranks your 36 most valuable copies (slabs in their cases) and shows stats: copies, distinct
   cards, versions, sets complete, estimated worth, what it would sell for, rarest pull, newest arrival, closest sets to
   complete.

First open plays a short Gus scene. Page turns take 0.2 s, never block input, and are instant with reduced motion.
Keyboard and controller work throughout (UI doc section 8).

4. **Themes** (owner decision 17): a Theme sort grouping pages under archetype headings (Dark Magician, Blue-Eyes...),
   an archetype filter, a Related cards button in the detail panel, and theme checklists on the Sets tab ("Dark
   Magician: 12 of 31").

**v1 pays nothing new:** no DP, tokens or cards. The existing set-completion reward (`CheckSets`) is unchanged and
simply shown.

## 2. Rules

- **One source of truth:** a set's main number is `CardUnlocks.Progress` (distinct cards owned, any copy, any source,
  desk included), exactly what the shop row shows and what `CheckSets` pays on. The checklist's owned pockets are the
  same set of cards; a harness test asserts pockets == Progress for every set.
- **"Every rarity"** (display only): counts (card, rarity) pairs in the set's pool for which you own a copy of that card
  at that rarity **printed in that set** (owner decision 5).
- **Spoilers:** only sets on sale (shop year and level) are open; others are sealed spines showing name, year or
  "arrives at level N". Ghosts in open sets show number, name, rarity and where to get it, never card text.
- **Sorting:** condition uses `Shown` (never the true grade); value is computed once per open; set number uses a public
  version of `PackCatalog.Number` (region stripped); newest uses copy `Id` (rising on arrival).
- **New flag:** copies with an id above the last id seen when the Album last closed. Save key `album` (last seen id,
  first-open flag); old saves load without it.

## 3. Parts, owners and interfaces

### Part E: engine and harness (general-purpose agent, Opus)

Files owned: a new `src/Ygo.Engine/Campaign/Album.cs` (+ .meta), `Packs.cs` (public number helper only), `Profile.cs`
(the `album` save key only), `src/Ygo.Harness/**` (a new AlbumTest and its hook). Touch nothing in `unity/`.

```csharp
namespace Ygo.Engine.Campaign
{
    public enum AlbumSort { SetNumber, Name, Rarity, Condition, Value, Newest, Theme }

    public sealed class AlbumQuery
    {
        public AlbumSort Sort = AlbumSort.SetNumber; public bool Descending;
        public bool EveryCopy; public string Search = "";
        public HashSet<Rarity>? Rarities; public string? SetPrefix; public string? CardType; public ushort? Archetype;
        public bool SlabsOnly, SparesOnly, PickedOnly, AtDeskOnly, OriginalOnly, NewOnly, WantedOnly;
    }

    public sealed class AlbumEntry      // one pocket: a card (or one copy in Every-copy mode)
    {
        public uint Code; public CardCopy Face = null!;   // the copy on show (best, or the copy itself)
        public int Copies, Versions; public int Value;    // value of Face
        public bool AnyDesk, AnyPicked, AnySlab, IsNew, Wanted;
        public string SetNumber = "";                     // e.g. "MRD-069" for sorting/labels ("" if none)
    }

    public sealed class AlbumStats
    {
        public int Copies, Cards, Versions, SetsComplete, SetsOpen, Worth, SellsFor;
        public CardCopy? Rarest, Newest;
    }

    public sealed class ChecklistSlot
    {
        public string Number = ""; public uint Code; public List<Rarity> Rarities = new List<Rarity>();
        public bool Owned; public List<Rarity> OwnedRarities = new List<Rarity>();
    }

    public sealed class SetChecklist
    {
        public PackSet Set = null!; public List<ChecklistSlot> Slots = new List<ChecklistSlot>();
        public int Owned, Total, EveryRarityOwned, EveryRarityTotal;
        public bool Complete, Sealed; public string SealedNote = "";   // "SEALED · 2008" / "ARRIVES AT LEVEL 14"
    }

    public sealed class AlbumIndex
    {
        /// <summary>Built once per open; values precomputed; pinned ids from saved decks; lastSeenId from the save.</summary>
        public static AlbumIndex Build(Profile profile, ICardDataProvider cards, PrintingIndex printings,
                                       PackCatalog catalog, ShopShelves? shelves, int shopYear,
                                       ISet<int> pinnedIds, Func<uint, int> neededByDecks);
        public IReadOnlyList<AlbumEntry> Pockets(AlbumQuery query);
        public IReadOnlyList<AlbumEntry> Top(int n);            // Appraisal: copies by value, slabs included
        public AlbumStats Stats { get; }
        public IReadOnlyList<SetChecklist> Sets { get; }        // shop sets, open first then sealed
        /// <summary>Theme sort: (archetype name, its pockets) groups, a card under each of its archetypes; "No archetype" last.</summary>
        public IReadOnlyList<(string theme, IReadOnlyList<AlbumEntry> pockets)> Themes(AlbumQuery query);
        /// <summary>Archetype checklists (every card of the archetype; owned, ghost, or sealed when no printing is on sale).</summary>
        public IReadOnlyList<SetChecklist> ThemeChecklists { get; }
        /// <summary>Related cards for the detail panel (the editor's Related logic), owned or not.</summary>
        public IReadOnlyList<uint> Related(uint baseCode);
    }

    public static partial class PackCatalog { public static string NumberOf(string setCode); }  // or an instance helper
}
```

`Profile` gains `AlbumLastSeen` (int) and `AlbumOpened` (bool), saved as one `album` line; absent = 0/false.

Tests (each must fail without its code): parity (every set's checklist Owned == `CardUnlocks.Progress`, and Complete ==
in `SetsDone` when Progress is full); Every-rarity counts on a hand-built collection; sealed sets by year and by level;
ghosts never carry text (the slot has no text field to leak); sort orders (condition by Shown: a Raw 9 and 10 tie; value
desc; set number region-stripped); filters; Every-copy mode counts == `Collection.Total`; the `album` save line
round-trips and an old save loads; performance: Build on a 20k-copy collection under a stated budget (report the time).

### Part U: Unity (Unity Architect, Opus), after Part E's interface exists

Files owned: a new `unity/Assets/Scripts/AlbumScreen*.cs` (+ .meta), the shared Find in packs panel extracted from
`DeckEditor.FindPacks.cs` where needed, `CampaignScreen.cs` (the header button), `ShopScreen.cs` (the "Open in Album"
button on a set's detail), `CampaignState.cs` (building the index), `DuelController.cs` (wiring and the screen lists:
`KeysElsewhere`, `UpdateMusic`, the resume gate, controller `Page` / `ControllerBack`), `campaign/story.txt` (the
`album` scene, Gus's draft lines from the UI doc), a new `DuelController.AlbumCheck.cs`.

Build the UI doc: the frame, the drawn album, pockets (Standard faces with the face copy's look via `CardFoil.Apply`,
lip text, chips, slab rims), the page turn with a 27-object pool, the grid and Every-copy modes, the docked detail
panel, the Sets shelf and checklists with ghosts and stamps, Appraisal, first-open scene, keys and controller, header
sizing (owner decision 1). Checks (`-albumcheck`, each step failing without its feature): opens from the bar, the key
and the shop; pocket count == distinct cards; Every copy == total copies; sorts change order as specified; filters;
page turn works with reduced motion on and off; detail lists every version; a set's "41 of 144" equals the shop row;
a ghost shows name and where-to-get and no text; a sealed set reveals nothing; completing a set shows the stamp once;
Appraisal's #1 is the most valuable copy; the album never changes DP; screenshots of each tab; the text rule; a
no-pictures run with FaceAudit. Rerun `-campaigncheck`, `-shopcheck`, `-layoutcheck`, `-themecheck`, `-focuscheck`.

## 4. Follow-up tickets (not v1)

From the design doc: T1 Front page showcase (favourite cards), T2 milestones and cosmetic covers (premium covers as a DP
sink), T3 themed spreads, T4 "The Road" page and the album-only gift card, T5 a slab case page, T6 a page-turn sound,
T7 an editor link and keyword search. Filed as Linear tickets when v1 ships.

## 5. How to verify

Part E's harness tests; Part U's `-albumcheck` and the reruns; `--arbitrage` unchanged (v1 has no DP path); the owner's
save copied to a scratch folder opens in the Album with every card; the Evidence Collector on a fresh build.

## As built (2026-11-29)

**What shipped.** All of sections 1 to 3 and owner decisions 1 to 17: the engine (`Campaign/Album.cs`,
`PackCatalog.NumberOf`, `Profile.AlbumLastSeen` / `AlbumOpened` and the `album` save line), `AlbumScreen*.cs` (Cards,
Sets and Themes shelves, Appraisal, the docked panel, keys and pad), the campaign header button and key B, the shop's
Open in Album button and clickable counts, New game inside the Menu's Campaign item, the `album-gift` scene, `--album-test`
and `-albumcheck`. Player docs are in docs/CAMPAIGN.md ("The Album") and docs/PLAYING.md.

**Deviations from this spec and the UI doc** (the code wins):
- **Find in packs is the Album's own copy** (`AlbumScreen.FindPacks.cs`), not a panel extracted from the editor. The
  editor's own Find in packs is unchanged. A shared panel is a follow-up.
- **No foil sweep on spread arrival.**
- **Tab, sort, layout and page are remembered per session only**, not saved. Filters and search reset on every open.
- **COMPLETE shows once and first-visit tips use `Profile.Seen`:** keys `album-stamp:<CODE>` and `album-tip:sets`.
- **The first open counts as "nothing new":** it sets `AlbumLastSeen` to the highest copy id.
- **Odile's line is worked out once per open** (per index build), not per visit to the tab.
- **Theme checklists put sealed pockets last.**
- **Multi-value filters are merged in Unity** (state filters OR'd; one pocket must match any).
- **Numbers come from one region per set.** LDS3 has one data duplicate.
- **Themes and Related cards are available only when a pack with the card is on sale** (`AlbumIndex.OnSale`).
- **Where-to-get names only on-sale packs.** Anything later reads "Also in a pack that arrives later." with no name,
  set, year, level or odds.

**Known gaps (not tested):** audio is unheard (the page turn reuses `flip`); a real gamepad was not tried (LT/RT and X
especially); mouse hover and scrubber drag are untested; Windows is untested; frame times were not measured (only
`Build`'s time on 20,000 copies).

Follow-ups: T1 to T7 in section 4, and extracting a shared Find in packs panel. See docs/dev/TODO.md.

## 6. Owner decisions

All decided (owner, 2026-11-29), through a form:
1. **Name: the Album.**
2. **Opens on pages** (18 pockets per spread), grid as a toggle.
3. **One pocket per card**, with an Every-copy switch.
4. **Ghost pockets show number, name, rarity and where to get it**, no card text; unreached sets are sealed.
5. **"Every rarity" counts only copies printed in that set** (a true master set): a copy counts for (card, rarity) in
   set S only when its `Set` code's prefix is S (region and number normalized). Copies with no recorded printing (old
   saves, `Set` "") never count toward Every rarity; they still count for the main number.
6. **Sets the shop opens by level are sealed too** ("Arrives at level N").
7. **Later rewards are cosmetic and story only**, never DP or tokens; v1 pays nothing new.
8. **Later: premium covers** (4-6, 2,500-10,000 DP) as a post-game DP sink (T2).
9. **Later: the "From Gus's album" gift card** at the last milestone (T4; Paid 0, can't be sold).
10. **Later: the Champion's shelf merges into the Album's front page and slab case** (T1/T5).
11. **Later: a mystery "The Road" page** for the Borrowed Road's 11 cards (when JAK-26 ships).
12. **Page turns reuse the `flip` sound** in v1.
13. **The pocket detail is a docked right panel.**
14. **The shop links both ways:** an "Open in Album" button on a set's detail, and the "41/144" count on a shop row is
    clickable too (opens that set's checklist; the button is the keyboard/controller path).
15. **No DP in the Album's header.**
16. **"New game" moves into the Menu** to make room for the Album button in the campaign header.
17. **Themes in v1** (owner request, 2026-11-29: "sort by theme and related cards too, like all Dark Magician and Dark
    Magician Girl"):
    - a **Theme sort**: pages grouped under archetype headings, a card listed under **each** of its archetypes, cards
      with none at the end ("No archetype");
    - an **archetype filter** (type two letters, like the editor's Archetype box);
    - a **Related cards** button in the detail panel (the editor's Related logic: archetype mates and cards that name
      it or that it names);
    - **theme checklists** on the Sets tab ("Dark Magician: 12 of 31") with ghost pockets. Default for spoilers
      (not asked; say if it should change): a theme's missing card that has no printing on sale yet shows as a sealed
      pocket ("Not in the shop yet"), without its name; on-sale ones show name and where to get it.
