# Duel snapshot: CPU lookahead without replaying the duel (JAK-122, JAK-131)

2026-12-18. Status: Stage A (measure and decide) done; Stage B (build) follows this spec.

## What the player gets

CPU moves late in long duels stop taking seconds, and the Cyber Jar summon form opens without a hitch. Nothing else
changes: same CPU decisions, same replays, same saves.

## Stage A: where the time goes

Measured on this Mac (10 cores, `RolloutThreads` 8) with a scratch profiler (`build/qa-snapshot/profile/`, logs in
`build/qa-snapshot/profile-*.log`) on a fresh build of the working tree (`build/bin/snapshot-base`).

| | JAK-122 repro (c2020, 21 vs 35, game 1, seed 573199747) | Typical duel (synchron vs zombies, seed 7) |
|---|---|---|
| Duel | 35 turns, 940 answers, 240 s wall | 11 turns, 520 answers, 2.3 s wall |
| Planner | 104 decisions, 739 rollouts, 236 s wall, slowest 16.1 s | 55 decisions, 307 rollouts, 2.2 s wall, slowest 71 ms |
| Rollout thread-time: create the scratch duel (Lua state, scripts) | 10 s (0.9%) | 3.8 s (46%) |
| Rollout thread-time: replay the answers so far | 1,033 s (92.8%) | 3.5 s (43%) |
| Rollout thread-time: the rest of the turn (the part that is the lookahead) | 70 s (6.3%) | 0.9 s (11%) |
| One full replay at the duel's end, core only | 3,800 ms | 13 ms (+ 11 ms create) |
| Same replay with the C# on top (runner, context, prompt parsing) | 3,800 ms (C# within noise) | 24 ms (C# within noise) |
| The C# alone over the recorded messages | 0.1 ms | 0.1 ms |

- So 89 to 94% of rollout time is spent getting back to where the duel already is. The C# share is nil; Lua script
  loading is 12 ms per rollout, which is half the cost in an ordinary duel and nothing in the slow one.
- In the repro, 13 core steps of about 290 ms each (Main Phase menus from answer 446 on: Special Summon procedure
  checks) are 3,729 of the 3,800 ms. Every later rollout pays all 13 again.
- A typical late decision: repro 4.2 s wall (5 rollouts, 20.7 s thread-time replay, 3 ms tail); typical duel 33 ms.
- `SummonLookahead.Probe` is one create plus one replay: 24 ms at 520 answers here, 132 ms at 705 answers in
  JAK-131's measurement.
- What a perfect snapshot cannot remove: the tail. The repro's worst decision has 10.7 s of tail thread-time (22
  rollouts that each build those 290 ms menus again), about 1.5 to 2 s wall on 8 threads.

## Options (recommendation first)

**B+A. Warm scratch duels that snapshot and restore in place (chosen).** Each planner keeps a few scratch duels
("lanes"). A lane follows the real duel by being fed only the new answers since it was last used. Before a rollout the
lane's core state is saved; after it, restored. The save is a copy of the duel's whole heap, which works because a
fourth core patch puts each scratch duel's memory in one private region at a fixed address.
Cost: one core patch (about 300 lines, mostly a new file), about 500 lines of C#. Risk: medium; a missed allocation
would corrupt a scratch duel (never the real one), see "Why this is safe". Gain: removes create and replay (89 to 94%
of rollout time); each lane pays the duel's core time once instead of once per rollout.

