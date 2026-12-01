# The Borrowed Road (JAK-26, JAK-27): build spec, 2026-11-30

The build of [ENDGAME-SPEC-2026-11-25.md](ENDGAME-SPEC-2026-11-25.md) (rules, numbers, owner decisions: read it first;
its §2-§4 are the rules and are not repeated here). This page says what changed since, fixes the interfaces so the
parts can be built side by side, lists the traps and says how to verify. Where this page and ENDGAME-SPEC §5 disagree,
this page wins. Design sources beside it: ENDGAME-LEVEL (tables), ENDGAME-ECONOMY (zero-pay rules, proofs),
ENDGAME-LINES (every line of text), `tools/road-prototype/` (the generator to port: `road.py`, `posters.py`, `tags.py`,
`final.py`, `kitwall.py`, `reach.py`, `data.py`).

## 1. What changed since the Road spec

1. **The 11 reward cards are keepsakes** (owner, 2026-11-29). They can't be sold, staked, traded or graded. ENDGAME-SPEC
   decision 6's proof "selling all 11 returns less than the fares" is now "returns 0 DP by every route";
   `--arbitrage` A4 (`Arbitrage.Album.cs`) already asserts it. The Road still pays no DP, EXP, tokens or ordinary cards.
2. **The Album's Road page is shipped** (JAK-45, [ROAD-PAGE-SPEC-2026-11-30.md](ROAD-PAGE-SPEC-2026-11-30.md)). The Road
   only has to do two things and the page opens and fills by itself:
   - the invite scene has the id `road-invite` (`AlbumRoad.InviteScene`) and is recorded in `Profile.Seen` when played;
   - the first clear of rank n calls `unlocks.GiveKeepsake(profile, code, rarity, 0, "road:<n>")` once.
   Nothing in `AlbumRoad.cs`, `Spreads.cs`, `spreads.txt` or the Album screens changes, except the optional "Gone" name
   (part D, a few lines, or not at all).
3. **The Card references rule** (CLAUDE.md, 2026-11-30): reward picks and rentals reference card ids and decks already
   loaded, shown through the existing card view. Story, characters, art, music and UI stay original. Settled.
4. **Shared helpers** (CAPSULE-SPEC §3 asks): the ratings reader, the toss call and the rated-pool picker are built as
   mode-neutral classes in `Rated.cs` (part A). Nothing else is built for the Season or the Capsule.
5. **The reward list** is JAK-26: [ROAD-REWARDS-2026-11-30.md](ROAD-REWARDS-2026-11-30.md), entered as `reward:` lines.

## 2. The model the parts share (part A writes it; C and D only read it)

All in namespace `Ygo.Engine.Campaign`, folder `src/Ygo.Engine/Campaign/`, C# 9, netstandard2.1. Each new `.cs` needs a
`.cs.meta` beside it (two lines, a new 32-hex guid, like `AlbumRoad.cs.meta`). Part A may **add** members; it may not
change or drop a listed one without saying so in its report.

