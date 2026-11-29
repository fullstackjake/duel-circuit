# Deck editor bundle: ban list menu, Save as / Rename, Find in packs (spec, 2026-11-28)

Linear: **JAK-35** (ban list menu, Save as / Rename, the hand-picked list counted as a change) and **JAK-37** (Find in
packs). Written from a code fact sheet (Explore agent, Sonnet, 2026-11-28); every claim below was taken from the code as
it stands on `main` (bd9bced). File:line references are to that commit. The code wins over this page.

## 1. What the player gets

1. **A ban list menu.** Clicking the "Ban list: …" label (or pressing L) opens a scrolling list of every ban list, the
   current one highlighted; pick one with the mouse, arrows + Enter, or the controller. The `<` `>` arrows stay.
2. **A hand-picked list counts as a change in free play:** the Save dot appears and Back / New / Decks ask first. In the
   campaign nothing changes (campaign decks don't store a list; the circuit picks it).
3. **Save as…** asks for a name and saves the deck under it; the original file stays as it was on disk.
4. **Rename…** asks for a name and renames the deck's file (no copy left behind).
5. **Typing a new name in the name field, then Save,** asks "Rename *old* to *new*, or save as a new deck?" (today it
   silently writes a second file). **Typing the name of a different existing deck, then Save,** refuses ("There's
   already a deck called X") instead of overwriting it silently.
6. **Find in packs** (campaign only): for the selected card, owned or not, a panel lists the packs the shop has on sale
   that contain it, with each rarity it comes at and the odds for that card ("Ultra Rare · 1 in 54 packs"), the pack's
   price, and a Buy button. Buying asks to confirm, then shows the shop's own pack opening over the editor (flip cards,
   Reveal all, Another, Done); Done returns to the editor with ownership updated. Packs not yet on sale are listed
   greyed ("opens at level 14", "on sale from 2009").

Free play keeps no Find in packs (it has no collection).

## 2. Facts that shape the design (from the code)

- Lists: `_banlists` (DeckEditor.cs:113, "No limits" first, Rush/Speed removed), `_banIndex` (:127); arrows at
  :873/:875, label `_banLabel` :874, text set :2662-2673. `CycleBanlist` :3346-3359 sets `_listPickedByHand`,
  `_handList`, `_deckListPicked` and refreshes, but never `MarkDirty`. Cup/alley/ladder openings append a format-only list
  (:307-329). About 45-50 lists.
- The list is stored only in free play, as a `#banlist` note written at save time by `NoteListPick` (:1990-1994).
  `Save()` already treats a changed note as a change (:1855, :1862); only `_dirty`, the dot and `AskFirst` miss it.
- `SaveAsNew(string typed, bool play)` (:1961-1992) exists but is reachable only from the `AskHowToSave` bar
  (:1920-1943). `Duplicate` ("Copy", :846, :2535-2548) saves a copy immediately and switches to it.
- `DeckLibrary` (src/Ygo.Engine/DeckBuilding/DeckLibrary.cs:11-103) has no rename. Names are case-sensitive dictionary
  keys on a case-insensitive macOS file system. `SafeName` (:98-103) has no length cap. Campaign and free decks share
  `mods/decks`, told apart by a `#campaign` line.
- Packs: `PackSet` (Packs.cs:10-25), pools hold base codes only (:114). `PackOdds` (PackOdds.cs:21-71) is per rarity;
  `LayoutOf` (Packs.cs:176-210) is internal. No "sets containing card X" API besides `CampaignState.WhereToGet`
  (CampaignState.cs:584-595, real catalog only).
- What's on sale: `CampaignState.Shelves()` (:845) → `ShopShelves.OnSale` (Shelves.cs; featured "soon" rows are visible
  but `Locked`, not in `OnSale`); house packs and imports are on the shelves too.
