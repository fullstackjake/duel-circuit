# Gus's Time Capsule (JAK-54): build spec, 2026-12-05

**Status: stage T0 done (the pilot and this spec); amended 2026-12-05 for the owner's four answers (§9), above all
decision 1: a capsule counts on the clock and in the Scorebook, as the Road does (§3.7). Built so far: T1, T2, T2b, T4
(§3.4's two "Fixed at T4" blocks) and T5 (§5's "Fixed at T5" block); nothing is reachable from the game yet.** This spec turns
[CAPSULE-SPEC-2026-11-30.md](CAPSULE-SPEC-2026-11-30.md) (the design, all 8 owner decisions taken) into stages with fixed
interfaces, so later sessions can build side by side on files that don't overlap. Where the two disagree on *what the
player gets*, the capsule spec wins; on *names, files and signatures*, this one wins. The pilot's report is
[CAPSULE-PILOT-2026-12-05.md](CAPSULE-PILOT-2026-12-05.md). `Camp/` = `src/Ygo.Engine/Campaign/`, `Har/` =
`src/Ygo.Harness/`, `Uni/` = `unity/Assets/Scripts/`. **(measured)** marks a pilot number, **(guess)** a guess.

## 1. What changed since the capsule spec

The code moved between 2026-11-30 and today (`main` at `8043c61`). Read from the code, not from older docs:

| The capsule spec said | The code today | So |
|---|---|---|
| A new shared rated-pool picker and toss call (~120 lines) | Shipped with the Road: `RatedPick.Candidates`, `RatedPick.LeastRecent`, `TossCall`, `RatedDeck`, `SeedRng` (Camp/Rated.cs) | No picker stage. The capsule calls them as they are; Rated.cs is not edited |
| The Road's `road-invite` scene doesn't exist | The Road shipped whole: `RoadPlay`, `RoadState`, `CampaignState.Road.cs`, `DuelController.Road.cs` | The Road is the model for every part: state on the save, `BeginDuel`/`RecordDuel`/`SettleLive`, the unlock, the screens |
| Its own `caplive` line | The Road keeps its live token inside its own state (`roadlive`) | The capsule does the same: `capsulelive`, inside `CapsuleState` |
| (not there) | The week calendar, Daytime, the Weekend Cup and the Scorebook: every result branch now may call `Calendar.Count` and `Accomplishments.AfterDuel` (through `CampaignState.AfterDuel` or `CountCareer`), which can pay DP | **Decided (owner, 2026-12-05): a capsule counts like the Road.** It takes the day and its duels reach the Scorebook through the Road's own path, `CountCareer` (§3.7). This amends the capsule spec's "nothing in the mode pays DP": the capsule's own code still never earns, but the calendar's challenges and the Scorebook's accomplishments may pay for a capsule duel as for any duel |
| (not there) | The controller's Highlight style and Pickers (`PadFocus`, `ClickTargets`, `Picker.Open`) | Every capsule screen is built pad-first (§4.4) |
| `--rate-decks` twice is the pilot | `--rate-decks` prints no draws, timeouts or long-duel share | The pilot logged every duel with a scratch copy of the same loop (pilot report, deviations) |
| 3,000-4,000 duels an hour | 3,300 an hour on this Mac with `--rate-decks`' rounds; the round barrier leaves 6 of 10 cores idle **(measured)** | `--capsule-rate` runs one flat batch with no rounds (§3.5) |

**The pilot in one paragraph** (numbers in the pilot report): **go.** 9,000 skilled duels on 24 c2002 piles
(two seeds) and 12 c2020 piles: 0 errors, 0 timeouts, 0 draws; mean 13.4-14.6 turns; 2.8-4.5% of duels at 40+ turns
(limit 5%); rating spread SD 87-121 (needs 50; the pairing model assumed 100); the fit's error 22 Elo a deck at 300
duels (assumed 25). Two-run reliability passes with the maximum-likelihood fit (r 0.98, no deck over 85 apart) and
narrowly fails with `--rate-decks`' online Elo (r 0.90, 3 of 24 over 85). No fallback rung applies; c2020 did not
fail, so all eight boxes stay candidates. A pile's first/second split measured as noise (owner decision 3).

## 2. Stages

One session and one push each, in this order. "After" is what must be pushed first. Sizes and hours are guesses.
Stages on one row of "may run beside" touch no common file, because T1 lays down every shared edit first (§2.1).