```csharp
// ---------------- Rated.cs: mode-neutral, reused by the Capsule later ----------------
public sealed class RatedDeck { public string Slug = ""; public double Elo, Turns, FirstPct, SecondPct; }
public static class RatedDecks {                       // the full reader; DeckRatings.Parse (Elo only) stays as it is
    public static Dictionary<string, RatedDeck> Parse(string ratingsText);
    public static double SecondEdge(IEnumerable<RatedDeck> all);   // mean(second - first) / 100: the engine-wide edge
}
public enum TossMode { Random, Cpu, Player }
public static class TossCall {
    public static double PlayerFirst(RatedDeck player, RatedDeck cpu, double edge);   // p(player wins) going first
    public static double PlayerSecond(RatedDeck player, RatedDeck cpu, double edge);
    public static double P(RatedDeck player, RatedDeck cpu, TossMode toss, double edge); // road.py p_duel
    public static bool CpuWantsPlayerFirst(RatedDeck player, RatedDeck cpu, double edge); // the side worse for the player
}
public static class RatedPick {                        // centre + half width, widening until n candidates
    public static List<T> Candidates<T>(IEnumerable<T> pool, Func<T, double> elo, double lo, double hi,
                                        Func<T, bool>? ok = null, int atLeast = 0, double widenBy = 20, int maxWidens = 0);
    public static T? LeastRecent<T>(IReadOnlyList<T> candidates, Func<T, int> lastMet, uint tieSeed) where T : class;
}
public sealed class SeedRng {                          // our own generator: identical on .NET 7 and Unity's Mono
    public SeedRng(uint seed); public uint NextUInt(); public int Next(int n); public double NextDouble();
    public T Choice<T>(IReadOnlyList<T> list); public T Weighted<T>(IReadOnlyList<T> list, Func<T, int> weight);
}

// ---------------- Road.cs: data ----------------
public sealed class RoadDeck {
    public string Slug = "", Character = "", Name = "", How = "";   // Character "" = wall-only; Name/How from history.json
    public double Elo, Turns, FirstPct, SecondPct; public int Era, Uses;
    public string Style = "", Mechanic = ""; public bool Easy, WallOnly, Rentable, Reachable;
    public int Bucket;                                               // 0: -2010, 1: 2011-16, 2: 2017-21, 3: 2022-
}
public sealed class RoadChampion { public string Id = "", Deck = "", Town = ""; public int FromBusStage; }
public sealed class RoadPoster { public string Id = "", Name = "", Constraint = "", Line = ""; public int FromBusStage; }
public sealed class RoadBoon { public string Id = "", Name = "", Text = ""; public int FromBusStage; }
public sealed class RoadBusStage { public int Stage, Dp; public string Adds = ""; }
public sealed class RoadReward { public int Rank; public uint Code; public Rarity Rarity; public string Name = ""; }
public sealed class RoadRankRule { public int Rank; public string Rule = ""; }      // the words shown for that rank
public sealed class RoadRules {                                                     // one rank's numbers, cumulative
    public int Rank, Strikes, MaxStrikes, BoonsShown, WallDecks; public double PMin, KitPMin;
    public bool ChampionCallsToss, EveryCpuCallsToss, KitWall, KitTwo, KitReplaysOne; public double KitLo, KitHi;
    public HashSet<string> BannedBoons = new HashSet<string>();
}
public sealed class Road {
    public const string FileName = "road.txt", OpenEvent = "road", InviteScene = AlbumRoad.InviteScene;
    public const double Skill = 1.0; public const int Ranks = 11, Stops = 6, MaxBusStage = 5;
    public const uint Salt = 0x0B05u;
    public List<RoadDeck> Pool; public List<RoadChampion> Champions; public List<RoadPoster> Posters;
    public List<RoadBoon> Boons; public List<RoadBusStage> BusStages; public List<RoadReward> Rewards;
    public List<string> Towns; public List<RoadRankRule> Ranks_; public List<string> Problems;
    public static readonly Road Empty;
    public static Road Parse(string roadText, IEnumerable<Personality> roster, string ratingsText, string historyJson,
                             Func<string, bool>? deckExists = null);
    public static Road Load(string campaignDir, IEnumerable<Personality> roster, Func<string, bool>? deckExists = null);
    public RoadDeck? Deck(string slug); public RoadRules RulesFor(int rank); public RoadReward? RewardFor(int rank);
    public bool IsOpen(Profile profile);          // profile.LibraryOpen and the file loaded with a pool
    public bool OpenDue(Profile profile);         // IsOpen and Seen lacks InviteScene: the screen raises OpenEvent
    public int Fare(int rank);                    // 600 + 200 * rank
    public static int MaxMilesPerRun(int rank);
    public static int MilesFor(RoadSeatKind kind, int rank, bool freeSeat);   // rounded to 5, halves up; free seat halves
    public double Predict(string playerDeck, string cpuDeck, TossMode toss);  // TossCall.P on the pool's numbers
    public IReadOnlyList<string> Lines(string pool);                          // "speaker: text" lines of a road.txt pool
    public bool IsTrigger(string trigger);        // road, roadclear:<0-10>, roadchamp:<id>, roadchampbeat:<id>, bus:<1-5>
}

// ---------------- RoadRoute.cs: one generated route ----------------
public enum RoadSeatKind { Low, High, Third, Champion, Kit }
public sealed class RoadSeat { public RoadSeatKind Kind; public string Character = "", Deck = ""; public string? Deck2; }
public sealed class RoadStop { public int Index; public string Town = ""; public List<RoadSeat> Seats; public List<string> Wall; }
public sealed class RoadRoute {
    public int Rank, RunNumber; public uint Seed; public string PosterId = ""; public bool Fallback; public int Attempts;
    public List<string> StartOffer, RerollOffer;            // RerollOffer: the second offer, generated with the first
    public List<RoadStop> Stops;                            // 6; stop 6 is Kit's, its seat filled when reached
    public static RoadRoute Generate(Road road, RoadState state, int rank, uint salt, int runNumber, string? routeCode = null);
    public string Describe();                               // stable text; also the save form
    public static RoadRoute? FromText(string text);         // reads Describe() back
}

// ---------------- RoadState.cs: per-save state, on Profile as `public RoadState Road = new RoadState();` ----------------
public enum RoadPhase { Offer, Fork, Duel, Swap, Boon, Over }
public sealed class RoadProgress {
    public RoadRoute Route; public RoadPhase Phase; public int Stop;        // Stop 1..6
    public int Strikes; public string Deck = ""; public RoadSeatKind? Chosen;
    public List<string> BoonsUsed, Beaten, PassedUp, BoonOffer, KitDecks;   // KitDecks resolved on reaching stop 6, saved
    public int KitIndex; public bool OfferRerolled, FreeSeat, RouteCode, RestStop, Scouted, LongWay, Cleared;
    public bool? PlayerGoesFirst;                                           // Call the Toss, for the next duel only
    public int MilesThisRun;
}
public sealed class RoadState {
    public int MaxRank, RunNumber, Miles, MilesEarned, MilesSpent, BusStage, KitWins, RunsFinished, Duels;
    public Dictionary<string, int> Log;                 // deck -> best rank cleared holding it
    public HashSet<string> Souvenirs, EverBeaten; public Dictionary<string, string> Equipped;  // slot (back/tint/frame) -> id
    public HashSet<int> Cleared;                        // ranks cleared at least once
    public RoadProgress? Active; public string? LiveDuel;
    public const string Prefix = "road";                // every save key starts with it: road, roadlog, roadrun, roadlive...
    public bool IsDefault { get; }                      // true: Write appends nothing
    public void Write(StringBuilder sb); public bool ReadLine(string key, string[] parts);
    public static RoadState Read(IEnumerable<string> lines);
    internal void EarnMiles(int miles); internal bool SpendMiles(int miles);   // the only Miles writes
}

// ---------------- RoadPlay.cs ----------------
public sealed class RoadDuelResult {
    public bool Won, Draw, RunOver, RunCleared; public int MilesEarned, StrikesLeft;
    public int? RankOpened; public List<string> NewLogDecks; public CardCopy? Keepsake;
    public List<string> Events;                         // story triggers to raise: roadchampbeat:<id>, roadclear:<n>
}
public static class RoadPlay {
    public static string? Blocked(Profile p, Road road, int rank, string? routeCode = null); // null = may start
    public static bool FreeSeat(Profile p, Road road, int rank);
    public static RoadRoute Preview(Profile p, Road road, int rank, string? routeCode = null);   // the offer; no state change
    public static RoadProgress? Start(Profile p, Road road, int rank, string rental, string? routeCode = null,
                                      bool rerolled = false);  // pays the fare or takes the spare seat; RunNumber++; Phase -> Fork
    public static IReadOnlyList<RoadSeat> Seats(RoadState s, Road road);          // this stop's seats (Kit's resolved)
    public static void PickSeat(RoadState s, Road road, RoadSeatKind kind);       // Phase Fork -> Duel
    public static string MeetEvent(RoadState s, Road road);                       // "roadchamp:<id>" at stop 3, else ""
    public static (RoadSeat seat, Personality opponent, string deck) Next(RoadState s, Road road, IEnumerable<Personality> roster);
    public static int? FirstPlayer(RoadState s, Road road);  // 0 the player, 1 the CPU, null = an ordinary coin toss
    public static void BeginDuel(RoadState s);               // sets LiveDuel; the caller saves
    public static RoadDuelResult RecordDuel(Profile p, Road road, int winner, CardUnlocks? unlocks = null); // 0 you, 1 them, 2 draw
    public static IReadOnlyList<string> SwapChoices(RoadState s, Road road);      // the beaten deck, the wall, (Second Look's)
    public static void Swap(RoadState s, Road road, string? deck);                // null keeps; Phase Swap -> Boon or Fork
    public static IReadOnlyList<string> BoonOffer(RoadState s, Road road);        // saved; empty = no offer
    public static void TakeBoon(RoadState s, Road road, string? boon, string? target = null);  // null skips; Phase -> Fork
    public static void Forfeit(Profile p);
    public static RoadDuelResult? SettleLive(Profile p, Road road);               // at load: a live road duel is a loss
    public static bool PayBus(Profile p, Road road);                              // Spend(Ledger.RoadBus); the caller raises "bus:<n>"
    public static string KitLine(RoadState s, Road road);                         // road-kit / -double / -fallback, tokens filled
}
public sealed class Souvenir { public string Id = "", Kind = "", Name = "", Deck = "", Look = ""; public int Price;
                              public bool Owned, Open, GoldRim; public string LockReason = ""; }
public static class Souvenirs {
    public static IReadOnlyList<Souvenir> Catalogue(Road road, RoadState s);
    public static bool Buy(RoadState s, Road road, string id);                   // the only SpendMiles caller
    public static bool Equip(RoadState s, Road road, string slot, string? id);   // owned only; null clears
}
// Profile.cs, class Ledger:  public const string RoadFare = "road.fare", RoadBus = "road.bus";   // sinks; no Earn kind
```