**A alone, a true clone (copy a duel into a second, independent duel): rejected.** The core's state is a graph of raw
pointers (`card`, `effect`, `group`, containers keyed by pointer, the `processor_unit` variant stack) tied to a Lua
state that holds closures, upvalues, registry references and suspended coroutines (`interpreter::coroutines`: an
effect's cost/target/operation yields in the middle of a script while the core asks a player something). Lua has no
API to copy a state or a suspended coroutine. A clone would need a relocating deep copy of both heaps: either a
hand-written copy of every core structure plus a patched Lua, or a pointer-fixup pass that must know which words are
pointers. Weeks of work, a patch touching most of the core, and every upstream core update would break it. Saving and
restoring at the same address needs none of that: no pointer changes value.

**B alone, warm scratch duels with no core change: rejected.** A rollout uses its scratch duel up. Without a way to
rewind it, the pool must rebuild each used duel by replaying from turn 1, so the total work is the same and only moves
to the background. CPU-vs-CPU runs (the Capsule rating that surfaced this) would gain nothing.

**C. Process-level copy (`fork`): rejected.** A forked .NET or Unity process is not safe (only the calling thread
survives), and Windows has no `fork`. A native helper process that forks per rollout would work on the Mac only and
would move every prompt across a pipe.

**D. Cheaper replay (cached scripts, no parsing): rejected as the fix.** Parsing is already free (0.1 ms). Caching
compiled scripts would save the 12 ms create per rollout, which is half of an ordinary duel's rollout but 1% of the
slow one, and the lanes of B+A already remove it (a lane loads its scripts once).

**Not in this change:** cheaper Extra Deck summon checks in the core (the 290 ms menus; JAK-122's old option 2). They
now set the floor for the repro's slow decisions; a ticket is filed.

## Design

```
real duel (unchanged, plain heap) --answers--> ResponseLog
                                                  |
ScratchPool (one per ResponseLog) ---------------+
  lane 1..N: core duel in its own arena + journal of what the core said so far
     CatchUp: feed the new answers, record statuses and messages, SaveState
     Rent:    RestoreState, hand out a Duel view = journal first, then the live lane
rollout: the same C# as today (runner, context, fed seats) on the view
```

### Core patch `patches/ygopro-core/0004-duel-arena-snapshot.patch`

New file `arena.cpp`/`arena.h`, small edits to `ocgapi.cpp`, `ocgapi.h`, `interpreter.cpp`, `meson.build`
(and `premake5.lua`/`Android.mk` source lists, for completeness).

- **Arena.** A region reserved at creation (`mmap` `PROT_NONE` + `mprotect` on growth; Windows `VirtualAlloc`
  `MEM_RESERVE` + `MEM_COMMIT` on growth), default reserve 1 GiB of address space, committed in 1 MiB steps. Inside:
  a header, then a deterministic size-class allocator (bump pointer plus per-class free lists, 16-byte alignment,
  `realloc` in place when the class allows). All allocator state lives in the arena, so a restore rewinds it too.
- **Routing.** A `thread_local` "current arena" set by an RAII guard at every `OCG_*` entry that takes a duel
  (nesting-safe: the script reader re-enters `OCG_LoadScript`). The library defines the replaceable
  `operator new`/`delete` family (plain, array, nothrow, aligned) with hidden visibility: current arena set, allocate
  there; else `malloc`. `delete`: pointer inside the current arena, arena free; else `free`. Lua gets the same arena
  through `lua_newstate(alloc, arena)` instead of `luaL_newstate`. A duel made by `OCG_CreateDuel` has no arena and
  behaves exactly as before.
- **Why that covers everything.** `nm -u libocgcore.dylib` today lists, from the C++ runtime, only the four
  `operator new`/`delete` symbols, `__next_prime` and exception plumbing; the core uses no `std::string`, no
  `std::function`, no streams. Lua's only allocation path is its allocator function. `tools/build_core.sh` checks
  after the build that the library no longer imports `operator new`/`delete`.
- **Arena full or commit refused:** the arena is marked failed, allocation falls back to `malloc` so nothing
  crashes, and save/restore report failure from then on (the C# drops the lane).
- **C API** (all `OCGAPI`, added to `ocgapi.h`):

```c
/* 1 when this library has the calls below. */
OCGAPI int OCG_ArenaVersion(void);
/* Like OCG_CreateDuel, with the duel's memory in a private arena. reserve_bytes 0: the default (1 GiB of address space). */
OCGAPI int OCG_CreateDuelInArena(OCG_Duel* out_ocg_duel, const OCG_DuelOptions* options, uint64_t reserve_bytes);
/* Copies the duel's arena (up to its high-water mark) into the duel's one save slot. 1 ok, 0 failed or not an arena duel. */
OCGAPI int OCG_DuelSaveState(OCG_Duel ocg_duel);
/* Copies the save slot back. 1 ok, 0 nothing saved or not an arena duel. Only between calls, never from a callback. */
OCGAPI int OCG_DuelRestoreState(OCG_Duel ocg_duel);
/* Bytes of the arena in use (high-water mark); 0 for a plain duel. */
OCGAPI uint64_t OCG_DuelArenaUsed(OCG_Duel ocg_duel);
/* Bytes the arena holds: committed pages plus the save slot (what the memory cap counts); 0 for a plain duel. */
OCGAPI uint64_t OCG_DuelArenaHeld(OCG_Duel ocg_duel);
```

  Added in the fix round (2026-12-18): `OCG_DuelArenaHeld`. `OCG_ArenaVersion` returns 0 and `OCG_CreateDuelInArena`
  refuses on builds where the `operator new`/`delete` replacements are not hidden inside the library (anything but
  the meson shared builds for macOS and Windows): Linux and Android play on the replay path.

  `OCG_DestroyDuel` frees an arena duel by running `~duel()` under the guard, then unmapping the region and freeing
  the save slot. `OCG_GetVersion` stays 11.0.

### Engine C#

`src/Ygo.Engine/Native/OcgApi.cs`: the six imports above.

`src/Ygo.Engine/Duel.cs`:

```csharp
/// True when the loaded core has the arena calls and YGO_NO_SNAPSHOT is not 1. Probed once; an old core
/// (EntryPointNotFoundException) gives false.
public static bool SnapshotSupported { get; }
public Duel(ICardDataProvider cards, IScriptProvider scripts, DuelSettings settings, bool arena = false);
public bool InArena { get; }
public bool SaveState();
public bool RestoreState();
public long ArenaBytes { get; }
/// Recording: Start, Process, GetMessages and SetResponse are appended to the journal as they happen.
internal DuelJournal? Recording { get; set; }
/// A duel that answers Start/Process/GetMessages from `journal` (checking each SetResponse against it) and, once the
/// journal is used up, passes every call to `lane`'s core duel. It does not own the native duel.
internal static Duel View(Duel lane, DuelJournal journal);
```

`DuelRecipe.Create(bool arena = false)` (`DuelRunner.cs`).

`src/Ygo.Engine/Scratch/DuelJournal.cs` (internal): the ordered list of entries (Start; Process + status;
GetMessages + messages; SetResponse + bytes). A view call that does not match the next entry, or a `QueryLocation`
while entries remain, throws `ScratchMismatchException` (derives from `Exception` directly, **not**
`InvalidOperationException`: `RolloutCore` turns that one into "a bad line").

`src/Ygo.Engine/Scratch/ScratchLane.cs` (internal, `IDisposable`):

```csharp
public ScratchLane(DuelRecipe recipe);                       // recipe.Create(arena: true), Recording on
public int Fed { get; }                                      // answers fed so far
public bool Broken { get; }
/// Checks the answers already fed are still the log's first `Fed` (same bytes); feeds answers[Fed..count) with a raw
/// pump (Process, GetMessages, SetResponse at each Awaiting); the core must end Awaiting with `count` answers fed;
/// then SaveState. False (and Broken) on any miss.
public bool CatchUp(IReadOnlyList<byte[]> answers, int count);
/// RestoreState, then a view over the journal. One renter at a time.
public Duel Rent();
public long Bytes { get; }                                   // arena in use + save slot
```

`src/Ygo.Engine/Scratch/ScratchPool.cs`:

```csharp
public sealed class ScratchPool : IDisposable
{
    /// The pool of a duel, keyed by its ResponseLog (ConditionalWeakTable); null when !Duel.SnapshotSupported.
    public static ScratchPool? For(DuelRecipe recipe, ResponseLog log);
    /// Runs `body` on a scratch duel that stands where the log's first `count` answers lead, on the calling thread.
    /// False when no lane could be had (over the memory cap, lane broken): the caller uses the replay path.
    /// A ScratchMismatchException from `body` marks the lane broken and is rethrown.
    public bool TryRun(int count, Action<Duel> body);
    public static void Release(ResponseLog log);             // DuelRunner calls it when its duel finishes
    public static void ReleaseAll();
    /// Process-wide cap on lane memory (arena + save slot), default 768 MiB, YGO_SNAPSHOT_MB overrides. Over it: an
    /// idle lane of the least recently used pool is disposed; none idle, TryRun returns false.
    public static long MaxBytes { get; set; }
    // Counters, process-wide (Interlocked): for tests and reports.
    public static long LanesCreated, LanesDisposed, LiveLanes, LiveBytes, CatchUpTicks, SaveTicks, RestoreTicks, Overflows;
    public static event Action<string>? Warning;             // raised once per kind of failure
}
```

A pool has at most `TurnPlanner.RolloutThreads` lanes, made on demand. A finalizer disposes lanes a caller forgot;
`GC.AddMemoryPressure` matches lane bytes.

`TurnPlanner` (`TurnPlanner.cs`, `TurnPlanner.Combo.cs`): `RolloutCore` and ComboSearch's rollout get their duel from
one helper. Fast path: `ScratchPool.For(_recipe, _log)?.TryRun(_log.Responses.Count, duel => ...)` with the body
unchanged (same runner, context, fed seats; the view replays the journal through them, so the C# sees exactly what a
real replay shows it). Rules:

- A decision is scored entirely on one path. Any `ScratchMismatchException`, a `false` from `TryRun`, or a fast
  rollout whose feed diverged or was not exhausted makes the planner score the **whole decision again on the replay
  path** (today's code, kept as is). `ScratchPool.Warning` fires once per failure kind.
- New counters on `TurnPlanner` (static): `FastRollouts`, `ReplayRollouts`, `FastFallbacks`, `ScratchDisagreements`.
- `TurnPlanner.UseScratch` (static, default true) turns the fast path off; `TurnPlanner.VerifyScratch` (static,
  default false, env `YGO_VERIFY_SNAPSHOT=1`) runs every rollout on both paths, compares score and
  `firstInterruptible` exactly, counts a difference in `ScratchDisagreements` and uses the replay result.
- The existing `CreateTicks`/`ReplayTicks`/`TailTicks` keep their meaning (on the fast path "replay" is the journal).

`SummonLookahead.Probe` (`Interactive/SummonLookahead.cs`): the same pool with its own body. A scratch failure reruns
today's path; a legitimate `null` does not. Same signature.

`DuelRunner`: when the duel finishes and it has a log, `ScratchPool.Release(log)`.

### Why this is safe

- The real duel never runs in an arena and is never saved or restored. A lane is a separate core duel.
- Restoring at the same address leaves every pointer valid: the duel object, the Lua state, suspended coroutines,
  the RNG, message buffers. Pointers out of the arena go only to code, static data and the C# callback payload,
  none of which move.
- The core is already address-independent (patch 0002, and today's rollouts and replays depend on it).
- A rollout's C# is not copied or cloned; it is rebuilt by the same code from the same core output.

## Determinism: how it is proved

Harness flag `--snapshot-test` (new file `src/Ygo.Harness/SnapshotTest.cs`), rows that each fail without their part:

1. **Core save/restore identity.** Arena duel: play to answer k, save, play to the end collecting messages, restore,
   play again: both message streams equal each other and a plain duel's. Several k, several deck pairs.
2. **Isolation.** A plain real duel and a lane side by side: run a lane rollout to the turn's end; the real duel's
   next messages and `QueryLocation` buffers are unchanged, and the lane after restore gives the same query buffers
   as before the rollout.
3. **Both paths agree.** N CPU-vs-CPU duels with `VerifyScratch`: zero `ScratchDisagreements`, zero `FastFallbacks`,
   `FastRollouts` above zero.
4. **Same response logs.** The same seeds with `UseScratch` on and off: response logs byte-identical.
5. **Fallback.** A lane forced to fail (mutants `YGO_SNAPSHOT_MUTANT=mismatch|nosave|query`): the decision equals the
   replay path's, `FastFallbacks` counts, one warning.
6. **Memory.** 2,000 save/rollout/restore cycles on one lane and 300 pools made and released: `ArenaBytes` and
   process RSS flat after warm-up (report the numbers); `LiveLanes` back to 0.
7. **Old core.** With `YGO_NO_SNAPSHOT=1`: `SnapshotSupported` false, duels run, zero fast rollouts.
8. **Probe.** `SummonLookahead.Probe` on both paths gives equal runs on the reveal test's duels.

Rows added in the fix round: 9 (a lane that cannot be created: no crash, nothing leaked), 10 (a catch-up that throws
drops the lane), 11 (the memory cap: eviction and overflow, same logs), 12 (ComboSearch on lanes), 13 (threads
contending for one pool), 14 (a log changed under a lane: rebuild), 15 (pools dropped without Release are cleaned up
by the finalizer). Row 7 also runs against the pre-patch library.

Mutants for the evidence pass (set by the harness only, `--mutant <name>`): `leak` (lane rollout skips the restore),
`stale` (lane skips the catch-up), `drop` (journal drops one message), `mismatch`, `nosave`, `query`, `pumpfault`.
Each must turn a row red.

Outside the test: `--matrix` or `--rate-decks` on a fixed seed set before and after with logs compared, `--reveal-test`
(replay hashes), and the list in CLAUDE.md.

## Windows

`unity/Assets/Plugins/Windows/x86_64/ocgcore.dll` is cross-built on this Mac by `tools/build_core.sh --windows`
(Homebrew `mingw-w64`, installed here; static C++ runtime, so the `operator new` replacement stays inside the DLL).
So the new DLL **can be built here**, and the patch is written for both (`VirtualAlloc`, no POSIX-only calls outside
`#ifdef`). It **cannot be run here** (no Windows, no Wine). An old DLL is safe: the entry points are missing,
`SnapshotSupported` is false and the game plays on today's path.

## Build and placement

- `tools/build_core.sh` applies 0004 like the others and gains `--out <dir>`: build in `<dir>/build-mac` (and
  `<dir>/build-win` with `--windows`), copy the libraries to `<dir>`, touch nothing under `unity/` or
  `vendor/ygopro-core/build`. Without `--out` it behaves as today.
- During Stage B the patched core lives in `build/snapshot-core/`; harness builds go to `build/bin/snapshot-*` and get
  that library copied over theirs. `src/Ygo.Harness.csproj` picks up `vendor/ygopro-core/build/libocgcore.dylib` when
  it exists, so that folder is not rebuilt until the evidence pass is green.

## Owner decisions

1. **Ship the Windows DLL untested?** Chosen default: no. The rebuilt `ocgcore.dll` stays in `build/snapshot-core/`
   and the committed one is left alone; the Windows game keeps today's path until `--snapshot-test` has run green on
   the PC. Alternative: commit the rebuilt DLL now and test on the PC before the next Windows release.
2. **Memory for lanes.** Chosen default: a process-wide cap of 768 MiB, lanes over it fall back to the replay path
   (same decisions, slower). Final number after the builder measures a lane's size.
3. **The 290 ms Main Phase menus** stay (core Special Summon procedure checks). Chosen default: a separate ticket.
4. **Replace the Mac plugin** (`unity/Assets/Plugins/macOS/libocgcore.dylib`) and the harness's core
   (`vendor/ygopro-core/build`): not done yet. Both happen with one run of `tools/build_core.sh` (no `--out`). Held
   back because the board work (JAK-95) was using the Unity project and nothing of this change has run inside Unity.
   Until then the app and ordinary harness builds load the old core, find no arena calls and play on the replay path.
   Recommended: run it when the board stage is pushed, then one app check of a CPU duel.

## Results (2026-12-19, evidence pass on a fresh build, machine under other load)

| | Before | After |
|---|---|---|
| JAK-122 repro duel, wall | 262.0 s | 17.5 s (same result line; 739 rollouts, all on lanes, 0 fallbacks) |
| Its slowest decision | 16,060 ms | 1,328 ms |
| `--games 20`, expert bots | 20.9 s | 3.5 s (identical output) |
| `--games 20`, default bots (no planner) | 1.0 s | 1.0 s |
| `--rate-decks --skilled --rounds 2 --seed 11` | 278 s, peak RSS 357 MB | 49 s, peak RSS 1,006 MB (identical output) |
| `SummonLookahead.Probe`, first of a duel at 705 answers | 128 ms | 89 ms |
| The same, 154 probes over a staged Cyber Jar duel | 1,554 ms | 46 ms |

A lane takes 5 to 9 MiB (arena plus save slot); a save 0.24 ms, a restore 0.06 ms. Same decisions: 60 planner duels
over 12 deck pairs, 20,320 answers, byte-identical between the old and the new build. Not tested: Windows at run time,
anything inside Unity, Linux/Android (they report no snapshot support). Follow-ups: JAK-132 (the 290 ms menus),
JAK-133 (release lanes when a duel is quit), JAK-134 (ComboSearch's time budget), JAK-135 (lane memory).