| Stage | What it gives | Owns (new files unless marked) | After | May run beside | Size, hours (guess) |
|---|---|---|---|---|---|
| **T1** Engine: sealed builder and the vault file | A developer can build a sealed deck from a pile and read or write a vault file; every later flag exists as a stub | `Camp/AutoDeck.Sealed.cs`, `Camp/CapsuleVault.cs`, `Har/CapsuleTest.cs`, `Har/Capsule*.cs` stubs; `Har/CapsuleFixtures.cs`, `campaign/capsules.txt` (the `box:` lines only); edits `Camp/AutoDeck.cs` (the word `partial`, nothing else), `Har/Program.cs`, `Har/Arbitrage.cs` | T0 | nothing | ~650 lines, 4-5 h |
| **T2** Harness: generate and rate | `--capsule-vault` writes a box's 48 pools; `--capsule-rate` plays all pairs, fits ratings and writes the `elo` lines | `Har/CapsuleVaultGen.cs`, `Har/CapsuleRate.cs`, `Har/CapsuleFit.cs` | T1 | T3, T4 | ~550, 4 h + a 1 h trial run |
| **T3** Harness: the audit | `--capsule-audit`: idle Main Phase turns, missed lethal, the random-pilot check, over a deck folder with neutral skilled seats | `Har/CapsuleAudit.cs`; edits `Har/BlunderAudit.cs` (the new finding only) | T1 | T2, T4 | ~350, 3 h |
| **T4** Engine: data, state and rules | The whole mode playable from the harness with no screen: shelf, pay, build, five seats, record, forfeit, frames, the Log; old saves load | `Camp/Capsules.cs`, `Camp/Capsule.cs`, `Camp/CapsulePlay.cs`, `Har/CapsuleCheck.cs`, `campaign/capsules.txt`, `Har/fixtures/capsule/`; edits `Camp/Profile.cs`, `Camp/LiveDuels.cs` and the one-line guard calls in `Camp/Ante.cs`, `Camp/Brackets.cs`, `Camp/WeekendCup.cs`, `Camp/Story.cs` (the trigger comment), `Camp/Accomplishments.cs` (`CareerMode.Capsule`), `Camp/CalendarEvents.cs`, `Camp/CalendarSchedule.cs`, `campaign/calendar.txt`, `campaign/accomplishments.txt` (the mode list in its header), `Har/CalendarTest.cs`, `Har/WeekendTest.cs`, `Har/DaytimeTest.cs`, `Har/CareerTest.cs` (the pinned lists, §3.7), `Camp/Covers.cs`, `campaign/covers.txt`, `Har/AlbumTest.cs` and `Har/Arbitrage.Album.cs` (the cover counts), `Har/LedgerCheck.cs`, `Har/CampaignTest.cs`, `Har/CapsuleTest.cs` (its part 2) | T1 | T2, T3 | ~1,250, 9 h |
| **T5** Harness: economy proofs and the sim | `--arbitrage --only Capsule` (loops C1-C10), the save-text invariant, the SourceGuard scan, `--capsule-sim` | `Har/Arbitrage.Capsule.cs`, `Har/CapsuleSim.cs`; edits `Har/LedgerCheck.cs` (the capsule guard and the mix) | T4 | T2, T3 | ~950, 7 h |
| **T6** Measure the boxes | The vault files for the boxes that pass, `ships:` set in `capsules.txt`, the pairing numbers retuned from real spreads | `campaign/capsule-vault/*.txt`, `campaign/capsules.txt` (numbers only), a measuring report in `docs/dev/` | T2, T3, T5 | U1 | no code; CPU hours in §6 |
| **U1** Unity: the table | Shelf and label, pay, the display-only pack replay, the seat card, five rounds, results, forfeit, a reload mid-capsule, the Log | `Uni/CampaignState.Capsule.cs`, `Uni/CampaignScreen.Capsule.cs`, `Uni/CampaignScreen.CapsulePacks.cs`, `Uni/DuelController.Capsule.cs`, `Uni/DuelController.CapsuleCheck.cs`; edits `Uni/DuelController.cs`, `Uni/CampaignScreen.cs`, `Uni/CampaignState.cs`, `Uni/CampaignState.LiveDuel.cs`, `Uni/CampaignState.Weekend.cs`, `Uni/ScorebookScreen.Career.cs` (the two ledger labels), `Har/CalendarTest.cs` (the wiring scan's branch list, §3.7) | T4, T5 | T6, T7 | ~1,220, 9-10 h |
| **U2** Unity: the capsule editor | The deck editor over the pile only, Auto-build, saved to the save, never to a file | `Uni/DeckEditor.Capsule.cs`; edits `Uni/DeckEditor*.cs` | U1 | T7 | ~450, 5 h |
| **U3** Unity: keepsakes and the pad pass | The corkboard pin, frames, the cover, `-capsulecheck` complete, `-padcheck` rows | `Uni/CampaignScreen.CapsuleWall.cs`; edits the U1 files, `Uni/DuelController.PadCheck*.cs` | U2, T6 | T7 | ~400, 4 h |
| **T7** Lines | The unlock scene, box notes, seat and status lines from [the lines pass](CAPSULE-LINES-2026-11-30.md), with this spec's canon and names | `campaign/story.txt` (capsule scenes), `campaign/capsules.txt` (words only), no code and no `.profile` file | T4 | U1-U3 | ~90 lines of text, 2 h (a cheaper model) |
| **T8** Evidence and docs | A fresh build tested end to end by an Evidence Collector; player and developer docs | `docs/`, and `CLAUDE.md`'s list of checks | all | nothing | 3 h |

About 5,900 lines and 50-56 session hours (guess), plus §6's CPU hours. The capsule spec guessed ~4,500 lines; the
difference is checks, and owner decision 1 (about 470 lines and 5-6 hours across T4, T5 and U1). U1 now waits for T5
too: U1 follows T5 so the count's proof (C10) exists before the branch that does the counting.

### 2.1 What T1 lays down so later stages don't collide

- **`Har/Program.cs`:** every flag in §3.5, each a one-line dispatch to a `Run` in its own file. T1 writes the stubs
  (`CapsuleVaultGen.Run`, `CapsuleRate.Run`, `CapsuleAudit.Run`, `CapsuleSim.Run`, `CapsuleCheck.Run`), each
  `public static int Run(string root, string[] args)` (the form of `RoadTest.Run`, Har/Program.cs:117), printing
  `not built (JAK-54 <stage>)` and returning 2. Later stages replace only their own file and never open `Program.cs`.
- **`Har/Arbitrage.cs`:** `--only Capsule` and the full run call `private static int CapsuleLoops(ICardDataProvider cards, string root, PrintingIndex printings,
  List<Personality> roster, Circuits circuits, Library library, int seed)` (the argument list of `RoadLoops`,
  Har/Arbitrage.Road.cs) in a stub `Har/Arbitrage.Capsule.cs`
  that prints one line and returns 0. T5 replaces the file.
- **The box registry:** T1 creates `campaign/capsules.txt` with its header and the eight `box:` lines (all `ships no`),
  and `CapsuleVault.Boxes(string capsulesText)` returning `(id, years, mix)` rows, so T2's generator never waits for
  T4's parser. T4 adds the other lines and `Capsules.Parse`, which reads `box:` through the same helper.
- **Fixtures:** `Har/CapsuleFixtures.cs` (T1): `public static string VaultText(ICardDataProvider cards, PackCatalog catalog,
  string box, IReadOnlyList<(string set, int packs)> mix, int pools = 48, int seed = 1)` builds a whole vault in memory:
  real packs, `BuildSealed` decks, and made-up `elo` lines (a seeded spread, SD 100, `rated:` line marked `fit fixture`).
  T4's tests, LedgerCheck's mix, T5's loops and U1's app check all use it through `Capsules.Parse`'s `vaultText`
  argument, so none of them needs a measured vault. A fixture vault is never written under `campaign/`.
- **Unity `.meta` files:** every stage that adds a file under `src/Ygo.Engine/` commits its `.meta` with it (copy a
  neighbour's, with a new 32-hex guid), as all 73 files in `Camp/` have one. No stage before U1 runs Unity.
- **`Har/CapsuleTest.cs`:** `--capsule-test` runs `Part1()` (T1's) then `Part2()` (a stub T4 fills). Two stages, one
  file, never at the same time: T4 starts after T1 is pushed.
- **Shared files with one owner each:** `Camp/Profile.cs`, `Har/CampaignTest.cs`, `Camp/Covers.cs` → T4 only.
  `Har/LedgerCheck.cs` → T4 (listing the two kinds so the check stays green), then T5 (the proofs).
  `Har/CalendarTest.cs` → T4 (the event list), then U1 (the wiring scan). Every calendar and Scorebook file of §3.7 →
  T4 only. **Decision 1 adds nothing to T1:** T2 and T3 touch none of those files, so T1's list above is unchanged. `Har/BlunderAudit.cs`
  → T3 only. `campaign/capsules.txt` → T4 writes it; T6 changes numbers and `ships:`; T7 changes words. T6 and T7 edit
  different lines; whoever pushes second rebases.
- **Unity** stages run one after another (one Unity at a time), so they share files freely. T6 needs no Unity.

## 3. Interfaces: engine and harness

Namespaces as the neighbours' (`Ygo.Engine.Campaign`, `Ygo.Harness`). C# 9, netstandard2.1 in the engine. Nothing seeded
uses `System.Random` in the engine: `Hash.Mix` (Camp/Profile.cs:290) and `SeedRng` (Camp/Rated.cs) only, as the Road.

### 3.1 The sealed builder (T1) — `Camp/AutoDeck.Sealed.cs`

```csharp
public static partial class AutoDeck
{
    /// <summary>Written into a vault's "made:" line; bump it when the builder's output can change.</summary>
    public const string SealedVersion = "sealed-2";   // sealed-1 until T2b (2026-12-05)

    public sealed class SealedOptions
    {
        public int? MonsterTarget;      // null: TargetMonsters (18). The best-of-K study passes 14 / 16 / 20 / 22.
        public bool SoftCeiling;        // the 24-monster ceiling: tested, not shipped (capsule spec section 3)
    }

    /// <summary>
    /// A deck from a sealed pile (Banlist.None, no release filter): Main exactly MainSize when the pile allows; the Extra
    /// Deck only what the Main can summon; Fusion spells only with a legal target; Rituals only in summonable pairs; no
    /// tribute monster below 12 no-tribute monsters. No randomness: the same pile gives the same deck, ties by card id.
    /// </summary>
    public static Result BuildSealed(Collection pile, ICardDataProvider cards, string name = "capsule deck", SealedOptions? options = null);

    /// <summary>The buildable gate (Level pass section 2) for a pile and its sealed build.</summary>
    public static SealedGate Gate(IReadOnlyCollection<uint> pileCards, Deck sealedBuild, ICardDataProvider cards);
}

public sealed class SealedGate
{
    public bool Ok;                          // all four rules hold
    public int Main, Monsters, LowMonsters, Playable, DeadRituals, Outside;
    public List<string> Fails = new List<string>();   // "main 38", "monsters 15", "low monsters 11", "playable 37", "dead ritual 2", "outside 1"
}
```

`AutoDeck.Build` and its callers are not changed. The pile is a standalone `Collection` filled with
`Add(code, rarity)` and no set code, so its copies play current text (Camp/Profile.cs:443), as they are rated.

**Fixed at T1 (2026-12-05, read against the code):**
- The card data has no material lists, only `CardInfo.Text`. "Named material" and "a Ritual Spell that can summon it"
  are read from the **quoted card names in the text** (a Fusion's own text for its materials; the Ritual Spell's text
  for its monster, or the monster's for its spell). A Fusion whose text names no card (generic materials) stays out:
  the builder cannot prove it summonable. The gate's dead-Ritual count uses the same pairing.
- The gate's rule 2 has two fail strings: `"monsters 15"` (under 16 monsters in the Main) and `"low monsters 11"`
  (under 13 non-Ritual Main Deck monsters of Level 1-4). `Playable` counts pile copies capped at 3, non-Extra, not a
  Ritual monster, not a token, `AutoDeck.Value >= 10`.
- **After the review (2026-12-05):** the gate also checks its rule 1's "from the pool": `Outside` counts the build's
  copies the pile doesn't cover, fail string `"outside N"`. "Main exactly 40 when the pile allows" means *under the
  rules*: rules 3 and 4 and the 5 / 2 tribute caps can leave the Main short of a pile that holds 40 cards (11 low
  monsters and 60 tribute monsters build a Main of 11); the gate then rejects the pile. Not built: a Fusion summoned by
  its own text with no spell (contact Fusions) and a Fusion whose quoted material is an archetype, not a card: both stay
  out. Copies are counted per card id as given: packs never hold alternate art (Camp/Packs.cs:121) and vault ids are
  base passcodes, so an alternate-art id in a hand-made pile would count as a card of its own.
- `BuildSealed` returns `Result.Changes` with one "Built ..." line, as `Build` does. The deck's `Campaign` is true.
- `Collection.Keep` (a static harness knob, Camp/Profile.cs:333) is not touched: `BuildSealed` counts copies with
  `Collection.Count`, capped at `Collection.DeckCopies`.

**Fixed at T2b (2026-12-05, owner decision 5 of §9): `sealed-2`, the Extra Deck only what the Main can summon.**
T2 measured `sealed-1` on 12 real c2020 piles: 7 of 124 kept Extra cards were Links the Main could never summon, and
Xyz and Synchros it could summon were dropped ([CAPSULE-T2-RUNS](CAPSULE-T2-RUNS-2026-12-05.md) section 3 and T2b).
- **One material-line reader** for Link, Xyz and Synchro monsters: the first line of the card's text (for a Pendulum,
  of its monster text), as T1 reads a Fusion's. It understands groups joined by " + "; a count (`N`, `N+`, `N or
  more`); a quoted name (a Main monster's name must hold it as whole words, T1's matching); an Attribute; monster Types,
  one or an "and/or" list; `Level N`, `Level N or lower/higher`; Effect, Normal, non-Effect, Tuner, non-Tuner, non-Link;
  `including a ...`; `with different names/Types/Attributes`; `with the same Type/Attribute`; `except Tokens`.
- **The rule for what can't be proven: the card stays out.** Any other wording on the line (materials Special Summoned
  from the Extra Deck, Link/Synchro/Xyz monsters as material, a named Tuner with no count, Pendulum or Flip monsters,
  an Attribute list, another "except") and any extra summoning condition later in the text ("Cannot be ... Summoned
  unless", "Must be Special Summoned", "materials must ...") makes the card unprovable. Of 1,589 Link, Xyz and Synchro
  cards in the data the reader reads 1,423 and the later-text scan refuses 5 of those.
- **Link:** 16+ Main monsters, as before, **and** the Main holds what the line asks for, in copies: at least the
  line's minimum of fitting monsters, one that fits each `including` part (counted among them), and enough different
  or alike ones where the line says so.
- **Xyz:** the line must name `Level N`; the Main holds as many fitting no-tribute monsters of that Level as the line
  asks for (two for most). Was: five. "No-tribute" is unchanged, so a Rank whose Level needs a tribute stays out.
- **Synchro:** the line must be one Tuner plus N or more non-Tuners; the Main holds a fitting no-tribute Tuner and one
  to three fitting no-tribute non-Tuners (at least N, each copy used once, a Tuner never as a non-Tuner) whose Levels
  sum with the Tuner's to the Synchro's Level. Was: two or more Tuners.
- **Known loss, accepted:** name matching misses archetype members whose names don't hold the quoted words as whole
  words (a "Bujin" line does not count a "Bujingi" monster). It only ever keeps a card out, never lets a wrong one in.
- Unchanged: the Main Deck's fill, Fusions, Rituals, the 15-card cap and its order, ties by card id, `AutoDeck.Build`,
  the gate. On the 12 c2020 piles and the 48 c2002 trial pools every Main Deck is the same under `sealed-1` and
  `sealed-2` **(measured)**; c2002's Extra Decks are empty under both.

### 3.2 The vault file (T1) — `Camp/CapsuleVault.cs`, `campaign/capsule-vault/<box>.txt`

The Level pass's format (its section 3), with two changes from the pilot: the `elo` line carries what the fit measures,
and `rated:` names the fit.

```
# header comment (written by the harness: what the file is, that pack and deck lines are never edited by hand)
box: c2002 | 2002 | LOB:4,MRD:4,MRL:4
made: 2026-12-10 seed 2002 builder sealed-2 pools 48 rejected 1
rated: 2026-12-11 6768 duels skilled seed 1 fit bt-1 core 11.0 scripts <CardScripts commit>
pack 0.0: LOB 15401633@Common 56283725@Common ... 4206964@SuperRare      (pool.pack: set, 9 pulls in opening order)
deck 0: 15401633x1 85309439x2 ... | 12345678x1 ...                       (Main | Extra; ids are base passcodes)
elo 0: 1534 se 21 halves 1541/1526 first 55 second 48 turns 13.8 games 282
```

```csharp
public sealed class VaultPull { public uint Code; public Rarity Rarity; }
public sealed class VaultPack { public string Set = ""; public List<VaultPull> Pulls = new List<VaultPull>(); }

public sealed class VaultPool
{
    public int Index;
    public List<VaultPack> Packs = new List<VaultPack>();
    public Deck Deck = new Deck();            // its sealed build, Name "capsule:<box>:<index>"
    public bool Rated;                        // an elo line was read
    public double Elo, Se, HalfA, HalfB, FirstPct, SecondPct, Turns;
    public int Games;
    public bool Disabled;                     // failed a loader check; never offered, never seated
    public IEnumerable<uint> Cards { get; }   // every pull's code, in opening order (108 for 12 packs)
    public RatedDeck AsRated { get; }         // for TossCall: Slug = Deck.Name, Elo, Turns, FirstPct, SecondPct
}

public sealed class CapsuleVault
{
    public string Box = "", Years = "", Made = "", RatedStamp = "";   // the text after "made: " / "rated: "; RatedStamp "" = unrated
    public List<(string set, int packs)> Mix = new List<(string, int)>();
    public IReadOnlyList<VaultPool> Pools { get; }
    public List<string> Problems { get; } = new List<string>();
    public const int MinPools = 40;                                   // fewer enabled, rated pools: the box is shut (guess)
    public bool Playable { get; }                                     // RatedStamp set and at least MinPools usable
    public double SecondEdge { get; }                                 // RatedDecks.SecondEdge over the usable pools
    public double MinElo { get; }  public double MaxElo { get; }      // over the usable pools

    public static CapsuleVault Parse(string text, Func<uint, bool>? cardExists = null);
    public static CapsuleVault Load(string path, Func<uint, bool>? cardExists = null);   // a missing file: empty, one Problem
    public string Write();                    // LF only; Parse(Write()) gives the same vault; the same vault the same bytes
}
```

Loader rules (each adds a `Problems` line and disables that pool, never repairs it): an unknown card id; a pack without
9 pulls; a deck not drawn from its packs (more copies of a card than pulled, or over 3); a Main under 40 or over 60; an
Extra over 15; an `elo` line with no `deck` line. A pool with no `elo` line in a rated vault is disabled.

**Fixed at T1 (2026-12-05):**
- `public static List<(string id, string years, List<(string set, int packs)> mix)> Boxes(string capsulesText)`: every
  `box:` line of `capsules.txt` in file order, reading the first three `|` fields and ignoring the rest (T4 reads
  those). The vault's own `box:` line is read by the same code. A `box:` line it can't read is skipped by `Boxes`
  and is a `Problems` line in a vault.
- `Made` and `RatedStamp` hold the text **after** `made: ` / `rated: `, trimmed (not the key). T4's stamp hashes
  `RatedStamp`.
- `Write()` starts with one fixed header comment (a constant in `CapsuleVault`), then `box:`, `made:`, `rated:` (when
  set), then each pool in index order: its `pack` lines, its `deck` line, its `elo` line (when `Rated`). Comments in a
  parsed file are not kept. Numbers use the invariant culture: `Elo`, `Se`, the halves, `first` and `second` as whole
  numbers, `turns` with one decimal. So `Write(Parse(text)) == text` for any text `Write` produced, and a caller that
  wants `Parse(Write())` to give back the same numbers rounds them first (T2 does).
- A disabled pool is still written, as read, so a hand-broken file does not lose lines on a rewrite.
- More `Problems` (the pool is disabled where one is named): a pool index or a pack index given twice (the later line
  is dropped); a pool whose packs don't match the box's mix (sets and counts, in the mix's order); a `pack` or `elo`
  line for a pool with no `deck` line; a line the loader can't read (named with its line number); `elo` lines in a
  vault with no `rated:` line (the vault is then not `Playable`); no `box:` line.
- **Added by the builder, needed to make a vault in code:** `public void Add(VaultPool pool)` (`Pools` is read-only)
  and `public const string Header` (the fixed header comment). `Playable` also needs a `box:` line. `Write()` leaves
  out `made:` when `Made` is empty. A pool line that can't be read (a number too large, a digit that isn't 0-9)
  disables its pool and is written back as read. A pack count outside 1-60 makes the `box:` line unreadable.
- **The capsule flags come first on the command line** (`--capsule-vault c2002 --write`), as the `--road-*` flags do:
  Har/Program.cs reads flags in order, and `--write` before the capsule flag would swallow it.
- **`--capsule-test` never calls a later stage's `Run`:** the stubs are checked from the command line only, so T2, T3
  and T5 can replace their files without touching `CapsuleTest.cs`.
- `PackCatalog.Open` takes a `System.Random` (Camp/Packs.cs:242). The fixture and T2's generator, both in the
  harness, seed one per pack from `Hash.Mix`/`SeedRng`; the engine's "no `System.Random`" rule is about engine code.

### 3.3 The data file (T4) — `Camp/Capsules.cs`, `campaign/capsules.txt`

Every tuned number is data, so T6 can retune after measuring without a code change.

```
# Gus's Time Capsule (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.3). Read by Capsules.Parse. LF only.
host: old-gus
seats: brask ines tink vera kit odile hollis rookie-ryo
rule: packs 12 | shelf 3 | rounds 5 | entry 700 | entry-step 200 | frame 2500 | free-below 700
rule: offset-start -160 | win-step 20 | loss-step -30 | offset-min -220 | offset-max 60
rule: window 60 | widen 20 | min-candidates 3 | clamp-margin 60 | gus-floor 0.30 | open-at 4
level: 0 | shift 0   | toss random | gus no  | autobuild yes
level: 1 | shift 50  | toss coin | gus no  | autobuild yes
level: 2 | shift 50  | toss cpu  | gus no  | autobuild yes      (owner decision 3 may change this line)
level: 3 | shift 50  | toss cpu  | gus yes | autobuild yes
level: 4 | shift 100 | toss cpu  | gus yes | autobuild no
box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships no | <Gus's note, T7>
```

`box:` is the registry: the generator reads the sets from it, the vault file repeats them, and the loader reports a
mismatch. `ships yes` is set by T6 only for a box that passed. `open-at 4` is level n+1 opening on a 4-1 or better.
The level's name on screen is "Tape n" (owner decision 3 of the capsule spec); code and data say `level`.

```csharp
public sealed class CapsuleBox { public string Id = "", Years = "", Note = ""; public bool Ships; public List<(string set, int packs)> Mix; public CapsuleVault Vault = ...; }
public sealed class CapsuleLevel { public int Level, Shift; public TossMode Toss; /* Random or Cpu (Camp/Rated.cs:52) */ public bool Gus, AutoBuild; }
public sealed class CapsuleRules { public int Packs, Shelf, Rounds, Entry, EntryStep, Frame, FreeBelow, OffsetStart, WinStep, LossStep, OffsetMin, OffsetMax, Window, Widen, MinCandidates, ClampMargin, OpenAt; public double GusFloor; }

public sealed class Capsules
{
    public const string FileName = "capsules.txt", VaultFolder = "capsule-vault";
    public const string OpenEvent = "capsule", UnlockScene = "capsule-unlock";
    public const string DonePrefix = "capsuledone:", PinEvent = "capsulepin";   // "capsuledone:<wins>" each finished capsule; a 5-0 pinned
    public const double Skill = 1.0;
    public const uint Salt = 0xCA95u;
    public static readonly Capsules Empty;
    public string Host = "";
    public IReadOnlyList<string> Seats { get; }
    public CapsuleRules Rules { get; }
    public IReadOnlyList<CapsuleLevel> Levels { get; }             // 0..4
    public IReadOnlyList<CapsuleBox> Boxes { get; }                 // file order
    public IEnumerable<CapsuleBox> Open { get; }                    // Ships and Vault.Playable
    public List<string> Problems { get; } = new List<string>();

    public static Capsules Load(string campaignDir, IEnumerable<Personality> roster, Func<uint, bool>? cardExists = null);
    public static Capsules Parse(string text, IEnumerable<Personality> roster, Func<string, string?> vaultText, Func<uint, bool>? cardExists = null);
    public CapsuleBox? Box(string id);
    public bool IsOpen(Profile p);        // p.LibraryOpen and any Open box
    public bool OpenDue(Profile p);       // IsOpen and UnlockScene not in p.Seen (the Road's pattern, Camp/Road.cs:144)
    public bool IsTrigger(string trigger);
}
```

**Words (T4 builds the reader, T7 writes the text).** All capsule text that isn't a story scene lives in `capsules.txt`,
so no `.profile` file and no `Personality.cs` change is needed (`Personality.Parse` drops unknown keys silently):

```
line: <key> | <text>                         a status or rules line; keys are the lines pass's own (R1-R7, H1-H4, the shelf's)
seatline: <character> | <when> | <text>      when: open | close | win | lose (lines pass section 4-5); several allowed
arc: <finished count> | <text>               Gus's line at the 1st, 5th, 20th... finished capsule (lines pass section 7)
```

```csharp
public string Line(string key, IReadOnlyDictionary<string, string>? fill = null);        // "" for an unknown key; {box} {year} {wins} filled
public string SeatLine(string character, string when, uint seed);                         // one of that character's lines, by Hash.Mix; "" for none
public string? ArcLine(int finished);
public const string AllEvent = "capsuleall";    // raised once, when every Open box has a finished capsule (the lines pass's capsule-complete scene)
```

`IsTrigger` accepts `capsule`, `capsuledone:<0-5>`, `capsulepin` and `capsuleall`. `--capsule-test` fails on a `line:` key
the code asks for that the file lacks, and on a `seatline:` for a character not in `seats:` or `host:`.

A missing `capsules.txt` gives `Capsules.Empty`: the mode stays shut and nothing else changes (the Road's rule).
`ships yes` on a box whose vault is missing or not `Playable` is a `Problems` line and `--capsule-check` fails.

### 3.4 State and rules (T4) — `Camp/Capsule.cs`, `Camp/CapsulePlay.cs`

**Save lines.** `Profile.Capsule` is a `CapsuleState`, written by `Capsule.Write(sb)` after `Road.Write(sb)`
(Camp/Profile.cs:1445) and read in `Load`'s default branch by prefix, beside the Road's (Profile.cs:1671). The prefix
is `capsule`; no existing prefix starts with it or is a prefix of it (`road`, `career`, `calendar`, `weekend`). A
default state writes nothing, so **a save without capsule lines loads to defaults and re-saves byte-identical**. A
malformed line is skipped; an active capsule that didn't load whole is dropped by `DropBroken()` (nothing counted, no
refund line: the entry was spent). New Game+ leaves the state alone.
`Shelf()` fills an empty shelf the first time the back room is shown, so `capsulebox` lines appear then, with nothing
paid: the byte-identical test must not call it.

```
capsule <counter> <levelOpen> <finished>                          counter: capsules paid or sat free, ever
capsulebox <box> lap=<n> pos=<n> shelf=<pool>,<pool>,<pool>
capsulemet <box> <pool>:<counter> ...                             seat deck -> the last capsule counter it was met in
capsulelog <box> wins=<best> level=<its level> played=<n> best5=<highest level with a 5-0, or ->
capsulepin <box> <level> <counter> | <id>x<n> ... | <id>x<n> ...  the 5-0 list (Main | Extra); the newest per box and level
capsuleframe <box> <level>                                        the box's one frame and the level it shows (one line a box)
capsulerun box=<box> pool=<n> level=<n> free=<0|1> par=<elo> gus=<pool|-> round=<1-5> results=<W|L per finished round, e.g. WLW, or -> phase=<Open|Build|Seat|Duel> opened=<0-12> stamp=<CardUnlocks.StableHash(the vault's rated: line), 8 hex>
capsulerunpack <n> <SET> <id>@<rarity> ...                        the pile as opened, 12 lines (so a capsule finishes after a data update)
capsulerunmet <pool>:<counter> ...                                the box's met-history as it was at payment
capsulerunseats <pool> ...                                        seat decks met in this capsule, in round order
capsulerundeck <id>x<n> ... | <id>x<n> ...                        your deck (Main | Extra); absent until first saved
capsulelive <token>                                               "<counter>.<round>.<replays>": a duel is live
```

```csharp
public enum CapsulePhase { Open, Build, Seat, Duel }     // Open: packs still to reveal; Seat: the seat card is up

public sealed class CapsuleRun
{
    public string Box = ""; public int Pool, Level, Round = 1, Opened, Replays;
    public string Results = "";       // "WLW": one letter a finished round; Wins and Losses are counted from it
    public int Wins { get; }  public int Losses { get; }
    public bool Free; public double Par; public int? GusPool; public string Stamp = "";
    public CapsulePhase Phase;
    public List<VaultPack> Packs = new List<VaultPack>();
    public Dictionary<int, int> MetAtStart = new Dictionary<int, int>();
    public List<int> SeatsMet = new List<int>();
    public Deck? Deck;
    public Collection Pile { get; }       // built from Packs; a standalone Collection, never Profile.Collection
}

public sealed class CapsuleBoxState { public int Lap, Pos; public List<int> Shelf = new List<int>(); public Dictionary<int, int> Met = ...; public int BestWins = -1, BestLevel, Played; public int? Best50Level; }
public sealed class CapsulePin { public string Box = ""; public int Level, Counter; public Deck List = new Deck(); }

public sealed class CapsuleState
{
    public const string Prefix = "capsule";
    public int Counter, LevelOpen, Finished;
    public Dictionary<string, CapsuleBoxState> Boxes = ...;
    public List<CapsulePin> Pins = ...;
    public Dictionary<string, int> Frames = ...;        // box -> the framed 5-0's level: one frame a box
    public CapsuleRun? Active; public string? Live;      // named Live, not LiveDuel, so the source guard can forbid `LiveDuel =` outright
    public bool IsDefault { get; }
    public void Write(StringBuilder sb);
    public bool ReadLine(string key, string[] parts, string rest);
    public void DropBroken();
    public static CapsuleState Read(IEnumerable<string> lines);    // for tests: the capsule lines of a whole save
}
```

**Rules.** `CapsulePlay` is the only code that changes `CapsuleState` or spends DP for the mode. It never earns DP, never
touches the calendar and never calls the Scorebook: the count is the caller's, through `CountCareer` (§3.7), exactly
as `RoadPlay.RecordDuel` leaves it to `FinishRoadDuel`. The caller saves.

```csharp
public sealed class CapsuleLabel { public string Box = ""; public int Pool, Stars, Entry; public bool FreeSeat; public string Note = ""; }
public sealed class CapsuleSeat { public int Round, Pool, Stars; public bool IsGus; public Personality Opponent = ...; public Deck Deck = ...; public double Chance; }
public sealed class CapsuleDuelResult
{
    public bool Recorded, Won, Draw, Over;      // Recorded false: no live duel matched, nothing changed
    public int Round, Wins, Losses;             // after the result
    public bool NewBest, Pinned; public int? LevelOpened;
    public List<string> Events = new List<string>();   // "capsuledone:<wins>", "capsulepin"
}

public static class CapsulePlay
{
    // ---- the shelf (free; reading it never changes what it shows) ----
    public static IReadOnlyList<CapsuleLabel> Shelf(Profile p, Capsules data, string box, int level);  // fills an empty shelf once, from the lap
    public static int Stars(CapsuleVault vault, VaultPool pool);          // 1-5: the pool's Elo quintile inside its own box
    public static int Entry(Capsules data, int level);                    // Entry + EntryStep * level
    public static bool FreeSeat(Profile p, Capsules data, int level);     // level 0, Dp < FreeBelow, no Active, AnteLive == null
    public static string? Blocked(Profile p, Capsules data, string box, int pool, int level);   // null: may start; else the words

    // ---- a sitting ----
    public static CapsuleRun? Start(Profile p, Capsules data, string box, int pool, int level); // Spend(Ledger.CapsuleEntry) or the free seat; Counter++; fixes Par, GusPool, MetAtStart
    public static void RevealPack(CapsuleState s);                        // Opened++; at Packs.Count the phase becomes Build
    public static Deck AutoBuild(CapsuleState s, ICardDataProvider cards);                       // AutoDeck.BuildSealed over the pile: the par deck
    public static List<string> DeckProblems(CapsuleState s, Deck deck, ICardDataProvider cards); // 40-60 Main, <= 15 Extra, no Side, only pile copies
    public static bool SetDeck(CapsuleState s, Deck deck, ICardDataProvider cards);              // false and unchanged on a problem
    public static void ToSeat(CapsuleState s);                            // Build -> Seat (a legal deck is saved)
    public static void ToBuild(CapsuleState s);                           // Seat -> Build (rebuild between rounds)
    public static CapsuleSeat Next(CapsuleState s, Capsules data, IEnumerable<Personality> roster);  // recomputed from saved state: a reload gives the same seat
    public static int? FirstPlayer(CapsuleState s, Capsules data);        // null: a coin; else the CPU's call (TossCall.CpuWantsPlayerFirst on the pool's and the seat's AsRated)
    public static void BeginDuel(CapsuleState s);                         // sets Live; required before every duel, replays included. The caller runs SettleLive first
    public static CapsuleDuelResult RecordDuel(Profile p, Capsules data, int winner);   // 0 you, 1 them, 2 draw; the only place a result lands
    public static CapsuleDuelResult? SettleLive(Profile p, Capsules data);              // a duel still live is a loss; null when none. At load, and before anything else starts
    public static void Forfeit(Profile p, Capsules data);                 // ends the sitting: no refund, no log, the shelf unchanged; seats met join Met

    // ---- keepsakes ----
    public static int? Frameable(Profile p, string box);                  // the box's highest pinned level if no frame hangs or it is above the framed one; else null
    public static bool BuyFrame(Profile p, Capsules data, string box);    // Spend(Ledger.CapsuleFrame); frames Frameable's level (one frame a box; a re-frame only for a higher level)

    // ---- seats ----
    public static Personality Opponent(Personality? character, string id);          // a Copy(): Skill 1.0, Aggression/Caution/Patience/Spending 0.5
    public static IReadOnlyList<string> Characters(CapsuleRun run, Capsules data, uint salt);   // the five, no repeat, by Hash.Mix(salt, counter, round)
}
```

Rules the signatures don't show:

- **Pairing** is the capsule spec's section 3, with `RatedPick.Candidates(pools, p => p.Elo, lo, hi, ok, atLeast:
  MinCandidates, widenBy: Widen, maxWidens: 20)` then `RatedPick.LeastRecent(candidates, lastMet, tieSeed)`. `ok`
  excludes your own pool, `SeatsMet`, `GusPool` and disabled pools; `lastMet` reads `MetAtStart` (0 for never). The
  offset is replayed from `Results` in order (start, then each step, clamped after each step), plus the level's shift:
  the clamp makes it depend on the order, so the save keeps the order (`results=`), not only the counts.
- **No retried round.** A duel left mid-way is a loss even without a restart, as on the Road. Three places settle a
  stale `Live` token: `AfterLiveLoad` at load (Uni/CampaignState.LiveDuel.cs:66, beside `SettleRoadLive`); the capsule
  screen opening and `StartCapsuleDuel` (the Road's does it at Uni/CampaignScreen.Road.cs:174); and any other duel
  starting (Uni/CampaignState.LiveDuel.cs:30). The mirror guard is `LiveDuels.CapsuleBlocked(Profile)` beside
  `RoadBlocked` (Camp/LiveDuels.cs:70), called wherever that is: Camp/Ante.cs:393, Camp/Brackets.cs:466/497/735,
  Camp/WeekendCup.cs:595/663 (T4) and Uni/CampaignState.Weekend.cs:405/445 (U1). `--capsule-test` and `-capsulecheck`
  each have a row: leave a duel, start it again, and the round is already lost.
- **A draw** bumps `Replays` and keeps the seat; `Live` is cleared; the next `BeginDuel` gives a new token.
- **Finishing round 5** writes the Log, opens the next level on `Wins >= OpenAt`, replaces the box's pin for that level
  on a 5-0, retires the pool (the shelf slot refills from the lap), merges `SeatsMet` into the box's `Met`, bumps
  `Finished`, clears `Active`.
- **Seats come from the vault as loaded now.** `Stamp` differing from the vault's is a warning in the Log line, not a
  block. A seat pool that is now disabled is skipped by `ok`. If the player's own pool is gone from the vault the
  capsule still finishes: the pile and `Par` are on the save.
- **Ledger** (Camp/Profile.cs, class `Ledger`, sinks): `public const string CapsuleEntry = "capsule.entry", CapsuleFrame
  = "capsule.frame";`. No source kind. The cover is the existing `album.cover`.
- **The cover** (capsule spec decision 8): a `premium` row in `campaign/covers.txt` with a new optional line
  `needs: capsule-level 4`; `Covers` lists and sells it only when `p.Capsule.LevelOpen >= 4` (and the Library is open,
  as every premium cover). Two checks count covers and T4 updates them in the same push: Har/AlbumTest.cs:1296-1303
  (13 covers, 5 premium, by name and price) and Har/Arbitrage.Album.cs:88 (29,500 DP for 5 covers; it must reach
  level 4 before buying the sixth).
- **The unlock:** trigger `capsule`, raised by the campaign screen's first Open with `Capsules.OpenDue` true, exactly as
  the Road raises `road` (Camp/Story.cs:48). The scene is `capsule-unlock` (lines pass section 2).
  `CampaignTest.TriggerOk` accepts `capsulesData.IsTrigger(t)`.

**Fixed at T4, before building (2026-12-05, read against the code at `257e264`; these win over the text above):**
- **The run carries its own counter and seed.** `Next` and `Characters` get no `Profile`, so they cannot read the
  save's salt. `CapsuleRun` gains `public int Counter; public uint Seed;`, fixed by `Start` (`Counter` = the state's
  counter after its bump; `Seed = Hash.Mix(p.Collection.Salt, Capsules.Salt, (uint)Counter)`) and saved in
  `capsulerun` as `n=<counter> seed=<8 hex>`. Pairing ties use `Hash.Mix(run.Seed, (uint)run.Round, ...)`;
  `Characters` is `Characters(CapsuleRun run, Capsules data)` (no `salt` argument). The live token is
  `<run.Counter>.<round>.<replays>`.
- **`toss coin` is not a value.** A `level:` line's toss is `random` or `cpu` (`TossMode.Random`, `TossMode.Cpu`);
  level 1's line says `toss random`. Anything else is a `Problems` line.
- **`Blocked` mirrors `RoadPlay.Blocked`** (Camp/RoadPlay.cs:32): the mode shut, an unknown or unshipped box, a pool
  not on that box's shelf, a level above `LevelOpen`, a capsule already active, a capsule duel live, `p.LiveDuel`,
  `p.Road.LiveDuel`, a live bracket match, `p.AnteLive`, and too little DP when the seat is not free.
- **The guard lines are at** Camp/Ante.cs:393, Camp/Brackets.cs:466, :497, :735 and Camp/WeekendCup.cs:595, :663
  (checked: each has `LiveDuels.RoadBlocked` today). `RoadPlay.Blocked` is not edited (the Road's files are not T4's):
  U1's "any other duel starting" settle point covers a Road duel started while a capsule duel is live.
- **The old-save fixture is `Har/fixtures/capsule/save-257e264.txt`** (the commit T4 starts from; the name
  `save-8043c61.txt` in §5 was T0's). It is written by T4's code from a save with no capsule activity, and T4 shows the
  harness built at `257e264` (before any capsule line existed) loads it and re-saves it byte-identical too.
- **`capsuleall`** is one of `RecordDuel`'s `Events`, added by the finished capsule that first leaves every `Open` box
  with a finished capsule (the scene itself plays once: `Profile.Seen`).
- **`CountCareer` is Unity's** (`Uni/CampaignState.Career.cs`). In the harness the count is driven as the app does it,
  `GameCalendar.Count` then `Accomplishments.AfterDuel`, by `CalendarTest.Challenges`; nothing in `Camp/Capsule*.cs`
  calls either.

**Fixed at T4, as built (2026-12-05; the code wins over the listings above where they differ):**
- **Signatures that changed.** `BeginDuel(CapsuleState s, Capsules data)`: it does nothing when no pool can sit (a
  vault gone or every pool disabled), needs the Seat or Duel phase, a saved deck and nothing live, and sets the phase
  to Duel; `RecordDuel` returns the phase to Seat. `Forfeit(Profile p, Capsules data)` returns `CapsuleDuelResult?`:
  a duel still live is settled first as a loss (its seat joins the met-history) and that result is returned for the
  caller to count as left; null when none was live. `Characters(CapsuleRun run, Capsules data)`.
- **The seed is the capsule's, not the counter's** (review finding 1: forfeit and re-pay showed a new seat for
  nothing). `CapsulePlay.SeedOf(p, box, pool)` = `Hash.Mix(Hash.Mix(salt, Capsules.Salt, StableHash(box)), pool, the
  box's Played)`: the same capsule paid again with nothing finished in between has the same seats and characters,
  apart from seats met in a duel that was begun. This replaces the seed formula in the block above; `Counter` still
  rises with every payment and free seat and is in the live token.
- **Save lines.** `capsulerun box= pool= level= free= par= gus= round= results= phase= opened= stamp= n=<counter>
  seed=<8 hex> replays=<n> packs=<n>`, every field needed once (`replays=` keeps a draw's token across a reload;
  `packs=` is how a cut-off pack block is seen). `capsulebox <box> lap=<n> drawn=<a,b,...|-> shelf=<a,b,c|->`: the
  lap is the list of pools drawn in it, not a position (review finding 3: a re-rated vault made a lap repeat pools);
  `CapsuleBoxState.Pos` is gone, `Drawn` added. `capsulelog` only once the box has a finished capsule. Deck lists are
  `<id>x<n>` in id order; your deck is named `capsule:you`, a pin `capsule:pin`.
- **What the load drops** (`DropBroken`, `ActiveValid`, `DeckFromPile`; review finding 6): a sitting whose `results`
  is not one letter a finished round, whose seats met don't match, whose phase is Duel without a matching
  `capsulelive` line (or the reverse), or whose pack block is short; a saved deck not drawn from the saved pile is
  dropped alone and the phase goes back to Build. Counters are capped at `CapsuleState.Cap` (1,000,000,000). A round
  beyond `rounds` is dropped by `CapsulePlay` the first time it reads the run. Nothing is counted or refunded.
  Since JAK-121 also: a pack line that isn't a full 9 cards, a tape above the save's open level, a free seat above tape 0, a box
  the save has no `capsulebox` line for, and a `capsulerunmet` that isn't the box's own `capsulemet` (it only changes when a
  sitting ends). The open level itself is lowered to the number of finishes on the Log (one finish opens at most one tape).
  **A sitting begun since JAK-121 is signed.** Its `capsulerun` line ends in `paid=<n> check=<8 hex>`: the DP the
  ledger said sittings had moved when this one last changed (`spent` entry and deposit, `earned` round, finish and deposit.back,
  added together), and a hash of every value in its block and the live token, except the cards (a
  card data update may renumber those in the save). A value typed over fails the check and the sitting is dropped at load. Its
  seed is `Hash.Mix(<the formula above>, 0x121)`, so one whose `paid=` and `check=` were deleted doesn't pass for an older one.
  A sitting an earlier version saved has neither field and is written back without them. (An older build given a newer save
  drops the open sitting: it doesn't know the two fields.) The hash is in the source, so this stops a text editor, not someone
  who runs the code.
  **What `CapsulePlay` drops the first time it reads a loaded sitting** (the load has no vaults, ledger or salt), the same way:
  nothing recorded, no DP moved.
  - Any sitting: a `seed` that isn't this save's for that box and pool, and, while the vault has the stamp the sitting was paid
    under, packs that aren't the pool's.
  - A signed one: `paid=` that isn't what the ledger says now (its lines copied earlier and pasted back after a round, a finish or
    a deposit was paid, or a later sitting paid for; or put into the save from before this one was paid for).
  - One that isn't signed, from the data (`FitsData`, at the seat): a deposit no larger than a lower tape's (the tape was
    raised); under the same stamp, a `par` that isn't the pool's, a `gus` the rules don't pick, and seats met that the pairing,
    replayed over `results`, doesn't give.
  - One that isn't signed, from the ledger (`FitsProfile`, before anything is recorded or paid): a paid seat whose price was
    never spent; a deposit that isn't still out; a paid seat with no deposit on a save that has paid one (only a sitting open at
    the JAK-153 update has none); round pay never earned.
  The checks on an unsigned sitting recompute from today's rules, so **a change to the `level:` lines, the offset, window or
  gus-floor rules, the pay table or the pairing must let the sittings v0.3.0 and earlier left open through.** The same goes for
  putting a disabled pool back without a new `rated:` line (a round played while it was away would be paired differently now).
  Changing a shipped vault's cards needs a new `rated:` line or a `card-renumbers.txt` entry, or every open sitting of that pool drops.
  Signed sittings don't depend on any of it. `--capsule-test` loads ten sittings saved by the versions that shipped
  (`fixtures/capsule/sitting-*.txt`, written by 502c571's and v0.3.0's own code) and fails if one no longer loads.
  Still loaded, on any save (each needs a hand edit):
  - The sitting's lines copied and pasted back with no capsule DP moved in between: a round lost for nothing, or a sitting
    given up. The same as putting back a copy of the whole save.
  - The same with the ledger's `earned capsule.*` lines and `spent capsule.*` lines typed back to match `paid=`: no easier than typing the `dp` line, which nothing
    checks.
  - An open level raised no further than the finishes on the Log, or raised along with the Log; and a `capsulemet` edited while
    no sitting is open (it steers who sits next).
  - `shelf=` and `drawn=`: another capsule to pay for. A vault that lost and regained a pool leaves the same shape, and the shelf
    must survive that.
  - An Extra Deck monster written into the Main: telling needs the card data, so the check belongs at `StartCapsuleDuel` in
    `Uni/DuelController.Capsule.cs` (`DeckProblems`, then `ToBuild`).
  - Cards of the pile swapped when the vault was re-rated, or the pool left it, since the sitting was paid for: nothing to
    compare them with.
  - A `capsulepin` or `capsuleframe` line typed in: plaques on the wall, no DP, card, win or tape; dropping one could take a paid
    frame from a damaged save.
  Still loaded, only on a sitting left open by v0.3.0 or earlier. It has no check, and the ledger's totals are for the save's whole
  life, so earlier sittings can cover for the edit. **Most gain DP, and the first two repeat without limit:**
  - A copy of its lines kept, and pasted back after it finished (as the free seat it pays every time), also on a save that has
    finished signed sittings since.
  - Rewound to round 1 with its round pay kept (`results=-`, no `capsulerunseats`), again and again.
  - A paid seat marked free, its deposit line gone: the rounds are paid twice.
  - A tape raised with its deposit, once a deposit of that size was lost on the save; or raised with no deposit line, on a save
    that never paid one.
  - A loss rewritten as a win when the seats come out the same, or are rewritten to what the pairing gives, and the lifetime round
    pay covers it (the free seat's isn't checked); a concession rewritten as a loss.
  - A `stamp=` changed too, which reads as a sitting paid before a re-rate: par, packs, Gus and seats aren't compared.
  - `capsulemet` and `capsulerunmet` rewritten alike; a live duel turned back into its seat card.
  Only a save that had a sitting open under v0.3.0 or earlier (or a copy of one) has such lines. Dropping every unsigned sitting
  would close all of these and cost an honest player the one they left open, against "old saves must load". **Decided (owner,
  2026-12-30): they keep loading.**
- **Choices the spec left open.** The lap: Fisher-Yates over the usable pools (rated, not disabled) by
  `SeedRng(Hash.Mix(Hash.Mix(salt, Capsules.Salt, StableHash(box)), lap, 0x1A9))`; a draw takes the first pool of that
  order not drawn this lap and not on the shelf. Stars: `1 + 5 × (usable pools rated below) / usable`, 1-5. `Chance`:
  `TossCall.P` of your pool's splits at `Par` against the seat's, under the level's toss and the vault's
  `SecondEdge`. Pairing ties: `Hash.Mix(run.Seed, round, 0x5EA7)` (no `Replays`, so a draw keeps the seat). Gus: the
  highest-rated usable pool, not yours, with `Chance >= gus-floor`, else the weakest; fixed at `Start`. Characters: the
  `seats:` list shuffled by the run's seed, the first five; Gus's round is `host:`.
- **Added public members:** `Capsules.Level(int)`, `LineKeys` (r1-r7, h1-h4), `SeatMoments`, `LineKeysPresent`,
  `SeatLineCharacters`; `CapsulePlay.Usable`, `LapOrder`, `Offset`, `Centre`, `LiveToken`, `SeedOf`, `StampOf`,
  `StampChanged` (the stamp warning is the screen's to show: the Log line has no field for it), `AutoBuildAllowed`
  (`AutoBuild` itself always builds the par deck; the editor asks this before offering it); `CapsuleState.ActiveValid`,
  `Cap`, `DeckFromPile`.
- **`Capsules.Parse` problems added:** `ships yes` with a mix that doesn't add up to `rule packs`; a vault whose box
  or mix differs from the box line; fewer seats than rounds; the host also seated; level 0 without Auto-build; a
  `level:` line with a field given twice or missing (the level is then not taken).
- **The cover:** `gus-back-room`, 5,000, `needs: capsule-level 4`, the last block of `covers.txt` (the five older
  premium covers keep their places; the drawer sorts by price). A cover already owned stays listed and wearable
  whatever the level reads. No stamp, trigger or accomplishment counts covers, so no existing goal changed.
- **The mode's number is saved nowhere** (the Scorebook writes modes by name), so `Capsule` last is a rule kept, not a
  save need; `WeekendTest` now pins `Road == 9`, `Weekend == 10`, `Capsule` last.
- **A capsule day past eight duels (§8's unread point, now measured by a `--calendar-test` row):** duels 1-7 hold the
  day; the eighth releases it and the day turns; a ninth is the next day's first and takes that day.
- **Not changed, on purpose:** New Game+ with a capsule duel live leaves the token for the next settle point;
  `RoadPlay.Blocked` does not look at a live capsule duel (U1's settle point).
- **`CapsuleState.MaxLevel = 4`:** a saved `LevelOpen` above it is read as 4 (the test pass's one finding: a
  hand-edited `capsule 1 99 0` line opened the level-4 cover's `needs:` rule; it could never start a tape above 4).
- **Review and test pass (2026-12-05).** One Code Reviewer pass: 9 findings, 7 fixed (the seat reroll by forfeit and
  re-pay, the empty seat when a vault is gone, laps repeating after a re-rate, the guard row that could not fail, a
  forfeit dropping a live duel, hand-edited sittings, `level:` fields), 2 left (the frame question below; the
  fixture is written by today's code). One independent test pass: 369 of its own checks, 259 hand-edited saves with no
  throw, the owner's real save (a copy) re-saved the same by this build and by the build at `257e264`, all 65 break
  names and 16 source mutations caught; it found the `LevelOpen` cap above and one test that crashed instead of
  failing (fixed).
- **For U1/U3:** `Uni/DuelController.AlbumCheck.cs:2127` pins 13 covers and needs 14; `FinishCapsuleDuel` passes
  `Capsules` to `BeginDuel`; a forfeit's returned result is counted as left, like `SettleCapsuleLive`'s.
- **Open, for the owner (review finding 8):** a frame stores the box and the level, so it shows the box's newest 5-0
  at that level; a later 5-0 there changes the list a paid frame shows. The other reading (a frame keeps the list it
  was bought for) needs the frame to save its own list. Default: as built.

### 3.5 Harness flags (T1 registers them all)

| Flag | Stage | What it does and prints |
|---|---|---|
| `--capsule-test` | T1, T4 | Unit rows, each able to fail: the sealed builder's rules on hand-made piles; the gate; vault parse/write round trip and every loader rule; then (T4) pairing, the offset, Gus's deck, levels, the free seat, frames, save and load, a draw, a live duel settled, a forfeit |
| `--capsule-vault <box> [--pools 48] [--seed N] [--write]` | T2 | Opens packs with `PackCatalog.Open` under `SeedRng`-derived seeds, builds with `BuildSealed`, applies the gate, stops at `--pools` passing pools. Prints one line a pool, the rejects, the mean Main-Deck Jaccard and the box's pass or flag (rejects ≤ 15%, Jaccard ≤ 0.20; the limit was 2% until owner decision 6, §9). `--write`: the vault file with no `elo` lines. The same arguments give the same bytes |
| `--capsule-rate <box> [--per-pair 6] [--seed N] [--threads T] [--out <csv>] [--write]` | T2 | Every pair plays `--per-pair` duels (half with each side first), both seats `new Personality { Skill = 1.0 }` with the planner and no playbook, `runner.Run(6000)`, in **one flat parallel batch** (no rounds). One CSV row a duel (`a,b,game,seed,aFirst,winner,raw,turns,prompts,error,ms`), appended as it goes; a rerun with the same `--out` skips the rows already there. Then the fit (§3.6) and the box's table against §6's gates. `--write`: the `elo` and `rated:` lines |
| `--capsule-audit <box or folder> [--games 500]` | T3 | Neutral skilled seats over the decks: idle Main Phase turns (new finding: a no-tribute monster in hand, a free zone, nothing played that turn), missed lethal (the existing finding, Har/BlunderAudit.cs:118), and the random-pilot check (each deck skilled against `RandomDuelist` with the same deck, 40 duels) |
| `--capsule-sim <box> --level N [--runs 500] [--gap E] [--duels]` | T5 | Whole capsules through `CapsulePlay` with an Auto-build pilot: mean wins, 5-0 and 4-1+ rates, seat repeats. Elo-model by default; `--duels` plays them (`--runs 50`) |
| `--capsule-check [--seeds 10000]` | T4 | No duels: the same salt gives the same shelf and seats; laps never repeat a pool; paying, forfeiting, saving and loading never change a shelf; every `ships yes` box loads and is `Playable`; a warning when the core or CardScripts commit differs from `rated:` |
| `--arbitrage --only Capsule` | T5 | Loops C1-C10 (§5) |

Long runs go from their own harness copy (`dotnet build src/Ygo.Harness -c Release -o build/bin/capsule-<name>`) and
write under `build/capsule/`.

**Fixed at T3, as built (2026-12-05)** — `Har/CapsuleAudit.cs`, the idle finding in `Har/BlunderAudit.cs`:

- **The flag:** `--capsule-audit <box | folder of .ydk> [--games 500] [--pilot-games 40] [--seed 1] [--threads T]
  [--out <csv>] [--vault <path>] [--examples 5]`, and `--capsule-audit --self-test [--break name,...]` (49 rows, 36
  break names). A box reads its vault as `--capsule-rate` does. Exit 0 every gate passes, 1 a gate is flagged or duels
  are missing, 2 usage or refused input. Default `--out`: `build/capsule/<box>/audit-seed<N>.csv`; the full idle list
  goes beside it as `audit-seed<N>.idle.txt`.
- **Two kinds of duel in one flat batch.** Audit duels: two different decks, both seats T2's skilled seat; the decks
  come from seeded shuffles of all decks, so each deck sits 20-21 times in 500 duels. Random-pilot duels: deck i
  skilled against `RandomDuelist` on the same deck i, exactly half with the skilled seat first. Decks, seeds and who
  goes first are pure functions of (seed, kind, deck, game).
- **The idle-turn rule.** A turn is *counted* when its turn player answered a Main Phase `IdlePrompt` (a skipped turn or
  a duel over before the Main Phase is neither idle nor counted). A counted turn is *idle* when (a) at some
  `IdlePrompt` of the turn the core's own `Summonable` or `MonsterSettable` list held a hand monster of printed Level 4
  or lower, and (b) the turn player made no play: no Normal or Special Summon, Set, position change, chosen activation
  (Idle or Battle prompt, a non-forced chain prompt, a yes to an effect prompt that then chains that card) or attack.
  A play needs the player's answer and the core's confirming message; a rejected answer is not a play. Legality is the
  core's (full zones, summon locks, the once-a-turn summon), never re-derived. *Held-summon* turns (the offer was there,
  something else was played, no monster was Normal Summoned or Set) are printed as information, with no gate.
- **Known imprecision:** printed Level, not current; an optional trigger picked from a forced chain list is not seen as
  a play (the prompt does not mark it); over replays with the old `Spy`, answers made only on a retry are not seen.
- **Gates:** idle turns <= 5% of counted turns; missed lethal in <= 1% of audit duels; >= 90% pilot wins (a draw,
  timeout or error is not a win) for n - floor(n/24) decks (46 of 48); engine errors <= 1% of duels. Errored audit
  duels are left out of the idle and lethal shares and the report says how many.
- **The CSV** is stamped (box or folder, seed, deck hash, core, CardScripts commit, games, pilot-games), appended a duel
  at a time and resumed like `--capsule-rate`'s; the report is a pure function of its rows.
- **`--audit` is unchanged:** the detector is opt-in (`Watcher.TrackIdle`) and never adds to `Findings`. Its output for
  `--audit --games 60 --seed 1` is the same before and after; note that `--audit` prints groups of equal count in an
  order that depends on thread timing (it always did), so compare sorted lines.

### 3.6 The fit (T2) — `Har/CapsuleFit.cs`

```csharp
public static class CapsuleFit
{
    public sealed class Row { public int A, B; public double Score; public bool AFirst; public int Game; public int Turns; }   // Score: A's, 1 / 0.5 / 0
    public sealed class Rating { public double Elo, Se, HalfA, HalfB, FirstPct, SecondPct, Turns; public int Games; }
    /// <summary>Bradley-Terry maximum likelihood on the Elo scale, mean 1500; Se from the Fisher information; HalfA/HalfB the
    /// same fit over each pair's even and odd games. A draw or an unfinished duel is half a win each. Order-free.</summary>
    public static Rating[] Fit(int decks, IReadOnlyList<Row> rows);
}
```

`Har/PeakRating.Estimate` (PeakRating.cs:205) stays as it is: it rates one deck against fixed opponents.
`build/capsule-pilot/analyse.py` has a working fit of the same kind to check against.

**Fixed at T2 (2026-12-05, as built):**
- `CapsuleFit.Row` also has `public int Turns;` (the spec's `Rating.Turns` had nothing to read); `Turns <= 0` means no
  turn count (an errored duel). `CapsuleFit.Version = "bt-1"`. An overload `Fit(decks, rows, out bool converged)`;
  the rater flags a box whose fit did not converge.
- One fixed regulariser, `RegulariserGames = 0.25`: a quarter of a drawn game against a 1500 deck, so a deck that won
  or lost everything stays finite. It moves a 300-game deck by under 0.25 Elo. `Se` is from the full information
  matrix under the mean-1500 constraint; it comes out 4-9% under `analyse.py`'s diagonal-only figure. The Elo agrees
  with `analyse.py` within 0.5 on the pilot's three CSVs **(measured)**.
- **Both flags** take `--vault <path>` (default `campaign/capsule-vault/<box>.txt`) and `--date YYYY-MM-DD` (default
  today; the only clock input, so the same arguments and date give the same bytes). A flagged box is never written to
  the default path, only to a `--vault` path. `--capsule-vault --write` refuses a target that already has `rated:` or
  `elo` lines without `--force`. Exit codes: 0 pass, 1 flagged, 2 bad arguments or refused input.
- `--capsule-vault`: default `--seed` is the digits of the box id (c2002: 2002); `--pools` is 2 or more; the Jaccard
  is the multiset one (sum of min copies over sum of max). Study mode: `--piles <dir> --builder sealed|plain|both`
  builds given piles (12 lines `<SET> <id>@<Rarity> ...` a file) instead of opening packs, with no rejects; `both`
  writes the plain builds as pools 0..n-1 and the sealed builds of the same piles as n..2n-1.
- `--capsule-rate`: the first player is `((game + (game >> 1) + flip) & 1) == 0` (A,B,B,A,A,B), `flip` a hash bit of
  (seed, a, b), so an even `--per-pair` is half each way and no half of a pair has one side first throughout. The duel
  seed is `Hash.Mix` over (seed, a, b, game), 30 bits. The CSV's first line is a stamp, `# capsule-rate box <box> seed
  <N> decks <hash of the pack and deck lines> core <v> scripts <commit>`; a resume under another box, seed, deck list,
  core or CardScripts commit is refused. An unterminated last row is dropped and replayed; any other bad row is
  refused. `--retry-errors` replays rows with `error=1`. Errored duels are left out of every turn number. With
  `--per-pair` under 2 the halves are not judged and `--write` is refused. `--write` needs every duel in the CSV.
  Default `--out`: `build/capsule/<box>/rate-seed<N>.csv`.
- `--capsule-rate --fit <csv>` fits any per-duel CSV with `a`, `b`, `winner` columns (the pilot's included);
  `--capsule-rate --self-test [--break <name,...>]` is T2's test (45 rows, 22 break names), reached through T2's own
  file so `Program.cs` and `CapsuleTest.cs` stayed closed.

### 3.7 The clock and the Scorebook (T4, U1) — decided (owner, 2026-12-05): "count like the Road"

The capsule does what the Road does today, through the same calls. Nothing new is invented.

**How the Road does it (read from the code).** `FinishRoadDuel` (Uni/DuelController.Road.cs:131) records the result
with `RoadPlay.RecordDuel`, then calls `_campaign.CountCareer(_stats, CareerContext(CareerMode.Road, null, opponent,
loaner: true, deck: ...), dayEvent: CalendarEvents.Road)` and saves. `CountCareer` (Uni/CampaignState.Career.cs:81)
calls `Calendar.Count(end, dayEvent)` (Camp/GameCalendar.cs:321: the day's and week's duel counts, and the event's
time), then `Accomplishments.AfterDuel` (Camp/Accomplishments.cs:584), then `TurnIfDue`. A duel settled as left
(`SettleRoadLive`, Uni/CampaignState.Road.cs:44) is counted with `End = DuelEnd.Left` and no `dayEvent`: a loss in the
record, no time, no pay. `calendar.txt` has `event: road-run | road | day`; `CalendarEvents.InProgress` answers "a run
is active" (Camp/CalendarEvents.cs:81).

**The capsule's version.**

| Piece | Where | What |
|---|---|---|
| The Scorebook mode | `Camp/Accomplishments.cs:12` | `CareerMode.Capsule`, **added last** (after `Weekend`). `mode:capsule` becomes valid in `accomplishments.txt`; its header's mode list gains `capsule`. No accomplishment is added or changed by this build |
| The event id | `Camp/CalendarEvents.cs` | `public const string Capsule = "capsule";` and in `InProgress`: `case Capsule when colon < 0: return profile.Capsule.Active != null;` |
| The target | `Camp/CalendarSchedule.cs:270` (`TargetName`) | `case CalendarEvents.Capsule when colon < 0: return "Gus's Time Capsule";` and `capsule` added to the target list in `calendar.txt`'s header |
| The data | `campaign/calendar.txt` | `event: capsule | capsule | day` (no weekdays, no slots) |
| A finished duel | `Uni/DuelController.Capsule.cs`, `FinishCapsuleDuel` | After `RecordCapsule(winner)` returned `Recorded == true`: `_campaign.CountCareer(_stats, CareerContext(CareerMode.Capsule, null, seat.Opponent.Id, loaner: true, deck: "Capsule " + box), dayEvent: CalendarEvents.Capsule)`, then `Save`. `Recorded == false` returns before the count |
| A duel left | `Uni/CampaignState.Capsule.cs`, `SettleCapsuleLive` | `CountCareer(null, new DuelContext { Mode = CareerMode.Capsule, End = DuelEnd.Left, Winner = 1, Opponent = ..., Loaner = true, DeckName = "Capsule " + box }, queueScenes: true)`: no `dayEvent` |
| The stats watcher | `Uni/DuelController.cs:2492` | `WatchCareer` on for a capsule duel, as for the Road |
| The cost line | the seat card | `_state.CostText(CalendarEvents.Capsule)`, as the Road's at Uni/CampaignScreen.cs:3482; the day's turn is said under the result (`_campaign.TurnLine`), as the Road's |

**The context, fixed:** `Reward` is always **null** (so repeat pay is never computed: Accomplishments.cs:666);
`Loaner` is **true** (a pile is not your collection: `own` accomplishments are not met, and the duel counts in
`loanerduels`, as a Road rental does); `DeckName` is `"Capsule <box id>"`, one row a box in the Scorebook's deck table,
not one a pile; `MainDeck` is the list you played; `Tag` false; `BigEvent` false.

**What a capsule duel therefore reaches**, all through existing code: the Scorebook's totals (duels, wins, losses,
draws, conceded, left, plays, the card table, bests, the streak), first-time pay for an in-duel accomplishment
(`accomplish.duel`, once a save each), career tiers (`accomplish.career`, once each), the day's and week's challenges
(`accomplish.day`, `accomplish.week`, under `daily-min`, `weekly-min` and `week-cap`), and whatever those grant besides
DP (tokens, titles, posters, an Album cover, a scene: `reward:` in `accomplishments.txt`). It reaches **no** repeat pay
(`accomplish.repeat`), no duel pay, no EXP, no win counts against characters and no card.

**The day.** As a Road run:
- Nothing is spent by paying, opening packs or building. The first counted capsule duel of a day spends the rest of
  that day ("Takes the whole day" / "Takes the rest of today"), and the event then holds the day while the capsule is
  active and has had fewer than `event-duels` (8) duels that day. A draw's replay is another counted duel.
- A conceded duel and a duel left are not counted by the calendar (`GameCalendar.Counts`): no time, no day's duel.
- **Left between rounds:** the capsule waits, and while it holds the day the day waits on it (other duels can still be
  played; the cost line says "today waits on Gus's Time Capsule"). Close up asks first, with the Road's plain question
  (`Resumes` stays true). **Resumed on a later day,** its next counted duel is that day's first for the event and
  spends the rest of that day too. A capsule played over three sittings costs three days.
- Finishing or forfeiting ends the hold; the day then turns at the next `TurnIfDue` if its time is spent.
- No weekday gate and no slot gate: `StartBlocked` and `SlotBlocked` are null for it.

**Tests that pin the lists this changes (T4 updates each in the same push):** Har/CalendarTest.cs:237-243 (the nine
events, now ten); Har/WeekendTest.cs:2013-2014 (`CareerMode.Weekend` is last: it becomes "`Capsule` is last, `Weekend`
second to last"; read why it wants the order before changing it); Har/DaytimeTest.cs:684-692 (the event and mode
pairs); Har/CareerTest.cs:1153 and :1176 (the Road's rows get capsule twins); the header of
`campaign/accomplishments.txt`. **U1 updates** Har/CalendarTest.cs:1296-1318, the source scan of the result branches:
"the nine result branches" become ten, the capsule's passing `CalendarEvents.Capsule`, its settle path passing none,
and its `Recorded == false` path returning before the count. That scan also holds that `Calendar?.Count(` appears only
in `AfterDuel` and `CountCareer`: the capsule adds no third place.

## 4. Interfaces: Unity

### 4.1 `Uni/CampaignState.Capsule.cs` (U1)

```csharp
public Capsules Capsules { get; private set; } = Capsules.Empty;      // loaded right after the Road (LoadCapsules)
public bool CapsuleOpen { get; }   public bool CapsuleDue { get; }
public const string CapsuleYourDeck = "capsule:you", CapsuleSeatDeck = "capsule:seat";
public static bool IsCapsuleDeck(string name);                         // either name above
public Deck? CapsuleDeck(string name);                                 // yours from the save; the seat's from CapsulePlay.Next
public CapsuleDuelResult? RecordCapsule(int winner);                   // CapsulePlay.RecordDuel; the caller saves
public CapsuleDuelResult? CapsuleSettled;                              // a live duel settled at load, for the screen
public bool SettleCapsuleLive();                                       // beside SettleRoadLive: a loss, counted once as left (3.7), the hub's notice
public Capsules DebugSwapCapsules(Capsules data);                      // for checks (Capsules.Empty proves a shut mode changes nothing)
```

### 4.2 `Uni/DuelController.Capsule.cs` (U1), the Road's shape (`DuelController.Road.cs`)

`InitCapsule()`, `StartCapsuleDuel()`, `TakeCapsuleDuel()`, `FinishCapsuleDuel()`, `CapsuleRematch()`,
`CapsuleControllerBack()`. `StartCapsuleDuel` calls `BeginDuel`, saves, then the toss (`FirstPlayer`, or `CoinToss`).
`FinishCapsuleDuel` calls `RecordCapsule`, then `CountCareer` (§3.7), `Save`, the result panel and the capsule's own
scenes; it never calls `CampaignState.AfterDuel`, `Unlocks.AfterDuel` or any pay path.

The edits in `Uni/DuelController.cs`, one for each place the Road is special-cased today:

| Where (today's line) | Road | Capsule |
|---|---|---|
| `LoadDeck` (2125) | `Alley.IsAlleyDeck` branch | add `if (CampaignState.IsCapsuleDeck(d)) return _campaign.CapsuleDeck(d) ?? new Deck { Name = d };` |
| `TakeRoadDuel()` (2061) | sets `_roadDuel` | `TakeCapsuleDuel()` beside it |
| opponent (2182), music (2199), title (2358) | `_roadDuel` | `_capsuleDuel` the same way |
| `owner` (2220) | null on the Road | null in a capsule too: pile copies are not `Profile.Collection` copies |
| `WatchCareer` (2492) | on for the Road | on for a capsule too (owner decision 1, §3.7) |
| `RecordSeen`'s mode (6556) | "the road" | **skipped**: a capsule duel records no seen cards (it would write `seen.txt` in the deck library's folder and put vault piles in the editor's "seen in duels" list) |
| the quit warning, `_menu.QuitLoses` (583) | reads `Profile.LiveDuel` only | also true while `Profile.Capsule.Live` is set: quitting mid-round says the round is lost |
| result dispatch (6588) | `if (FinishRoadDuel()) return;` | `if (FinishCapsuleDuel()) return;` before every other branch |

### 4.3 Screens

- **`Uni/CampaignScreen.Capsule.cs` (U1):** `OpenCapsule(string? notice = null)`, `HideCapsule()`, `CapsuleShown`,
  `CapsuleBack()`, `event Action CapsuleDuelStart`, `event Action<List<string>, Dictionary<string, string>, Action>
  CapsuleStory`, `event Action CapsuleEditDeck`, `CapsuleResultPending(...)`, `OpenCapsuleResult(...)`. Views: the boxes;
  a box's shelf of three labels (year, sets, 4/4/4, stars, entry, Gus's note, the "stars describe the pile, not your
  odds" line, and everything rule 2 of the capsule spec lists before paying, with its last item reworded for owner decision 1: the
  capsule itself pays no DP, cards or tokens, and its duels count for the Scorebook and the day like any duel); the pay confirm; the seat card (regular,
  stars for an Auto-build deck, the day's cost line, Rebuild, Duel, Leave the capsule); the round result; the end card; the Log.
  The way in is one button on the campaign screen, shown when `CapsuleOpen` (owner decision 2).
- **`Uni/CampaignScreen.CapsulePacks.cs` (U1):** the display-only pack replay. It draws the pulls with the existing
  card view from `CapsuleRun.Packs`; it must not call `Profile.OpenPack`, the shop's reveal or anything that shows a
  value, a sell price, a "new" mark or the pull-rate fanfare. One pack per press, "Open all" allowed; `RevealPack` then
  `Save` after each.
- **`Uni/DeckEditor.Capsule.cs` (U2):**
  `public void OpenCapsule(Deck deck, Collection pile, Func<Deck> autoBuild, bool autoBuildAllowed, Action<Deck> save, Action closed)`.
  The editor over `pile` as `OwnedCards` (the loaner pattern, Camp/DeckAccess.cs:80) with: no ban list (`Banlist.None`),
  no release filter, no Ban Passes, no recipes, no wishlist writes, no Find packs or Find trader, no versions menu, no
  rename, Save as or Delete. **Every write goes to `save`, never to `DeckLibrary`:** the editor writes the library at
  `DeckEditor.cs:2186`, `:2226`, `:2246` and `DeckEditor.Names.cs:324` today; in capsule mode none of them may run. This
  is the riskiest Unity part (the editor is ~9,800 lines). If closing every path proves unsafe, the fallback is a small
  builder screen of its own over the same `CapsulePlay` calls; say so before building it.
- **`Uni/CampaignScreen.CapsuleWall.cs` (U3):** the corkboard (pins: the list in the card view, ink only), the frame
  purchase, the trim showing the level.

### 4.4 Controller

Built for the Highlight style from the start (JAK-74..76): every button is a `ClickTargets` item so `PadFocus` frames
it; every list of choices (boxes, levels) goes through `Picker.Open`; panels trap the frame and give it back to the
item that opened them; the pad's back button is `CapsuleControllerBack()`. The shelf's three labels are one row; the
pack replay is A to open, Y for "Open all"; the capsule editor inherits C3's editor handling. U3 adds `-padcheck` rows
for the shelf, the seat card and the wall. Cursor style needs nothing extra.

### 4.5 App check

`-capsulecheck <folder> -mods <fresh empty folder> -mute` (`Uni/DuelController.CapsuleCheck.cs`, the form of
`-roadcheck`): rows for the app checks in the capsule spec's section 6, on a dev vault the check writes into its own
`-mods` folder (flat-colour cards: no pictures), each row able to fail.

## 5. The rules that must hold, as checks

| Rule | Check (where) | How it can fail |
|---|---|---|
| CPUs at skill 1.0, neutral knobs | `--capsule-test`: `CapsulePlay.Opponent` over every roster character gives Skill 1.0 and four knobs 0.5, name and lines kept. `-capsulecheck`: the seat in a real duel has them | A character's knob or skill leaks through |
| The capsule's own code never pays (decision 1 reworded this rule) | `--arbitrage --only Capsule`, loops C1-C9, which drive `CapsulePlay` alone: `Dp` moves only by −entry or −frame; `DpEarned` unchanged and with no `capsule.*` key; `Tokens`, `Exp`, `Wins`, `Losses`, `MatchWins`, `LibraryWins`, `DuelsPlayed`, loss streaks, the Scorebook and the calendar all unchanged | Any of them changes |
| What may pay for a capsule duel: only the calendar's challenges and the Scorebook's accomplishments, through their existing paths | Loop C10, which adds the count as the app does it (`GameCalendar.Count` then `Accomplishments.AfterDuel`, the driver `CalendarTest.Challenges` already used by Har/Arbitrage.Weekend.cs:182): after every step `DpEarned` differs only under `accomplish.duel`, `accomplish.career`, `accomplish.day`, `accomplish.week`; `accomplish.repeat` never moves; still no `Exp`, `Wins`, `Losses`, `MatchWins`, `LibraryWins`, `DuelsPlayed` or collection change | Another key moves, or repeat pay appears |
| The free seat can't farm the count | C10a: 200 free-seat capsules with full stats from 0 DP: the free seat stops being offered the moment `Dp >= 700`; challenge pay in any in-game week ≤ `week-cap`; first-time and tier pay never exceed the save-wide totals `Arbitrage.Career` already bounds; `accomplish.repeat` is 0 | Pay keeps coming while the seat stays free, or a week pays over its cap |
| A paid capsule can't out-earn its entry for long | C10b: from a save whose first-time and tier pay are used up, 28 in-game days of paid level-0 capsules: DP falls every week (entries ≥ 700 a capsule against at most `week-cap` 1,500 a week) | DP rises over any whole week |
| No duel is counted twice | C10c: a result recorded twice (the second `RecordDuel` returns `Recorded == false`) counts once; a duel left, then settled at load and again at the screen's opening, counts one loss as left; a forfeit counts nothing; save and load between record and count is impossible by construction (record, count, save in one call) and the scan in Har/CalendarTest.cs holds the order | The Scorebook's `duels` or the day's count moves by 2, or a forfeit moves either |
| The same, in source | SourceGuard (in `Har/LedgerCheck.cs`, beside the Road's at :949) over `Camp/Capsule*.cs` and the Unity capsule files: none of `.Earn(`, `PayDuel`, `AddExp`, `AddWin`, `AfterDuel(`, `Calendar.Count`, `Calendar?.Count`, `TurnIfDue`, `NoteResult`, `CheckSets`, `OpenPack`, `AddPulled`, `GiveKeepsake`, `Tokens`/`Exp` writes, `LiveDuel =` (the capsule's own token is `Live`), `HoldStake`, `_library.Save`, `RecordSeen`; and the Road guard's collection rule (any `Collection` mention, Har/LedgerCheck.cs:~975) with the allowed sites named in the guard (corrected at T5 against the code as built: `CapsulePlay` reads the save's salt in three methods and `CapsuleVault.cs`, which the `Capsule*.cs` pattern also covers, reads the copy limit): reading `Collection.Salt` and the constant `Collection.DeckCopies` anywhere in those files, the `Collection` type only in `CapsuleRun.Pile` in `Camp/Capsule.cs`, and `DeckEditor.OpenCapsule`'s `pile` argument; `.Spend(` only with the two capsule kinds. `CountCareer(` is allowed in exactly two places, named in the guard: `FinishCapsuleDuel` (with `CalendarEvents.Capsule`) and `SettleCapsuleLive` (without); nowhere in `Camp/`. A probe file proves each pattern is caught | A forbidden call is added, or a third count |
| No pulled card reaches the collection | C-loops: `Profile.Collection` (count, ids, `NextId`) identical before and after every step; the deck library folder gains no file | A pile card is added, or a `.ydk` is written |
| No payment shows a different pile | `--capsule-check` and loop C2/C4: the shelf's three pools are identical before `Start`, after `Start`, after `Forfeit`, after save and load, and after a second payment of the same capsule; only a finished capsule changes its slot | The shelf changes on pay or forfeit |
| `--arbitrage` at 0 DP-positive | The full `--arbitrage` run (the Scorebook's and the calendar's own sources stay bounded by their own loops, `--only Career` and `--only Calendar`, which must still pass), with C9's 1-3 action search over: start (each level), win, lose, draw, forfeit, frame, New Game+, save and load, a live duel settled, an alley stake held and settled | DP rises on any sequence |
| The ledger | LedgerCheck: `capsule.entry` and `capsule.frame` in `wantSinks` and hit by the mix; `Ledger.Net == Dp − start` after every step and across saves | A DP move outside `Spend` |
| The save invariant | Over whole capsules at every level and result sequence (not C7: New Game+ itself rewrites match wins, loss streaks and the cycle, so C7 checks only that it changes no `capsule*` line and no DP): with `CapsulePlay` alone, the save text before and after differs only in `capsule*` lines, `dp`, `spent capsule.*`, `seen` lines and saved voice counts. With the count (C10) it may differ besides only in the Scorebook's lines (`career*`, `acc`, `title`, `accday`, `accweek`), the calendar's (`calendar*`), `earned accomplish.*`, `tokens`, and what an accomplishment's `reward:` grants (a poster, an Album cover, a queued scene) | Any other line changes |
| Old saves load | `--capsule-test` and `--campaign-test`: a save with no capsule lines loads to defaults and re-saves byte-identical; a text fixture T4 adds, `Har/fixtures/capsule/save-257e264.txt` (named at T4 for the commit it starts from; a save with no capsule line, which the harness built at `257e264` also re-saves byte-identical), loads and re-saves byte-identical (`Har/fixtures` holds no save today); a truncated `capsulerun` block is dropped and re-saves stably | A load throws or a re-save differs |
| The free seat creates nothing | C5: at 699 DP a free seat changes no DP and creates nothing sellable; at 700 it is not offered; with an alley stake held it is not offered | Anything of value comes out |

The loops (Economy pass section 7, renumbered): **C1** each level × each result sequence of five; **C2** forfeit at
every step, then re-pay; **C3** quit and reload mid-duel (a loss, no second charge, no reroll); **C4** save and load after
every step; **C5** the free seat; **C6** frames and re-frames; **C7** New Game+ mid-capsule; **C8** an alley stake held
across a capsule; **C9** the action search; **C10** the count (a-c above), the only loop that calls the calendar and the
Scorebook.

**Fixed at T5, as built (2026-12-05; the code wins over the table above where they differ):**
- **Where it lives.** `Har/Arbitrage.Capsule.cs` (the loops; `--arbitrage --only Capsule`, and in the full run),
  `Har/LedgerCheck.cs` (`CapsuleGuard` beside `RoadGuard`, and the step-by-step ledger proof; both run inside
  `--campaign-test`), `Har/CapsuleSim.cs`. Every loop runs on the fixture vault (`CapsuleCheck.FixtureData`, box c2002).
- **Loops added to the list:** **C0** proves the step guard itself catches eight kinds of sabotage; **C0b** pins the
  owner's prices as read from `capsules.txt` (entry 700, step 200, frame 2,500, free below 700). The loops compute each
  expected price from the rules, never from `CapsulePlay.Entry` or `FreeSeat`.
- **The step guard** snapshots DP, both ledger books, tokens, EXP, the record, every copy's id and card code, `NextId`,
  seen, wishlist, covers, posters, titles, the scene queue, voice counts, the Scorebook, the calendar and a capsule
  signature, with one allowance a step kind (capsule, New Game+, stake, reload). The save-text invariant runs in C1-C6;
  C8 and C9 compare against a control run of the same New Game+, save and stake steps without the capsule actions.
- **C9** is every sequence of 1-3 of 24 actions from 7 start states (a rich save, 699 DP, mid-capsule, a pinned 5-0,
  WWWW and WWWL at the seat of level 0, two pins with a frame on the lower). Its line prints how many actions were
  refused or changed nothing (about two thirds: most actions are not legal in most states).
- **C10b as written above does not hold for one case, and the check says so.** One capsule a day: DP falls every week
  (measured: −3,400 to −3,700 a week). But one 700 DP capsule kept open a week by draw replays (each replay is a
  counted duel at no fee) earned 900 DP of challenge pay that week: **+200**. It stays inside `week-cap` and under what
  the same results earn as free duels, which is all the stretched row asserts. See §8.
- **Break names:** `--arbitrage --only Capsule --capsule-break <name,...>` (or the environment variable
  `CAPSULE_BREAK`), read inside `CapsuleLoops` so `Program.cs` stayed closed; the names are `Arbitrage.Breaks`. The flag
  needs a value: `Program.cs` takes unknown arguments as deck paths.
- **`CapsuleGuard`** scans `Camp/Capsule*.cs` (four files today, `CapsuleVault.cs` included) and the Unity files in
  the one array at its top (`CampaignState.Capsule.cs`, `CampaignScreen.Capsule.cs`, `CampaignScreen.CapsulePacks.cs`,
  `CampaignScreen.CapsuleWall.cs`, `DuelController.Capsule.cs`, `DeckEditor.Capsule.cs`; a listed file not there yet is
  skipped and counted: **U1 adds a path there only for a file not on the list**). Beyond the row above it also scans
  the holes of interpolated strings, forbids a write to `Collection.Salt`, and holds `CountCareer(` to exactly one call
  in `FinishCapsuleDuel` (passing `CalendarEvents.Capsule`, no other event, no `?`) and exactly one in
  `SettleCapsuleLive` (no event). Its probe has 41 forbidden forms and 13 near misses.
- **`--capsule-sim`** also takes `--seed S`, `--vault <path>`, `--rating-error` (each pool's true Elo drawn from its
  `se`), `--threads T`, `--career K` (K capsules in a row on one save: the repeat metric; the error is then clustered by
  save), `--pick first|best|worst`, and `--capsule-sim --self-test [--break name,...]`. Every seat comes from
  `CapsulePlay.Next` and every result goes through `BeginDuel`/`RecordDuel`; the model's chance must equal
  `CapsuleSeat.Chance` at gap 0 or the run exits 1. With no vault file for the box it runs on the fixture and prints
  `FIXTURE VAULT` at the top and beside the result. Exit codes: 0 ran, 1 an invariant broke, 2 bad arguments or an
  unusable vault. Fixture numbers (they test the machinery, not balance; the fixture's rating SD is 79, not 100):
  level 0 mean 2.99 wins, 9.6% 5-0, 33.8% 4-1 or better (the Level pass: 3.15 / 9.6% / 40%); levels 1-4: 2.89, 2.73,
  2.51, 2.38 (the Level pass: 2.99, 2.79, 2.50, 2.39).
- **Review and test pass (2026-12-05).** One Code Reviewer pass: 10 findings, all fixed (the count rule let two
  counts through; calls hidden in interpolated strings and a salt write passed the guard; only three loops compared the
  save text; prices came from the code under test; C9 could not reach a 5-0, a level opening or a re-frame; the
  stretched row passed while DP rose; tokens unguarded in C10; a helper set the deck directly; scratch outside
  `build/`). One independent test pass on a fresh build: all 25 loop break names and 13 sim break names fail their own
  row; 20 mutations of `CapsulePlay.cs` in a scratch copy of the tree were each caught by the guard, a loop or
  `--capsule-test`. It found two gaps, both fixed afterwards by the architect and shown to fail the same way (so that
  last step was not independent): a direct `Dp` write inside an interpolated string passed every scan (the guard now has
  a Dp-write rule, in holes too), and a loop that threw on an engine bug ended the run with a crash (now a FAIL line
  and exit 1). Left as they are: `--campaign-test` alone does not catch rule bugs in prices, the free seat, the shelf
  or frames, so capsule changes need `--arbitrage --only Capsule` and `--capsule-test` too; a hand-written vault whose
  `rated:` line does not say `fixture` is reported as measured; the band reading is printed even for a handful of runs;
  under some engine bugs `--capsule-test` crashes instead of failing (T4's file).

## 6. Measuring plan (T6)

**Speed.** Measured: 4.6 CPU seconds a skilled duel in c2002, 6.3 in c2020; `--rate-decks`' loop gave 3,280 duels an
hour with about 4 of 10 cores busy. `--capsule-rate`'s flat batch was guessed at 5,000-6,500 an hour.
**T2's trial run (measured, 2026-12-05): 6,936 duels an hour on c2002** with all 10 cores busy (48 sealed pools, 6 a
pair, 6,768 duels in 58.5 minutes); the gain study's 6,768 c2002 duels ran at 6,300 an hour. **c2020 ran at 3,517 an
hour** (4,416 duels, 24 decks, 75 minutes; measured). Plan on 6,300-6,900 for c2002 and about 3,500 for the Link era;
the boxes between are not measured. The same 1,128 c2002 duels at 10 threads (twice) and at 4 threads gave identical
rows **(measured)**: load did not change play there; not checked for later eras. The trial's table and the builder's
gain are in [CAPSULE-T2-RUNS-2026-12-05.md](CAPSULE-T2-RUNS-2026-12-05.md).

| Per box | Duels | Hours (guess from measured CPU time) |
|---|---|---|
| `--capsule-vault --write` (48 pools, no duels) | 0 | minutes |
| `--capsule-rate` (48 decks, 6 a pair) | 6,768 (282 a deck; fit error 22.2 **(measured)**) | 1.0 for c2002, 1.9 for c2020 at its measured speed; between them a guess |
| `--capsule-audit` (500 audit duels, 48 × 40 random-pilot duels) | 2,420 | 0.19 for c2002, 0.78 for c2020 **(measured at T3)**; c2020 was 0.39 but for one duel that took 39 minutes |
| `--capsule-sim --duels --runs 50` (once the rest passes) | ~250 | 0.1 |
| **A box** | | **1.5-2.5** (the capsule spec guessed 2.5-3) |

Eight boxes: **12-20 hours** (the rating alone is 1 hour for c2002 and 1.9 for c2020); each failed box adds a spare's 1.5-2.5. The sealed builder's gain study and the best-of-K
gap (capsule spec section 7) are about 2 hours each, once, on c2002.

**Order.** c2002 first (the pilot's piles are a cross-check: the plain builder's 24 are in `build/capsule-pilot/`), then
c2020 (the riskiest; a failure there is known early), then c2004, c2007, c2008, c2010, c2012, c2017. Stop adding spares
once six boxes pass; four is the floor to launch.

**A box passes** on the capsule spec's section 6 list (its generator limit is now rejects ≤ 15%, owner decision 6),
with two readings fixed by the pilot: the halves test is on the
fit's `halves` (even and odd games of each pair), not on online Elo; and "errors" and "timeouts" are counted apart (a
timeout is `raw == -1` with no exception).

**Keeping runs from breaking each other.**
- One measuring run at a time on the machine, and no Unity build or other study beside it (§7, wall-clock).
- Each run from its own harness copy: `dotnet build src/Ygo.Harness -c Release -o build/bin/capsule-<box>`; a rebuild
  of the game's harness can't touch it.
- Output under `build/capsule/<box>/`: the per-duel CSV, the log, the vault before `--write`. `--capsule-rate` appends
  and resumes, so a stopped run loses at most the duels in flight.
- `caffeinate -i` around a long run; start it in the background and keep the log.
- Only a passed box's vault is copied to `campaign/capsule-vault/`; `rated:` records the core version and the
  CardScripts commit, and `--capsule-check` warns when they differ from the checkout.
- Determinism check, able to fail: `--capsule-rate <box> --per-pair 1 --seed 1` twice gives identical CSV rows.

**T3's trial audits (measured, 2026-12-05;** [CAPSULE-T3-RUNS-2026-12-05.md](CAPSULE-T3-RUNS-2026-12-05.md)**):** c2002 and
c2020, 48 sealed-2 pools each, pass every audit gate: idle turns 0.1% and 0.7% (limit 5%), missed lethal 0 of 500 in
both, 46 of 48 piles hold the random-pilot check in both (the limit exactly), 0 errors and 0 timeouts in 4,840 duels.

## 7. Traps
- **One duel can take most of an hour.** In c2020's audit one skilled duel (32 turns, 1,008 prompts) ran 39 minutes
  of wall time on its own after the rest had finished **(measured at T3)**. A run that looks hung at its last few
  duels may not be; the CSV resumes if it is stopped.

- **Wall-clock in the CPU.** `TurnPlanner.Combo` stops its search after `SearchBudgetMs = 900` real milliseconds
  (Camp/../AI/TurnPlanner.Combo.cs:31, :87). A run that shares cores with another can play differently. One rating run
  at a time; never start a second study beside it. The pilot's same-seed rows replayed identically twice on an
  otherwise idle machine **(measured, 120 duels)**; under load nobody has checked.
- **`--rate-decks` waits for each round's slowest duel:** about 4 of 10 cores busy **(measured)**. Don't copy its loop.
- **No `bin/` or `obj/` under `src/`** (Unity imports them). Build with `-o build/bin/<name>`.
- **A scratch project that links the harness** needs `Ygo.Harness.dll` as well as `Ygo.Engine.dll`
  (`SqliteCardDatabase` lives in the harness), and `libocgcore.dylib` copied beside its own dll.
- **`Ygo.Engine.AI.DuelContext` and `Ygo.Engine.Campaign.DuelContext`** are two types; name the namespace.
- **LedgerCheck fails on an unlisted `Ledger` key** (Har/LedgerCheck.cs:505): T4 lists both kinds and makes the mix
  reach them in the same push that adds them.
- **`Collection.Add` with a set code** stamps a printing; the pile is added with none.
- **`.ydk` files:** the pilot wrote decks as files only because it was scratch. In the game a capsule deck is never a
  file (capsule spec section 2, Building).
- **MRL and SRL** are one real set under two names; c2002 uses MRL only.
- **zsh** doesn't split `$VAR` holding a command: write the command out.

## 8. What T0 did not settle

- Idle Main Phase turns, the random-pilot check, missed lethal: built at T3 and measured on c2002 and c2020 (both pass; §6). The six boxes between are not measured. Two CPU habits the audit found are open for the owner (T3's runs, section 4).
- The sealed builder's gain, and whether c2017/c2020 Extra Decks play better once only summonable cards are kept (T1, T2).
- Six of the eight boxes, and the 48-pile versions of c2002 and c2020. c2002's long-duel share (4.1-4.5%) is near its 5% limit.
- Whether level 2's toss rule does anything in any box (owner decision 3).
- `--capsule-sim`'s win rates on a real vault; every level number is still the Elo model's.
- Neutral knobs against a character's own (capsule spec decision 1's optional study): not run.
- The human-versus-Auto-build gap, the 60-80 minutes a capsule, and CPU think time as a player feels it (c2020's slowest
  duel took 198 CPU seconds).
- Whether a load on the machine changes CPU play through `TurnPlanner.Combo`'s 900 ms budget on piles with no playbook.
- Whether the deck editor can be closed off safely for capsule mode (§4.3), or needs its own small screen.
- Windows: nothing here ran on the owner's PC.
- **Open, with a default (decision 1's economy):** a new save's first capsules can pay more in first-time
  accomplishments and career tiers than their entry costs. Default: accepted, as on the Road, because that pay is once
  a save and any free circuit duel earns the same. No Economy Designer was asked.
- **Open, with a default:** a capsule deck counts as a loaner in the Scorebook (`Loaner = true`, the Road's rental
  rule), so `own` accomplishments are not met with a pile. The other reading (you built it, so it is yours) is one word.
- **Open, with a default:** taking the day makes a capsule compete with the day's other play; the sink model (62-87k
  over 60 capsules) assumed no such cost and was not rerun. Default: leave the entry prices as decided.
- **Open, for the owner (T5, measured on the fixture):** a capsule stretched by draws can out-earn its entry in a week
  (+200 DP with 48 forced draw replays: 900 of challenge pay against 700). Default: accepted, because the pay is the
  calendar's own, inside `week-cap`, no more than the same duels earn free, and the pilot saw 0 draws in 9,000 duels.
  The smallest rule that closes it: a draw's replay is not counted by the calendar for a capsule.
- **Open, with a default (T5, measured):** the free seat from 0 DP. A fresh save's first free capsule paid 3,250 DP in
  first-time accomplishments and the seat closed at once; with first-time pay used up, 200 capsules moved a save from 0
  to 400 DP (challenge pay 41,700 against 41,300 of entries; never offered at 700 or more; no week over the cap; no
  repeat pay). Default: accepted as grind income (owner, "farming is OK").
- Not read: how `event-duels 8` behaves when one capsule day runs past eight duels (draw replays); it is the Road's
  rule and the Road's tests cover it, but nobody ran a capsule through it.
- This spec's sizes and hours: all guesses.

## 9. Owner decisions (new since the 8 decided ones; recommendation first, and what this spec assumes)

None of the 8 decisions of 2026-11-30 is reopened. The first four below were new at T0; the owner answered three by
form on 2026-12-05 and the fourth was not asked. Decisions 5 and 6 came out of T2's runs the same day.

1. **Does a capsule duel count on the clock and in the Scorebook?** Recommended was neither. **Decided (owner,
   2026-12-05): "Count like the Road"** — the alternative. A capsule takes the day and its duels count in the
   Scorebook, so challenges and accomplishments can pay DP for capsule duels. Built as §3.7; the zero-pay rule is
   reworded in §5; the cost is about 470 lines and 5-6 hours across T4, T5 and U1.
2. **Where the capsule is entered.** **Decided (owner, 2026-12-05): "Campaign button (Recommended)"**: one "Gus's back
   room" button on the campaign screen, beside the Road's, shown once the Library is open.
3. **Level 2's rule.** Not asked; the default stands. **Assumed (2026-12-05):** the toss rule as designed until T6 has
   every box's splits; then, where a box's splits don't repeat across two seeds, Tape 2 becomes a plain step (shift 75,
   `toss random`), a one-line change in `capsules.txt`. T6 brings the numbers back to the owner.
4. **How many boxes to wait for.** **Decided (owner, 2026-12-05): "All that passed (Recommended)"**: launch with every
   box that has passed when U3 is done, four at least; later boxes arrive as data-only updates.

5. **The sealed builder after T2's gain study** (zero gain in c2002 and c2020; 7 Links kept that can't be summoned,
   11 Xyz and Synchros dropped that could). Recommended was to keep `sealed-1` unchanged. **Decided (owner,
   2026-12-05): "Keep it, fix both rules (Recommended)"** on the form's wording: keep the sealed builder and fix the
   Link and Xyz rules now, before any box is measured, so auto-built decks hold only Extra Deck cards they can summon.
   Built as `sealed-2` (§3.1, "Fixed at T2b"), with the single-Tuner Synchro case.
6. **The generator's reject limit** (c2002 rejects 11.1% of piles, 6.8% over 148 piles, all for under 40 playable
   cards). **Decided (owner, 2026-12-05): "Raise the limit to 15% (Recommended)"**: the gate's 40-playable-cards rule
   stays; the reject limit goes from 2% to 15% (`CapsuleVaultGen.MaxRejectShare`).

**Chosen without asking** (say if any is wrong): pairing numbers and levels live in `capsules.txt`, not code; rating is
6 duels a pair (282 a deck) rather than 300 random pairings; a box is shut below 40 usable pools; the capsule's live
line is `capsulelive`; whether a capsule duel is kept as a replay follows what the Road's duels do (U1 reads `ReplayKeeper` and says); a capsule may be
left between rounds to play anything else, and waits.

## 10. Review (2026-12-05)

One independent pass by a Software Architect agent (Opus), read-only, given this spec, the capsule spec and the code
paths. 13 findings; all taken, none rejected. Spot-checked here against the code: the live-duel guards
(Camp/LiveDuels.cs:70, Uni/CampaignState.LiveDuel.cs:30 and :66), the cover counts (Har/AlbumTest.cs:1296), line 6556
being `RecordSeen`'s mode, `TossMode`'s names, `CardUnlocks.StableHash` and the `Run(root, args)` form. The rest was
taken on the reviewer's reading.

| # | Finding | What changed |
|---|---|---|
| 1 | A round left mid-way could be started again in the same session (only the load settled it) | §3.4 "No retried round": three settle points, the `CapsuleBlocked` guard, owners named, two check rows |
| 2 | The level-4 cover breaks `--album-test` and `--arbitrage --only Album` (fixed counts) | T4 owns both edits |
| 3 | Frames were one per box *and level*; the design says one per box, re-framed only higher | `Frames` is box -> level; `Frameable`, `BuyFrame(p, data, box)` |
| 4 | The lines had no interface; `capsuleall` was no trigger; `.profile` keys would be dropped | §3.3 "Words": `line:`, `seatline:`, `arc:`, their readers, `capsuleall` |
| 5 | The source guard's patterns would flag the capsule's own code | The token is `Live`; three named allowed `Collection` sites |
| 6 | T2's generator needed T4's file | T1 writes the `box:` lines and `CapsuleVault.Boxes` |
| 7 | No vault for tests before T6; no old-save fixtures exist | `CapsuleFixtures.VaultText` (T1); a save fixture (T4) |
| 8 | Stub and loop signatures missing; `toss coin` is no `TossMode`; no string hash named; AutoDeck helpers | §2.1, §3.3, §3.4 |
| 9 | Line 6556 is `RecordSeen`, which writes `seen.txt` in the library folder | A capsule duel skips it; guard pattern added |
| 10 | No owner for Unity `.meta` files of new engine files | Each stage commits them (§2.1) |
| 11 | Unowned edits: `AfterLiveLoad`, the quit warning, the Scorebook's ledger labels, `CLAUDE.md`'s checks | U1 and T8 |
| 12 | The save invariant can't hold across New Game+ | C7 exempted, with its own narrower check |
| 13 | A default state stops being empty once the shelf is shown | Said in §3.4; the test avoids it |

The reviewer did not check: the Level pass and pilot numbers, `LiveDuels.Settle` in full, whether Unity's CPU seats
play exactly as the harness rates them (planner settings), `--texts-check`'s rules for new data files, Windows, or a
run of any of it.
