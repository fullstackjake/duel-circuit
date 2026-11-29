# Keep extra copies, and choose which copy plays (spec, 2026-11-28)

Linear: **JAK-38**. Inputs: the code facts ([KEEP-COPIES-FACTS-2026-11-28.md](KEEP-COPIES-FACTS-2026-11-28.md), Explore
agent, Sonnet) and the economy design ([KEEP-COPIES-ECONOMY-2026-11-28.md](KEEP-COPIES-ECONOMY-2026-11-28.md), Economy
Designer, Opus; its sections 2-7 are part of this spec). Written against `main` 849ea98. The code wins over this page.

## 1. What the player gets

1. **Every version of a card is kept.** A version is the card's rarity, printing, errata text and condition word. A new
   copy is sold on arrival only when you already hold 3 Raw copies identical to it (same version). You can own an
   Ultra Rare, three Commons, a 2002 printing and an original-text copy of the same card at once.
2. **Nothing you own is ever pushed out.** Today a rarer 4th copy replaces your least rare one; now both stay.
3. **Choose which copies a deck plays.** In the deck editor, a card's copies can be picked for the deck's slots (still at
   most 3 of a card in a deck). Unpicked slots play your best copies, as today.
4. **Sell spares** at the Sell desk: one click sells everything beyond a playset of each text and the best copy of each
   other version, never slabs, gifts, copies at the desk, copies your decks need or copies you picked; it shows the
   total first.
5. Shops that sell single copies (used market, special orders, Moth's van, the rail) refuse a 4th identical copy ("You
   have 3 of this exact copy") instead of buying and selling it back.

## 2. Owner decisions taken (2026-11-28)

Decided (owner, 2026-11-28), from the economy doc's list:
- **Keep every version** (option c), not "keep everything" or a bigger cap.
- **Sell spares** is built in this ticket.
- **A picked copy is a preference, not a lock:** it can still be sold, graded or staked when counts allow; its slot then
  falls back best-first and the editor says so.

Defaults taken from the economy doc (say if any should change): version = rarity + printing + text + condition word
(Raw 9 and 10 both Mint; "printing not recorded" is its own version); slabs and desk copies never sell on arrival and
never count toward a version's three; pack, box, recipe and structure refunds stay for identical copies (capped at half
the price); single-copy shops refuse a 4th identical copy; the Card Trader, recipes, Make it yours, gifts, drops,
bounties and trade offers still stop at 3 playable copies of a card; no keep/sell toggle; no save migration.

## 3. Rules (exact)

- **Version key:** (base code, rarity, `Set` with "" as "not recorded", `Canonical(Text)`, `Grades.Word(min(Grade, 9))`).
- **Arrival:** a Raw copy sells on arrival when you own ≥ `IdenticalCopies` (3) Raw, not-at-desk copies with its key;
  otherwise it is kept. The sold copy is always the new one; `Added.Replaced` is always null. Slabs never sell on arrival.
