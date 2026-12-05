# Gus's Time Capsule (JAK-54): build spec, 2026-12-05

**Status: stage T0 done (the pilot and this spec). Nothing is built.** This spec turns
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
| (not there) | The week calendar, Daytime, the Weekend Cup and the Scorebook: every result branch now may call `Calendar.Count` and `Accomplishments.AfterDuel` (through `CampaignState.AfterDuel` or `CountCareer`), which can pay DP | New zero-pay paths to stay clear of (§5), and owner decision 1 |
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
| **T4** Engine: data, state and rules | The whole mode playable from the harness with no screen: shelf, pay, build, five seats, record, forfeit, frames, the Log; old saves load | `Camp/Capsules.cs`, `Camp/Capsule.cs`, `Camp/CapsulePlay.cs`, `Har/CapsuleCheck.cs`, `campaign/capsules.txt`, `Har/fixtures/capsule/`; edits `Camp/Profile.cs`, `Camp/LiveDuels.cs` and the one-line guard calls in `Camp/Ante.cs`, `Camp/Brackets.cs`, `Camp/WeekendCup.cs`, `Camp/Story.cs` (the trigger comment), `Camp/Covers.cs`, `campaign/covers.txt`, `Har/AlbumTest.cs` and `Har/Arbitrage.Album.cs` (the cover counts), `Har/LedgerCheck.cs`, `Har/CampaignTest.cs`, `Har/CapsuleTest.cs` (its part 2) | T1 | T2, T3 | ~1,100, 7-8 h |
| **T5** Harness: economy proofs and the sim | `--arbitrage --only Capsule` (loops C1-C9), the save-text invariant, the SourceGuard scan, `--capsule-sim` | `Har/Arbitrage.Capsule.cs`, `Har/CapsuleSim.cs`; edits `Har/LedgerCheck.cs` (the capsule guard and the mix) | T4 | T2, T3 | ~750, 5 h |
| **T6** Measure the boxes | The vault files for the boxes that pass, `ships:` set in `capsules.txt`, the pairing numbers retuned from real spreads | `campaign/capsule-vault/*.txt`, `campaign/capsules.txt` (numbers only), a measuring report in `docs/dev/` | T2, T3, T5 | U1 | no code; CPU hours in §6 |
| **U1** Unity: the table | Shelf and label, pay, the display-only pack replay, the seat card, five rounds, results, forfeit, a reload mid-capsule, the Log | `Uni/CampaignState.Capsule.cs`, `Uni/CampaignScreen.Capsule.cs`, `Uni/CampaignScreen.CapsulePacks.cs`, `Uni/DuelController.Capsule.cs`, `Uni/DuelController.CapsuleCheck.cs`; edits `Uni/DuelController.cs`, `Uni/CampaignScreen.cs`, `Uni/CampaignState.cs`, `Uni/CampaignState.LiveDuel.cs`, `Uni/CampaignState.Weekend.cs`, `Uni/ScorebookScreen.Career.cs` (the two ledger labels) | T4 | T6, T7 | ~1,100, 8 h |
| **U2** Unity: the capsule editor | The deck editor over the pile only, Auto-build, saved to the save, never to a file | `Uni/DeckEditor.Capsule.cs`; edits `Uni/DeckEditor*.cs` | U1 | T7 | ~450, 5 h |
| **U3** Unity: keepsakes and the pad pass | The corkboard pin, frames, the cover, `-capsulecheck` complete, `-padcheck` rows | `Uni/CampaignScreen.CapsuleWall.cs`; edits the U1 files, `Uni/DuelController.PadCheck*.cs` | U2, T6 | T7 | ~400, 4 h |
| **T7** Lines | The unlock scene, box notes, seat and status lines from [the lines pass](CAPSULE-LINES-2026-11-30.md), with this spec's canon and names | `campaign/story.txt` (capsule scenes), `campaign/capsules.txt` (words only), no code and no `.profile` file | T4 | U1-U3 | ~90 lines of text, 2 h (a cheaper model) |
| **T8** Evidence and docs | A fresh build tested end to end by an Evidence Collector; player and developer docs | `docs/`, and `CLAUDE.md`'s list of checks | all | nothing | 3 h |

