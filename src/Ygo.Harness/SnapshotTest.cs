using System.Diagnostics;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;
using Ygo.Engine.Scratch;

namespace Ygo.Harness;

/// <summary>
/// `--snapshot-test [--row N[,N]] [--duels N] [--mutant leak|stale|drop|mismatch|nosave|query|pumpfault|clock|share|notrim] [--verbose]` (JAK-122, JAK-131, JAK-134, JAK-135;
/// docs/dev/DUEL-SNAPSHOT-SPEC-2026-12-18.md "Determinism: how it is proved"): the duel snapshot's rows, each failing without
/// its part.
/// <list type="number">
/// <item>Core save/restore identity: an arena duel saved at answer k (several k, some in the middle of a chain's resolution,
/// where a Lua coroutine is suspended) plays to the end twice, restored in between: both message streams equal each other and
/// a plain duel's. Reports arena bytes and save/restore times.</item>
/// <item>Isolation: a plain duel and a lane side by side; a lane rollout to the turn's end changes neither the plain duel's
/// next messages and query buffers, nor (after restore) the lane's query buffers.</item>
/// <item>Both paths agree: CPU-vs-CPU duels with VerifyScratch: zero disagreements, zero fallbacks, fast rollouts above zero.</item>
/// <item>Same response logs: the same seeds with UseScratch on and off give byte-identical answer logs.</item>
/// <item>Fallback: lanes forced to fail (mismatch, nosave, query): the same logs as the replay path, FastFallbacks counts,
/// one warning per kind.</item>
/// <item>Memory: 2,000 save/rollout/restore cycles on one lane and 300 pools made and released: arena bytes and RSS flat
/// after warm-up, LiveLanes back to 0.</item>
/// <item>Old core: child processes with YGO_NO_SNAPSHOT=1 and with the pre-patch library (a copy of this harness in
/// build/bin/snapshot-oldcore with build/bin/snapshot-base's libocgcore.dylib): SnapshotSupported false, zero fast rollouts,
/// the same answer log as this process.</item>
/// <item>Probe: SummonLookahead.Probe on both paths gives equal runs on the reveal test's duels.</item>
/// <item>A lane whose duel cannot be made (no constant.lua; a child process): no finalizer crash, no leaked arena.</item>
/// <item>A fault in the middle of a catch-up drops the lane (it is never rented half fed).</item>
/// <item>Memory cap: a small cap reaches eviction and the overflow path; logs stay identical.</item>
/// <item>ComboSearch on lanes (verify mode, an unlimited search budget): zero disagreements, zero fallbacks, same log.</item>
/// <item>Contention: more rollouts than lanes from many threads on one pool: every rollout that ran equals a plain duel's.</item>
/// <item>Stale rebuild: a log changed under a lane: the lane is rebuilt and the rollout equals a plain duel's.</item>
/// <item>Finalizers: pools dropped without Release: LiveLanes and LiveBytes come back after a GC.</item>
/// </list>
/// Row 17 (JAK-134): ComboSearch's budget is work, not time. The same duels under a clock that stands still and one that jumps
/// 400 ms at every look give the same logs, with the default budget and with one small enough to cut searches short, and the
/// time guard never trips; each half of the budget (steps, answers replayed) stops at the same lines on both rollout paths; a guard that does trip is counted and warned about. Mutant clock: the 900 ms time budget from
/// before, whose logs must differ.
/// Row 18 (JAK-135): duels played side by side share the processors, so ten of them don't hold eight lanes each. Lanes made
/// while a duel was alone go once others run (also in the middle of a planner's duel); a duel beside ten others runs one rollout at a time on one lane, and gives
/// the same log as alone; a duel alone again gets everything back. Mutants: share (every duel takes the most, as
/// before), notrim (lanes made while alone stay).
/// `--mutant` (or YGO_SNAPSHOT_MUTANT, read here: the engine never reads it) breaks one part on purpose: leak (a rollout skips
/// the restore), stale (a lane skips the catch-up), drop (the journal drops one message), mismatch, nosave, query, pumpfault,
/// clock (row 17), share and notrim (row 18) must each turn a row red.
/// </summary>
public static class SnapshotTest
{
    private static ICardDataProvider _cards = null!;
    private static IScriptProvider _scripts = null!;
    private static string _root = "";
    private static bool _verbose;
    private static int _failures;