- **Prices:** every sale (arrival, Sell desk, Sell spares, Moth's Sell tab) pays `SellPrice = min(V/4, Paid/2)`; arrival
  refunds stay capped per purchase as today. `Paid` only rises by DP spent on that copy.
- **Constants:** `MaxCopies` splits into `DeckCopies = 3` (per deck: AutoDeck, Ban Passes, loaner top-ups, the editor,
  validation) and `IdenticalCopies = 3` (arrival). Gates that used `Owned >= MaxCopies` for "you have enough" (Trader,
  RivalGift, drops, bounties, trade offers, recipes, Make it yours, starter) use `Count(code) >= DeckCopies`, with no
  behaviour change for players below 3. RivalGift with 3 owned gives its rarest printing as a kept extra (no swap).
- **Retire** `Outgoing` and `KeepLoneText` from play (a harness knob may keep the old rule for side-by-side runs, as the
  economy doc's `Collection.Keep` = Three / Versions / All).
- **Pins:** a deck note `#pins` holds, per base code, an ordered list of picked copy ids (k = pick order; changed after
  the UI pass, which found slot-position keys break on sort, remove and text switches). `Assign` places pinned copies
  first into slots of that card whose text pass they fit (deck order), at most the card's Main+Extra slot count, when
  the copy exists and isn't at the desk; leftover slots fall back to today's passes. `Added` gains `NewVersion` (the
  first kept copy of its version) for the shop's NEW VERSION badge. Side deck slots have no pins. Pins apply to your
  seat only (a partner's lent deck assigns as today). Rename, Save as and Copy carry the note with the deck.
- **Sell spares** keeps, per card: the best 3 copies of each text, the best copy of every other version, every slab,
  every copy at the desk, every gift (Paid 0), every copy a saved deck needs (`NeededByDecks`) and every pinned copy;
  it sells the rest through `SellDesk.Sell` one by one under `sell`.
- **Save:** copy lines unchanged; no migration. `Load` sorts each card's list once after reading.

## 4. Parts, owners and interfaces

### Part E: engine and harness (general-purpose agent, Opus)

Files owned: `src/Ygo.Engine/**` and `src/Ygo.Harness/**` (with Unity `.meta` files for any new engine file). Touch
nothing in `unity/`.

```csharp
namespace Ygo.Engine.Campaign
{
    public sealed class Collection   // existing
    {
        public const int DeckCopies = 3;        // per deck
        public const int IdenticalCopies = 3;   // Raw identical copies kept before arrival sales
        // MaxCopies is removed; every use moves to DeckCopies or IdenticalCopies (or Count(code) >= DeckCopies).

        public readonly struct VersionKey : IEquatable<VersionKey>
        {
            public readonly uint Code; public readonly Rarity Rarity; public readonly string Set; public readonly uint Text;
            public readonly string Word;   // Grades.Word(min(grade, 9))
        }
        public VersionKey KeyOf(CardCopy copy);
        /// <summary>Raw, not-at-desk copies you own with this copy's version.</summary>
        public int Identical(CardCopy copy);
        public bool WouldKeep(CardCopy copy);          // false only for a 4th identical Raw copy
        public Added Take(CardCopy copy);              // the new rule; Replaced always null
        /// <summary>Distinct versions owned of a card (for the binder later, and the editor's lines).</summary>
        public IReadOnlyList<IGrouping<VersionKey, CardCopy>> Versions(uint baseCode);
        /// <summary>What Sell spares would sell (section 3), best-value-last order irrelevant; never pinned/needed/etc.</summary>
        public List<CardCopy> Spares(Func<uint, int> neededByDecks, ISet<int> pinnedIds);
        public List<CardCopy?> Assign(Deck deck, ICardDataProvider cards);   // now honours deck pins
    }

    public static class CopyPins
    {
        public const string NoteKey = "pins";   // added to Deck.NoteKeys
        /// <summary>(base code, k) → copy id, from the deck's #pins note ("" or absent: none).</summary>
        public static Dictionary<(uint code, int k), int> Read(Deck deck);
        public static void Write(Deck deck, IReadOnlyDictionary<(uint code, int k), int> pins);   // empty removes the note
        /// <summary>Copy ids pinned by any of these decks (for Sell spares).</summary>
        public static HashSet<int> PinnedIds(IEnumerable<Deck> decks);
    }

    public static class SellDesk   // existing (GradeEconomy.cs)
    {
        /// <summary>Sells each copy through Sell (ledger "sell"); returns the DP paid. Skips any it refuses.</summary>
        public static int SellSpares(Profile profile, IReadOnlyList<CardCopy> spares);
    }
}
```

Every `Take` / `WouldKeep` / `Added` caller (facts section A) follows the new rule; refusal text for single-copy shops:
"You have 3 of this exact copy." Ledger: no new kind; `refund.alley` moves to LedgerCheck's `notInMix`.

Tests (each must fail without its code): the economy doc section 5 list (LedgerCheck new checks 1-5 and the van
change; Arbitrage loop 1 replaced and the new loops; CampaignTest 587-609 and CopiesTest.Versions updated; AlleyTest,
PackEv, ShopProbe, AlleyProbe, BracketStudy, CampaignSim fills), plus: `Assign` honours a pin, falls back when the
pinned copy is at the desk / sold / doesn't fit the slot's text; `#pins` round-trips through .ydk and survives
`DeckLibrary.Rename`; an old save (≤ 3 copies a card, unstamped copies) loads with every copy, id and Paid unchanged.

Verify (build into `build/bin/keep-copies`): `--campaign-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage`
(0 DP-positive, every new loop ≤ 50% back), the alley and copies tests the repo runs (`--alley-test` etc.: read
Program.cs), and `--campaign-sim` / `--ladder-test` if they touch collections.

### Part U: Unity (Unity Architect, Opus), after Part E's interface exists and the UI Designer's layout

Files owned: `unity/Assets/Scripts/**` (DeckEditor*.cs, CardDetail.cs, ShopScreen.cs, StructureScreen.cs,
GradingDeskScreen.cs, VanScreen.cs, TraderScreen.cs, CampaignState*.cs, DuelController*.cs and the checks).

- Duel start passes pins through `Assign` (DuelController.cs:1689; your seat only).
- Editor: the copy picker (UI doc), the "pinned copy away / sold" note, own lines and tiles for more than 3 copies,
  CardDetail's `Take(3)` cap lifted (list versions, or "and N more").
- Shop: the footer, summaries and tile badges reworded ("4TH COPY" only for an identical copy sold; no "UPGRADE"
  displacement); StructureScreen and alley result texts; single-copy shop refusals.
- Sell desk: the Sell spares button with a confirm showing the count and total; the van's Sell tab may share it.
- Every list that shows copies (desk, van, editor) stays usable with many copies (group by card or version, page or
  scroll); `Collection.All` uses that run per frame are cached.
- App checks updated where they assert the 3-copy cap or the 4th-copy swap (facts section F), plus new steps: picking a
  copy changes what the duel plays (look on the board or the assigned copy), a pinned copy sold falls back, Sell spares
  pays exactly the sum and keeps what the rule keeps, a non-identical 4th pull is kept and shown.

## 5. Design pass

**UI Designer (Opus)** in parallel with Part E: the copy picker in the editor (reading view copy list and/or the detail
panel; how many copies a deck can pick; what an unpicked slot shows), the "pinned copy away/sold" note, own lines with
many copies, CardDetail's copy list, the Sell spares button and its confirm, and the reworded shop texts and badges.

## 6. How to verify

Part E's harness; Part U's app checks; `--arbitrage` 0 DP-positive; the owner's save copied to a scratch folder loads
with every copy unchanged and plays; the Evidence Collector reruns everything from a fresh build.

## As built (2026-11-29)

Built as specced, on `main` 849ea98 plus the working tree. The code wins over this page. Player docs: CAMPAIGN.md
("A 4th copy?", the Grading Desk, the van) and PLAYING.md ("Your copies"); harness and check rows: DEVELOPING.md.

**What shipped**
- Engine: `Collection.DeckCopies` / `IdenticalCopies`, `KeyOf`, `Versions`, `Spares`, `WouldKeep` / `Take` (the new
  rule; `Added.Replaced` always null), `Assign` honouring pins, `Added.NewVersion`; `CopyPins` (`#pins`, `PinnedIds`);
  `SellDesk.SellSpares`. `MaxCopies` is gone. `Collection.Keep` (`Three` / `Versions` / `All`) is a harness knob only.
- Harness: `KeepCopiesTest` (`Ledger` from `--campaign-test`, `Pins` from `--copies-test`, `DeckFiles` from
  `--deckbuilding-test`); `YGO_KEEP=three|versions|all` in `--arbitrage` and `PackEv`; `YGO_SAVE_COPY=<copy of a
  save's profile.txt>` loads a real save through the same checks.
- Unity: the editor's Copies button, **C** and the **Your copies** tab (`DeckEditor.Copies.cs`); Sell spares and its
  confirm (`SellSpares.cs`) on the Grading Desk's Sell tab and Moth's van (**S**); the **All copies / Spares only** chip
  (**F**); NEW VERSION and 4TH COPY tags; CardDetail's versions list ("and N more versions"); single-copy shop refusals
  ("You have 3 of this exact copy."); `-copiescheck` (`DuelController.CopiesCheck.cs`, about 63 or more ok lines).

**Deviations from the spec**
- The deck-completion gates (Trader, gifts, drops, bounties, trade offers, recipes) count copies at the Grading Desk
  (`Owned`, not `Count`), to keep today's behaviour. The Trader shows how many are at the desk ("you own 3 (1 at the
  desk)").
- A slab's `VersionKey` word is its label (not `Grades.Word(min(grade, 9))`), so slabs are their own versions.
- Picks are keyed by pick order (k), as the UI pass found. `TrimPicks` keeps the picks that fit the slots left; for
  current-text slots it prefers current copies.
- Sell spares keeps the best non-desk copy of each version (a desk copy never stands in for it), besides the rules in
  section 3.
- The editor's facts box keeps a 14 floor for its type size.
- `Added.NewVersion` marks the first kept copy of a version for the shop's NEW VERSION badge (as specced); a first
  copy of a card is plain NEW.

**Known gaps (also in TODO.md)**
- Windows untested.
- Controller pad **A** was tested only on the van's confirm.
- A paid pack's "+N DP" badge was not seen on screen.
- A 1920x1080 shop pack-tag clip ("Captain Brask and 1 more play...") predates this change and remains.
- The owner's save has no spares yet (it was played under the old rule), so Sell spares has not run on it.

## 7. Owner decisions

1. **Keep every version; sell only a 4th identical Raw copy on arrival.** Decided (owner, 2026-11-28).
2. **Sell spares in this build.** Decided (owner, 2026-11-28).
3. **A picked copy is a preference, not a lock.** Decided (owner, 2026-11-28).
4. Version = rarity + printing + text + condition word; "not recorded" printing is its own version. Default: yes.
5. Identical-copy refunds stay (capped at half the price). Default: yes.
6. Single-copy shops refuse a 4th identical copy. Default: yes.
7. Trader, recipes, Make it yours and gifts still stop at 3 playable copies. Default: yes.
8. No keep/sell toggle in this build. Default: yes.