**Rules of the model**

- `Profile.Road` is written by `Road.Write(sb)` next to `Ladder.Write(sb)` (Profile.cs:1356) and read by a
  `default:`-safe case for keys starting with `road` beside the Ladder's (Profile.cs:1461). **A default state writes
  nothing**, so a save with no Road data re-saves byte-identical. `NewGamePlus` leaves `Road` alone.
- The whole route is saved (`Describe()` / `FromText`), with every choice, offer and reroll. A reload never rerolls.
- **Seed:** `Hash.Mix(Hash.Mix(profile.Collection.Salt, Road.Salt, (uint)runNumber), (uint)rank, (uint)attempt)`. A
  route code replaces the first `Mix` with a hash of the 6 characters. `RunNumber` goes up in `Start`, not `Preview`.
- **Frozen inputs:** `Generate` reads `state.Log`, `state.BusStage` and the data only. The poster is the run's place in a
  seeded lap of the posters open at that bus stage.
- **Kit's seat** is resolved once, when stop 5's swap is done (it depends on what was passed up), then saved.
- **`RecordDuel`** is the only place a road result lands. Order on a clear: Log, Miles, `MaxRank`, then for a paid or
  spare-seat run (never a route code) whose rank is not in `Cleared`: add it, and if `unlocks` and
  `road.RewardFor(rank)` exist call `unlocks.GiveKeepsake(p, code, rarity, 0, AlbumRoad.KeepsakeId(rank))`. The call is
  once per save by its own Seen key; a null return (already given) is fine.