About 5,400 lines and 45-50 session hours (guess), plus §6's CPU hours. The capsule spec guessed ~4,500 lines; the
difference is checks.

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
  `Har/LedgerCheck.cs` → T4 (listing the two kinds so the check stays green), then T5 (the proofs). `Har/BlunderAudit.cs`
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
    public const string SealedVersion = "sealed-1";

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
    public int Main, Monsters, LowMonsters, Playable, DeadRituals;
    public List<string> Fails = new List<string>();   // "main 38", "low monsters 11", "playable 37", "dead ritual 2"
}
```

`AutoDeck.Build` and its callers are not changed. The pile is a standalone `Collection` filled with
`Add(code, rarity)` and no set code, so its copies play current text (Camp/Profile.cs:443), as they are rated.

### 3.2 The vault file (T1) — `Camp/CapsuleVault.cs`, `campaign/capsule-vault/<box>.txt`

The Level pass's format (its section 3), with two changes from the pilot: the `elo` line carries what the fit measures,
and `rated:` names the fit.

```
# header comment (written by the harness: what the file is, that pack and deck lines are never edited by hand)
box: c2002 | 2002 | LOB:4,MRD:4,MRL:4
made: 2026-12-10 seed 2002 builder sealed-1 pools 48 rejected 1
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
    public string Box = "", Years = "", Made = "", RatedStamp = "";   // RatedStamp: the whole "rated:" line, "" unrated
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

**Rules.** `CapsulePlay` is the only code that changes `CapsuleState` or spends DP for the mode. The caller saves.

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

### 3.5 Harness flags (T1 registers them all)

| Flag | Stage | What it does and prints |
|---|---|---|
| `--capsule-test` | T1, T4 | Unit rows, each able to fail: the sealed builder's rules on hand-made piles; the gate; vault parse/write round trip and every loader rule; then (T4) pairing, the offset, Gus's deck, levels, the free seat, frames, save and load, a draw, a live duel settled, a forfeit |
| `--capsule-vault <box> [--pools 48] [--seed N] [--write]` | T2 | Opens packs with `PackCatalog.Open` under `SeedRng`-derived seeds, builds with `BuildSealed`, applies the gate, stops at `--pools` passing pools. Prints one line a pool, the rejects, the mean Main-Deck Jaccard and the box's pass or flag (rejects ≤ 2%, Jaccard ≤ 0.20). `--write`: the vault file with no `elo` lines. The same arguments give the same bytes |
| `--capsule-rate <box> [--per-pair 6] [--seed N] [--threads T] [--out <csv>] [--write]` | T2 | Every pair plays `--per-pair` duels (half with each side first), both seats `new Personality { Skill = 1.0 }` with the planner and no playbook, `runner.Run(6000)`, in **one flat parallel batch** (no rounds). One CSV row a duel (`a,b,game,seed,aFirst,winner,raw,turns,prompts,error,ms`), appended as it goes; a rerun with the same `--out` skips the rows already there. Then the fit (§3.6) and the box's table against §6's gates. `--write`: the `elo` and `rated:` lines |
| `--capsule-audit <box or folder> [--games 500]` | T3 | Neutral skilled seats over the decks: idle Main Phase turns (new finding: a no-tribute monster in hand, a free zone, nothing played that turn), missed lethal (the existing finding, Har/BlunderAudit.cs:118), and the random-pilot check (each deck skilled against `RandomDuelist` with the same deck, 40 duels) |
| `--capsule-sim <box> --level N [--runs 500] [--gap E] [--duels]` | T5 | Whole capsules through `CapsulePlay` with an Auto-build pilot: mean wins, 5-0 and 4-1+ rates, seat repeats. Elo-model by default; `--duels` plays them (`--runs 50`) |
| `--capsule-check [--seeds 10000]` | T4 | No duels: the same salt gives the same shelf and seats; laps never repeat a pool; paying, forfeiting, saving and loading never change a shelf; every `ships yes` box loads and is `Playable`; a warning when the core or CardScripts commit differs from `rated:` |
| `--arbitrage --only Capsule` | T5 | Loops C1-C9 (§5) |