    private static readonly (string a, string b, int seed)[] Pairs =
    {
        ("classic", "modern", 11), ("stall-burn", "zombies", 12), ("synchron", "warriors", 13),
        ("mekk-knight-invoked", "gadgets", 14), ("kit-swordsoul", "zombies-2011", 15), ("classic-2011", "warriors-2011", 16),
        ("stall-burn", "classic", 17), ("mekk-knight-invoked", "synchron", 18),
    };

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string root, string[] args)
    {
        _cards = cards;
        _scripts = scripts;
        _root = root;
        _verbose = args.Contains("--verbose");
        string? Arg(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        // The mutant switch is the harness's: the engine never reads the environment for it.
        var mutantArg = Arg("--mutant") ?? Environment.GetEnvironmentVariable("YGO_SNAPSHOT_MUTANT");
        if (!string.IsNullOrEmpty(mutantArg)) ScratchPool.Mutant = mutantArg;
        if (args.Contains("--child-probe")) return ChildProbe();
        if (args.Contains("--child-badlane")) return ChildBadLane();
        var rows = Arg("--row")?.Split(',').Select(int.Parse).ToHashSet() ?? Enumerable.Range(1, 18).ToHashSet();
        int duels = int.TryParse(Arg("--duels"), out var d) ? d : 0;
        ScratchPool.Warning += w => { if (_verbose) Console.WriteLine($"    [warning] {w}"); };
        Console.WriteLine($"snapshot test: core {Duel.CoreVersion}, SnapshotSupported {Duel.SnapshotSupported}, RolloutThreads {TurnPlanner.RolloutThreads}"
                          + (ScratchPool.Mutant != null ? $", MUTANT {ScratchPool.Mutant}" : ""));
        if (!Duel.SnapshotSupported)
        {
            Console.WriteLine("FAIL: this core has no duel arenas (build it with tools/build_core.sh --out build/snapshot-core)");
            return 1;
        }
        var total = Stopwatch.StartNew();
        if (rows.Contains(1)) Row1();
        if (rows.Contains(2)) Row2();
        if (rows.Contains(3)) Row3(duels > 0 ? duels : 8);
        if (rows.Contains(4)) Row4(duels > 0 ? duels : 8);
        if (rows.Contains(5)) Row5();
        if (rows.Contains(6)) Row6();
        if (rows.Contains(7)) Row7();
        if (rows.Contains(8)) Row8();
        if (rows.Contains(9)) Row9();
        if (rows.Contains(10)) Row10();
        if (rows.Contains(11)) Row11();
        if (rows.Contains(12)) Row12();
        if (rows.Contains(13)) Row13();
        if (rows.Contains(14)) Row14();
        if (rows.Contains(15)) Row15();
        if (rows.Contains(16)) Row16();
        if (rows.Contains(17)) Row17();
        if (rows.Contains(18)) Row18();
        Console.WriteLine($"snapshot test: {(_failures == 0 ? "all rows passed" : $"{_failures} FAILED")} ({total.Elapsed.TotalSeconds:F0} s)");
        return _failures == 0 ? 0 : 1;
    }

    private static void Check(string row, bool ok, string detail)
    {
        if (!ok) _failures++;
        Console.WriteLine($"  {(ok ? "PASS" : "FAIL")} {row}: {detail}");
    }

    private static Deck LoadDeck(string name) => Deck.LoadYdk(Path.Combine(_root, "decks", name + ".ydk"));

    private static DuelRecipe Recipe(string a, string b, int seed) => new DuelRecipe
    {
        Cards = _cards, Scripts = _scripts, Settings = new DuelSettings { Seed = (ulong)seed }, Deck0 = LoadDeck(a), Deck1 = LoadDeck(b),
    };

    private static long Rss()
    {
        using var p = Process.GetCurrentProcess();
        p.Refresh();
        return p.WorkingSet64;
    }

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    // ------------------------------------------------------------ Plain duels and raw pumps

    /// <summary>A CPU-vs-CPU duel (generic bots, no planner: quick) on a plain duel; its answer log.</summary>
    private static List<byte[]> QuickLog(DuelRecipe recipe, int seed, bool random = false)
    {
        var log = new ResponseLog();
        using var duel = recipe.Create();
        var ctx = new DuelContext(duel, _cards);
        IDuelist Bot(int seat) => random ? new RandomDuelist("r" + seat, seed * 2 + seat, _cards) : new SmartDuelist(seat == 0 ? "a" : "b", seed * 2 + seat, ctx);
        var runner = new DuelRunner(duel, Bot(0), Bot(1), log);
        runner.MessageReceived += ctx.Observe;
        runner.Run(3000);
        return log.Responses;
    }

    /// <summary>Process / GetMessages / SetResponse straight on the core, answers from a log (as a lane's catch-up does).</summary>
    private sealed class Pump
    {
        public readonly Duel D;
        private readonly IReadOnlyList<byte[]> _log;
        public int Fed;
        public bool Started, Ended;
        public readonly List<byte[]> Messages = new();
        /// <summary>At each answer awaited: messages so far, and whether a chain link was resolving (a Lua coroutine suspended).</summary>
        public readonly List<(int messages, bool resolving)> Awaits = new();
        private bool _resolving;

        public Pump(Duel d, IReadOnlyList<byte[]> log) { D = d; _log = log; }

        public void To(int answers)
        {
            if (!Started) { D.Start(); Started = true; Step(); }
            while (Fed < answers && Fed < _log.Count && !Ended) { D.SetResponse(_log[Fed++]); Step(); }
        }

        public void ToEnd() => To(_log.Count);

        private void Step()
        {
            while (true)
            {
                var st = D.Process();
                foreach (var m in D.GetMessages())
                {
                    Messages.Add(m);
                    if (m[0] == Msg.ChainSolving) _resolving = true;
                    else if (m[0] == Msg.ChainSolved || m[0] == Msg.ChainEnd) _resolving = false;
                }
                if (st == DuelStatus.Awaiting) { Awaits.Add((Messages.Count, _resolving)); return; }
                if (st == DuelStatus.End) { Ended = true; return; }
            }
        }
    }

    /// <summary>FNV-1a over messages (and anything else added): equal streams, equal values.</summary>
    private sealed class Hash
    {
        public ulong Value = 14695981039346656037UL;
        public void Add(byte[] message)
        {
            var v = Value;
            foreach (var b in message) { v ^= b; v *= 1099511628211UL; }
            v ^= 0xFF; v *= 1099511628211UL;
            Value = v;
        }
        public void Add(int x) => Add(BitConverter.GetBytes(x));
    }

    private static ulong LogHash(IEnumerable<byte[]> log)
    {
        var h = new Hash();
        foreach (var a in log) h.Add(a);
        return h.Value;
    }

    private static int FirstDifference(IReadOnlyList<byte[]> a, IReadOnlyList<byte[]> b)
    {
        int n = Math.Min(a.Count, b.Count);
        for (int i = 0; i < n; i++)
            if (!a[i].AsSpan().SequenceEqual(b[i])) return i;
        return a.Count == b.Count ? -1 : n;
    }

    private static byte[] QueryAll(Duel duel)
    {
        var bytes = new List<byte>();
        for (byte p = 0; p < 2; p++)
            foreach (var loc in new[] { Location.MZone, Location.SZone, Location.Hand, Location.Grave, Location.Removed, Location.Extra, Location.Deck })
                bytes.AddRange(duel.QueryLocationRaw(p, loc, QueryParser.BoardFlags));
        return bytes.ToArray();
    }

    // ------------------------------------------------------------ Row 1

    private static void Row1()
    {
        Console.WriteLine("row 1: core save/restore identity");
        int pairs = 0, points = 0, midChain = 0;
        long saveTicks = 0, restoreTicks = 0;
        int saves = 0, restores = 0;
        var startBytes = new List<long>();
        var lateBytes = new List<long>();
        foreach (var (a, b, seed) in Pairs.Take(6))
        {
            var recipe = Recipe(a, b, seed);
            var log = QuickLog(recipe, seed);
            Pump plain;
            using (var pd = recipe.Create()) { plain = new Pump(pd, log); plain.ToEnd(); }
            // Save points: the start, a spread over the duel, and up to three in the middle of a chain's resolution.
            var ks = new SortedSet<int> { 0, log.Count / 4, log.Count / 2, 3 * log.Count / 4, Math.Max(0, log.Count - 1) };
            var resolvingAt = Enumerable.Range(0, plain.Awaits.Count).Where(i => plain.Awaits[i].resolving).ToList();
            foreach (var i in new[] { 0, resolvingAt.Count / 2, resolvingAt.Count - 1 }.Where(i => i >= 0 && i < resolvingAt.Count)) ks.Add(resolvingAt[i]);
            bool pairOk = true;
            string detail = "";
            foreach (int k in ks)
            {
                using var duel = recipe.Create(arena: true);
                var pump = new Pump(duel, log);
                pump.To(k);
                int at = pump.Messages.Count;
                bool resolving = k < plain.Awaits.Count && plain.Awaits[k].resolving;
                long t0 = Stopwatch.GetTimestamp();
                bool saved = duel.SaveState();
                saveTicks += Stopwatch.GetTimestamp() - t0; saves++;
                long bytesAtSave = duel.ArenaBytes;
                if (k == 0) startBytes.Add(bytesAtSave);
                if (k == Math.Max(0, log.Count - 1)) lateBytes.Add(bytesAtSave);
                var query0 = QueryAll(duel);
                pump.ToEnd();
                var first = pump.Messages.Skip(at).ToList();
                var runs = new List<List<byte[]>> { first };
                bool restoredOk = true;
                for (int again = 0; again < 2; again++)
                {
                    long t1 = Stopwatch.GetTimestamp();
                    restoredOk &= duel.RestoreState();
                    restoreTicks += Stopwatch.GetTimestamp() - t1; restores++;
                    restoredOk &= duel.ArenaBytes == bytesAtSave && QueryAll(duel).AsSpan().SequenceEqual(query0);
                    var again2 = new Pump(duel, log) { Started = true, Fed = k };
                    again2.ToEnd();
                    runs.Add(again2.Messages);
                }
                var reference = plain.Messages.Skip(at).ToList();
                int d1 = FirstDifference(reference, runs[0]), d2 = FirstDifference(reference, runs[1]), d3 = FirstDifference(reference, runs[2]);
                bool ok = saved && restoredOk && d1 < 0 && d2 < 0 && d3 < 0 && reference.Count > 0 || (saved && restoredOk && reference.Count == 0 && runs.All(r => r.Count == 0));
                points++;
                if (resolving) midChain++;
                if (_verbose || !ok)
                    Console.WriteLine($"    {a} vs {b} k={k}{(resolving ? " (mid-chain)" : "")}: saved {saved}, restore ok {restoredOk}, {reference.Count} messages after; first difference plain/run1/run2/run3 {d1}/{d2}/{d3}; arena {bytesAtSave / 1024} KiB");
                if (!ok) { pairOk = false; detail = $"k={k}"; }
            }
            pairs++;
            Check($"row 1 {a} vs {b} (seed {seed}, {log.Count} answers, save points {string.Join(",", ks)})", pairOk,
                pairOk ? $"{ks.Count} save points, {ks.Count(k => k < plain.Awaits.Count && plain.Awaits[k].resolving)} mid-chain: all runs equal the plain duel" : "differs at " + detail);
        }
        Check("row 1 coverage", pairs >= 6 && midChain >= 6, $"{pairs} deck pairs, {points} save points, {midChain} in the middle of a chain's resolution");
        Console.WriteLine($"    arena bytes at start: {string.Join(", ", startBytes.Select(x => $"{x / 1024 / 1024.0:F1} MiB"))}");
        Console.WriteLine($"    arena bytes late (last answer): {string.Join(", ", lateBytes.Select(x => $"{x / 1024 / 1024.0:F1} MiB"))}");
        Console.WriteLine($"    save: {saves} took {Ms(saveTicks) / Math.Max(1, saves):F2} ms each; restore: {restores} took {Ms(restoreTicks) / Math.Max(1, restores):F2} ms each");
    }

    // ------------------------------------------------------------ Row 2

    /// <summary>Answers the log's answers, then plays as the generic bot (a stand-in rollout; random without a context).</summary>
    private sealed class FedRandom : IDuelist
    {
        private readonly IReadOnlyList<byte[]> _log;
        private readonly int _count;
        private readonly IDuelist _policy;
        public int Next;
        public bool Exhausted => Next >= _count;
        public FedRandom(IReadOnlyList<byte[]> log, int count, int seed, DuelContext? ctx = null)
        {
            _log = log;
            _count = count;
            _policy = ctx != null ? new SmartDuelist("r", seed, ctx) : new RandomDuelist("r", seed, _cards);
        }
        public void OnPhaseChanged() => _policy.OnPhaseChanged();
        public byte[]? Respond(Prompt prompt, int attempt) => Next < _count ? _log[Next++] : _policy.Respond(prompt, attempt);
    }

    /// <summary>A rollout on a view: the journal, then the generic bot to the end of the turn (at most `limit` steps after).</summary>
    private static int RandomRollout(Duel view, IReadOnlyList<byte[]> log, int count, int seed, int limit = 400, bool toTurnEnd = true, Hash? hash = null)
    {
        var ctx = new DuelContext(view, _cards);
        var seat = new FedRandom(log, count, seed, ctx);
        var runner = new DuelRunner(view, seat, seat);
        runner.MessageReceived += ctx.Observe;
        if (hash != null) runner.MessageReceived += hash.Add;
        bool turnOver = false;
        runner.MessageReceived += m => { if (toTurnEnd && seat.Exhausted && m[0] == Msg.NewTurn) turnOver = true; };
        int steps = 0;
        try
        {
            while (!turnOver && runner.Step())
                if (seat.Exhausted && ++steps > limit) break;
        }
        catch (InvalidOperationException) { }
        return steps;
    }

    private static void Row2()
    {
        Console.WriteLine("row 2: isolation (a plain duel and a lane side by side)");
        foreach (var (a, b, seed) in Pairs.Take(3))
        {
            var recipe = Recipe(a, b, seed);
            var log = QuickLog(recipe, seed);
            int k = log.Count / 2;
            // The reference: the plain duel's messages after answer k, played alone.
            Pump reference;
            using (var rd = recipe.Create()) { reference = new Pump(rd, log); reference.ToEnd(); }
            using var plainDuel = recipe.Create();
            var plain = new Pump(plainDuel, log);
            plain.To(k);
            int at = plain.Messages.Count;
            var plainQuery = QueryAll(plainDuel);
            using var lane = new ScratchLane(recipe);
            bool caught = lane.CatchUp(log, k);
            var laneView0 = lane.Rent();
            // Lane query buffers before any rollout (the view is at the journal's end after replaying it).
            var replayer = new FedRandom(log, k, 1);
            var r0 = new DuelRunner(laneView0, replayer, replayer);
            while (!(replayer.Exhausted && laneView0.JournalRemaining == 0) && r0.Step()) { }
            var laneQuery = QueryAll(laneView0);
            int steps = 0;
            for (int rollout = 0; rollout < 3; rollout++)
                steps += RandomRollout(lane.Rent(), log, k, seed + rollout);
            // After the rollouts: the plain duel is untouched...
            bool plainQuerySame = QueryAll(plainDuel).AsSpan().SequenceEqual(plainQuery);
            plain.ToEnd();
            int diff = FirstDifference(reference.Messages.Skip(at).ToList(), plain.Messages.Skip(at).ToList());
            // ...and the lane, restored, answers the same queries as before the rollouts.
            var view = lane.Rent();
            var again = new FedRandom(log, k, 1);
            var r1 = new DuelRunner(view, again, again);
            while (!(again.Exhausted && view.JournalRemaining == 0) && r1.Step()) { }
            bool laneSame = QueryAll(view).AsSpan().SequenceEqual(laneQuery);
            bool laneEqualsPlain = laneQuery.AsSpan().SequenceEqual(plainQuery);
            Check($"row 2 {a} vs {b} (k={k})", caught && plainQuerySame && diff < 0 && laneSame && laneEqualsPlain && steps > 0,
                $"caught up {caught}; {steps} rollout steps; plain duel's queries unchanged {plainQuerySame}, next messages equal (first difference {diff}); lane's queries after restore unchanged {laneSame}; lane equals plain duel {laneEqualsPlain}");
        }
    }

    // ------------------------------------------------------------ Planner duels (rows 3, 4, 5, 7)

    public sealed class PlannedDuel
    {
        public List<byte[]> Log = new();
        public DuelResult Result = new();
        public double Seconds;
        public string Error = "";
    }

    /// <summary>
    /// A CPU-vs-CPU duel with both seats planning (the harness's expert bot: the planner, and the deck's playbook if it has one).
    /// </summary>
    public static PlannedDuel PlayPlanned(DuelRecipe recipe, string nameA, string nameB, int seed, int maxPrompts = 4000, bool combo = false, Action<TurnPlanner>? comboSetup = null, Action<ResponseLog>? watch = null)
    {
        var outp = new PlannedDuel();
        var answers = new ResponseLog();
        var sw = Stopwatch.StartNew();
        using var duel = recipe.Create();
        var ctx = new DuelContext(duel, _cards);
        IDuelist Make(int seat)
        {
            var name = seat == 0 ? nameA : nameB;
            var planner = new TurnPlanner(recipe, answers, Personality.Balanced, () => Playbooks.ForDeck(name));
            // Row 12: the combo search with a budget it never reaches. Row 17 sets its own.
            if (combo) { planner.ComboSearch = true; planner.SearchBudgetSteps = planner.SearchBudgetReplayed = int.MaxValue; }
            comboSetup?.Invoke(planner);
            return new SmartDuelist(name, seed * 2 + seat, ctx, null, playbook: Playbooks.ForDeck(name), planner: planner);
        }
        var runner = new DuelRunner(duel, Make(0), Make(1), answers);
        runner.MessageReceived += ctx.Observe;
        if (watch != null) runner.MessageReceived += _ => watch(answers);
        try { outp.Result = runner.Run(maxPrompts); }
        catch (Exception e) { outp.Error = e.GetType().Name + ": " + e.Message; }
        outp.Log = answers.Responses;
        outp.Seconds = sw.Elapsed.TotalSeconds;
        return outp;
    }

    private static (long fast, long replay, long fallbacks, long disagreements) Counters() =>
        (Interlocked.Read(ref TurnPlanner.FastRollouts), Interlocked.Read(ref TurnPlanner.ReplayRollouts),
         Interlocked.Read(ref TurnPlanner.FastFallbacks), Interlocked.Read(ref TurnPlanner.ScratchDisagreements));

    private static IEnumerable<(string a, string b, int seed)> DuelList(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var (a, b, s) = Pairs[i % Pairs.Length];
            yield return (a, b, s * 100 + i);
        }
    }

    private static void Row3(int count)
    {
        Console.WriteLine($"row 3: both paths agree ({count} duels with VerifyScratch)");
        var before = Counters();
        TurnPlanner.UseScratch = true;
        TurnPlanner.VerifyScratch = true;
        try
        {
            foreach (var (a, b, seed) in DuelList(count))
            {
                var c0 = Counters();
                var d = PlayPlanned(Recipe(a, b, seed), a, b, seed);
                var c1 = Counters();
                if (_verbose || d.Error.Length > 0)
                    Console.WriteLine($"    {a} vs {b} seed {seed}: {d.Log.Count} answers, winner {d.Result.Winner}, {d.Result.Turns} turns, {d.Seconds:F1} s; fast {c1.fast - c0.fast}, disagreements {c1.disagreements - c0.disagreements}, fallbacks {c1.fallbacks - c0.fallbacks} {d.Error}");
            }
        }
        finally { TurnPlanner.VerifyScratch = false; }
        var after = Counters();
        long fast = after.fast - before.fast, dis = after.disagreements - before.disagreements, fb = after.fallbacks - before.fallbacks;
        Check("row 3", fast > 0 && dis == 0 && fb == 0, $"{fast} fast rollouts checked against the replay path: {dis} disagreements, {fb} fallbacks; early queries {DuelJournal.EarlyQueries}");
    }

    private static void Row4(int count)
    {
        Console.WriteLine($"row 4: same response logs ({count} duels, UseScratch on and off)");
        int same = 0, total = 0;
        double onSeconds = 0, offSeconds = 0;
        var before = Counters();
        var pairsSeen = new HashSet<string>();
        foreach (var (a, b, seed) in DuelList(count))
        {
            TurnPlanner.UseScratch = false;
            var off = PlayPlanned(Recipe(a, b, seed), a, b, seed);
            TurnPlanner.UseScratch = true;
            var on = PlayPlanned(Recipe(a, b, seed), a, b, seed);
            total++;
            pairsSeen.Add(a + "/" + b);
            onSeconds += on.Seconds;
            offSeconds += off.Seconds;
            int diff = FirstDifference(off.Log, on.Log);
            bool ok = diff < 0 && off.Error == on.Error && off.Result.Winner == on.Result.Winner && off.Result.Turns == on.Result.Turns;
            if (ok) same++;
            if (_verbose || !ok)
                Console.WriteLine($"    {a} vs {b} seed {seed}: {off.Log.Count}/{on.Log.Count} answers, winner {off.Result.Winner}/{on.Result.Winner}, turns {off.Result.Turns}/{on.Result.Turns}, {off.Seconds:F1}/{on.Seconds:F1} s (replay/fast){(ok ? "" : $" FIRST DIFFERENCE at answer {diff}")} {off.Error}{on.Error}");
        }
        var after = Counters();
        Check("row 4", same == total && after.fast > before.fast && after.fallbacks == before.fallbacks,
            $"{same} of {total} duels over {pairsSeen.Count} deck pairs byte-identical; {after.fast - before.fast} fast rollouts, {after.fallbacks - before.fallbacks} fallbacks; wall {offSeconds:F0} s replay path, {onSeconds:F0} s fast path");
    }

    private static void Row5()
    {
        Console.WriteLine("row 5: fallback (lanes forced to fail)");
        var saved = ScratchPool.Mutant;
        var (a, b, seed) = ("synchron", "warriors", 13);
        TurnPlanner.UseScratch = false;
        var reference = PlayPlanned(Recipe(a, b, seed), a, b, seed);
        TurnPlanner.UseScratch = true;
        foreach (var mutant in new[] { "mismatch", "nosave", "query" })
        {
            ScratchPool.Mutant = mutant;
            ScratchPool.ResetWarnings();
            var warnings = new List<string>();
            void OnWarning(string w) { lock (warnings) warnings.Add(w); }
            ScratchPool.Warning += OnWarning;
            var c0 = Counters();
            var d = PlayPlanned(Recipe(a, b, seed), a, b, seed);
            var c1 = Counters();
            ScratchPool.Warning -= OnWarning;
            int diff = FirstDifference(reference.Log, d.Log);
            long fb = c1.fallbacks - c0.fallbacks;
            // Once per kind: many failures of this kind (fb), yet its warning came exactly once.
            var expected = mutant == "nosave" ? "scratch lane broke" : "scratch view disagreed";
            int ofKind = warnings.Count(w => w.StartsWith(expected, StringComparison.Ordinal));
            Check($"row 5 {mutant}", diff < 0 && fb >= 2 && ofKind == 1,
                $"log equal to the replay path's {diff < 0} ({d.Log.Count} answers); {fb} fallbacks, {ofKind} \"{expected}\" warning; warnings: {string.Join(" | ", warnings)}");
        }
        ScratchPool.Mutant = saved;
        ScratchPool.ResetWarnings();
    }

    // ------------------------------------------------------------ Row 6

    private static void Row6()
    {
        Console.WriteLine("row 6: memory");
        var recipe = Recipe("stall-burn", "zombies", 12);
        var log = QuickLog(recipe, 12);
        int k = log.Count / 2;
        long lanesBefore = Interlocked.Read(ref ScratchPool.LiveLanes);
        using (var lane = new ScratchLane(recipe))
        {
            bool caught = lane.CatchUp(log, k);
            long laneBytes = lane.Bytes;
            var rss = new List<(int cycle, long rss, long arena)>();
            long arenaAfterRestore = -1;
            bool arenaFlat = true;
            int steps = 0;
            var sw = Stopwatch.StartNew();
            for (int cycle = 1; cycle <= 2000; cycle++)
            {
                var view = lane.Rent(); // restores the save
                if (arenaAfterRestore < 0) arenaAfterRestore = lane.ArenaUsed;
                else if (lane.ArenaUsed != arenaAfterRestore) arenaFlat = false;
                steps += RandomRollout(view, log, k, cycle, limit: 60, toTurnEnd: false);
                if (cycle % 200 == 0) rss.Add((cycle, Rss(), lane.Bytes));
            }
            long warm = rss.First(r => r.cycle == 400).rss, last = rss[^1].rss;
            Console.WriteLine($"    {k} answers fed; lane {laneBytes / 1024 / 1024.0:F1} MiB at the save (committed + save slot + journal), {lane.Bytes / 1024 / 1024.0:F1} MiB after 2,000 cycles; {steps} rollout steps, {sw.Elapsed.TotalSeconds:F1} s");
            Console.WriteLine("    RSS by cycle: " + string.Join(", ", rss.Select(r => $"{r.cycle}: {r.rss / 1024 / 1024} MiB")));
            Check("row 6 one lane, 2,000 cycles", caught && arenaFlat && last - warm < 64L * 1024 * 1024,
                $"arena in use after each restore always {arenaAfterRestore / 1024} KiB: {arenaFlat}; RSS {warm / 1024 / 1024} MiB at cycle 400, {last / 1024 / 1024} MiB at cycle 2,000");
        }
        // 300 pools made, used and released.
        var rssPools = new List<long>();
        long created0 = Interlocked.Read(ref ScratchPool.LanesCreated);
        bool allRan = true;
        int shortK = Math.Min(40, log.Count);
        for (int i = 0; i < 300; i++)
        {
            var answers = new ResponseLog();
            answers.Responses.AddRange(log.Take(shortK));
            var pool = ScratchPool.For(recipe, answers)!;
            int ran = 0;
            for (int r = 0; r < 2; r++)
                allRan &= pool.TryRun(shortK, view => { ran++; RandomRollout(view, answers.Responses, shortK, i * 2 + r, limit: 20); });
            ScratchPool.Release(answers);
            if (i % 50 == 49) rssPools.Add(Rss());
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long lanesAfter = Interlocked.Read(ref ScratchPool.LiveLanes);
        long created = Interlocked.Read(ref ScratchPool.LanesCreated) - created0;
        Console.WriteLine("    RSS every 50 pools: " + string.Join(", ", rssPools.Select(r => $"{r / 1024 / 1024} MiB")));
        Check("row 6 300 pools", allRan && lanesAfter == lanesBefore && rssPools[^1] - rssPools[1] < 64L * 1024 * 1024,
            $"every rollout ran on a lane {allRan}; {created} lanes made; LiveLanes {lanesBefore} before, {lanesAfter} after; LiveBytes {Interlocked.Read(ref ScratchPool.LiveBytes)}; RSS {rssPools[1] / 1024 / 1024} MiB at 100 pools, {rssPools[^1] / 1024 / 1024} MiB at 300");
    }

    // ------------------------------------------------------------ Row 7

    private const int ChildPrompts = 400;

    private static int ChildProbe()
    {
        var c0 = Counters();
        var (a, b, seed) = ("synchron", "warriors", 13);
        var d = PlayPlanned(Recipe(a, b, seed), a, b, seed, maxPrompts: ChildPrompts);
        var c1 = Counters();
        Console.WriteLine($"CHILD SnapshotSupported={Duel.SnapshotSupported} ArenaVersion={ArenaVersion()} answers={d.Log.Count} log={LogHash(d.Log):X16} fast={c1.fast - c0.fast} replay={c1.replay - c0.replay} pools={(ScratchPool.For(Recipe(a, b, seed), new ResponseLog()) == null ? "none" : "some")} error={d.Error}");
        return 0;
    }

    /// <summary>The core's own answer: OCG_ArenaVersion, or what calling it throws (an old core: EntryPointNotFoundException).</summary>
    private static string ArenaVersion()
    {
        try { return Ygo.Engine.Native.OcgApi.OCG_ArenaVersion().ToString(); }
        catch (Exception e) { return e.GetType().Name; }
    }

    private static (int exit, string line) RunChild(string dll, string flag, Dictionary<string, string?> env)
    {
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.ArgumentList.Add(dll);
        psi.ArgumentList.Add("--snapshot-test");
        psi.ArgumentList.Add(flag);
        psi.Environment.Remove("YGO_SNAPSHOT_MUTANT");
        psi.Environment.Remove("YGO_NO_SNAPSHOT");
        foreach (var kv in env)
            if (kv.Value == null) psi.Environment.Remove(kv.Key); else psi.Environment[kv.Key] = kv.Value;
        using var p = Process.Start(psi)!;
        var errTask = p.StandardError.ReadToEndAsync();
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        var line = output.Split('\n').FirstOrDefault(l => l.StartsWith("CHILD")) ?? $"(no answer; stderr: {errTask.Result.Split('\n').FirstOrDefault()})";
        return (p.ExitCode, line.Trim());
    }

    private static void Row7()
    {
        Console.WriteLine("row 7: old core (child processes: YGO_NO_SNAPSHOT=1, and the pre-patch library)");
        var (a, b, seed) = ("synchron", "warriors", 13);
        TurnPlanner.UseScratch = true;
        var here = PlayPlanned(Recipe(a, b, seed), a, b, seed, maxPrompts: ChildPrompts);
        string want = $"log={LogHash(here.Log):X16}";
        bool Good(string line) => line.Contains("SnapshotSupported=False") && line.Contains(want) && line.Contains(" fast=0 ")
                                  && !line.Contains(" replay=0 ") && line.Contains("pools=none") && line.EndsWith("error=");
        var self = typeof(SnapshotTest).Assembly.Location;
        var (exit1, line1) = RunChild(self, "--child-probe", new Dictionary<string, string?> { ["YGO_NO_SNAPSHOT"] = "1" });
        Check("row 7 YGO_NO_SNAPSHOT=1", exit1 == 0 && Good(line1), $"{line1} (this process: {want})");

        // The pre-patch core: a copy of this harness with build/bin/snapshot-base's library, so OCG_ArenaVersion is missing.
        var oldLib = Path.Combine(_root, "build", "bin", "snapshot-base", "libocgcore.dylib");
        if (!OperatingSystem.IsMacOS() || !File.Exists(oldLib))
        {
            Check("row 7 pre-patch library", false, $"needs macOS and {oldLib} (the pre-patch core)");
            return;
        }
        var copy = Path.Combine(_root, "build", "bin", "snapshot-oldcore");
        if (Directory.Exists(copy)) Directory.Delete(copy, true);
        CopyDir(AppContext.BaseDirectory, copy);
        File.Copy(oldLib, Path.Combine(copy, "libocgcore.dylib"), true);
        var (exit2, line2) = RunChild(Path.Combine(copy, Path.GetFileName(self)), "--child-probe", new Dictionary<string, string?>());
        Check("row 7 pre-patch library", exit2 == 0 && Good(line2) && line2.Contains("ArenaVersion=EntryPointNotFoundException"), $"{line2} (this process: {want})");
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    // ------------------------------------------------------------ Row 8

    private static void Row8()
    {
        Console.WriteLine("row 8: SummonLookahead.Probe on both paths (the reveal test's duels, every probe verified)");
        long f0 = Interlocked.Read(ref SummonLookahead.FastProbes), d0 = Interlocked.Read(ref SummonLookahead.ProbeDisagreements),
             b0 = Interlocked.Read(ref SummonLookahead.ProbeFallbacks);
        TurnPlanner.UseScratch = true;
        TurnPlanner.VerifyScratch = true;
        int reveal;
        var console = Console.Out;
        var captured = new StringWriter();
        try
        {
            if (!_verbose) Console.SetOut(captured);
            reveal = RevealTest.Run(_cards, _scripts, _root, new[] { "--reveal-test" });
        }
        finally
        {
            Console.SetOut(console);
            TurnPlanner.VerifyScratch = false;
        }
        long fast = Interlocked.Read(ref SummonLookahead.FastProbes) - f0, dis = Interlocked.Read(ref SummonLookahead.ProbeDisagreements) - d0,
             fb = Interlocked.Read(ref SummonLookahead.ProbeFallbacks) - b0;
        var last = captured.ToString().Split('\n').Where(l => l.Trim().Length > 0).LastOrDefault() ?? "";
        Check("row 8", reveal == 0 && fast > 0 && dis == 0 && fb == 0,
            $"reveal test exit {reveal}{(last.Length > 0 ? $" ({last.Trim()})" : "")}; {fast} probes run on both paths: {dis} disagreements, {fb} fallbacks");
    }

    // ------------------------------------------------------------ Row 9

    /// <summary>A script provider that has no constant.lua: Duel's constructor throws.</summary>
    private sealed class NoConstants : IScriptProvider
    {
        private readonly IScriptProvider _inner;
        public NoConstants(IScriptProvider inner) { _inner = inner; }
        public byte[]? Load(string name) => name == "constant.lua" ? null : _inner.Load(name);
    }

    private static int ChildBadLane()
    {
        var recipe = Recipe("classic", "modern", 11);
        recipe.Scripts = new NoConstants(_scripts);
        long vm0 = VirtualBytes();
        int refused = 0;
        for (int i = 0; i < 40; i++)
        {
            var log = new ResponseLog();
            if (!ScratchPool.For(recipe, log)!.TryRun(0, _ => { })) refused++;
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        for (int i = 0; i < 10; i++)
        {
            try { using var d = recipe.Create(arena: true); }
            catch (InvalidOperationException) { refused++; }
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long grew = VirtualBytes() - vm0;
        Console.WriteLine($"CHILD refused={refused} liveLanes={Interlocked.Read(ref ScratchPool.LiveLanes)} liveBytes={Interlocked.Read(ref ScratchPool.LiveBytes)} virtualGrowthMiB={grew / 1024 / 1024}");
        return 0;
    }

    private static long VirtualBytes()
    {
        using var p = Process.GetCurrentProcess();
        p.Refresh();
        return p.VirtualMemorySize64;
    }

    private static void Row9()
    {
        Console.WriteLine("row 9: a lane whose duel cannot be made (no constant.lua; a child process)");
        var (exit, line) = RunChild(typeof(SnapshotTest).Assembly.Location, "--child-badlane", new Dictionary<string, string?>());
        // 50 failed arena duels: each would leave a 1 GiB reservation behind if the constructor did not free it.
        long growth = long.TryParse(line.Split("virtualGrowthMiB=").ElementAtOrDefault(1), out var g) ? g : long.MaxValue;
        Check("row 9", exit == 0 && line.Contains("refused=50") && line.Contains("liveLanes=0") && line.Contains("liveBytes=0") && growth < 4096,
            $"child exit {exit} (134: the finalizer crashed); {line}");
    }

    // ------------------------------------------------------------ Row 10

    private static void Row10()
    {
        Console.WriteLine("row 10: a fault in the middle of a catch-up drops the lane");
        var recipe = Recipe("stall-burn", "zombies", 12);
        var full = QuickLog(recipe, 12);
        var log = new ResponseLog();
        log.Responses.AddRange(full);
        int k1 = full.Count / 4, k2 = full.Count / 2;
        var pool = ScratchPool.For(recipe, log)!;
        var saved = ScratchPool.Mutant;
        // LiveLanes is process-wide: an earlier row's unreleased pool (row 8's reveal duels) is freed only by its finalizer.
        // Settle those first, or a GC during this row drops them and the count looks short (JAK-148: Windows, .NET 10).
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long live0 = Interlocked.Read(ref ScratchPool.LiveLanes);
        bool first = pool.TryRun(k1, _ => { });
        int lanesAfterFirst = pool.Lanes;
        string thrown = "nothing";
        ScratchPool.Mutant = "pumpfault";
        try { pool.TryRun(k2, _ => { }); }
        catch (Exception e) { thrown = e.GetType().Name; }
        finally { ScratchPool.Mutant = saved; }
        int lanesAfterFault = pool.Lanes;
        // The next rollout at the count the broken lane was fed to must equal a plain duel's.
        var h = new Hash();
        bool again = pool.TryRun(k1 + 1, view => RandomRollout(view, full, k1 + 1, 5, hash: h));
        var reference = new Hash();
        using (var plain = recipe.Create()) RandomRollout(plain, full, k1 + 1, 5, hash: reference);
        ScratchPool.Release(log);
        Check("row 10", first && lanesAfterFirst == 1 && thrown == "InvalidOperationException" && lanesAfterFault == 0 && again && h.Value == reference.Value
                        && Interlocked.Read(ref ScratchPool.LiveLanes) == live0,
            $"first run {first} ({lanesAfterFirst} lane); the faulted catch-up threw {thrown}; lanes after it {lanesAfterFault}; the next rollout ran {again} and equals a plain duel's {h.Value == reference.Value}; LiveLanes {Interlocked.Read(ref ScratchPool.LiveLanes)} (was {live0})");
    }

    // ------------------------------------------------------------ Row 11

    private static void Row11()
    {
        Console.WriteLine("row 11: memory cap (small caps: eviction and the overflow path)");
        var (a, b, seed) = ("synchron", "warriors", 1300);
        TurnPlanner.UseScratch = false;
        var reference = PlayPlanned(Recipe(a, b, seed), a, b, seed);
        TurnPlanner.UseScratch = true;
        var savedCap = ScratchPool.MaxBytes;
        foreach (var mib in new[] { 24, 1 })
        {
            ScratchPool.MaxBytes = mib * 1024L * 1024;
            long ev0 = Interlocked.Read(ref ScratchPool.Evictions), ov0 = Interlocked.Read(ref ScratchPool.Overflows);
            var c0 = Counters();
            long peak = 0;
            using var timer = new Timer(_ => { long v = Interlocked.Read(ref ScratchPool.LiveBytes); if (v > Interlocked.Read(ref peak)) Interlocked.Exchange(ref peak, v); }, null, 0, 5);
            var d = PlayPlanned(Recipe(a, b, seed), a, b, seed);
            var c1 = Counters();
            long ev = Interlocked.Read(ref ScratchPool.Evictions) - ev0, ov = Interlocked.Read(ref ScratchPool.Overflows) - ov0;
            int diff = FirstDifference(reference.Log, d.Log);
            bool ok = diff < 0 && d.Error == reference.Error && (mib == 1 ? ov > 0 && c1.fast == c0.fast : ev > 0 && c1.fast > c0.fast);
            Check($"row 11 cap {mib} MiB", ok,
                $"log equal to the replay path's {diff < 0} ({d.Log.Count} answers); {c1.fast - c0.fast} fast rollouts, {c1.fallbacks - c0.fallbacks} fallbacks; {ev} evictions, {ov} overflows; LiveBytes peak {peak / 1024 / 1024.0:F1} MiB (sampled)");
        }
        ScratchPool.MaxBytes = savedCap;
    }

    // ------------------------------------------------------------ Row 12

    private static void Row12()
    {
        Console.WriteLine("row 12: ComboSearch on lanes (verify mode; a search budget never reached)");
        int same = 0, total = 0;
        long fastAll = 0, disAll = 0, fbAll = 0;
        foreach (var (a, b, seed) in new[] { ("classic", "modern", 1201), ("mekk-knight-invoked", "gadgets", 1402), ("synchron", "warriors", 1303) })
        {
            TurnPlanner.UseScratch = false;
            var off = PlayPlanned(Recipe(a, b, seed), a, b, seed, combo: true);
            TurnPlanner.UseScratch = true;
            TurnPlanner.VerifyScratch = true;
            var c0 = Counters();
            PlannedDuel verified;
            try { verified = PlayPlanned(Recipe(a, b, seed), a, b, seed, combo: true); }
            finally { TurnPlanner.VerifyScratch = false; }
            var c1 = Counters();
            var on = PlayPlanned(Recipe(a, b, seed), a, b, seed, combo: true);
            var c2 = Counters();
            total++;
            bool ok = FirstDifference(off.Log, on.Log) < 0 && FirstDifference(off.Log, verified.Log) < 0 && off.Error == on.Error;
            if (ok) same++;
            fastAll += c1.fast - c0.fast;
            disAll += c1.disagreements - c0.disagreements;
            fbAll += (c1.fallbacks - c0.fallbacks) + (c2.fallbacks - c1.fallbacks);
            if (_verbose || !ok)
                Console.WriteLine($"    {a} vs {b} seed {seed}: {off.Log.Count}/{on.Log.Count} answers, equal {ok}; verify: fast {c1.fast - c0.fast}, disagreements {c1.disagreements - c0.disagreements}, fallbacks {c1.fallbacks - c0.fallbacks}; plain fast run: fallbacks {c2.fallbacks - c1.fallbacks}; {off.Seconds:F1}/{on.Seconds:F1} s {off.Error}{on.Error}");
        }
        Check("row 12", same == total && fastAll > 0 && disAll == 0 && fbAll == 0,
            $"{same} of {total} combo-search duels byte-identical (replay path, lanes, verify); {fastAll} lane rollouts and lines checked: {disAll} disagreements, {fbAll} fallbacks");
    }

    // ------------------------------------------------------------ Row 17

    private static void Row17()
    {
        Console.WriteLine("row 17: ComboSearch's budget is work, not time (JAK-134)");
        bool mutant = ScratchPool.Mutant == "clock";
        // A machine so slow that every look at the clock finds 400 ms gone (the 900 ms budget before JAK-134 stopped at the
        // third), and one so fast that no time passes. A full search looks about 60 times: 24 s, under the guard.
        void Setup(TurnPlanner planner, int budget, long perLook, int? guard = null)
        {
            planner.ComboSearch = true;
            planner.SearchBudgetSteps = mutant ? int.MaxValue : budget;
            if (mutant) planner.SearchBudgetReplayed = int.MaxValue;
            planner.SearchGuardMs = mutant ? 900 : guard ?? planner.SearchGuardMs;
            long now = 0, search = -1;
            planner.SearchClock = () =>
            {
                if (search != TurnPlanner.Searches) { search = TurnPlanner.Searches; now = 0; }
                return now += perLook;
            };
        }
        int standard = new TurnPlanner(Recipe("classic", "modern", 1), new ResponseLog(), Personality.Balanced, () => null).SearchBudgetSteps;
        var duels = new[] { ("classic", "modern", 1701), ("mekk-knight-invoked", "gadgets", 1702), ("synchron", "warriors", 1703) };
        foreach (var budget in new[] { standard, 1500 })
        {
            int same = 0;
            long trips = TurnPlanner.SearchGuardTrips, searches = TurnPlanner.Searches, cuts = TurnPlanner.SearchBudgetCuts;
            foreach (var (a, b, seed) in duels)
            {
                var fast = PlayPlanned(Recipe(a, b, seed), a, b, seed, comboSetup: p => Setup(p, budget, 0));
                var slow = PlayPlanned(Recipe(a, b, seed), a, b, seed, comboSetup: p => Setup(p, budget, 400));
                int at = FirstDifference(fast.Log, slow.Log);
                if (at < 0 && fast.Error == slow.Error && fast.Error.Length == 0) same++;
                else Console.WriteLine($"    {a} vs {b} seed {seed}: the logs differ from answer {at} on ({fast.Log.Count} and {slow.Log.Count} answers) {fast.Error}{slow.Error}");
            }
            searches = TurnPlanner.Searches - searches;
            cuts = TurnPlanner.SearchBudgetCuts - cuts;
            trips = TurnPlanner.SearchGuardTrips - trips;
            // The small budget must really cut searches short, or it proves nothing about where a search stops.
            Check($"row 17 budget {budget}", same == duels.Length && searches > 0 && trips == 0 && (budget == standard || cuts > 0),
                $"{same} of {duels.Length} duels the same under a slow and a fast clock; {searches} searches, {cuts} cut short by the budget, {trips} stopped by the time guard");
        }
        // Each half of the budget (steps; answers replayed, for long duels) stops a search at the same line on both rollout
        // paths, and verify mode sees the same steps line by line.
        foreach (var (what, steps, replayed) in new[] { ("1500 steps", 1500, int.MaxValue), ("4000 replayed answers", int.MaxValue, 4000) })
        {
            var (a, b, seed) = duels[0];
            PlannedDuel Play() => PlayPlanned(Recipe(a, b, seed), a, b, seed, comboSetup: p => { Setup(p, steps, 0); if (!mutant) p.SearchBudgetReplayed = replayed; });
            long cuts = TurnPlanner.SearchBudgetCuts;
            var c0 = Counters();
            PlannedDuel lanes = Play(), replay, verify;
            long laneCuts = TurnPlanner.SearchBudgetCuts - cuts;
            TurnPlanner.UseScratch = false;
            try { replay = Play(); }
            finally { TurnPlanner.UseScratch = true; }
            long replayCuts = TurnPlanner.SearchBudgetCuts - cuts - laneCuts;
            TurnPlanner.VerifyScratch = true;
            try { verify = Play(); }
            finally { TurnPlanner.VerifyScratch = false; }
            var c1 = Counters();
            bool same = FirstDifference(lanes.Log, replay.Log) < 0 && FirstDifference(lanes.Log, verify.Log) < 0
                        && (lanes.Error + replay.Error + verify.Error).Length == 0;
            Check($"row 17 paths, {what}", same && laneCuts > 0 && laneCuts == replayCuts && c1.disagreements == c0.disagreements && c1.fallbacks == c0.fallbacks,
                $"on the lanes, the replay path and in verify mode: the same log {same}; {laneCuts} and {replayCuts} searches cut short, "
                + $"{c1.disagreements - c0.disagreements} disagreements, {c1.fallbacks - c0.fallbacks} fallbacks");
        }
        // The guard itself: 1 s on the slow clock stops searches; each one is counted, the process warns, the duel goes on.
        var warned = new List<string>();
        void OnWarning(string w) { if (w.Contains("time guard")) lock (warned) warned.Add(w); }
        ScratchPool.Warning += OnWarning;
        long before = TurnPlanner.SearchGuardTrips;
        PlannedDuel guarded;
        try { guarded = PlayPlanned(Recipe("synchron", "warriors", 1703), "synchron", "warriors", 1703, comboSetup: p => Setup(p, standard, 400, guard: 1000)); }
        finally { ScratchPool.Warning -= OnWarning; }
        long tripped = TurnPlanner.SearchGuardTrips - before;
        Interlocked.Add(ref TurnPlanner.SearchGuardTrips, -tripped); // tripped on purpose: SearchGuardReport leaves them out
        Check("row 17 guard", tripped > 0 && (warned.Count == 1 || mutant) && guarded.Error.Length == 0 && guarded.Result.Winner is 0 or 1,
            $"{tripped} searches stopped, {warned.Count} warning ({string.Join("; ", warned)}); the duel ended (winner {guarded.Result.Winner}) {guarded.Error}");
    }

    // ------------------------------------------------------------ Row 13

    private static void Row13()
    {
        Console.WriteLine("row 13: contention (more rollouts than lanes, many threads, one pool)");
        var recipe = Recipe("classic", "modern", 11);
        var full = QuickLog(recipe, 11);
        var log = new ResponseLog();
        log.Responses.AddRange(full);
        var counts = new[] { full.Count / 3, full.Count / 2, 2 * full.Count / 3 };
        // References: each (count, seed) rollout on a plain duel.
        var reference = new Dictionary<(int, int), ulong>();
        foreach (var k in counts)
            for (int s = 0; s < 3; s++)
            {
                var h = new Hash();
                using var plain = recipe.Create();
                RandomRollout(plain, full, k, s, limit: 80, hash: h);
                reference[(k, s)] = h.Value;
            }
        var pool = ScratchPool.For(recipe, log)!;
        int ran = 0, refused = 0, wrong = 0, maxLanes = 0, errors = 0;
        // Three waves: the first makes the lanes (most callers find them busy), the next ones share warm lanes.
        for (int wave = 0; wave < 3; wave++)
        Parallel.For(0, 96, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
        {
            int k = counts[i % counts.Length], s = (i / counts.Length) % 3;
            var h = new Hash();
            try
            {
                bool ok = pool.TryRun(k, view =>
                {
                    int lanes = pool.Lanes;
                    for (int m = Volatile.Read(ref maxLanes); lanes > m; m = Volatile.Read(ref maxLanes))
                        if (Interlocked.CompareExchange(ref maxLanes, lanes, m) == m) break;
                    RandomRollout(view, full, k, s, limit: 80, hash: h);
                });
                if (!ok) Interlocked.Increment(ref refused);
                else
                {
                    Interlocked.Increment(ref ran);
                    if (h.Value != reference[(k, s)]) Interlocked.Increment(ref wrong);
                }
            }
            catch (Exception) { Interlocked.Increment(ref errors); }
        });
        int lanesLeft = pool.Lanes;
        ScratchPool.Release(log);
        Check("row 13", ran > 0 && wrong == 0 && errors == 0 && maxLanes <= TurnPlanner.RolloutThreads && lanesLeft <= TurnPlanner.RolloutThreads,
            $"3 waves of 96 rollouts from 16 threads at 3 counts: {ran} ran, {refused} refused (busy: replay path), {wrong} differ from a plain duel, {errors} threw; at most {maxLanes} lanes (cap {TurnPlanner.RolloutThreads})");
    }

    // ------------------------------------------------------------ Row 18

    private static void Row18()
    {
        Console.WriteLine("row 18: duels side by side share the processors (JAK-135)");
        const int duels = 10, most = 8, start = 4; // ten duels on ten processors, whatever this machine has
        int threads0 = TurnPlanner.RolloutThreads, cores0 = ScratchPool.Cores;
        TurnPlanner.UseScratch = true;
        TurnPlanner.RolloutThreads = most;
        ScratchPool.Cores = 10;
        var logs = new List<ResponseLog>();
        try
        {
            // Earlier rows leave duels nobody released (row 8's copied logs, row 7's): they would count until a GC.
            ScratchPool.ReleaseAll();
            GC.WaitForPendingFinalizers();
            int serving0 = ScratchPool.Serving;
            var (a, b, seed) = Pairs[0];
            var recipe = Recipe(a, b, seed);
            var full = QuickLog(recipe, seed);
            int count = Math.Min(40, full.Count);
            // Each duel first rents four lanes at once, as a duel on its own does.
            bool rented = true;
            for (int i = 0; i < duels; i++)
            {
                var log = new ResponseLog();
                log.Responses.AddRange(full.Take(count));
                logs.Add(log);
                var pool = ScratchPool.For(recipe, log)!;
                using var all = new Barrier(start);
                var renters = Enumerable.Range(0, start).Select(_ => new Thread(() =>
                {
                    try { if (!pool.TryRun(count, _ => { if (!all.SignalAndWait(60_000)) rented = false; })) rented = false; }
                    catch (Exception) { rented = false; }
                })).ToList();
                foreach (var t in renters) t.Start();
                foreach (var t in renters) t.Join();
            }
            // Then goes on, one rollout at a time.
            for (int round = 0; round < start; round++)
                foreach (var log in logs)
                {
                    rented &= ScratchPool.For(recipe, log)!.TryRun(count, _ => { });
                    ScratchPool.Trim(log); // as the planner does after a decision
                }
            int serving = ScratchPool.Serving - serving0, held = logs.Sum(ScratchPool.LanesOf), widest = logs.Max(ScratchPool.LanesOf);
            Check("row 18 lanes", serving0 == 0 && rented && serving == duels && widest <= 2 && held >= duels,
                $"{duels} duels that each used {start} lanes at once now hold {held} in all, {widest} at most (their share, 1, and one spare); {serving} counted as playing");

            // A real duel beside those ten, then alone: one rollout at a time against several, the same log.
            (PlannedDuel duel, int peak, long made, long fallbacks) Play()
            {
                TurnPlanner.PeakConcurrentRollouts = 0;
                long made0 = Interlocked.Read(ref ScratchPool.LanesCreated), fallbacks0 = Counters().fallbacks;
                var d = PlayPlanned(Recipe(a, b, seed), a, b, seed);
                return (d, TurnPlanner.PeakConcurrentRollouts, Interlocked.Read(ref ScratchPool.LanesCreated) - made0, Counters().fallbacks - fallbacks0);
            }
            var beside = Play();
            foreach (var log in logs) ScratchPool.Release(log);
            int left = ScratchPool.Serving, shareAlone = ScratchPool.Share(most);
            var alone = Play();
            // A duel that starts alone and gets company in the middle: the planner itself lets the spare lanes go.
            int before = 0, after = 0;
            bool joined = false;
            var others = Enumerable.Range(0, duels).Select(_ => new ResponseLog()).ToList();
            logs.AddRange(others);
            var company = PlayPlanned(Recipe(a, b, seed), a, b, seed, watch: own =>
            {
                int lanes = ScratchPool.LanesOf(own);
                if (joined) { if (lanes > 0) after = lanes; return; }
                before = Math.Max(before, lanes);
                if (own.Responses.Count < beside.duel.Log.Count / 2) return;
                foreach (var log in others) ScratchPool.For(recipe, log);
                joined = true;
            });
            foreach (var log in others) ScratchPool.Release(log);
            Check("row 18 company midway", joined && after >= 1 && after <= 2 && LogHash(company.Log) == LogHash(alone.duel.Log),
                $"{before} lanes while alone, {after} once ten others played; same log {LogHash(company.Log) == LogHash(alone.duel.Log)}");
            // A duel stopped early (a study's prompt cap) stops counting too.
            var stopped = PlayPlanned(Recipe(a, b, seed), a, b, seed, maxPrompts: 60);
            Check("row 18 stopped early", stopped.Log.Count >= 60 && ScratchPool.Serving == 0, $"a duel stopped after {stopped.Log.Count} answers: {ScratchPool.Serving} still counted");
            bool same = beside.duel.Error == "" && alone.duel.Error == "" && beside.duel.Log.Count > 0 && LogHash(beside.duel.Log) == LogHash(alone.duel.Log);
            Check("row 18 beside ten others", beside.peak == 1 && beside.made <= 2 && beside.fallbacks == 0,
                $"at most {beside.peak} rollouts at once, {beside.made} lanes made, {beside.fallbacks} fallbacks");
            Check("row 18 alone again", left == 0 && shareAlone == most && ScratchPool.Serving == 0 && alone.fallbacks == 0,
                $"{left} duels counted once the others were released, share {shareAlone} of {most}; at most {alone.peak} rollouts at once, {alone.made} lanes made");
            Check("row 18 same log", same, $"{beside.duel.Log.Count} answers beside ten others, {alone.duel.Log.Count} alone: identical {same}");
        }
        finally
        {
            foreach (var log in logs) ScratchPool.Release(log);
            TurnPlanner.RolloutThreads = threads0;
            ScratchPool.Cores = cores0;
        }
    }

    // ------------------------------------------------------------ Row 14

    private static void Row14()
    {
        Console.WriteLine("row 14: stale rebuild (a log changed under a lane)");
        var recipe = Recipe("synchron", "warriors", 13);
        var logA = QuickLog(recipe, 13);
        var logB = QuickLog(recipe, 13, random: true);
        int d = FirstDifference(logA, logB);
        int k = Math.Min(logA.Count, logB.Count) - 1;
        var log = new ResponseLog();
        log.Responses.AddRange(logA);
        var pool = ScratchPool.For(recipe, log)!;
        bool first = d >= 0 && pool.TryRun(Math.Max(d + 1, logA.Count / 2), _ => { });
        long rebuilds0 = Interlocked.Read(ref ScratchPool.Rebuilds);
        // The same log object now holds another duel's answers (a replay analyzer's partial log, say).
        log.Responses.Clear();
        log.Responses.AddRange(logB);
        int kb = Math.Min(logB.Count, Math.Max(d + 1, Math.Max(d + 1, logA.Count / 2)));
        var h = new Hash();
        bool ran = pool.TryRun(kb, view => RandomRollout(view, logB, kb, 3, limit: 80, hash: h));
        var reference = new Hash();
        using (var plain = recipe.Create()) RandomRollout(plain, logB, kb, 3, limit: 80, hash: reference);
        long rebuilds = Interlocked.Read(ref ScratchPool.Rebuilds) - rebuilds0;
        ScratchPool.Release(log);
        Check("row 14", d >= 0 && first && ran && rebuilds == 1 && h.Value == reference.Value,
            $"logs differ from answer {d}; lane fed to {Math.Max(d + 1, logA.Count / 2)} of log A, then asked for {kb} of log B: ran {ran}, {rebuilds} rebuild, rollout equals a plain duel's {h.Value == reference.Value}");
    }

    // ------------------------------------------------------------ Row 15

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int MakeAndDropPools(DuelRecipe recipe, List<byte[]> full, int pools, out long lanesHeld)
    {
        int ran = 0;
        var held = new List<ResponseLog>();
        for (int i = 0; i < pools; i++)
        {
            var log = new ResponseLog();
            held.Add(log);
            log.Responses.AddRange(full.Take(30 + i));
            if (ScratchPool.For(recipe, log)!.TryRun(30 + i, view => RandomRollout(view, log.Responses, 30 + i, i, limit: 20))) ran++;
        }
        lanesHeld = Interlocked.Read(ref ScratchPool.LiveLanes);
        GC.KeepAlive(held);
        return ran;
    }

    private static void Row15()
    {
        Console.WriteLine("row 15: finalizers (pools dropped without Release)");
        var recipe = Recipe("classic", "modern", 11);
        var full = QuickLog(recipe, 11);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long lanes0 = Interlocked.Read(ref ScratchPool.LiveLanes), bytes0 = Interlocked.Read(ref ScratchPool.LiveBytes);
        int ran = MakeAndDropPools(recipe, full, 6, out long lanesMid);
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        long lanes1 = Interlocked.Read(ref ScratchPool.LiveLanes), bytes1 = Interlocked.Read(ref ScratchPool.LiveBytes);
        Check("row 15", ran == 6 && lanesMid >= lanes0 + 6 && lanes1 == lanes0 && bytes1 == bytes0,
            $"6 pools ran {ran} rollouts and were dropped: LiveLanes {lanes0} before, {lanesMid} while held, {lanes1} after a GC; LiveBytes {bytes0} before, {bytes1} after");
    }

    /// <summary>The real duel is a plain duel: only a scratch lane asks for an arena, and a plain duel refuses to save or restore.</summary>
    private static void Row16()
    {
        Console.WriteLine("row 16: the real duel is never in an arena");
        var recipe = Recipe("classic", "modern", 16);
        bool plain, refusesSave, refusesRestore, laneInArena;
        long arenaBytes;
        using (var real = recipe.Create())
        {
            plain = !real.InArena;
            arenaBytes = real.ArenaBytes;
            real.Start();
            real.Process();
            refusesSave = !real.SaveState();
            refusesRestore = !real.RestoreState();
        }
        using (var lane = recipe.Create(arena: true)) laneInArena = lane.InArena;
        Check("row 16", plain && arenaBytes == 0 && refusesSave && refusesRestore && laneInArena,
            $"recipe.Create(): InArena {!plain}, ArenaBytes {arenaBytes}, SaveState refused {refusesSave}, RestoreState refused {refusesRestore}; Create(arena: true): InArena {laneInArena}");
    }

    private static string Describe(SummonRun? run)
    {
        if (run == null) return "null";
        return $"player {run.Player} source {run.Source} summon {run.Summon} selection {run.IsSelection} prompts {run.Prompts} free [{string.Join(",", run.FreeZones)}] codes [{string.Join(",", run.PromptCodes)}] "
               + $"entries [{string.Join(";", run.Entries.Select(e => $"{e.Code}/{e.Positions}/{e.Position}/{e.Zone}/{e.RevealIndex}/{e.Candidate}"))}] fates [{string.Join(";", run.Fates.Select(f => $"{f.code}/{f.index}/{f.fate}"))}]";
    }
}
