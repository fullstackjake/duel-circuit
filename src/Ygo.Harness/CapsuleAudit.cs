using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.Protocol;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-audit <box | folder of .ydk> [--games 500] [--pilot-games 40] [--seed 1] [--threads T] [--out <csv>] [--vault <path>]
/// [--examples 5]`: Gus's Time Capsule's audit (JAK-54 T3, docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 2, 3.5, 6). A box id reads its
/// vault as --capsule-rate does (campaign/capsule-vault/&lt;box&gt;.txt, or --vault); a folder loads every .ydk in it, sorted by
/// name. One flat parallel batch (no rounds) of two kinds of duels, each duel's decks, seed and first player a pure function of
/// (seed, kind, deck, game):
/// <list type="bullet">
/// <item>Audit duels (--games): two different decks, both seats skilled exactly as --capsule-rate builds them (skill 1.0, the turn
/// planner, no playbook, runner.Run(6000)), each watched by a <see cref="BlunderAudit.Watcher"/> with its idle detector on. The
/// decks are spread evenly: the seats of game g are slots 2g and 2g+1 of a stream made of seeded shuffles of all n decks, one
/// shuffle after another, so every deck sits in floor(2G/n) or ceil(2G/n) seats (a slot that would repeat the deck across a
/// shuffle's end takes the next slot, which can move one deck by one more). The first slot's deck goes first.</item>
/// <item>Random-pilot duels (--pilot-games a deck): the deck skilled against <see cref="RandomDuelist"/> playing the same deck,
/// the skilled seat first in exactly half (A,B,B,A... shifted by a hash bit of the deck). No idle or lethal counting.</item>
/// </list>
/// Gates (each printed with its number, limit and pass/FLAG): idle turns / counted turns &lt;= 5%; audit duels with a missed
/// lethal &lt;= 1%; decks whose skilled seat wins &gt;= 90% of its pilot duels (a draw, a timeout or an error is not a win)
/// &gt;= n - floor(n/24); engine errors &lt;= 1% of all duels. The idle rule and how a play is detected are in BlunderAudit.cs
/// (the idle Main Phase block of Watcher).
/// <para>The per-duel CSV (default build/capsule/&lt;box or folder&gt;/audit-seed&lt;N&gt;.csv) has a stamp line, a header, then one
/// row a duel, flushed as each ends. The idle turns' details ride in the row's idleturns field, so a resumed run (same --out)
/// prints the same report as an uninterrupted one. A cut-off last line is dropped and replayed; another run's stamp is refused.
/// The full idle list goes to &lt;out without .csv&gt;.idle.txt. An errored duel's counts are zeroed, and errored audit duels are
/// left out of the idle and missed-lethal denominators (the report says how many under the gates); errors have their own gate.</para>
/// <para>Determinism holds only on an otherwise idle machine: TurnPlanner.Combo stops on a 900 ms wall-clock budget, so under load
/// the same arguments can play differently. The self-test's determinism and resume rows can then fail falsely.</para>
/// <para>`--capsule-audit --self-test [--break name,...]`: T3's tests (see <see cref="Breaks"/>). Exit 0 every gate passes, 1 a
/// gate flagged (or a self-test failure), 2 usage or refused input.</para>
/// </summary>
public static class CapsuleAudit
{
    public const string CsvHeader = "kind,i,j,game,seed,first,winner,raw,turns,prompts,error,counted0,idle0,held0,lethal0,counted1,idle1,held1,lethal1,idleturns,ms";
    private const int Fields = 21;

    /// <summary>One duel to play. Audit ('a'): I on seat 0 (first), J on seat 1. Pilot ('p'): I skilled, J the deck the random seat plays.</summary>
    public sealed class Job { public char Kind; public int I, J, Game, Seed; public bool First; }

    /// <summary>One CSV row. Side 0 is deck I's seat, side 1 deck J's.</summary>
    public sealed class Row
    {
        public char Kind;
        public int I, J, Game, Seed, Winner = 2, Raw = -9, Turns, Prompts;
        public bool First, Error;
        public readonly int[] Counted = new int[2], Idle = new int[2], Held = new int[2], Lethal = new int[2];
        public string IdleText = "";
        public double Ms;
        public string Played => string.Join(",", Kind.ToString(), F(I), F(J), F(Game), F(Seed), First ? "1" : "0", F(Winner), F(Raw), F(Turns), F(Prompts),
            Error ? "1" : "0", F(Counted[0]), F(Idle[0]), F(Held[0]), F(Lethal[0]), F(Counted[1]), F(Idle[1]), F(Held[1]), F(Lethal[1]), IdleText);
        public string Line => Played + "," + Ms.ToString("F0", CultureInfo.InvariantCulture);
        public (char, int, int) Key => (Kind, Kind == 'a' ? 0 : I, Game);
    }

    /// <summary>An idle turn read back from a row: side 0 = deck I. Lp and Monsters by side.</summary>
    internal sealed class IdleRec
    {
        public Row Row = null!;
        public int Turn, Side;
        public int[] Lp = new int[2], Monsters = new int[2];
        public List<uint> Offered = new(), Hand = new();
        public int Deck => Side == 0 ? Row.I : Row.J;
    }