Long runs go from their own harness copy (`dotnet build src/Ygo.Harness -c Release -o build/bin/capsule-<name>`) and
write under `build/capsule/`.

### 3.6 The fit (T2) — `Har/CapsuleFit.cs`

```csharp
public static class CapsuleFit
{
    public sealed class Row { public int A, B; public double Score; public bool AFirst; public int Game; }   // Score: A's, 1 / 0.5 / 0
    public sealed class Rating { public double Elo, Se, HalfA, HalfB, FirstPct, SecondPct, Turns; public int Games; }
    /// <summary>Bradley-Terry maximum likelihood on the Elo scale, mean 1500; Se from the Fisher information; HalfA/HalfB the
    /// same fit over each pair's even and odd games. A draw or an unfinished duel is half a win each. Order-free.</summary>
    public static Rating[] Fit(int decks, IReadOnlyList<Row> rows);
}
```

`Har/PeakRating.Estimate` (PeakRating.cs:205) stays as it is: it rates one deck against fixed opponents.
`build/capsule-pilot/analyse.py` has a working fit of the same kind to check against.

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
public bool SettleCapsuleLive();                                       // at load, beside SettleRoadLive: a loss, the hub's notice
public Capsules DebugSwapCapsules(Capsules data);                      // for checks (Capsules.Empty proves a shut mode changes nothing)
```

### 4.2 `Uni/DuelController.Capsule.cs` (U1), the Road's shape (`DuelController.Road.cs`)

`InitCapsule()`, `StartCapsuleDuel()`, `TakeCapsuleDuel()`, `FinishCapsuleDuel()`, `CapsuleRematch()`,
`CapsuleControllerBack()`. `StartCapsuleDuel` calls `BeginDuel`, saves, then the toss (`FirstPlayer`, or `CoinToss`).
`FinishCapsuleDuel` calls **only** `RecordCapsule`, `Save`, the result panel and the capsule's own scenes.

The edits in `Uni/DuelController.cs`, one for each place the Road is special-cased today:

| Where (today's line) | Road | Capsule |
|---|---|---|
| `LoadDeck` (2125) | `Alley.IsAlleyDeck` branch | add `if (CampaignState.IsCapsuleDeck(d)) return _campaign.CapsuleDeck(d) ?? new Deck { Name = d };` |
| `TakeRoadDuel()` (2061) | sets `_roadDuel` | `TakeCapsuleDuel()` beside it |
| opponent (2182), music (2199), title (2358) | `_roadDuel` | `_capsuleDuel` the same way |
| `owner` (2220) | null on the Road | null in a capsule too: pile copies are not `Profile.Collection` copies |
| `WatchCareer` (2492) | on for the Road | **off** for a capsule (owner decision 1) |
| `RecordSeen`'s mode (6556) | "the road" | **skipped**: a capsule duel records no seen cards (it would write `seen.txt` in the deck library's folder and put vault piles in the editor's "seen in duels" list) |
| the quit warning, `_menu.QuitLoses` (583) | reads `Profile.LiveDuel` only | also true while `Profile.Capsule.Live` is set: quitting mid-round says the round is lost |
| result dispatch (6588) | `if (FinishRoadDuel()) return;` | `if (FinishCapsuleDuel()) return;` before every other branch |

### 4.3 Screens

- **`Uni/CampaignScreen.Capsule.cs` (U1):** `OpenCapsule(string? notice = null)`, `HideCapsule()`, `CapsuleShown`,
  `CapsuleBack()`, `event Action CapsuleDuelStart`, `event Action<List<string>, Dictionary<string, string>, Action>
  CapsuleStory`, `event Action CapsuleEditDeck`, `CapsuleResultPending(...)`, `OpenCapsuleResult(...)`. Views: the boxes;
  a box's shelf of three labels (year, sets, 4/4/4, stars, entry, Gus's note, the "stars describe the pile, not your
  odds" line, and everything rule 2 of the capsule spec lists before paying); the pay confirm; the seat card (regular,
  stars for an Auto-build deck, Rebuild, Duel, Leave the capsule); the round result; the end card; the Log.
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
| No pay, EXP, win-count or duel-counter path | `--arbitrage --only Capsule`, every step of C1-C9: `Dp` moves only by −entry or −frame; `DpEarned` unchanged and with no `capsule.*` key; `Tokens`, `Exp`, `Wins`, `Losses`, `MatchWins`, `LibraryWins`, `DuelsPlayed`, loss streaks, the Scorebook's counts and the calendar's `DuelsToday`/`DuelsWeek`/`Spent` unchanged | Any of them changes |
| The same, in source | SourceGuard (in `Har/LedgerCheck.cs`, beside the Road's at :949) over `Camp/Capsule*.cs` and the Unity capsule files: none of `.Earn(`, `PayDuel`, `AddExp`, `AddWin`, `AfterDuel`, `CountCareer`, `Calendar.Count`, `NoteResult`, `CheckSets`, `OpenPack`, `AddPulled`, `GiveKeepsake`, `Tokens`/`Exp` writes, `LiveDuel =` (the capsule's own token is `Live`), `HoldStake`, `_library.Save`, `RecordSeen`; and the Road guard's collection rule (any `Collection` mention, Har/LedgerCheck.cs:~975) with exactly three allowed sites, named in the guard: `CapsuleRun.Pile`'s builder in `Camp/Capsule.cs`, `CapsulePlay.AutoBuild`/`DeckProblems`, and `DeckEditor.OpenCapsule`'s `pile` argument; `.Spend(` only with the two capsule kinds. A probe file proves each pattern is caught | A forbidden call is added |
| No pulled card reaches the collection | C-loops: `Profile.Collection` (count, ids, `NextId`) identical before and after every step; the deck library folder gains no file | A pile card is added, or a `.ydk` is written |
| No payment shows a different pile | `--capsule-check` and loop C2/C4: the shelf's three pools are identical before `Start`, after `Start`, after `Forfeit`, after save and load, and after a second payment of the same capsule; only a finished capsule changes its slot | The shelf changes on pay or forfeit |
| `--arbitrage` at 0 DP-positive | The full `--arbitrage` run, with C9's 1-3 action search over: start (each level), win, lose, draw, forfeit, frame, New Game+, save and load, a live duel settled, an alley stake held and settled | DP rises on any sequence |
| The ledger | LedgerCheck: `capsule.entry` and `capsule.frame` in `wantSinks` and hit by the mix; `Ledger.Net == Dp − start` after every step and across saves | A DP move outside `Spend` |
| The save invariant | Over whole capsules at every level and result sequence (not C7: New Game+ itself rewrites match wins, loss streaks and the cycle, so C7 checks only that it changes no `capsule*` line and no DP): the save text before and after differs only in `capsule*` lines, `dp`, `spent capsule.*`, `seen` lines and saved voice counts | Any other line changes |
| Old saves load | `--capsule-test` and `--campaign-test`: a save with no capsule lines loads to defaults and re-saves byte-identical; a text fixture T4 adds, `Har/fixtures/capsule/save-8043c61.txt` (a save written by today's code, before any capsule line exists), loads and re-saves byte-identical (`Har/fixtures` holds no save today); a truncated `capsulerun` block is dropped and re-saves stably | A load throws or a re-save differs |
| The free seat can't be farmed | C5: at 699 DP a free seat changes no DP and creates nothing sellable; at 700 it is not offered; with an alley stake held it is not offered | Anything of value comes out |

The loops (Economy pass section 7, renumbered): **C1** each level × each result sequence of five; **C2** forfeit at
every step, then re-pay; **C3** quit and reload mid-duel (a loss, no second charge, no reroll); **C4** save and load after
every step; **C5** the free seat; **C6** frames and re-frames; **C7** New Game+ mid-capsule; **C8** an alley stake held
across a capsule; **C9** the action search.

## 6. Measuring plan (T6)

**Speed.** Measured: 4.6 CPU seconds a skilled duel in c2002, 6.3 in c2020; `--rate-decks`' loop gave 3,280 duels an
hour with about 4 of 10 cores busy. `--capsule-rate`'s flat batch should reach 5,000-6,500 an hour on this Mac (guess:
the CPU time over 10 cores, less 15-30%). T2's trial run replaces the guess.

| Per box | Duels | Hours (guess from measured CPU time) |
|---|---|---|
| `--capsule-vault --write` (48 pools, no duels) | 0 | minutes |
| `--capsule-rate` (48 decks, 6 a pair) | 6,768 (282 a deck; fit error about 22) | 1.1-1.5 |
| `--capsule-audit` (500 audit duels, 48 × 40 random-pilot duels) | 2,420 | 0.3-0.5 |
| `--capsule-sim --duels --runs 50` (once the rest passes) | ~250 | 0.1 |
| **A box** | | **1.5-2** (the capsule spec guessed 2.5-3) |

Eight boxes: **12-16 hours**; each failed box adds a spare's 1.5-2. The sealed builder's gain study and the best-of-K
gap (capsule spec section 7) are about 2 hours each, once, on c2002.

**Order.** c2002 first (the pilot's piles are a cross-check: the plain builder's 24 are in `build/capsule-pilot/`), then
c2020 (the riskiest; a failure there is known early), then c2004, c2007, c2008, c2010, c2012, c2017. Stop adding spares
once six boxes pass; four is the floor to launch.

**A box passes** on the capsule spec's section 6 list, with two readings fixed by the pilot: the halves test is on the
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

## 7. Traps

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

- Idle Main Phase turns, the random-pilot check, missed lethal: no tool yet (T3). The dead-turn gate could still fail a box.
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
- This spec's sizes and hours: all guesses.

## 9. Owner decisions (new since the 8 decided ones; recommendation first, and what this spec assumes)

None of the 8 decisions of 2026-11-30 is reopened. These are new; each has a default, and building starts on it.

1. **Does a capsule duel count on the clock and in the Scorebook?** Both shipped after the capsule was designed.
   **Recommended, and assumed here: neither.** A capsule spends no day time, adds nothing to the day's or week's duel
   counts, and never reaches the Scorebook: "nothing in the mode pays DP" stays true to the letter, and the save
   invariant needs no exception. The Capsule Log is its own record. **Alternative:** as the Road does it: a capsule
   takes the day (`event: capsule | capsule | day` in `calendar.txt`) and its duels count in the Scorebook as a new mode
   `capsule`, so accomplishments and the day's and week's challenges can pay DP for capsule duels. That needs the
   zero-pay rule reworded, a proof that the free seat can't farm repeat pay, and about a day more work in T4, T5 and U1.
2. **Where the capsule is entered.** **Recommended, and assumed: one "Gus's back room" button on the campaign screen,**
   beside the Road's, shown once the Library is open. **Alternative:** a door inside the shop screen.
3. **Level 2's rule.** The pilot measured a pile's first/second split as noise in both boxes (pilot report), so "every
   CPU calls the toss" would make Tape 2 play like Tape 1. **Recommended: decide after T6 has every box's splits.** If a
   box's splits repeat across two seeds, keep the toss rule there; otherwise Tape 2 becomes a plain step (shift 75,
   `toss random`), a one-line change in `capsules.txt`. **Assumed until then:** the toss rule as designed. **Alternative:**
   make Tape 2 a plain step everywhere now.
4. **How many boxes to wait for.** **Recommended: launch with every box that has passed when U3 is done, four at
   least;** later boxes arrive as data-only updates. **Alternative:** hold the launch for all eight.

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