- **Zero pay.** No file named `Road*.cs` or `Souvenirs.cs` may call `.Earn(`, `PayDuel`, `AddExp`, `AddWin`, `AfterDuel`,
  `NoteResult`, write `Tokens`, or add to the collection, except the single `GiveKeepsake` call in `RoadPlay.RecordDuel`.
  DP moves only in `Start` (`Spend(Ledger.RoadFare, fare)`) and `PayBus`.
- **Live duels block each other** (ENDGAME-SPEC §5): `Blocked` refuses while `Profile.LiveDuel`, a live bracket match or
  a held alley stake exists; part A adds the mirror guard where those start (a one-line check of `Road.LiveDuel`).
- **CPUs:** `Next` returns `character.Copy()` with `Skill = Road.Skill`. A wall-only deck in Kit's hands uses Kit's
  profile. Nothing else about a CPU changes; no knob, no deck edit.
- **Rentals** are `.ydk` files played as built; they never enter the collection and no ban list is applied to them.

## 3. Parts and owners

| Part | Agent (model) | Owns (touch nothing else) |
|---|---|---|
| **A** engine and data | general-purpose (Opus) | new `Rated.cs`, `Road.cs`, `RoadRoute.cs`, `RoadState.cs`, `RoadPlay.cs`, `Souvenirs.cs` (+ `.meta`); edits in `Profile.cs` (the `Road` field, save/load hooks, `Ledger` constants, live-duel guard), `Story.cs` (tokens `{deck}`, `{deck2}`, `{town}`; the `bus` place; trigger doc), `Posters.cs` (4 milestone posters), `LiveDuels.cs`/`BackAlley.cs`/`Brackets.cs` only for the one-line guards; **`campaign/road.txt`** (format header, decks and tags from `tags.py`, usage counts from `data.py`, towns, champions, posters, boons, ranks, bus stages, souvenirs, the safe route, the `reward:` lines, the line pools copied from ENDGAME-LINES) |
| **B** story | general-purpose (Sonnet) | `campaign/story.txt` (the Road scenes only, appended in one block), new `personalities/mabel.profile` |
| **C** harness | general-purpose (Opus) | new `src/Ygo.Harness/RoadTest.cs`, `RoadCheck.cs`, `RoadSim.cs`, `Arbitrage.Road.cs`; edits in `Program.cs` (flags), `Arbitrage.cs` (register the loops, `--only Road`), `LedgerCheck.cs` (sinks, scripted mix, `RoadGuard` + probe), `CampaignTest.cs` (`TriggerOk`, the step) |
| **D** Unity | Unity Architect (Opus) | new `CampaignState.Road.cs`, `CampaignScreen.Road.cs` (and `.RoadStand.cs` / `.RoadLog.cs` if it helps), `DuelController.Road.cs`, `DuelController.RoadCheck.cs`, `RoadArt.cs`; small hooks in `CampaignState.cs`, `CampaignScreen.cs`, `DuelController.cs`, `DuelController.LiveDuel.cs`, `StoryScreen.cs`/`PosterView.cs` (ink-only posters, the `bus` backdrop), `CardView.cs`/`Playmat.cs` (the equipped back and tint); the "Gone" name in the Album only if it is a few lines |