    private static string F(int n) => n.ToString(CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- the job list (pure functions of the arguments)

    private static uint Mix(int seed, uint salt, int a, int b = 0) => Hash.Mix(Hash.Mix((uint)seed, salt, (uint)a), (uint)b, 0x7A3u);

    /// <summary>The deck in slot s of the audit stream: shuffle number s / n of 0..n-1, position s % n.</summary>
    private static int Slot(int decks, int seed, long s)
    {
        int block = (int)(s / decks);
        var perm = Enumerable.Range(0, decks).ToArray();
        var rng = new SeedRng(Mix(seed, 0x5107u, block));
        for (int k = decks - 1; k > 0; k--) { int j = rng.Next(k + 1); (perm[k], perm[j]) = (perm[j], perm[k]); }
        return perm[(int)(s % decks)];
    }

    /// <summary>Audit game g's decks: slots 2g and 2g+1; if they are the same deck (a shuffle's end), the second takes slot 2g+2.</summary>
    internal static (int a, int b) AuditPair(int decks, int seed, int game, HashSet<string>? br = null)
    {
        if (br != null && br.Contains("spread")) return (0, 1 + game % (decks - 1));   // break: deck 0 in every game
        int a = Slot(decks, seed, 2L * game), b = Slot(decks, seed, 2L * game + 1);
        if (a == b) b = Slot(decks, seed, 2L * game + 2);
        return (a, b);
    }

    private static int SeedFrom(uint h) { h &= 0x3FFFFFFFu; return h == 0 ? 1 : (int)h; }

    /// <summary>Whether the skilled seat goes first in pilot game k of deck i: A,B,B,A,A,B... shifted by a hash bit of (seed, i).</summary>
    internal static bool PilotFirst(int seed, int deck, int k, HashSet<string>? br = null) =>
        (br != null && br.Contains("pilot-first")) || ((k + (k >> 1) + (int)(Mix(seed, 0xF125u, deck) & 1u)) & 1) == 0;   // break: always first

    /// <summary>Every duel: the audit games in order, then the pilot games by game then deck.</summary>
    internal static List<Job> Jobs(int decks, int games, int pilotGames, int seed, HashSet<string>? br = null)
    {
        var jobs = new List<Job>();
        for (int g = 0; g < games; g++)
        {
            var (a, b) = AuditPair(decks, seed, g, br);
            jobs.Add(new Job { Kind = 'a', I = a, J = b, Game = g, First = true, Seed = SeedFrom(Mix(seed, 0xA0D1u, g)) });
        }
        bool otherDeck = br != null && br.Contains("pilot-seat");   // break: the random seat plays the next deck
        for (int k = 0; k < pilotGames; k++)
            for (int i = 0; i < decks; i++)
                jobs.Add(new Job { Kind = 'p', I = i, J = otherDeck ? (i + 1) % decks : i, Game = k, First = PilotFirst(seed, i, k, br), Seed = SeedFrom(Mix(seed, 0x9170u, i, k)) });
        return jobs;
    }

    // ---------------------------------------------------------------- gates (pure, with their edges in the self-test)

    public const double MaxIdleShare = 0.05, MaxLethalShare = 0.01, MaxErrorShare = 0.01, HoldShare = 0.90;

    /// <summary>Idle turns at most 5% of counted turns (5.0% passes).</summary>
    internal static bool IdleOk(int idle, int counted, HashSet<string>? br = null) => br != null && br.Contains("gate-idle") ? idle * 20 < counted : idle * 20 <= counted;
    /// <summary>Audit duels with a missed lethal at most 1%.</summary>
    internal static bool LethalOk(int duels, int of, HashSet<string>? br = null) => br != null && br.Contains("gate-lethal") ? duels * 100 < of : duels * 100 <= of;
    /// <summary>Engine errors at most 1% of all duels.</summary>
    internal static bool ErrorsOk(int errors, int of, HashSet<string>? br = null) => br != null && br.Contains("gate-errors") ? errors * 100 < of : errors * 100 <= of;
    /// <summary>A deck holds when its skilled seat wins at least 90% of its pilot duels (36 of 40 holds, 35 misses).</summary>
    internal static bool Holds(int wins, int of, HashSet<string>? br = null) => of > 0 && (br != null && br.Contains("hold") ? wins * 10 > 9 * of : wins * 10 >= 9 * of);
    /// <summary>Decks that must hold: n - floor(n/24) (46 of 48).</summary>
    internal static int HoldNeeded(int decks, HashSet<string>? br = null) => br != null && br.Contains("need") ? decks - (decks + 23) / 24 : decks - decks / 24;

    // ---------------------------------------------------------------- options, run

    internal sealed class Options
    {
        public string Target = "", Name = "";
        public bool IsFolder;
        public int Games = 500, PilotGames = 40, Seed = 1, Threads = Environment.ProcessorCount, Examples = 5;
        public string? Out, VaultPath;
        public int StopAfter = -1;          // test seam: play at most this many duels this run
        public HashSet<string> Breaks = new();
    }

    internal sealed class Outcome
    {
        public int Exit, Found, Dropped, ToPlay, Played, Missing;
        public string LastLine = "", OutPath = "", IdlePath = "";
        public List<string> Report = new();
        public List<string> Flags = new();
    }

    public static int Run(string root, string[] args)
    {
        if (args.Length >= 2 && args[1] == "--self-test") return SelfTest(root, args);
        var o = new Options();
        var why = Parse(args, o);
        if (why != null) return Usage(why);
        why = Resolve(root, o, out var files);
        if (why != null) return Usage(why);
        var env = new CapsuleRate.Env
        {
            Root = root,
            Cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")),
            Scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts")),
        };
        why = LoadDecks(env, o, files, out var decks);
        if (why != null) return Usage(why);
        return Audit(env, o, decks, Console.WriteLine).Exit;
    }

    private static int Usage(string message)
    {
        Console.WriteLine(message);
        return 2;
    }

    private const string Synopsis = "--capsule-audit <box | folder of .ydk> [--games 500] [--pilot-games 40] [--seed 1] [--threads T] [--out <csv>] [--vault <path>] [--examples 5]";

    /// <summary>Reads the arguments into <paramref name="o"/>; the reason they are refused, or null.</summary>
    internal static string? Parse(string[] args, Options o, HashSet<string>? br = null)
    {
        int minGames = br != null && br.Contains("usage") ? int.MinValue : 1;   // break: --games 0 and below taken
        if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal)) return $"--capsule-audit needs a box id or a folder: {Synopsis}";
        o.Target = args[1];
        for (int i = 2; i < args.Length; i++)
        {
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            string? v;
            switch (args[i])
            {
                case "--games":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out o.Games) || o.Games < minGames || o.Games > 1_000_000) return $"--games: a number 1-1000000, not {v}";
                    break;
                case "--pilot-games":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.PilotGames) || o.PilotGames < 1 || o.PilotGames > 100_000) return $"--pilot-games: a number 1-100000, not {v}";
                    break;
                case "--seed":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out o.Seed)) return $"--seed: a whole number, not {v}";
                    break;
                case "--threads":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.Threads) || o.Threads < 1 || o.Threads > 512) return $"--threads: a number 1-512, not {v}";
                    break;
                case "--examples":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.Examples) || o.Examples > 100_000) return $"--examples: a number 0-100000, not {v}";
                    break;
                case "--out":
                    o.Out = Next();
                    if (o.Out == null) return "--out needs a path";
                    break;
                case "--vault":
                    o.VaultPath = Next();
                    if (o.VaultPath == null) return "--vault needs a path";
                    break;
                default: return $"--capsule-audit: unknown argument {args[i]} ({Synopsis})";
            }
        }
        return null;
    }

    /// <summary>Box or folder, checked before the card data loads: the folder's .ydk files (sorted), or the box's vault path.</summary>
    internal static string? Resolve(string root, Options o, out List<string> files)
    {
        files = new List<string>();
        if (Directory.Exists(o.Target))
        {
            if (o.VaultPath != null) return "--vault goes with a box id, not a folder";
            o.IsFolder = true;
            o.Name = Path.GetFileName(Path.GetFullPath(o.Target).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            files = Directory.GetFiles(o.Target, "*.ydk").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
            if (files.Count < 2) return $"{o.Target}: {files.Count} .ydk files; an audit needs at least 2 decks";
            return null;
        }
        o.Name = o.Target;
        var capsules = Path.Combine(root, "campaign", "capsules.txt");
        if (!File.Exists(capsules)) return $"no {capsules}";
        if (!CapsuleVault.Boxes(File.ReadAllText(capsules)).Any(b => b.id == o.Target))
            return $"unknown box {o.Target} (no box: line in campaign/capsules.txt, and no folder by that name)";
        var vault = o.VaultPath ?? Path.Combine(root, "campaign", "capsule-vault", o.Target + ".txt");
        if (!File.Exists(vault)) return $"no vault file at {vault} (make one with --capsule-vault {o.Target} --write)";
        o.VaultPath = vault;
        return null;
    }

    /// <summary>The decks: the folder's files, or the vault's pools in index order.</summary>
    internal static string? LoadDecks(CapsuleRate.Env env, Options o, List<string> files, out List<Deck> decks)
    {
        decks = new List<Deck>();
        if (o.IsFolder)
        {
            foreach (var f in files)
            {
                var d = Deck.LoadYdk(f);
                d.Name = Path.GetFileNameWithoutExtension(f);
                if (d.Main.Count == 0) return $"{f}: no Main Deck cards";
                var unknown = d.Main.Concat(d.Extra).Where(c => env.Cards.Get(c) == null).Distinct().ToList();
                if (unknown.Count > 0) return $"{f}: unknown card id {string.Join(", ", unknown.Take(5))}";
                decks.Add(d);
            }
            return null;
        }
        var vault = CapsuleVault.Load(o.VaultPath!, c => env.Cards.Get(c) != null);
        if (vault.Problems.Count > 0) return $"{o.VaultPath}: {vault.Problems.Count} problems, first: {vault.Problems[0]}; fix the vault first";
        bool lax = o.Breaks.Contains("loader");   // break: another box's vault, or one of fewer than 2 pools, is taken
        if (vault.Box != o.Target && !lax) return $"{o.VaultPath} is box {vault.Box}, not {o.Target}";
        var pools = vault.Pools.OrderBy(p => p.Index).ToList();
        if (pools.Count < 2 && !lax) return $"{o.VaultPath} has {pools.Count} pools: an audit needs at least 2";
        if (pools.Where((p, i) => p.Index != i).Any()) return $"{o.VaultPath}: pool indexes aren't 0..{pools.Count - 1}";
        decks.AddRange(pools.Select(p => p.Deck));
        return null;
    }

    /// <summary>The CSV's first line: what was audited, the seed, an FNV-1a hash of the decks' cards, core, scripts, the sizes.</summary>
    internal static string Stamp(Options o, List<Deck> decks, string core, string scripts)
    {
        uint h = 2166136261u;
        for (int i = 0; i < decks.Count; i++)
            foreach (var by in Encoding.UTF8.GetBytes($"deck {F(i)}: {string.Join(" ", decks[i].Main.Select(c => c.ToString(CultureInfo.InvariantCulture)))} | {string.Join(" ", decks[i].Extra.Select(c => c.ToString(CultureInfo.InvariantCulture)))}\n"))
            { h ^= by; h *= 16777619u; }
        return $"# capsule-audit {(o.IsFolder ? "folder" : "box")} {o.Name} seed {F(o.Seed)} decks {h:x8} core {core} scripts {scripts} games {F(o.Games)} pilot-games {F(o.PilotGames)}";
    }

    /// <summary>The audit: resume, play the missing duels, then the report and its gates.</summary>
    internal static Outcome Audit(CapsuleRate.Env env, Options o, List<Deck> decks, Action<string> say)
    {
        var outcome = new Outcome();
        void Say(string line) { outcome.LastLine = line; say(line); }
        Outcome Refuse(string why) { Say(why); outcome.Exit = 2; return outcome; }
        int n = decks.Count;
        string what = $"{(o.IsFolder ? "folder" : "box")} {o.Name}";
        Say($"--capsule-audit {what}: {n} decks, {o.Games} audit duels, {o.PilotGames} pilot duels a deck, seed {o.Seed}, {o.Threads} threads, {Environment.ProcessorCount} cores "
            + "(TurnPlanner's search stops on a 900 ms wall-clock budget: run nothing else beside an audit)");
        if (n < 2) return Refuse($"{what}: {n} decks; an audit needs at least 2");

        var outPath = o.Out ?? Path.Combine(env.Root, "build", "capsule", o.Name, $"audit-seed{F(o.Seed)}.csv");
        outcome.OutPath = outPath;
        string core = CapsuleRate.CoreVersion(), scripts = CapsuleRate.ScriptsCommit(env.Root);
        var stamp = Stamp(o, decks, core, scripts);
        var jobs = Jobs(n, o.Games, o.PilotGames, o.Seed, o.Breaks);
        var byKey = jobs.ToDictionary(j => (j.Kind, j.Kind == 'a' ? 0 : j.I, j.Game));
        var rows = new List<Row>();
        var refused = ReadCsv(outPath, stamp, byKey, rows, out long keep, out bool haveHeader, out int dropped, o.Breaks);
        if (refused != null) return Refuse(refused);
        if (o.Breaks.Contains("resume")) rows.Clear();   // break: what the file holds is forgotten and played again
        outcome.Found = rows.Count;
        outcome.Dropped = dropped;
        var have = new HashSet<(char, int, int)>(rows.Select(r => r.Key));
        var missing = jobs.Where(j => !have.Contains((j.Kind, j.Kind == 'a' ? 0 : j.I, j.Game))).ToList();
        outcome.ToPlay = missing.Count;
        Say($"--capsule-audit {what}: {jobs.Count} duels; {outPath}: {rows.Count} rows found{(dropped > 0 ? " (a cut-off last line dropped)" : "")}, {missing.Count} to play");

        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var gate = new object();
        int played = 0, started = 0;
        double sumMs = 0;
        var timer = Stopwatch.StartNew();
        using (var fs = new FileStream(outPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
        {
            fs.SetLength(keep);
            fs.Seek(0, SeekOrigin.End);
            using var writer = new StreamWriter(fs, new UTF8Encoding(false)) { NewLine = "\n" };
            if (keep == 0) writer.WriteLine(stamp);
            if (!haveHeader) writer.WriteLine(CsvHeader);
            writer.Flush();
            string Progress() =>
                $"  {rows.Count}/{jobs.Count} done ({timer.Elapsed:hh\\:mm\\:ss}), {played / Math.Max(1e-9, timer.Elapsed.TotalHours):F0} duels an hour this run, {rows.Count(r => r.Error)} errors";
            if (missing.Count > 0)
                Parallel.ForEach(Partitioner.Create(missing, EnumerablePartitionerOptions.NoBuffering),
                    new ParallelOptions { MaxDegreeOfParallelism = o.Threads },
                    (job, state) =>
                    {
                        if (o.StopAfter >= 0 && Interlocked.Increment(ref started) > o.StopAfter) { state.Stop(); return; }
                        var row = Play(env, decks, job, o.Breaks, gate, Say);
                        lock (gate)
                        {
                            writer.WriteLine(row.Line);
                            writer.Flush();
                            rows.Add(row);
                            played++;
                            sumMs += row.Ms;
                            if (played % 100 == 0) Say(Progress());
                        }
                    });
            if (played % 100 != 0) lock (gate) Say(Progress());
        }
        var wall = timer.Elapsed;
        outcome.Played = played;
        Say($"wall {wall:hh\\:mm\\:ss}, {played} duels played this run, {played / Math.Max(1e-9, wall.TotalHours):F0} duels an hour, "
            + $"mean {(played == 0 ? 0 : sumMs / played / 1000):F2} s a duel, cores busy {100 * sumMs / Math.Max(1e-9, wall.TotalMilliseconds * o.Threads):F0}%");

        outcome.Missing = jobs.Count - rows.Count;
        string Name(uint code) => env.Cards.Get(code)?.Name ?? $"#{code}";
        outcome.Report = Report(rows, decks.Select(d => d.Name).ToList(), o, jobs.Count, Name, out var flags, out var idleList);
        outcome.Flags = flags;
        foreach (var line in outcome.Report) Say(line);
        var idlePath = outPath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? outPath.Substring(0, outPath.Length - 4) + ".idle.txt" : outPath + ".idle.txt";
        outcome.IdlePath = idlePath;
        var tmp = idlePath + ".tmp";
        File.WriteAllText(tmp, $"{stamp}\n# {idleList.Count / 3} idle Main Phase turns (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5; the rule: BlunderAudit.cs)\n"
                               + string.Concat(idleList.Select(l => l + "\n")));
        File.Move(tmp, idlePath, overwrite: true);
        Say($"the full idle list: {idlePath}");
        Say(flags.Count == 0 ? $"capsule-audit {what}: pass" : $"capsule-audit {what}: FLAG ({string.Join(", ", flags)})");
        outcome.Exit = flags.Count == 0 ? 0 : 1;
        return outcome;
    }

    /// <summary>Passes a bot's answers through: attempt 0 to Watcher.Decided (as BlunderAudit.Spy does), retries to Watcher.Retried.</summary>
    internal sealed class AuditSpy : IDuelist
    {
        private readonly IDuelist _inner;
        private readonly BlunderAudit.Watcher _watcher;
        private readonly bool _noDecided;
        public AuditSpy(IDuelist inner, BlunderAudit.Watcher watcher, HashSet<string>? br = null)
        {
            _inner = inner;
            _watcher = watcher;
            _noDecided = br != null && br.Contains("spy-decided");   // break: the watcher never hears the decisions
        }
        public void OnPhaseChanged() => _inner.OnPhaseChanged();
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            var answer = _inner.Respond(prompt, attempt);
            if (answer != null && !_noDecided)
            {
                if (attempt == 0) _watcher.Decided(prompt, answer);
                else _watcher.Retried(prompt, answer);
            }
            return answer;
        }
    }

    /// <summary>One duel. Audit: both seats skilled (as CapsuleRate.Play), the watcher on. Pilot: skilled against RandomDuelist, no watcher.</summary>
    private static Row Play(CapsuleRate.Env env, List<Deck> decks, Job job, HashSet<string> br, object gate, Action<string> say)
    {
        var sw = Stopwatch.StartNew();
        var row = new Row { Kind = job.Kind, I = job.I, J = job.J, Game = job.Game, Seed = job.Seed, First = job.First };
        try
        {
            int seatOfI = job.First ? 0 : 1;
            ulong duelSeed = (ulong)job.Seed;
            if (br.Contains("seed")) duelSeed ^= (ulong)(Stopwatch.GetTimestamp() & 0xFFFF) + 1;   // break: the seed depends on the clock
            var recipe = new DuelRecipe
            {
                Cards = env.Cards, Scripts = env.Scripts, Settings = new DuelSettings { Seed = duelSeed },
                Deck0 = decks[seatOfI == 0 ? job.I : job.J], Deck1 = decks[seatOfI == 0 ? job.J : job.I],
            };
            using var duel = recipe.Create();
            var context = new Ygo.Engine.AI.DuelContext(duel, env.Cards);
            var answers = new ResponseLog();
            IDuelist Skilled(int seat)
            {
                var style = new Personality { Name = $"p{seat}", Skill = 1.0 };
                var planner = new TurnPlanner(recipe, answers, style, () => null);
                return new SmartDuelist(style.Name, job.Seed * 2 + seat, context, null, style, null, planner);
            }
            BlunderAudit.Watcher? watcher = null;
            DuelRunner runner;
            if (job.Kind == 'a')
            {
                var names = new[] { decks[seatOfI == 0 ? job.I : job.J].Name, decks[seatOfI == 0 ? job.J : job.I].Name };
                watcher = new BlunderAudit.Watcher(duel, env.Cards, names, job.Game) { TrackIdle = true, IdleBreaks = br.Count > 0 ? br : null };
                runner = new DuelRunner(duel, new AuditSpy(Skilled(0), watcher, br), new AuditSpy(Skilled(1), watcher, br), answers);
            }
            else
            {
                IDuelist Random(int seat) => new RandomDuelist($"r{seat}", job.Seed * 2 + seat, env.Cards);
                runner = new DuelRunner(duel, seatOfI == 0 ? Skilled(0) : Random(0), seatOfI == 1 ? Skilled(1) : Random(1), answers);
            }
            runner.MessageReceived += context.Observe;
            if (watcher != null) runner.MessageReceived += watcher.Handle;
            var result = runner.Run(6000);
            row.Turns = result.Turns;
            row.Raw = result.Winner;
            row.Prompts = result.Prompts;
            row.Winner = result.Winner is 0 or 1 ? (result.Winner == seatOfI ? 0 : 1) : 2;
            if (watcher != null)
            {
                watcher.EndIdle();
                for (int side = 0; side < 2; side++)
                {
                    int seat = side == 0 ? seatOfI : 1 - seatOfI;
                    row.Counted[side] = watcher.CountedTurns[seat];
                    row.Idle[side] = watcher.IdleCount[seat];
                    row.Held[side] = watcher.HeldTurns[seat];
                    row.Lethal[side] = watcher.Findings.Count(f => f.Kind == "missed lethal" && f.Player == seat);
                }
                row.IdleText = string.Join(";", watcher.IdleTurns.Select(t =>
                {
                    int side = t.Seat == seatOfI ? 0 : 1, seatI = seatOfI, seatJ = 1 - seatOfI;
                    return string.Join("/", F(t.Turn), F(side), F(t.Lp[seatI]), F(t.Lp[seatJ]), F(t.Monsters[seatI]), F(t.Monsters[seatJ]),
                        string.Join("+", t.Offered.Select(c => c.ToString(CultureInfo.InvariantCulture))), string.Join("+", t.Hand.Select(c => c.ToString(CultureInfo.InvariantCulture))));
                }));
            }
        }
        catch (Exception ex)
        {
            lock (gate) say($"  error: {(job.Kind == 'a' ? "audit" : "pilot")} game {job.Game}, decks {job.I} and {job.J} (seed {job.Seed}): {ex.GetType().Name}: {ex.Message}");
            row = new Row { Kind = job.Kind, I = job.I, J = job.J, Game = job.Game, Seed = job.Seed, First = job.First, Error = true, Winner = 2, Raw = -9 };
        }
        row.Ms = sw.Elapsed.TotalMilliseconds;
        return row;
    }

    // ---------------------------------------------------------------- the CSV

    /// <summary>
    /// Reads an existing CSV for a resume (as CapsuleRate.ReadCsv). Null when it can be continued (rows filled, keep = bytes to
    /// keep, a cut-off last line dropped), or the reason it is refused (the file is then untouched).
    /// </summary>
    internal static string? ReadCsv(string path, string stamp, Dictionary<(char, int, int), Job> jobs, List<Row> rows, out long keep, out bool haveHeader, out int dropped,
        HashSet<string>? br = null)
    {
        keep = 0; haveHeader = false; dropped = 0;
        if (!File.Exists(path)) return null;
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length == 0) return null;
        var segs = new List<(int s, int e, bool nl)>();
        for (int pos = 0; pos < bytes.Length;)
        {
            int j = Array.IndexOf(bytes, (byte)'\n', pos);
            if (j < 0) { segs.Add((pos, bytes.Length, false)); break; }
            segs.Add((pos, j, true));
            pos = j + 1;
        }
        string Text((int s, int e, bool nl) sg) => Encoding.UTF8.GetString(bytes, sg.s, sg.e - sg.s).TrimEnd('\r');
        bool noStampCheck = br != null && br.Contains("stamp");   // break: another run's file is taken
        bool noDrop = br != null && br.Contains("cut");           // break: a cut-off last line is refused, not dropped
        var first = Text(segs[0]);
        if (!segs[0].nl)
        {
            if (stamp.StartsWith(first, StringComparison.Ordinal) && !noDrop) { dropped = 1; return null; }
            return $"{path}: its first line isn't this run's stamp (\"{Short(first)}\", this run: \"{stamp}\"); refusing, the file is untouched";
        }
        if (first != stamp && !noStampCheck)
            return $"{path} was made for another run (\"{Short(first)}\", this run: \"{stamp}\"); refusing, the file is untouched (use another --out)";
        keep = segs[0].e + 1;
        if (segs.Count < 2) return null;
        var head = Text(segs[1]);
        if (!segs[1].nl)
        {
            if (CsvHeader.StartsWith(head, StringComparison.Ordinal) && !noDrop) { dropped = 1; return null; }
            return $"{path}: line 2 isn't the header; refusing, the file is untouched";
        }
        if (head != CsvHeader) return $"{path}: line 2 is \"{Short(head)}\", not the header \"{CsvHeader}\"; refusing, the file is untouched";
        haveHeader = true;
        keep = segs[1].e + 1;
        var seen = new HashSet<(char, int, int)>();
        for (int k = 2; k < segs.Count; k++)
        {
            if (!segs[k].nl)
            {
                if (noDrop) return $"{path}: line {k + 1} is cut off; refusing, the file is untouched";
                dropped = 1;
                break;
            }
            var line = Text(segs[k]);
            var row = ParseRow(line);
            if (row == null) return $"{path}: line {k + 1} can't be read (\"{Short(line)}\"); refusing, the file is untouched";
            if (!jobs.TryGetValue(row.Key, out var job))
                return $"{path}: line {k + 1} is no duel of this run ({row.Kind} game {row.Game}); refusing, the file is untouched";
            if (!seen.Add(row.Key)) return $"{path}: line {k + 1} repeats {row.Kind} game {row.Game}; refusing, the file is untouched";
            if (row.I != job.I || row.J != job.J || row.Seed != job.Seed || row.First != job.First)
                return $"{path}: line {k + 1}'s decks, seed or first player aren't the ones derived for it; refusing, the file is untouched";
            rows.Add(row);
            keep = segs[k].e + 1;
        }
        return null;
    }

    private static string Short(string s) => s.Length <= 70 ? s : s.Substring(0, 67) + "...";

    /// <summary>A CSV row, or null when it isn't 21 readable fields (its idle field must hold as many entries as its idle counts).</summary>
    internal static Row? ParseRow(string line)
    {
        var f = line.Split(',');
        if (f.Length != Fields || f[0].Length != 1 || (f[0][0] != 'a' && f[0][0] != 'p')) return null;
        var n = new int[18];
        for (int i = 1; i <= 18; i++)
            if (!int.TryParse(f[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i - 1])) return null;
        if (!double.TryParse(f[20], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms)) return null;
        if (n[4] is not (0 or 1) || n[5] is < 0 or > 2 || n[9] is not (0 or 1)) return null;
        var row = new Row { Kind = f[0][0], I = n[0], J = n[1], Game = n[2], Seed = n[3], First = n[4] == 1, Winner = n[5], Raw = n[6], Turns = n[7], Prompts = n[8], Error = n[9] == 1, IdleText = f[19], Ms = ms };
        for (int s = 0; s < 2; s++)
        {
            row.Counted[s] = n[10 + 4 * s]; row.Idle[s] = n[11 + 4 * s]; row.Held[s] = n[12 + 4 * s]; row.Lethal[s] = n[13 + 4 * s];
        }
        var recs = IdleRecs(row);
        if (recs == null || recs.Count != row.Idle[0] + row.Idle[1]) return null;
        return row;
    }

    /// <summary>The idle turns a row carries: turn/side/lpI/lpJ/monstersI/monstersJ/offered+codes/hand+codes, ';' between them.</summary>
    internal static List<IdleRec>? IdleRecs(Row row)
    {
        var list = new List<IdleRec>();
        if (row.IdleText.Length == 0) return list;
        foreach (var e in row.IdleText.Split(';'))
        {
            var p = e.Split('/');
            if (p.Length != 8) return null;
            var v = new int[6];
            for (int i = 0; i < 6; i++)
                if (!int.TryParse(p[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v[i])) return null;
            if (v[1] is not (0 or 1)) return null;
            var rec = new IdleRec { Row = row, Turn = v[0], Side = v[1] };
            rec.Lp[0] = v[2]; rec.Lp[1] = v[3]; rec.Monsters[0] = v[4]; rec.Monsters[1] = v[5];
            foreach (var (text, into) in new[] { (p[6], rec.Offered), (p[7], rec.Hand) })
                if (text.Length > 0)
                    foreach (var c in text.Split('+'))
                    {
                        if (!uint.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var code)) return null;
                        into.Add(code);
                    }
            list.Add(rec);
        }
        return list;
    }

    // ---------------------------------------------------------------- the report

    /// <summary>Picks <paramref name="count"/> idle turns spread over decks: decks in index order, round robin, each deck's turns in a seeded hash order.</summary>
    internal static List<IdleRec> PickExamples(List<IdleRec> all, int count, int seed, HashSet<string>? br = null)
    {
        var ordered = all.OrderBy(r => r.Row.Game).ThenBy(r => r.Turn).ToList();
        if (br != null && br.Contains("examples")) return ordered.Take(count).ToList();   // break: the first N
        var queues = ordered.GroupBy(r => r.Deck).OrderBy(g => g.Key)
            .Select(g => new Queue<IdleRec>(g.OrderBy(r => Hash.Mix((uint)seed, (uint)r.Row.Game, (uint)r.Turn)).ThenBy(r => r.Row.Game).ThenBy(r => r.Turn))).ToList();
        var picked = new List<IdleRec>();
        while (picked.Count < count && queues.Any(q => q.Count > 0))
            foreach (var q in queues)
                if (q.Count > 0 && picked.Count < count) picked.Add(q.Dequeue());
        return picked;
    }

    /// <summary>The report from the rows alone (so a resumed run prints the same): per deck, totals, gates, examples.</summary>
    internal static List<string> Report(List<Row> rows, List<string> names, Options o, int jobsTotal, Func<uint, string> cardName, out List<string> flags, out List<string> idleList)
    {
        var br = o.Breaks;
        int n = names.Count;
        var lines = new List<string>();
        var flagged = new List<string>();
        flags = flagged;
        var audit = rows.Where(r => r.Kind == 'a').ToList();
        var auditOk = audit.Where(r => !r.Error).ToList();
        var pilot = rows.Where(r => r.Kind == 'p').ToList();
        var recs = audit.SelectMany(r => IdleRecs(r) ?? new List<IdleRec>()).OrderBy(r => r.Row.Game).ThenBy(r => r.Turn).ToList();
        string Pct(int k, int of) => of == 0 ? "-" : (100.0 * k / of).ToString("F1", CultureInfo.InvariantCulture) + "%";
        string Label(int d) => $"{d,2} {(names[d].Length > 22 ? names[d].Substring(0, 22) : names[d]),-22}";

        lines.Add("");
        lines.Add($"{(o.IsFolder ? "folder" : "box")} {o.Name}: {n} decks");
        lines.Add("  deck                        audit  counted  idle  idle%  held%  lethal   pilot W-L-other of N    win%");
        int holding = 0;
        for (int d = 0; d < n; d++)
        {
            int duels = 0, counted = 0, idle = 0, held = 0, lethal = 0;
            foreach (var r in audit)
                for (int side = 0; side < 2; side++)
                {
                    if ((side == 0 ? r.I : r.J) != d) continue;
                    duels++;
                    counted += r.Counted[side]; idle += r.Idle[side]; held += r.Held[side];
                    if (r.Lethal[side] > 0) lethal++;
                }
            var mine = pilot.Where(r => r.I == d).ToList();
            int w = mine.Count(r => r.Winner == 0), l = mine.Count(r => r.Winner == 1), other = mine.Count - w - l;
            bool hold = Holds(w, mine.Count, br);
            if (hold) holding++;
            lines.Add($"  {Label(d)}  {duels,5}  {counted,7}  {idle,4}  {Pct(idle, counted),5}  {Pct(held, counted),5}  {lethal,6}   {$"{w}-{l}-{other} of {mine.Count}",-17}  {Pct(w, mine.Count),5}  {(hold ? "hold" : "MISS")}");
        }

        int errors = rows.Count(r => r.Error), timeouts = rows.Count(r => !r.Error && r.Raw == -1);
        double MeanTurns(IEnumerable<Row> rs) { var ok = rs.Where(r => !r.Error).ToList(); return ok.Count == 0 ? 0 : ok.Average(r => r.Turns); }
        lines.Add("");
        lines.Add($"  {rows.Count} duels ({audit.Count} audit, {pilot.Count} pilot), {errors} errors, {timeouts} timeouts (raw -1, no exception), "
                  + $"mean turns {MeanTurns(rows).ToString("F1", CultureInfo.InvariantCulture)} (audit {MeanTurns(audit).ToString("F1", CultureInfo.InvariantCulture)}, pilot {MeanTurns(pilot).ToString("F1", CultureInfo.InvariantCulture)})");
        int totalCounted = auditOk.Sum(r => r.Counted[0] + r.Counted[1]), totalIdle = auditOk.Sum(r => r.Idle[0] + r.Idle[1]), totalHeld = auditOk.Sum(r => r.Held[0] + r.Held[1]);
        lines.Add($"  held-summon turns (information only): {totalHeld} of {totalCounted} counted turns ({Pct(totalHeld, totalCounted)})");
        int missing = jobsTotal - rows.Count;
        if (missing > 0)
        {
            lines.Add($"  {missing} of {jobsTotal} duels still missing: the numbers are partial");
            flagged.Add($"incomplete ({missing} duels missing)");
        }

        lines.Add("");
        void Gate(string name, string shown, string limit, bool ok)
        {
            lines.Add($"  gate {name,-28} {shown,-26} limit {limit,-12} {(ok ? "pass" : "FLAG")}");
            if (!ok) flagged.Add(name);
        }
        Gate("idle turns", $"{totalIdle}/{totalCounted} ({Pct(totalIdle, totalCounted)})", "<= 5%", IdleOk(totalIdle, totalCounted, br));
        int lethalDuels = auditOk.Count(r => r.Lethal[0] + r.Lethal[1] > 0);
        Gate("missed lethal", $"{lethalDuels}/{auditOk.Count} duels ({Pct(lethalDuels, auditOk.Count)})", "<= 1%", LethalOk(lethalDuels, auditOk.Count, br));
        int need = HoldNeeded(n, br);
        Gate("random pilot", $"{holding}/{n} decks hold (>= 90%)", $">= {need} decks", holding >= need);
        Gate("engine errors", $"{errors}/{rows.Count} ({Pct(errors, rows.Count)})", "<= 1%", ErrorsOk(errors, rows.Count, br));
        lines.Add($"  (the idle and missed-lethal shares leave out the {audit.Count - auditOk.Count} errored audit duels; errors have their own gate)");

        idleList = new List<string>();
        string Describe(IdleRec r, bool full)
        {
            int opp = 1 - r.Side;
            var sb = new StringBuilder();
            sb.Append($"game {r.Row.Game} turn {r.Turn}: deck {r.Deck} ({names[r.Deck]}), {(r.Side == 0 == r.Row.First ? "went first" : "went second")}, "
                      + $"LP {r.Lp[r.Side]} vs {r.Lp[opp]}, monsters {r.Monsters[r.Side]} vs {r.Monsters[opp]} (own vs opponent's), against deck {(r.Side == 0 ? r.Row.J : r.Row.I)}");
            sb.Append(full ? "\n      " : " | ");
            sb.Append($"offered: {string.Join(", ", r.Offered.Select(cardName))}");
            sb.Append(full ? "\n      " : " | ");
            sb.Append($"hand: {string.Join(", ", r.Hand.Select(cardName))}");
            return sb.ToString();
        }
        foreach (var r in recs)
        {
            var text = Describe(r, true).Split('\n');
            idleList.AddRange(text);
        }
        var examples = PickExamples(recs, o.Examples, o.Seed, br);
        if (examples.Count > 0)
        {
            lines.Add("");
            lines.Add($"  {examples.Count} of {recs.Count} idle turns (spread over decks):");
            foreach (var r in examples) lines.Add("    " + Describe(r, true).Replace("\n", "\n  "));
        }
        return lines;
    }

    // ---------------------------------------------------------------- --self-test

    /// <summary>
    /// The names `--break` takes. Each disables one piece of the real code (BlunderAudit.Watcher's idle detector through IdleBreaks,
    /// or this file's job list, spy, loader, CSV reader, gates and picker), so the matching checks FAIL:
    /// offer-level (tribute monsters count as a free summon), offer-list (the offer re-derived from the hand, not the core's lists),
    /// confirm (an answer counts as a play without the core's message, so a rejected one does), set, summon, attack, spsummon,
    /// reposition, activate (that kind of play unseen), spsummon-controller (a Special Summon confirms only onto the turn
    /// player's own field: the old bug), chain-player (the opponent's chain links close the turn player's intent), forced (a
    /// forced ChainPrompt's pick counts as a play), effectyn (an EffectYesNo yes unseen), effectyn-code (a yes closes on any
    /// chain link and lives on), retry-drop (MSG_RETRY leaves the rejected answer's intent open), retried (Watcher.Retried does
    /// nothing), win-settle (MSG_WIN leaves the turn open), counted (every turn counted, Main Phase or not), held (held turns
    /// never counted), isolate (an idle turn also goes into Findings), spy-decided (the spy never feeds Watcher.Decided), spread
    /// (deck 0 in every audit game), pilot-first (the skilled seat always first), pilot-seat (the random seat plays another deck),
    /// hold (90% needs more than 90%), need (n - ceil(n/24) decks), gate-idle, gate-lethal, gate-errors (the limit itself flags),
    /// resume (a resume plays everything again), cut (a cut-off last line is refused), stamp (another run's CSV is taken), seed (a
    /// duel's seed depends on the clock), examples (the first N idle turns, not spread), usage (--games 0 and a negative --games
    /// are taken), loader (a vault of another box, or of fewer than 2 pools, is taken).
    /// </summary>
    public static readonly string[] Breaks =
    {
        "offer-level", "offer-list", "confirm", "set", "summon", "attack", "spsummon", "reposition", "activate",
        "spsummon-controller", "chain-player", "forced", "effectyn", "effectyn-code", "retry-drop", "retried", "win-settle",
        "counted", "held", "isolate", "spy-decided",
        "spread", "pilot-first", "pilot-seat", "hold", "need", "gate-idle", "gate-lethal", "gate-errors",
        "resume", "cut", "stamp", "seed", "examples", "usage", "loader",
    };

    // Cards for the staged duels (BabelCDB): Normal monsters, tribute monsters, a Trap, a Spell, summon procedures, a GY trigger.
    private const uint Vorse = 14898066, Stone = 13039848, Skull = 70781052, BlueEyes = 89631139, TrapHole = 4206964,
        PotOfGreed = 55144522, CyberDragon = 70095154, LavaGolem = 102380, Treeborn = 12538374;

    /// <summary>A staged-duel bot: does its one act on its first chance, otherwise passes.</summary>
    private sealed class StageBot : IDuelist
    {
        public enum Act { Pass, Summon, SetMonster, SetSpell, Attack, LeaveBattle, RejectThenPass, RejectThenSummon, Activate, SpSummon, Reposition, YesToTriggers }
        private readonly Act _act;
        private readonly uint _target;
        private readonly RandomDuelist _fallback;
        private bool _done;
        public StageBot(Act act, ICardDataProvider cards, uint target = 0) { _act = act; _target = target; _fallback = new RandomDuelist("stage", 5, cards); }
        public void OnPhaseChanged() { }
        private static byte[] Pass(IdlePrompt p) => Responses.Idle(p.CanEndPhase ? IdleAction.ToEndPhase : IdleAction.ToBattlePhase);
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (attempt > 0)
            {
                if (prompt is not IdlePrompt ip) return _fallback.Respond(prompt, attempt);
                int s = ip.Summonable.FindIndex(c => c.Code == Vorse);
                return _act == Act.RejectThenSummon && s >= 0 ? Responses.Idle(IdleAction.Summon, s) : Pass(ip);
            }
            switch (prompt)
            {
                case IdlePrompt p:
                    if (!_done)
                    {
                        int i;
                        switch (_act)
                        {
                            case Act.Summon:
                                if ((i = p.Summonable.FindIndex(c => c.Code == Vorse)) >= 0) { _done = true; return Responses.Idle(IdleAction.Summon, i); }
                                break;
                            case Act.SetMonster:
                                if ((i = p.MonsterSettable.FindIndex(c => c.Code == Vorse)) >= 0) { _done = true; return Responses.Idle(IdleAction.SetMonster, i); }
                                break;
                            case Act.SetSpell:
                                if (p.SpellSettable.Count > 0) { _done = true; return Responses.Idle(IdleAction.SetSpellTrap, 0); }
                                break;
                            case Act.Attack:
                            case Act.LeaveBattle:
                                if (p.CanBattlePhase) { _done = true; return Responses.Idle(IdleAction.ToBattlePhase); }
                                break;
                            case Act.RejectThenPass:
                            case Act.RejectThenSummon:
                                _done = true;
                                return Responses.Idle(IdleAction.Summon, 99);   // no such card: the core answers MSG_RETRY
                            case Act.Activate:
                                if ((i = p.Activatable.FindIndex(o => o.Card.Code == _target)) >= 0) { _done = true; return Responses.Idle(IdleAction.Activate, i); }
                                break;
                            case Act.SpSummon:
                                if ((i = p.SpSummonable.FindIndex(c => c.Code == _target)) >= 0) { _done = true; return Responses.Idle(IdleAction.SpecialSummon, i); }
                                break;
                            case Act.Reposition:
                                if (p.Repositionable.Count > 0) { _done = true; return Responses.Idle(IdleAction.ChangePosition, 0); }
                                break;
                        }
                    }
                    return Pass(p);
                case BattlePrompt p:
                    if (_act == Act.Attack && p.Attackers.Count > 0) return Responses.Battle(BattleAction.Attack, 0);   // every monster that still can
                    return Responses.LeaveBattle(p);
                case ChainPrompt p:
                    return p.Forced && p.Chains.Count > 0 ? Responses.Int32(0) : Responses.NoChain();
                case EffectYesNoPrompt _:
                    return Responses.YesNo(_act == Act.YesToTriggers);
                case YesNoPrompt _:
                    return Responses.YesNo(false);
                default:
                    return _fallback.Respond(prompt, 0);
            }
        }
    }

    private sealed class Staged
    {
        public BlunderAudit.Watcher Watcher = null!;
        public DuelResult Result = null!;
        public string Error = "";
        public List<uint> Field0 = new(), Field1 = new();
        public int Field0FaceUp;
    }

    /// <summary>
    /// A staged duel: no starting hands; <paramref name="hand"/> in seat 0's hand (<paramref name="hand1"/> in seat 1's) and
    /// <paramref name="placed"/> anywhere; seat 1 passes. Seat 1 goes first unless <paramref name="seat0First"/>; it stops when
    /// turn <paramref name="stopTurn"/> starts (seat 0's act is on turn 2), or when the duel ends.
    /// </summary>
    private static Staged Stage(CapsuleRate.Env env, StageBot.Act act, uint[] hand, PlacedCard[] placed, bool track, HashSet<string> br,
        bool seat0First = false, bool emptyDeck1 = false, uint target = 0, uint startingLp = 8000, int stopTurn = 3, uint[]? hand1 = null)
    {
        var st = new Staged();
        var filler = new Deck { Name = "filler", Main = Enumerable.Repeat(BlueEyes, 20).ToList() };
        var recipe = new DuelRecipe
        {
            Cards = env.Cards, Scripts = env.Scripts,
            Settings = new DuelSettings { Seed = 11, StartingHand = 0, FirstPlayer = seat0First ? 0 : 1, StartingLP = startingLp },
            Deck0 = filler.Clone(), Deck1 = emptyDeck1 ? new Deck { Name = "empty" } : filler.Clone(),
        };
        foreach (var c in hand) recipe.Setup.Add(new PlacedCard(0, c, Location.Hand));
        foreach (var c in hand1 ?? Array.Empty<uint>()) recipe.Setup.Add(new PlacedCard(1, c, Location.Hand));
        recipe.Setup.AddRange(placed);
        try
        {
            using var duel = recipe.Create();
            st.Watcher = new BlunderAudit.Watcher(duel, env.Cards, new[] { "seat0", "seat1" }, 0) { TrackIdle = track, IdleBreaks = br.Count > 0 ? br : null };
            var runner = new DuelRunner(duel, new AuditSpy(new StageBot(act, env.Cards, target), st.Watcher, br), new AuditSpy(new StageBot(StageBot.Act.Pass, env.Cards), st.Watcher, br));
            runner.MessageReceived += st.Watcher.Handle;
            while (runner.Result.Turns < stopTurn && runner.Result.Prompts < 2000 && runner.Step()) { }
            st.Watcher.EndIdle();
            st.Result = runner.Result;
            var f0 = duel.QueryLocation(0, Location.MZone).Where(c => c != null).Select(c => c!).ToList();
            st.Field0 = f0.Select(c => c.Code).ToList();
            st.Field0FaceUp = f0.Count(c => c.IsFaceUp);
            st.Field1 = duel.QueryLocation(1, Location.MZone).Where(c => c != null).Select(c => c!.Code).ToList();
        }
        catch (Exception e)
        {
            st.Error = $"{e.GetType().Name}: {e.Message}";
            st.Result = new DuelResult();
        }
        return st;
    }

    // State level: the real Watcher fed hand-made prompts, answers and messages (for what a real duel can't stage cheaply).
    // The duel is created (seat 0 holding Vorse Raider) but never started; only its hand and Monster Zones are queried.

    private static byte[] MsgNewTurn(int player) => new[] { Msg.NewTurn, (byte)player };
    private static byte[] MsgWin(int winner) => new[] { Msg.Win, (byte)winner, (byte)0 };
    private static byte[] MsgRetry() => new[] { Msg.Retry };
    private static byte[] MsgChaining(uint code, int controller, int chainPlayer, int number)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Msg.Chaining); w.Write(code);
        w.Write((byte)controller); w.Write((byte)Location.MZone); w.Write(0u); w.Write(Position.FaceUpAttack);   // the card's place
        w.Write((byte)chainPlayer); w.Write((byte)Location.MZone); w.Write(0u);                                // chain player, location, sequence
        w.Write(0UL); w.Write((uint)number);                                                                    // description, link number
        return ms.ToArray();
    }
    private static IdlePrompt FreeIdle()
    {
        var p = new IdlePrompt { Player = 0, CanEndPhase = true, CanBattlePhase = true };
        p.Summonable.Add(new CardRef(Vorse, 0, Location.Hand, 0));
        p.MonsterSettable.Add(new CardRef(Vorse, 0, Location.Hand, 0));
        p.Activatable.Add(new ChainOption { Card = new CardRef(Stone, 0, Location.MZone, 0) });
        return p;
    }
    private static byte[] Pass() => Responses.Idle(IdleAction.ToEndPhase);

    /// <summary>Runs a hand-made turn 1 of seat 0 (holding Vorse Raider, so a free summon is on offer) through a real Watcher; MSG_WIN settles it.</summary>
    private static BlunderAudit.Watcher? StateTurn(CapsuleRate.Env env, HashSet<string> br, Action<BlunderAudit.Watcher> body, out string error)
    {
        error = "";
        var recipe = new DuelRecipe
        {
            Cards = env.Cards, Scripts = env.Scripts, Settings = new DuelSettings { Seed = 11, StartingHand = 0 },
            Deck0 = new Deck { Main = Enumerable.Repeat(BlueEyes, 10).ToList() }, Deck1 = new Deck { Main = Enumerable.Repeat(BlueEyes, 10).ToList() },
        };
        recipe.Setup.Add(new PlacedCard(0, Vorse, Location.Hand));
        try
        {
            using var duel = recipe.Create();
            var w = new BlunderAudit.Watcher(duel, env.Cards, new[] { "seat0", "seat1" }, 0) { TrackIdle = true, IdleBreaks = br.Count > 0 ? br : null };
            w.Handle(MsgNewTurn(0));
            body(w);
            w.Handle(MsgWin(1));
            return w;
        }
        catch (Exception e)
        {
            error = $"{e.GetType().Name}: {e.Message}";
            return null;
        }
    }

    private static int SelfTest(string root, string[] args)
    {
        var broken = new HashSet<string>();
        for (int i = 2; i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
            else { Console.WriteLine($"--capsule-audit --self-test: unknown argument {args[i]}"); return 2; }
        var unknown = broken.Where(b => !Breaks.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown name {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 2; }
        int failures = 0, passed = 0, row = 0;
        void Check(string what, bool ok)
        {
            row++;
            Console.WriteLine($"  {row,2}. {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        if (broken.Count > 0) Console.WriteLine($"--capsule-audit --self-test with these pieces of the real code disabled: {string.Join(", ", broken)} (their checks must FAIL)");
        var timer = Stopwatch.StartNew();
        var dir = Path.Combine(root, "build", "capsule-t3", "selftest");
        Directory.CreateDirectory(dir);

        Console.WriteLine("\nbad input (exit 2, before any duel)");
        try { InputTests(root, dir, broken, Check); }
        catch (Exception e) { Check($"the input tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        Console.WriteLine("\njob list, gates and picker (no duels)");
        try { PureTests(broken, Check); }
        catch (Exception e) { Check($"the pure tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        var env = new CapsuleRate.Env
        {
            Root = root,
            Cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")),
            Scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts")),
        };
        Console.WriteLine("\nthe idle detector and missed lethal through the real Watcher (staged duels)");
        try { StagedTests(env, broken, Check); }
        catch (Exception e) { Check($"the staged tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        Console.WriteLine("\nthe loader (vaults made in memory with CapsuleFixtures, exit 2 before any duel)");
        try { LoaderTests(root, dir, env, broken, Check); }
        catch (Exception e) { Check($"the loader tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        Console.WriteLine($"\nthe audit with real duels (3 decks, {Math.Min(8, Environment.ProcessorCount)} threads of {Environment.ProcessorCount} cores)");
        try { RunTests(root, dir, env, broken, Check); }
        catch (Exception e) { Check($"the run tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:F1} s)");
        int total = passed + failures;
        Console.WriteLine(failures == 0 ? $"\nCapsule T3 test: all {total} checks passed." : $"\nCapsule T3 test: {failures} of {total} checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void InputTests(string root, string dir, HashSet<string> br, Action<string, bool> Check)
    {
        int Exit(params string[] a)
        {
            var o = new Options();
            var why = Parse(a, o, br);
            return why != null ? 2 : Resolve(root, o, out _) != null ? 2 : 0;
        }
        // The real-duel tests' three decks; a good folder, so --games 0 is refused for itself alone.
        var deckDir = Path.Combine(dir, "decks");
        Directory.CreateDirectory(deckDir);
        foreach (var name in new[] { "classic", "warriors", "zombies" })
            File.Copy(Path.Combine(root, "decks", name + ".ydk"), Path.Combine(deckDir, name + ".ydk"), overwrite: true);
        int good = Exit("--capsule-audit", deckDir, "--games", "3");
        Check($"input: a folder of three decks with --games 3 is taken ({good})", good == 0);
        var empty = Path.Combine(dir, "empty");
        Directory.CreateDirectory(empty);
        foreach (var f in Directory.GetFiles(empty)) File.Delete(f);
        var one = Path.Combine(dir, "one-deck");
        Directory.CreateDirectory(one);
        File.Copy(Path.Combine(root, "decks", "classic.ydk"), Path.Combine(one, "classic.ydk"), overwrite: true);
        int unknownBox = Exit("--capsule-audit", "c1999"), emptyFolder = Exit("--capsule-audit", empty), oneDeck = Exit("--capsule-audit", one);
        Check($"input: an unknown box ({unknownBox}), an empty folder ({emptyFolder}) and a folder with one deck ({oneDeck}) exit 2", unknownBox == 2 && emptyFolder == 2 && oneDeck == 2);
        int zero = Exit("--capsule-audit", deckDir, "--games", "0"), negative = Exit("--capsule-audit", deckDir, "--games", "-5"), word = Exit("--capsule-audit", deckDir, "--pilot-games", "x");
        Check($"input: --games 0 ({zero}), --games -5 ({negative}), --pilot-games x ({word}) exit 2", zero == 2 && negative == 2 && word == 2);
        int noVault = Exit("--capsule-audit", "c2002", "--vault", Path.Combine(dir, "no-such-vault.txt")), noTarget = Exit("--capsule-audit", "--games", "5");
        Check($"input: a missing vault ({noVault}) and no box or folder ({noTarget}) exit 2", noVault == 2 && noTarget == 2);
    }

    private static void PureTests(HashSet<string> br, Action<string, bool> Check)
    {
        // The audit spread: 48 decks, 500 games.
        var jobs = Jobs(48, 500, 40, 1, br);
        var audit = jobs.Where(j => j.Kind == 'a').ToList();
        var seats = new int[48];
        foreach (var j in audit) { seats[j.I]++; seats[j.J]++; }
        Check($"jobs: 500 audit games over 48 decks: every deck in {seats.Min()}-{seats.Max()} seats (1000/48 = 20.8), never against itself",
            audit.Count == 500 && audit.All(j => j.I != j.J && j.First) && seats.Min() >= 20 && seats.Max() <= 22);
        var pilot = jobs.Where(j => j.Kind == 'p').ToList();
        bool pilotShape = pilot.Count == 48 * 40 && pilot.GroupBy(j => j.I).All(g => g.Count() == 40 && g.Count(j => j.First) == 20 && g.All(j => j.J == j.I));
        bool halves = Enumerable.Range(0, 48).All(i => new[] { 0, 1 }.All(par => Enumerable.Range(0, 40).Where(k => k % 2 == par).Count(k => PilotFirst(1, i, k, br)) == 10));
        Check($"jobs: 40 pilot games a deck, the same deck on both seats, the skilled seat first in exactly 20 (and 10 of each parity)", pilotShape && halves);
        var again = Jobs(48, 500, 40, 1, br);
        var other = Jobs(48, 500, 40, 2, br);
        bool pure = jobs.Zip(again).All(x => x.First.I == x.Second.I && x.First.J == x.Second.J && x.First.Seed == x.Second.Seed && x.First.First == x.Second.First);
        bool seeds = jobs.All(j => j.Seed > 0 && j.Seed < (1 << 30)) && jobs.Select(j => j.Seed).Distinct().Count() == jobs.Count;
        Check("jobs: a pure function of the arguments (twice the same), seeds distinct, 30 bits and positive; another --seed gives other seeds",
            pure && seeds && !jobs.Select(j => j.Seed).SequenceEqual(other.Select(j => j.Seed)));

        // Gates at their edges.
        Check("gate idle: 5 of 100 (5.0%) and 0 of 0 pass, 6 of 100 and 51 of 1000 flag",
            IdleOk(5, 100, br) && IdleOk(50, 1000, br) && IdleOk(0, 0, br) && !IdleOk(6, 100, br) && !IdleOk(51, 1000, br));
        Check("gate missed lethal: 5 of 500 (1.0%) passes, 6 of 500 flags",
            LethalOk(5, 500, br) && LethalOk(0, 500, br) && !LethalOk(6, 500, br));
        Check("gate errors: 24 of 2420 passes, 25 of 2420 flags (1% is 24.2)", ErrorsOk(24, 2420, br) && !ErrorsOk(25, 2420, br) && ErrorsOk(1, 100, br) && !ErrorsOk(2, 100, br));
        Check("hold: 36 of 40 (90%) holds, 35 of 40 misses, 0 of 0 misses, 40 of 40 holds",
            Holds(36, 40, br) && !Holds(35, 40, br) && !Holds(0, 0, br) && Holds(40, 40, br) && Holds(9, 10, br) && !Holds(8, 10, br));
        Check($"need: n - floor(n/24): 48 -> {HoldNeeded(48, br)}, 47 -> {HoldNeeded(47, br)}, 24 -> {HoldNeeded(24, br)}, 23 -> {HoldNeeded(23, br)}, 3 -> {HoldNeeded(3, br)}",
            HoldNeeded(48, br) == 46 && HoldNeeded(47, br) == 46 && HoldNeeded(24, br) == 23 && HoldNeeded(23, br) == 23 && HoldNeeded(3, br) == 3);

        // The picker: deck 0 has five idle turns, decks 1 and 2 one each; three examples cover all three decks.
        var rows = new List<Row>();
        IdleRec Rec(int deck, int game, int turn)
        {
            var r = new Row { Kind = 'a', I = deck, J = (deck + 1) % 3, Game = game, First = true };
            return new IdleRec { Row = r, Turn = turn, Side = 0 };
        }
        var all = new List<IdleRec> { Rec(0, 0, 2), Rec(0, 0, 4), Rec(0, 1, 3), Rec(0, 2, 5), Rec(0, 3, 2), Rec(1, 7, 3), Rec(2, 9, 6) };
        var pick = PickExamples(all, 3, 1, br);
        var pick2 = PickExamples(all.AsEnumerable().Reverse().ToList(), 3, 1, br);
        Check($"examples: 3 of 7 idle turns cover decks {string.Join(",", pick.Select(p => p.Deck))} (all three), the same whatever the input order",
            pick.Select(p => p.Deck).OrderBy(d => d).SequenceEqual(new[] { 0, 1, 2 }) && pick.Select(p => (p.Row.Game, p.Turn)).SequenceEqual(pick2.Select(p => (p.Row.Game, p.Turn))));

        // A row's idle field round-trips and must match its counts.
        var row = new Row { Kind = 'a', I = 3, J = 5, Game = 7, Seed = 99, First = true, Winner = 0, Raw = 0, Turns = 9, Prompts = 120, IdleText = $"4/1/8000/3100/2/0/{Vorse}/{Vorse}+{BlueEyes}" };
        row.Counted[0] = 5; row.Counted[1] = 4; row.Idle[1] = 1; row.Ms = 1234;
        var back = ParseRow(row.Line);
        var bad = new Row { Kind = 'a', IdleText = row.IdleText };
        Check("csv: a row with an idle turn reads back field for field; one whose idle count doesn't match its entries is refused",
            back != null && back.Played == row.Played && IdleRecs(back)![0].Hand.SequenceEqual(new[] { Vorse, BlueEyes }) && IdleRecs(back)![0].Deck == 5
            && ParseRow(bad.Line) == null);
    }

    private static void StagedTests(CapsuleRate.Env env, HashSet<string> br, Action<string, bool> Check)
    {
        var missingCards = new[] { Vorse, Stone, Skull, BlueEyes, TrapHole }.Where(c => env.Cards.Get(c) == null).ToList();
        if (missingCards.Count > 0) { Check($"staged: the cards exist in BabelCDB (missing {string.Join(", ", missingCards)})", false); return; }
        var none = Array.Empty<PlacedCard>();
        string Show(Staged s) => s.Error.Length > 0 ? $"error {s.Error}" :
            $"counted {s.Watcher.CountedTurns[0]}/{s.Watcher.CountedTurns[1]}, idle {s.Watcher.IdleCount[0]}/{s.Watcher.IdleCount[1]}, held {s.Watcher.HeldTurns[0]}/{s.Watcher.HeldTurns[1]}, {s.Result.Turns} turns";
        bool Is(Staged s, int idle0, int held0, int counted0 = 1, int counted1 = 1) => s.Error.Length == 0 && s.Watcher.IdleCount[0] == idle0 && s.Watcher.IdleCount[1] == 0
            && s.Watcher.HeldTurns[0] == held0 && s.Watcher.CountedTurns[0] == counted0 && s.Watcher.CountedTurns[1] == counted1;

        var idle = Stage(env, StageBot.Act.Pass, new[] { Vorse }, none, true, br);
        var t = idle.Error.Length == 0 && idle.Watcher.IdleTurns.Count == 1 ? idle.Watcher.IdleTurns[0] : null;
        Check($"idle: a Level 4 in hand, a free zone, the player passes: one idle turn ({Show(idle)})", Is(idle, 1, 0));
        Check($"idle: its record is turn 2, seat 0, Vorse Raider offered, hand Vorse Raider and the drawn Blue-Eyes, LP 8000/8000, monsters 0/0"
              + (t == null ? "" : $" (turn {t.Turn}, seat {t.Seat}, offered {string.Join(",", t.Offered)}, hand {string.Join(",", t.Hand)}, LP {t.Lp[0]}/{t.Lp[1]}, monsters {t.Monsters[0]}/{t.Monsters[1]})"),
            t != null && t.Turn == 2 && t.Seat == 0 && t.Offered.SequenceEqual(new[] { Vorse }) && t.Hand.OrderBy(c => c).SequenceEqual(new[] { Vorse, BlueEyes }.OrderBy(c => c))
            && t.Lp[0] == 8000 && t.Lp[1] == 8000 && t.Monsters[0] == 0 && t.Monsters[1] == 0 && t.Game == 0);

        var tribute = Stage(env, StageBot.Act.Pass, new[] { Skull }, new[] { new PlacedCard(0, Stone, Location.MZone, 0, Position.FaceUpDefense) }, true, br);
        Check($"not idle: only a tribute monster in hand (Summoned Skull, a monster to tribute on the field) ({Show(tribute)})", Is(tribute, 0, 0));

        var full = Stage(env, StageBot.Act.Pass, new[] { Vorse }, Enumerable.Range(0, 5).Select(s => new PlacedCard(0, Stone, Location.MZone, (uint)s, Position.FaceUpDefense)).ToArray(), true, br);
        Check($"not idle: no free Monster Zone (five monsters), a Level 4 in hand, the player passes ({Show(full)})", Is(full, 0, 0));

        var setMonster = Stage(env, StageBot.Act.SetMonster, new[] { Vorse }, none, true, br);
        Check($"not idle: a monster Set, and not held ({Show(setMonster)})", Is(setMonster, 0, 0));

        var setSpell = Stage(env, StageBot.Act.SetSpell, new[] { Vorse, TrapHole }, none, true, br);
        Check($"not idle: a Trap Set; held (a free summon offered and not made) ({Show(setSpell)})", Is(setSpell, 0, 1));

        var summon = Stage(env, StageBot.Act.Summon, new[] { Vorse }, none, true, br);
        Check($"not idle: a Normal Summon, not held ({Show(summon)})", Is(summon, 0, 0));

        var attack = Stage(env, StageBot.Act.Attack, new[] { Vorse }, new[] { new PlacedCard(0, Vorse, Location.MZone, 0) }, true, br);
        bool hit = attack.Error.Length == 0 && attack.Watcher.Findings.Count == 0;
        Check($"not idle: an attack only (a direct attack, nothing summoned); held ({Show(attack)})", Is(attack, 0, 1) && hit);

        var reject = Stage(env, StageBot.Act.RejectThenPass, new[] { Vorse }, none, true, br);
        Check($"idle: a Normal Summon the core rejected (MSG_RETRY, {reject.Result.Retries} retries), then a pass, is no play ({Show(reject)})",
            Is(reject, 1, 0) && reject.Result.Retries >= 1);

        var over = Stage(env, StageBot.Act.Pass, new[] { Vorse }, none, true, br, seat0First: true, emptyDeck1: true);
        Check($"not counted: seat 1 decks out in its Draw Phase (no Main Phase prompt): counted 1/0, seat 0's turn 1 idle (winner {over.Result.Winner}, {Show(over)})",
            Is(over, 1, 0, 1, 0) && over.Result.Winner == 0 && over.Result.Turns == 2);

        // Missed lethal: three Blue-Eyes on the field against an empty one, into the Battle Phase and out without attacking.
        var lethalBoard = Enumerable.Range(0, 3).Select(s => new PlacedCard(0, BlueEyes, Location.MZone, (uint)s)).ToArray();
        var lethal = Stage(env, StageBot.Act.LeaveBattle, new[] { Vorse }, lethalBoard, true, br);
        var lethalFindings = lethal.Error.Length == 0 ? lethal.Watcher.Findings.Where(f => f.Kind == "missed lethal").ToList() : new List<BlunderAudit.Finding>();
        Check($"missed lethal: 9000 ATK able to attack directly, out of the Battle Phase: the existing finding, by seat 0 on turn 2 ({lethalFindings.Count} found"
              + (lethalFindings.Count > 0 ? $": \"{lethalFindings[0].Text}\"" : "") + ")",
            lethalFindings.Count == 1 && lethalFindings[0].Player == 0 && lethalFindings[0].Turn == 2);

        // --audit unaffected: tracking off adds nothing, and Findings are identical with it on and off.
        static string Dump(BlunderAudit.Watcher w) => string.Join("\n", w.Findings.Select(f => $"{f.Kind}|{f.Who}|{f.Card}|{f.Text}|{f.Game}|{f.Turn}|{f.Player}"));
        var lethalOff = Stage(env, StageBot.Act.LeaveBattle, new[] { Vorse }, lethalBoard, false, br);
        var idleOff = Stage(env, StageBot.Act.Pass, new[] { Vorse }, none, false, br);
        bool offSilent = lethalOff.Error.Length == 0 && idleOff.Error.Length == 0
            && new[] { lethalOff.Watcher, idleOff.Watcher }.All(w => w.IdleTurns.Count == 0 && w.CountedTurns.Sum() == 0 && w.IdleCount.Sum() == 0 && w.HeldTurns.Sum() == 0);
        bool sameFindings = lethalOff.Error.Length == 0 && idle.Error.Length == 0 && Dump(lethalOff.Watcher) == Dump(lethal.Watcher) && Dump(idleOff.Watcher) == Dump(idle.Watcher)
                            && lethalOff.Result.Prompts == lethal.Result.Prompts;
        Check($"--audit unaffected: with tracking off the Watcher counts nothing, and Findings are identical on and off ({(lethalOff.Error.Length == 0 ? lethalOff.Watcher.Findings.Count : -1)} and {(idleOff.Error.Length == 0 ? idleOff.Watcher.Findings.Count : -1)} findings)",
            offSilent && sameFindings);

        // Each play below is the turn's only one (Vorse Raider in hand, so a free summon is on offer), through real duels.
        var activate = Stage(env, StageBot.Act.Activate, new[] { Vorse, PotOfGreed }, none, true, br, target: PotOfGreed);
        Check($"not idle: a Spell activated from the hand (Pot of Greed) is the only play; held ({Show(activate)})", Is(activate, 0, 1));

        var cyber = Stage(env, StageBot.Act.SpSummon, new[] { Vorse, CyberDragon }, new[] { new PlacedCard(1, Stone, Location.MZone, 0, Position.FaceUpDefense) }, true, br, target: CyberDragon);
        Check($"not idle: a Special Summon by its own procedure (Cyber Dragon) is the only play; held ({Show(cyber)}, seat 0's field {string.Join(",", cyber.Field0)})",
            Is(cyber, 0, 1) && cyber.Field0.Contains(CyberDragon));

        var golem = Stage(env, StageBot.Act.SpSummon, new[] { Vorse, LavaGolem },
            new[] { new PlacedCard(1, Stone, Location.MZone, 0), new PlacedCard(1, Stone, Location.MZone, 1) }, true, br, target: LavaGolem);
        Check($"not idle: a Special Summon onto the OPPONENT's field (Lava Golem) is the only play; held ({Show(golem)}, seat 1's field {string.Join(",", golem.Field1)})",
            Is(golem, 0, 1) && golem.Field1.Contains(LavaGolem));

        var flip = Stage(env, StageBot.Act.Reposition, new[] { Vorse }, new[] { new PlacedCard(0, Stone, Location.MZone, 0, Position.FaceDownDefense) }, true, br);
        Check($"not idle: a Flip Summon of a face-down monster is the only play; held ({Show(flip)}, flipped face-up {flip.Field0FaceUp})", Is(flip, 0, 1) && flip.Field0FaceUp > 0);

        var rescued = Stage(env, StageBot.Act.RejectThenSummon, new[] { Vorse }, none, true, br);
        Check($"not idle: a Normal Summon the core rejected, then made on the retry (attempt 1, seen through Watcher.Retried) ({Show(rescued)}, {rescued.Result.Retries} retries)",
            Is(rescued, 0, 0) && rescued.Result.Retries >= 1);

        var frog = Stage(env, StageBot.Act.YesToTriggers, new[] { Vorse }, new[] { new PlacedCard(0, Treeborn, Location.Grave) }, true, br);
        Check($"not idle: yes to an optional trigger (Treeborn Frog's, an EffectYesNo) is the only play; held ({Show(frog)}, seat 0's field {string.Join(",", frog.Field0)})",
            Is(frog, 0, 1) && frog.Field0.Contains(Treeborn));

        var won = Stage(env, StageBot.Act.Attack, new[] { Vorse }, Enumerable.Range(0, 3).Select(s => new PlacedCard(0, BlueEyes, Location.MZone, (uint)s)).ToArray(), true, br);
        Check($"MSG_WIN settles the turn: seat 0 wins by three direct attacks on turn 2: counted, not idle, held (winner {won.Result.Winner}, {Show(won)})",
            Is(won, 0, 1) && won.Result.Winner == 0 && won.Result.Turns == 2);

        // Exact numbers over five turns: both players hold Vorse Raider and pass every turn.
        var five = Stage(env, StageBot.Act.Pass, new[] { Vorse }, none, true, br, stopTurn: 6, hand1: new[] { Vorse });
        var shape = five.Error.Length == 0 ? string.Join(" ", five.Watcher.IdleTurns.Select(x => $"{x.Turn}:{x.Seat}:{x.Hand.Count}")) : five.Error;
        Check($"exact: five turns of passing with a free summon: counted 2/3, idle 2/3, idle turns turn:seat:hand {shape} (want 1:1:1 2:0:2 3:1:2 4:0:3 5:1:3)",
            five.Error.Length == 0 && five.Watcher.CountedTurns.SequenceEqual(new[] { 2, 3 }) && five.Watcher.IdleCount.SequenceEqual(new[] { 2, 3 })
            && five.Watcher.HeldTurns.Sum() == 0 && shape == "1:1:1 2:0:2 3:1:2 4:0:3 5:1:3");

        // State level (the real Watcher, hand-made prompts and messages): what a real duel can't stage cheaply.
        string St(BlunderAudit.Watcher? w, string err) => w == null ? $"error {err}" : $"counted {w.CountedTurns[0]}, idle {w.IdleCount[0]}, held {w.HeldTurns[0]}";
        static ChainOption Opt(uint code) => new ChainOption { Card = new CardRef(code, 0, Location.MZone, 0) };
        var opp = StateTurn(env, br, w =>
        {
            w.Decided(FreeIdle(), Responses.Idle(IdleAction.Activate, 0));   // an activation backed out of: its own link never comes
            w.Handle(MsgChaining(Stone, 1, 1, 1));                         // the opponent's link
            w.Decided(FreeIdle(), Pass());
        }, out var e1);
        Check($"state: the opponent's chain link in the turn player's turn closes nothing of theirs: still idle ({St(opp, e1)})", opp != null && opp.IdleCount[0] == 1 && opp.CountedTurns[0] == 1);
        var forced = StateTurn(env, br, w =>
        {
            w.Decided(FreeIdle(), Pass());
            var cp = new ChainPrompt { Player = 0, Forced = true };
            cp.Chains.Add(Opt(Stone)); cp.Chains.Add(Opt(Skull));
            w.Decided(cp, Responses.Int32(0));                              // a forced pick of two mandatory triggers
            w.Handle(MsgChaining(Stone, 0, 0, 1));
        }, out var e2);
        Check($"state: a forced trigger of the turn player is no play: still idle ({St(forced, e2)})", forced != null && forced.IdleCount[0] == 1);
        var retry = StateTurn(env, br, w =>
        {
            w.Decided(FreeIdle(), Pass());
            var ch = new ChainPrompt { Player = 0, Forced = false };
            ch.Chains.Add(Opt(Stone));
            w.Decided(ch, Responses.Int32(99));                             // rejected
            w.Handle(MsgRetry());
            w.Retried(ch, Responses.NoChain());                             // the retry passes
            w.Handle(MsgChaining(Skull, 0, 0, 1));                          // then a lone mandatory trigger chains, no prompt
        }, out var e3);
        Check($"state: a chain answer the core rejected (MSG_RETRY), passed on the retry, is not closed by a later forced link: still idle ({St(retry, e3)})",
            retry != null && retry.IdleCount[0] == 1);
        var yesNo = StateTurn(env, br, w =>
        {
            w.Decided(FreeIdle(), Pass());
            w.Decided(new EffectYesNoPrompt { Player = 0, Card = new CardRef(Treeborn, 0, Location.Grave, 0) }, Responses.YesNo(true));   // a yes that chains nothing
            w.Handle(MsgChaining(Stone, 0, 0, 1));                          // another card's forced link
        }, out var e4);
        var yesNoOk = StateTurn(env, br, w =>
        {
            w.Decided(FreeIdle(), Pass());
            w.Decided(new EffectYesNoPrompt { Player = 0, Card = new CardRef(Treeborn, 0, Location.Grave, 0) }, Responses.YesNo(true));
            w.Handle(MsgChaining(Treeborn, 0, 0, 1));                       // that card's link
        }, out var e5);
        Check($"state: an EffectYesNo yes closes only on its own card's link: another card's forced link leaves the turn idle ({St(yesNo, e4)}), its own makes it a play ({St(yesNoOk, e5)})",
            yesNo != null && yesNo.IdleCount[0] == 1 && yesNoOk != null && yesNoOk.IdleCount[0] == 0 && yesNoOk.CountedTurns[0] == 1);
    }

    private static void LoaderTests(string root, string dir, CapsuleRate.Env env, HashSet<string> br, Action<string, bool> Check)
    {
        var catalog = new PackCatalog(PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin")), env.Cards);
        var box = CapsuleVault.Boxes(File.ReadAllText(Path.Combine(root, "campaign", "capsules.txt"))).First(b => b.id == "c2002");
        var two = Path.Combine(dir, "vault-c2002-two.txt");
        var one = Path.Combine(dir, "vault-c2002-one.txt");
        File.WriteAllText(two, CapsuleFixtures.VaultText(env.Cards, catalog, "c2002", box.mix, pools: 2));
        File.WriteAllText(one, CapsuleFixtures.VaultText(env.Cards, catalog, "c2002", box.mix, pools: 1));
        int Load(params string[] a)
        {
            var o = new Options { Breaks = br };
            var why = Parse(a, o, br);
            if (why != null) return 2;
            why = Resolve(root, o, out var files);
            if (why != null) return 2;
            return LoadDecks(env, o, files, out _) == null ? 0 : 2;
        }
        int good = Load("--capsule-audit", "c2002", "--vault", two), otherBox = Load("--capsule-audit", "c2004", "--vault", two), onePool = Load("--capsule-audit", "c2002", "--vault", one);
        Check($"loader: a 2-pool c2002 vault loads ({good}); the same vault given as box c2004 ({otherBox}) and a 1-pool vault ({onePool}) exit 2",
            good == 0 && otherBox == 2 && onePool == 2);
    }

    private static void RunTests(string root, string dir, CapsuleRate.Env env, HashSet<string> br, Action<string, bool> Check)
    {
        var deckDir = Path.Combine(dir, "decks");   // made by InputTests
        const int games = 4, pilotGames = 2;
        int threads = Math.Min(8, Environment.ProcessorCount);
        var quiet = new List<string>();
        void Say(string s) { lock (quiet) quiet.Add(s); }
        string Fresh(string name)
        {
            var p = Path.Combine(dir, name);
            if (File.Exists(p)) File.Delete(p);
            return p;
        }
        Outcome AuditTo(string csv, int stopAfter = -1, int threadCount = 0, int seed = 1)
        {
            var o = new Options { Target = deckDir, Games = games, PilotGames = pilotGames, Seed = seed, Threads = threadCount > 0 ? threadCount : threads, Out = csv, StopAfter = stopAfter, Breaks = br, Examples = 2 };
            var why = Resolve(root, o, out var files);
            var decks = new List<Deck>();
            if (why == null) why = LoadDecks(env, o, files, out decks);
            if (why != null) { Say(why); return new Outcome { Exit = 2, LastLine = why }; }
            return Audit(env, o, decks, Say);
        }
        List<string> Rows(string csv) => File.ReadAllLines(csv).Skip(2).ToList();
        List<string> Played(string csv) => Rows(csv).Select(l => l.Substring(0, l.LastIndexOf(',')))
            .OrderBy(x => x, StringComparer.Ordinal).ToList();
        int total = games + 3 * pilotGames;

        // A: one full run.
        var a = Fresh("a.csv");
        var ra = AuditTo(a);
        var pa = Played(a);
        Check($"run: a full run plays all {total} duels into a.csv (played {ra.Played}, exit {ra.Exit}, {pa.Count} rows, last line \"{ra.LastLine}\")",
            ra.Exit != 2 && ra.Played == total && pa.Count == total && ra.LastLine.StartsWith("capsule-audit folder decks: ", StringComparison.Ordinal));
        var rows = Rows(a).Select(ParseRow).ToList();
        var pilots = rows.Where(r => r != null && r.Kind == 'p').ToList();
        bool sameDeck = pilots.Count == 3 * pilotGames && pilots.All(r => r!.I == r.J) && pilots.GroupBy(r => r!.I).All(g => g.Count(r => r!.First) == pilotGames / 2);
        Check($"pilot: {pilots.Count} pilot duels, the random seat on the same deck as the skilled one, the skilled seat first in half of each deck's", sameDeck);
        // The deck lines' pilot numbers against the rows.
        bool tally = true;
        for (int d = 0; d < 3; d++)
        {
            var mine = pilots.Where(r => r!.I == d).ToList();
            int w = mine.Count(r => r!.Winner == 0), l = mine.Count(r => r!.Winner == 1);
            var line = ra.Report.FirstOrDefault(x => x.StartsWith($"  {d,2} ", StringComparison.Ordinal)) ?? "";
            tally &= line.Contains($"{w}-{l}-{mine.Count - w - l} of {mine.Count}") && line.TrimEnd().EndsWith(Holds(w, mine.Count) ? "hold" : "MISS", StringComparison.Ordinal);
        }
        Check($"pilot: each deck's line shows its W-L-other of N from the rows and hold/MISS by the 90% rule", tally);
        bool gateLines = new[] { "idle turns", "missed lethal", "random pilot", "engine errors" }.All(g => ra.Report.Any(l => l.StartsWith($"  gate {g}", StringComparison.Ordinal)));
        Check("run: the report prints the four gates, each with pass or FLAG", gateLines && ra.Report.Where(l => l.StartsWith("  gate ")).All(l => l.EndsWith("pass") || l.EndsWith("FLAG")));

        // B: stopped after 4 duels, then resumed: the same rows and the same report as A.
        var b = Fresh("b.csv");
        var rb1 = AuditTo(b, stopAfter: 4);
        var rb2 = AuditTo(b);
        var pb = Played(b);
        int differ = pa.Count == pb.Count ? pa.Zip(pb).Count(x => x.First != x.Second) : -1;
        Check($"resume: stopped after 4 duels then resumed plays exactly the missing ones (first {rb1.Played}, then found {rb2.Found}, played {rb2.Played})",
            rb1.Played == 4 && rb2.Found == 4 && rb2.Played == total - 4 && Rows(b).Count == total);
        Check($"determinism: the resumed run's rows equal the full run's without ms ({differ} of {pa.Count} differ)", differ == 0);
        Check("resume: the resumed run prints the same report as the uninterrupted one", rb2.Report.SequenceEqual(ra.Report) && File.ReadAllText(rb2.IdlePath) == File.ReadAllText(ra.IdlePath));

        // C: a copy of A with its last row cut off mid-line.
        var c = Fresh("c.csv");
        var aBytes = File.ReadAllBytes(a);
        File.WriteAllBytes(c, aBytes.Take(aBytes.Length - 6).ToArray());
        var rc = AuditTo(c);
        Check($"resume: a cut-off last line is dropped and replayed (dropped {rc.Dropped}, found {rc.Found}, played {rc.Played}, exit {rc.Exit})",
            rc.Dropped == 1 && rc.Found == total - 1 && rc.Played == 1 && Played(c).SequenceEqual(pa));

        // D: another run's stamp is refused, the file untouched.
        var d2 = Fresh("d-other-stamp.csv");
        var aText = File.ReadAllText(a);
        File.WriteAllText(d2, aText.Replace(" seed 1 ", " seed 2 "));
        var before = File.ReadAllBytes(d2);
        var rd = AuditTo(d2);
        Check($"resume: a CSV with another run's stamp is refused with exit 2 and left untouched (exit {rd.Exit})",
            rd.Exit == 2 && rd.Played == 0 && File.ReadAllBytes(d2).SequenceEqual(before));

        // E: one thread gives the same rows (the first 3 duels it plays) as many threads.
        var e = Fresh("e-one-thread.csv");
        var re = AuditTo(e, stopAfter: 3, threadCount: 1);
        var pe = Played(e);
        Check($"determinism: 1 thread gives the same rows as {threads} threads ({pe.Count} rows, {pe.Count(x => !pa.Contains(x))} not in the full run)",
            re.Played == 3 && pe.Count == 3 && pe.All(pa.Contains));
    }
}