- Buying: `ShopScreen.Buy` (:~733) → `Profile.Spend(set.Sink, price)` → `OpenPack` (:854-890) → `Profile.OpenPack`
  (Profile.cs:947-966, which does not charge) → `_state.Save()`, `_state.CheckSets()`. The opening UI is private to
  ShopScreen, on canvas order 14 (above the editor's 10). Precedent for a standalone opening: `OpenPrizes(…, Action done)`
  (ShopScreen.cs:1308).
- The editor has no `CampaignState`; it gets campaign data through injected Funcs (`WhereToGet`, DeckEditor.cs:99, wired
  DuelController.cs:324). `OwnedCards != null` means campaign (all campaign openings, cups included).
- Every new overlay must join `Shortcuts`' `overlay` gate (DeckEditor.Keys.cs:73), `BackOne` (:106-115), `FocusInput`'s
  `blocked` (DeckEditor.Focus.cs:323), the wheel guard (:326), `Open`/`Close` cleanup (DeckEditor.cs:339, :652-665) and,
  for text fields, `DebugTextFields` (Focus.cs:655-661).
- The left detail column is full (y 20-1070). The reading view (ShowReading, :1044-1135) has room in its action row.

## 3. Parts, owners and interfaces

Two parts in parallel on files that don't overlap. Only Part U runs Unity.

### Part E: engine and harness (general-purpose agent, Opus)

Files owned: `src/Ygo.Engine/Campaign/PackOdds.cs`, `src/Ygo.Engine/Campaign/Packs.cs` (only to expose what PackOdds
needs from `LayoutOf`), a new `src/Ygo.Engine/Campaign/PackFinder.cs`, `src/Ygo.Engine/DeckBuilding/DeckLibrary.cs`,
`src/Ygo.Harness/CampaignTest.cs`, `src/Ygo.Harness/DeckBuildingTest.cs`. Touch nothing else.

```csharp
namespace Ygo.Engine.Campaign
{
    /// <summary>One rarity a card comes at in one pack, and how often a pack holds that card at that rarity.</summary>
    public readonly struct CardOdds
    {
        public readonly Rarity Rarity;
        /// <summary>Expected copies of this card at this rarity per pack (exact, from the pack's layout).</summary>
        public readonly double PerPack;
        public CardOdds(Rarity rarity, double perPack);
        /// <summary>"1 in 54 packs" / "about 1.3 a pack" / "never", the same wording rules as PackOdds.Text.</summary>
        public string Text { get; }
    }

    public static partial class PackOdds   // (or add to the existing static class)
    {
        /// <summary>The card's rarities in this pack with exact per-pack odds, rarest first; empty if the pack lacks it.
        /// Uses the same layout as Packs.Open (base, rare and foil slots, ShortPrint 1x vs 3x weights, foil weights,
        /// rarity sets' 2 foil slots, the foil slot's fall-back to the rare tier).</summary>
        public static List<CardOdds> ForCard(PackSet set, uint baseCode);
    }

    public enum OfferState { OnSale, Locked, Later }

    public sealed class PackOffer
    {
        public PackSet Set = null!;
        public List<CardOdds> Odds = new List<CardOdds>();
        public OfferState State;
        /// <summary>Locked: the level the featured row opens at. Later: 0.</summary>
        public int OpensAtLevel;
        /// <summary>Later: the year it goes on sale ("" otherwise).</summary>
        public string OnSaleFrom = "";
        public bool IsHouse, IsImport;
    }

    public static class PackFinder
    {
        /// <summary>Every pack that contains the card: on sale first (in the shelves' order), then locked featured rows,
        /// then real boosters not on sale yet (year after the shop year), oldest first, at most 3 of those. Base code in
        /// (callers map alternate artworks with Banlist.BaseCode).</summary>
        public static List<PackOffer> WithCard(ShopShelves shelves, PackCatalog catalog, int shopYear, uint baseCode);
    }
}

namespace Ygo.Engine.DeckBuilding
{
    public sealed partial class DeckLibrary   // add to the existing class
    {
        /// <summary>The existing deck name equal to this one ignoring case ("My Deck" vs "my deck"), or null.</summary>
        public string? Clash(string name);
        /// <summary>Renames an own deck's file (keeps its #campaign line and contents). False with a reason when: it's
        /// built-in, it doesn't exist, the new SafeName is empty, the same, or clashes (ignoring case) with another deck.
        /// On success <paramref name="finalName"/> is the SafeName saved under.</summary>
        public bool Rename(string oldName, string newName, out string finalName, out string error);
    }
}
```

~~Also: cap `SafeName` at 64 characters (trim the end).~~ **Reversed after the code review (2026-11-28):** callers
that append suffixes (" (copy)", " (recipe)", " (2)") and then test or store names looped forever or stored a name the
file didn't have once SafeName cut them. `SafeName` keeps its old behaviour; the 64-character limit
(`DeckLibrary.MaxNameLength`) is on the name inputs instead, so old long-named decks still save in place.

Tests (each must fail without its code):
- `--campaign-test`: `ForCard` against a sampled `Packs.Open` run (within a tolerance) for a normal set, a rarity set and
  a house pack, ShortPrint and foil cases included; a card the pack lacks gives empty odds; `WithCard` order and states
  (on sale, locked, later) on a built profile; alternate artwork maps to the base card's offers.
- `--deckbuilding-test`: `Rename` (success, built-in refused, clash ignoring case refused, `#campaign` kept, old file
  gone), `Clash`, the `SafeName` cap.

Verify: `dotnet build src/Ygo.Harness -c Release` into `build/bin/editor-bundle` (not over the shared build), then
`--campaign-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage` (0 DP-positive; no new DP path is expected in
Part E).

### Part U: Unity (Unity Architect, Opus), after the UI Designer's layout

Files owned: `unity/Assets/Scripts/DeckEditor*.cs`, `unity/Assets/Scripts/ShopScreen.cs`,
`unity/Assets/Scripts/CampaignState.cs`, the editor and shop wiring in `unity/Assets/Scripts/DuelController.cs`,
`unity/Assets/Scripts/DuelController.EditorCheck.cs`, `unity/Assets/Scripts/DuelController.Shop.cs`. Touch nothing else.

Editor interface (new members on `DeckEditor`):

```csharp
/// <summary>Campaign only: the packs that contain a base card (null in free play: no Find in packs).</summary>
public Func<uint, IReadOnlyList<PackOffer>>? PacksWithCard;
/// <summary>Campaign only: buy one pack and show its opening over the editor; the callback runs after Done (the
/// collection has changed, so the editor refreshes ownership and its open panel).</summary>
public Action<PackSet, Action>? BuyPackFromEditor;
/// <summary>Fired after a successful rename (old name, new name), so the campaign can update profile.Deck and any other
/// stored reference to the deck's name.</summary>
public event Action<string, string>? Renamed;
```

Shop interface (new public entry on `ShopScreen`):

```csharp
/// <summary>Confirms, charges through the same path as Buy (Profile.Spend with set.Sink), and shows the opening only
/// (no shop list behind it; doesn't count a shop visit). "Another" buys one more the same way; Done (and Esc) closes it,
/// saves, runs CheckSets, and calls done. Refuses with a status line when DP are short or the set is locked.</summary>
public void BuyAndOpenOver(PackSet set, Action done);
```

Wiring in DuelController: `PacksWithCard = c => PackFinder.WithCard(state.Shelves(), state.Shop, state.ShopYear, c)`
(null-safe: no shelves → empty), `BuyPackFromEditor = (set, done) => _shop.BuyAndOpenOver(set, done)`, `Renamed` →
update `profile.Deck` when it names the old deck (grep for other stored deck names: tag partners, cup decks, recipes)
and save.

Behaviour rules:
- `SetBanlist(int index)` holds `CycleBanlist`'s body; the arrows and the menu call it. In free play it marks dirty only
  when the picked list differs from the one the deck opened under (its note, or the default it opened on); picking the
  same list back clears nothing by itself (no false clean). Programmatic changes (Open's preselect :375-379, LoadDeck
  :1829-1832, dropping format lists) never mark dirty. Reword "Pick a list with < >." (:2694).
- Save as… and Rename… use one small name dialog (Ui.Input, Enter = OK, Esc = Cancel, the leave dialog's look).
  Save as reuses `SaveAsNew(typed, play:false)`. Rename of a deck never saved yet just sets the name. Rename of a
  built-in deck is not offered.
- Save after editing the name field (deck already saved under another name): ask Rename / Save as new / Cancel. Save
  under a name that `Clash`es with a different deck: refuse with the status line, nothing written.
- Find in packs: a button in the reading view's action row and a compact one in the left column where the UI Designer
  puts it, plus key P. Disabled in free play (hidden) and with no card selected. The panel shows "You own N" and, when you
  own 3, a note that a 4th copy is kept only if it's better and the extra sells back (at most half the pack price).
- Every new overlay joins the gates listed in section 2. New Debug hooks for the checks: `DebugOpenBanMenu()`,
  `DebugBanMenuOpen`, `DebugPickBanMenu(string name)`, `DebugOpenFindPacks()`, `DebugFindPacksRows` (text of each row),
  `DebugNameDialogOpen`, plus the dialog's input in `DebugTextFields`.

Checks (each step must fail with its feature broken):
- `-editorcheck`: open the ban menu by click and by L, pick a list, see the label change; free play: the pick sets the dot
  and Back asks; campaign: no dot; Save as (new file exists, original unchanged); Rename (old file gone, new one there);
  name-field edit + Save asks; a clashing name refuses; screenshots of the menu and the name dialog.
- `-shopcheck` (or a new section in it): from the campaign editor, Find in packs on a card on sale lists it with odds;
  Buy charges exactly the price (ledger `packs`), the opening shows over the editor, Done returns to the editor with the
  copy counted; Esc closes the panel; a free-play editor has no Find in packs.
- Run one at a time, `-mute`, fresh absolute `-mods`, from a separate build (`-buildout build/qa-editor-bundle`); never
  build over `build/unity`.

## 4. Design pass

**UI Designer (Opus)** before Part U: exact boxes (1920x1080 canvas), words and states for the ban list menu, the name
dialog, the Rename/Save-as question bar, the Find in packs panel (rows, greyed rows, empty state "No pack on sale has
this card", the 4th-copy note) and where the left-column button goes. Plain cards, no pictures; type no smaller than the
house 15 px floor (text rule in the checks).

## 5. How to verify (end to end)

Part E's harness tests; Part U's app checks; `--arbitrage` 0 DP-positive after Part U (the editor buy goes through
`Spend` with `set.Sink`, the same kind as the shop); an old save and old deck files load (no format change); the
Evidence Collector reruns everything from a fresh build and looks at every screenshot.

## 6. As built (2026-11-28)

Built from this spec and [the UI page](EDITOR-BUNDLE-UI-2026-11-28.md). The code wins where it differs from either.

**What shipped.**
- The ban list menu (click the label or press L; the arrows follow the menu's order). In free play a hand-picked list is
  an unsaved change; in the campaign it isn't.
- Save as... (Ctrl/Cmd+Shift+S) and Rename... (F2) from the ▼ button on the name field, with one name dialog.
- After the name field is edited on a saved deck, Save asks Rename / Save as new / Cancel.
- Save refuses another deck's name, ignoring case, built-in decks included. Before, it overwrote silently or shadowed a
  built-in deck. A case-only change renames the deck.
- A rename updates the deck's title and, through `CampaignState.RenameDeckReferences`, the current deck, the partners'
  decks, wishlists, Library decks and a bracket in progress.
- Imports are new decks: a name clash offers Overwrite / Save as new. Recovery copies remember the saved file.
- Find in packs (left column button, reading view button, key P): packs on sale first, with each rarity and its exact
  odds (`PackOdds.ForCard`), then greyed packs that arrive later (`PackFinder.WithCard`). Buy opens the pack over the
  editor with the shop's own opening (`ShopScreen.BuyAndOpenOver`).
- Engine: `PackOdds.ForCard`, `CardOdds`, `PackFinder.WithCard`, `PackOffer`, `OfferState`, `DeckLibrary.Rename`,
  `DeckLibrary.Clash`, `DeckLibrary.MaxNameLength`.

**Deviations from the spec.**
- Extra editor members for Find in packs: `DuelPoints` (the wallet, for the affordability check), `PlaysDeck` (whether the
  edited deck is the one the campaign plays, for the rename message) and `IsOwnCollection` (so borrowed collections
  can be told from yours).
- `SaveAsNew` gained a `named` flag: `SaveAsNew(typed, play, named: true)` skips the check that finds a saved copy with the same cards, so a name the player typed always makes the copy asked for.
- The `SafeName` 64-character cap was reversed into an input limit (`MaxNameLength`, already noted in section 3).
- A deck never saved gets Overwrite / Save as new when its name clashes, not a refusal (a new deck or an import can
  mean to replace one).
- Built-in names are refused for Save as and Rename, as well as other own decks' names.
- Find in packs is hidden on borrowed (loaner) collections, not only in free play.
- Recovery files carry a `#recovery-saved <name>` line: the deck file the unsaved edits belong to.

**Known gaps (nobody has tested these).**
- Windows: the whole bundle was built and checked on a Mac.
- Controller B on the new panels (ban list menu, name dialog, Find in packs).
- The Recipe Book -> editor -> buy -> shop route was tested by opening the shop with `Open(visit:false)`, not through the
  real screens.
- A 1920x1080 shop-opening tag clip that predates this change.

## 7. Owner decisions (defaults chosen; say if any should change)

1. **Find in packs only in the campaign editor** (all campaign openings, cups included). Recommended: yes.
2. **What it lists:** packs on sale (boosters, house packs, imports), then locked featured rows and up to 3 later
   boosters, greyed and not buyable. Recommended as written.
3. **Buying from the editor shows the shop's normal opening over the editor,** one pack per click with "Another".
4. **A hand-picked ban list counts as a change only in free play.** Campaign decks keep not storing a list.
5. **The `<` `>` arrows stay** beside the new menu.
6. **Rename moves the file;** Save after editing the name asks Rename / Save as new / Cancel.
7. **Save refuses a name that belongs to another deck** (today it overwrites silently).
8. **The Copy button stays** as it is.

Added after the UI Designer's pass ([EDITOR-BUNDLE-UI-2026-11-28.md](EDITOR-BUNDLE-UI-2026-11-28.md), which has the exact
boxes and words and wins over this page on layout and wording):

9. **The `<` `>` arrows step through the menu's order** (No limits, this event, latest, classic, TCG history newest
   first), not today's load order.
10. **Rename is disabled for built-in decks and for campaign decks opened in free play** (it would leave
    `profile.Deck` pointing at the old name).
11. **Save as in the campaign also offers "Save & play it",** like the existing save bar.
12. **Enter under either save question bar never reaches the card focus keys** (`FocusInput`'s `blocked` gains
    `_savePrompt`; likely an existing bug under the AskHowToSave bar, untested).

Out of scope, noted: "2026.10 TCG" and "TCG October 2026" may be the same list loaded twice.