**Deviation from owner decision 13:** `road.txt` is written by part A (Opus), not Sonnet. Its format and its parser have
to agree line for line, and the generator's tables come from the prototype; one author is safer than two. Sonnet still
writes the story block and the docs.

**Order.** A, B and C start together (C builds against §2 and retries until A's files compile). D starts when A's
`--road-test` passes, because Unity compiles the engine package. Then review, one fix round, evidence, docs.

### Part A notes

- Port `road.py generate`, `kit_decks`, the rank rules (`RANK_RULES`, `TUNED`), `posters.py` (13 posters with Bargain
  Bin; 11 at the start, Underdog Day and Back Roads at bus stage 1) and the fork/wall/boon rules of ENDGAME-SPEC §2-§3.
  The numbers live in `road.txt`, not in code. Up to 8 internal retries, then the winnability gate (32 attempts), then
  the authored safe route (`Fallback = true`).
- Pool rules (ENDGAME-LEVEL §1): seat decks are `decks/history` decks with a same-id character, minus `frog-ftk` and
  `geargia`; wall-only decks have no character; `stall-burn` and `gadgets` are out; a rental averages ≤ 14.0 turns.
  `Problems` lists any deck in the file with no rating, no `.ydk`, or no era.
- `Parse` must report, not throw. A missing `road.txt` gives `Road.Empty` (the mode is then shut, nothing else changes).
- `Posters.cs`: `road-log-10`, `-25`, `-50`, `-all`, `Card = 0`, `HiddenUntil = "road-invite"`, placed before
  `midnight-bill`; `Earned` reads `profile.Road.Log.Count` (the last one: every reachable deck, the live count).
- Test hook for C: `RoadState` and `RoadPlay` must be drivable with no Unity and no duel (winner passed in).

### Part B notes

- Scenes, verbatim from ENDGAME-LINES where it gives them: `road-invite` (`when: road`, `place: corkboard`),
  `postcard-0` .. `postcard-10` (`when: roadclear:<n>`), `bus-1` .. `bus-5` (`when: bus:<n>`, `place: bus`), and each
  champion's `roadchamp:<id>` / `roadchampbeat:<id>` scenes. No `{card}` grants in any Road scene.
- `mabel.profile`: an original character, no portrait (like `ladder-top.profile`), `ladder: 0`, no deck she duels with.
- No line over 100 characters. LF endings. The texts check (`--texts-check`) must stay clean.

### Part C notes

- `--road-test`: parse with 0 problems; determinism (`Describe()` twice, and across a save/load); every rule of §2 above;
  strikes, draws, each boon, swaps, Kit's rule, RR7's two strikes, RR10's two decks; the spare seat at 599 and 600 DP;
  route codes pay nothing and grant nothing; **a first clear grants `road:<rank>` once, a second clear doesn't, a route
  code clear doesn't, and after it `AlbumRoad.Earned` and `AlbumSpreads` show that pocket filled, also after save and
  load**; `road-invite` marked seen opens the page; a save with no Road data re-saves byte-identical; an old save file
  loads; New Game+ keeps everything; a live road duel settles as a strike and 0 DP. Each line must fail when its rule is
  broken (say how you checked: break it, see it fail, restore).
- `--road-check [--seeds N]` (default 10,000 per rank, no duels): every constraint of ENDGAME-SPEC §3; gate rejects and
  fallbacks counted (must be 0); oatmeal metrics; all rentals reachable; the predicted clear table beside the
  prototype's (`out-final-10k.txt`).
- `--road-sim --rr N --runs K [--seed S]`: real duels, both seats skill 1.0, the greedy pilot of `road.py play`. Reports
  clear rate, measured p per stop against predicted (flag beyond ±8 points), mean turns, duels past turn 40, draws, and
  per-deck counts. It must be safe to run from a harness copy for hours and print progress lines.
- `Arbitrage.Road.cs`, LedgerCheck and the source guard: ENDGAME-ECONOMY §6, with the keepsake as the one allowed grant.
  The DP proof is "the 11 return 0" (A4 already covers the keepsakes; reference it, don't duplicate it).

### Part D notes

- **Entry:** a "Kit's bus" entry where the hub lists the post-game places, shown only when `Road.IsOpen(profile)`. On a
  save where the Road isn't open, no screen may look or behave differently. When `Road.OpenDue`, raise `Road.OpenEvent`
  so the invite plays (as `LadderDue` does, CampaignScreen.Alley.cs:249); playing it records `road-invite`.
- **Screens:** rank picker with fare and block reason; the start offer (3 rentals with stars, era, the "how" line, one
  reroll); the route strip (6 stops, strikes, poster, town names); the fork; the versus; the swap; the boon offer; the
  run-over and run-cleared panels (Miles, new Log decks, the rank opened, "a card is waiting in your Album" on a first
  clear, with no card shown here: the Album's reveal is the moment); the bus (5 stages, `PayBus`); Mabel's stand
  (catalogue, buy, equip); the Pilot's Log grid. Words from ENDGAME-LINES. Keyboard and pad like the Ladder's screens.
- **Duels:** like Ladder duels (`DuelController.Ladder.cs`), with the rental `.ydk` as the player's deck, no ban list,
  `RoadPlay.FirstPlayer` deciding the toss when it isn't null, `BeginDuel` + save before the duel, `RecordDuel` after,
  never `Profile.LiveDuel`, never the paid result path. `SettleLive` runs at load beside `SettleLiveDuel`.
- **Art, all drawn in code, no card pictures:** deck pins, 8 card backs, 12 mat tints, 6 poster frames, the bus backdrop.
- **`-roadcheck <folder>`** on its own scratch saves, rows that fail when the rule is broken, screenshots in the folder:
  shut before the Gauntlet; the invite; a run started and paid once; reload mid-run (same offer, same route, no second
  fare); a duel won through the test keyboard or the check's result hook; swap and boon; **a rank cleared for the first
  time grants the keepsake, the Album's Road page shows that pocket filled, and it is still filled after a reload**; the
  bus and the stand; no DP moved except fares and bus stages.

## 4. Traps

- `GiveKeepsake` is an instance method on `CardUnlocks`; a null `unlocks` must not lose the clear (the rank still
  counts; the keepsake is given the next time the rank is cleared with `unlocks` present, since `Cleared` alone must not
  block it: gate the grant on `Keepsakes.Given`, not on `Cleared`).
- `System.Random` differs between runtimes only in theory, but route codes must match everywhere: use `SeedRng`.
- `deck-ratings.txt` has a run log above its table and a second section below; read only the numbered rows.
- `history.json` is `campaign/history.json`; root decks have no entry (era from `road.txt`).
- Text files are matched on `"\n"`: LF only. No `bin/` or `obj/` under `src/`.
- `LedgerCheck` reflects every `Ledger` const and fails on an unlisted key: C adds both sinks the moment A adds them.
- `Posters` always drew `poster.Card`; `Card = 0` needs the ink-only branch in `PosterView` before the posters show.
- Only one Unity may have the project open: part D, alone. App checks run muted (`-mute`), at the checks' fast speed,
  one at a time, each with a fresh absolute `-mods` scratch folder, never the owner's save folder.
- Harness builds go to `build/bin/<name>`; long studies run from a copy.

## 5. How to verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/road
dotnet build/bin/road/Ygo.Harness.dll --road-test
dotnet build/bin/road/Ygo.Harness.dll --road-check
dotnet build/bin/road/Ygo.Harness.dll --road-sim --rr 0 --runs 50
dotnet build/bin/road/Ygo.Harness.dll --arbitrage
dotnet build/bin/road/Ygo.Harness.dll --campaign-test
dotnet build/bin/road/Ygo.Harness.dll --deckbuilding-test
dotnet build/bin/road/Ygo.Harness.dll --texts-check
dotnet build/bin/road/Ygo.Harness.dll --album-test
```

App: a fresh build made after the last source change, `-roadcheck`, the Ladder, Album and campaign checks that cover
touched screens, and `-roadsavecheck` plus a Road first clear on a copy of the owner's save, with the original files
compared byte for byte afterwards.

## 6. Owner decisions

Chosen so the build could start; each can change without a redesign.

1. **The 11 reward cards:** see ROAD-REWARDS-2026-11-30.md (recommended list entered in `road.txt`; it is data).
2. **`road.txt` written by the engine agent (Opus), not Sonnet.** (Chosen: format and parser from one author.)
3. **Where the Road is entered:** a "Kit's bus" entry beside the other post-game places, absent until the Gauntlet is
   cleared. (Chosen.) Alternative: a plaque on the Library shelf like the Ladder's.
4. **The run-cleared panel names no card;** it points at the Album, where the pocket's reveal plays. (Chosen: one
   reveal, the Album's.) Alternative: show the card on the results panel too.
5. **An equipped Road card back** replaces the game's drawn back for your own cards in duels; a `mods/cards/back.png`
   still wins. (Chosen.)
6. **Ranks 8-10 are left as designed** until a human has played ranks 0-2 (ENDGAME-SPEC §2). `--road-sim` numbers go in
   "As built".
7. **Mabel has no portrait and the bus is drawn in code** until the owner supplies art. (ENDGAME-SPEC, unchanged.)

## As built (2026-11-30)

Built as specified, with these differences and additions. Agents: Economy Designer (Opus) for JAK-26; engine and
`road.txt` (Opus); story and Mabel (Sonnet); harness (Opus); Unity (Unity Architect, Opus); two independent reviews
(Code Reviewer, Opus), one fix round each; Evidence Collector (Opus); docs (Technical Writer, Sonnet).

**The rewards (JAK-26). Decided (owner, 2026-11-30): the trophy list**, in `campaign/road.txt` as `reward:` lines; the
rule, the checks and the conflicts are in [ROAD-REWARDS-2026-11-30.md](ROAD-REWARDS-2026-11-30.md). The first proposal
is kept there as "First proposal, replaced". No story line named a card from either list.

**Engine.**
- `RoadPlay.RecordDuel` takes exactly one result per `RoadPlay.BeginDuel` (a token of route seed, stop, seat and Kit's
  deck index); any other call changes nothing. `SettleLive` acts once. (Review fix: a repeated result cost a second
  strike, and at Rank 10 could clear the rank.)
- **The one reroll is saved** (`RoadPlay.Reroll` / `Rerolled`, a `roadreroll` save line): after it only the second
  offer's decks can be rented, also after going back to the ranks or a restart. The reroll offer is empty in 11-17% of
  runs (it is drawn last from decks the route doesn't use); then there is no reroll button.
- A run that didn't load whole is dropped at load with nothing counted.
- Fork boons (Detour, Long Way Round, Scouting Report) are not offered after stop 5's win.
- Kit's line is the passed-up line only for a deck the player was shown and didn't take; every wall deck shown counts
  as met.
- Guards: `Ante.Blocked`, both `Brackets.EnterBlocked` and the new `Brackets.StartYours(Profile, Bracket)` refuse while
  a road duel is live; Unity asks `LiveDuels.RoadBlocked` before any other live duel.
- A route-code run advances no counter at all (no run number, runs finished, duels, Miles, Log, rank or keepsake).
- At Rank 10 each of Kit's two decks pays Kit's Miles (that gives the 830 maximum). The Long Way's third seat pays
  like the high road. A pin opens once its deck is beaten **or flown**. The stand totals 12,140 Miles (86 pins).
- The era cap of 15 years is on. Kit's weighted pick doubles decks used 0-1 times elsewhere.
- `Road.MilesFor` / `MaxMilesPerRun` and `Posters.RoadData` read the last `Road.Load` (static); every load reads the
  same file, so nothing differs today.
- Added members beyond §2 are listed in the code's doc comments (`Road.Excluded`, `Host`, `Edge`, `OpenPosters`,
  `RoadRules.TossAt`, `RoadRoute.KitSeed`, `RoadState.EverHeld`, `RerolledRun`, and others).

**Unity.**
- **Entry:** "Kit's bus" is the last tab of the hub's district switch, absent until the Library is open.
- Kit's seat shows Kit's name, face and lines whatever deck Kit holds; the deck's owner's play profile at skill 1.0
  drives it.
- A road duel counts as a campaign duel for the in-duel menu and the dev tools (only Back to duel, Concede, Settings,
  About and Quit). Concede is a strike.
- From bus stage 2 the rank picker has a route code box.
- The equipped back and tint are worn in your duels and cleared for replays; `mods/cards/back.png` still wins.
- `ProjectSetup` now ships `campaign/history.json` (the Road reads deck names, eras and "how" lines from it).
- Checks: `-roadcheck` (70 rows), `-roadsaveclear` on a copy of a real save, with `-roadopen` to open the Library on
  that copy when the save hasn't cleared the Gauntlet. Both refuse the game's own folders. `HoldRoadInvite` keeps the
  invite out of `-albumcheck` and `-roadsavecheck`.

**Left as it is.**
- The "Gone" pocket still reads "Road Rank {n} - Gone" with no card name: the call is in the engine's `Spreads.cs`,
  and the Album was not to change.
- The run-cleared panel has no button to the Album's Road page (no way to open the Album at a spread exists).
- Posters' ink-only branch and the equipped frame are drawn; frame equip in the Locker was not exercised by a check.
- Small visual issues from the evidence pass: the Pilot's Log grid and the pin grid cut a row at the bottom edge with
  no scroll hint; the navy tab on the Road page's note card touches the "Kit" label.
- A hand-edited save can hold a `roadlog` or `roadequip` line naming something that doesn't exist; it is kept and
  ignored. Miles are not cross-checked against Miles earned.

**`--road-sim`: measured against predicted** (100 runs a rank, seed 7, real duels, both seats at skill 1.0, the greedy
pilot; outputs in `build/qa-road-sim/`, not committed):

| RR | Measured clear | Greedy model | Human -5 model |
|---|---|---|---|
| 0 | 48% | 62.7% | 49.9% |
| 1 | 48% | 59.0% | 46.8% |
| 2 | 39% | 54.8% | 42.3% |
| 3 | 33% | - | - |
| 4 | 36% | - | - |
| 5 | 19% | 32.0% | 21.9% |
| 6 | 19% | - | - |
| 7 | 19% | 17.1% | 10.8% |
| 8 | 10% | - | - |
| 9 | 5% | - | - |
| 10 | 5% | 5.0% | 2.3% |

- Ranks 3, 4, 6, 8 and 9 finished after the first write-up (19:40). No model figure was worked out for them ("-").
  The curve has two flat steps (ranks 5-7 at 19%, ranks 9-10 at 5%) and one big drop, from 36% at rank 4 to 19% at
  rank 5; with +-4 to 5 points a figure, only the drop is certain.
- Each figure is +-4 to 5 points. Rank 0 sits at the bottom edge of the 50-65% target; the measured curve follows the
  "human -5" column at ranks 0-5, not the greedy one.
- **The house champion's stop is the outlier:** the pilot won 14, 8, 20, 7 and 11 points less than predicted at stop 3
  (ranks 0, 2, 5, 7, 10). Other stops are mostly inside +-8.
- **Per deck, the ratings mislead most for:** sacred-beast (the pilot won 17% against it, 64% predicted),
  artmage, danger-dark-world, floowandereeze, elfnote and power-patron (20-36 points harder than rated); wind-up,
  kozmo, satellarknight and lunalight are 14-21 points easier. Samples are 12-34 duels a deck: directions, not numbers.
- No stall: 1 duel past turn 40 in about 2,500, none unfinished, no draws. Mean 6.8-7.1 turns.

## Owner decisions after the build

1. **Tuning from the simulator.** Recommended: keep the rank rules as built for the first human playtest, then run a
   Road-only rating correction: a long `--road-sim` (CPU only, overnight, from a copy) that measures each deck as an
   opponent at skill 1.0, written to `road.txt` as per-deck Elo corrections the generator uses in place of the balanced
   bot's rating. It fixes the cause (the champions and a few combo decks are underrated) and never touches a CPU.
   Alternatives: lower the champion's window by about 40 Elo now (quick, blunt), or leave everything and accept
   Rank 0 near 48%.
2. **Kit's last resort.** When nothing fair is left (Rank 6+, the player refused the deck on the last wall), Kit plays
   the window's weakest deck even under the fairness floor, as ENDGAME-SPEC section 3 says. (Kept.) Alternative: let
   Kit reach below the window.
3. **Call the Toss lasts the whole stop**, replays and both Rank 10 decks included, as the prototype did. (Kept; the
   clear rates were tuned on it. ENDGAME-SPEC section 2 said "next duel".)
4. **The reward list's conflicts** (ROAD-REWARDS, "Owner decisions"): Book of Moon is a staple; nine of the 11 can also
   be pulled from packs at their Road rarity. (Recommended: keep the list.)
5. **The owner's save has not cleared the Gauntlet**, so the Road is shut on it until then. The save-copy test opened
   the Library on a scratch copy only.

**Not tested.** Audio by ear (checks run muted). A real gamepad. Windows. Window sizes other than 1280x720. Ranks 1-9
and Rank 10's two-deck sitting through the UI (harness only). Bus stages 2-5 through the UI (route codes at stage 2
were). Scouting Report, Detour and Second Look through the UI. A human playing a run: nobody has.
