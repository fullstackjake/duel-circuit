using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-rate <box> [--per-pair 6] [--seed 1] [--threads T] [--out <csv>] [--vault <path>] [--date YYYY-MM-DD] [--write]`:
/// Gus's Time Capsule's rater (JAK-54 T2, docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5, 3.6, 6). Every pair of the vault's
/// pools plays `--per-pair` duels, both seats skilled (skill 1.0, the turn planner, no playbook), `runner.Run(6000)`, in one
/// flat parallel batch (no rounds, no barrier). Who goes first and each duel's seed are pure functions of (seed, a, b, game),
/// so nothing depends on thread timing. One CSV row a duel, flushed as it goes; a rerun with the same `--out` resumes. Then
/// <see cref="CapsuleFit"/> and the box's table against the measuring plan's gates. `--write` puts the elo lines and the
/// rated: line into the vault.
/// <para>`--retry-errors`: on a resume, duels that ended in an engine error are played again; the new row is appended and
/// replaces the error row when the CSV is read. A flagged box's elo lines are written only to a `--vault` path, never to
/// campaign/. `--per-pair` under 2 has no halves: the box is "not judged" and `--write` is refused.</para>
/// <para>`--capsule-rate --fit <csv>`: fits any per-duel CSV (a, b, winner; optionally aFirst, turns, error, game or round), no
/// duels. Names are indexed in sorted order (numeric when all are whole numbers); with a `round` column the halves are the
/// rounds' parity (as analyse.py), not each pair's game.
/// `--capsule-rate --self-test [--break name,...]`: T2's tests (the fit, the generator, the rater with a few real duels).</para>
/// Exit 0 pass, 1 flag (or a failed self-test), 2 usage or refused input.
/// </summary>
public static class CapsuleRate
{
    public const string CsvHeader = "a,b,game,seed,aFirst,winner,raw,turns,prompts,error,ms";

    // The measuring plan's gates (spec 6, capsule spec 6).
    public const double MaxErrorShare = 0.01, MaxTimeoutShare = 0.01, MaxDrawShare = 0.02, MaxMeanTurns = 22, MaxLongShare = 0.05;
    public const int LongTurns = 40;
    public const double MinRatingSd = 50, MinHalvesR = 0.7, HalvesGap = 85, MaxHalvesGapShare = 0.10;

    /// <summary>One duel to play: pools A &lt; B, game number, its seed and who goes first.</summary>
    public sealed class Job { public int A, B, Game, Seed; public bool AFirst; }

    /// <summary>One CSV row.</summary>
    public sealed class DuelRow
    {
        public int A, B, Game, Seed, Winner, Raw, Turns, Prompts;
        public bool AFirst, Error;
        public double Ms;
        public string Line => string.Join(",", Key, F(Seed), AFirst ? "1" : "0", F(Winner), F(Raw), F(Turns), F(Prompts), Error ? "1" : "0",
            Ms.ToString("F0", CultureInfo.InvariantCulture));
        /// <summary>The row without its ms (what two runs must agree on).</summary>
        public string Played => string.Join(",", Key, F(Seed), AFirst ? "1" : "0", F(Winner), F(Raw), F(Turns), F(Prompts), Error ? "1" : "0");
        private string Key => $"{F(A)},{F(B)},{F(Game)}";
        public double Score => Winner == 0 ? 1 : Winner == 1 ? 0 : 0.5;
    }

    private static string F(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Whether A goes first: A,B,B,A,A,B,B,A... (flip 0), the pattern shifted by one bit of the pair's hash (flip 1: B,A,A,B...).
    /// Every two consecutive games have one each way, so an even --per-pair is exactly half each way, and each half (the even
    /// games, the odd games) is split as evenly as it can be (2-1 of 3, never 3-0).
    /// </summary>
    public static bool AFirstOf(int seed, int a, int b, int game) =>
        ((game + (game >> 1) + (int)(Hash.Mix(Hash.Mix((uint)seed, 0xF125u), (uint)a, (uint)b) & 1u)) & 1) == 0;

    /// <summary>A duel's seed: a pure function of (seed, a, b, game), 30 bits and positive (gameSeed * 2 + seat can't overflow).</summary>
    public static int SeedOf(int seed, int a, int b, int game)
    {
        uint h = Hash.Mix(Hash.Mix((uint)seed, 0x5EEDu, (uint)a), (uint)b, (uint)game) & 0x3FFFFFFFu;
        return h == 0 ? 1 : (int)h;
    }

    /// <summary>Every duel of a rating, by game then pair, so a stopped run covers the pairs evenly.</summary>
    public static List<Job> Jobs(int decks, int perPair, int seed)
    {
        var jobs = new List<Job>();
        for (int g = 0; g < perPair; g++)
            for (int a = 0; a < decks; a++)
                for (int b = a + 1; b < decks; b++)
                    jobs.Add(new Job { A = a, B = b, Game = g, Seed = SeedOf(seed, a, b, g), AFirst = AFirstOf(seed, a, b, g) });
        return jobs;
    }

    /// <summary>
    /// The CSV's first line: the box, the seed, an 8-hex FNV-1a hash of the vault's pack and deck lines, the core's version and
    /// the CardScripts commit (a resume under another core or scripts would mix two rule sets in one fit).
    /// </summary>
    public static string Stamp(CapsuleVault vault, int seed, string core, string scripts)
    {
        uint h = 2166136261u;
        foreach (var line in vault.Write().Split('\n'))
        {
            if (!line.StartsWith("pack ", StringComparison.Ordinal) && !line.StartsWith("deck ", StringComparison.Ordinal)) continue;
            foreach (var by in Encoding.UTF8.GetBytes(line + "\n")) { h ^= by; h *= 16777619u; }
        }
        return $"# capsule-rate box {vault.Box} seed {F(seed)} decks {h:x8} core {core} scripts {scripts}";
    }

    internal sealed class Options
    {
        public string Box = "";
        public int PerPair = 6, Seed = 1, Threads = Environment.ProcessorCount;
        public string? Out, VaultPath, Date;
        public bool Write, RetryErrors;
        public int StopAfter = -1;      // test seam: play at most this many duels this run
    }

    internal sealed class Outcome
    {
        public int Exit;
        public int Found, Dropped, ToPlay, Played, Missing, ErrorRows;
        public string LastLine = "";
        public string OutPath = "", VaultPath = "";
    }

    internal sealed class Env
    {
        public string Root = "";
        public ICardDataProvider Cards = null!;
        public IScriptProvider Scripts = null!;
    }

    public static int Run(string root, string[] args)
    {
        if (args.Length >= 2 && args[1] == "--self-test") return SelfTest(root, args);
        if (args.Length >= 2 && args[1] == "--fit")
        {
            if (args.Length != 3) return Usage("--capsule-rate --fit <csv>");
            return FitCsv(args[2]);
        }
        if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal))
            return Usage("--capsule-rate needs a box id: --capsule-rate <box> [--per-pair 6] [--seed 1] [--threads T] [--out <csv>] [--vault <path>] [--date YYYY-MM-DD] [--write] [--retry-errors]");
        var o = new Options { Box = args[1] };
        for (int i = 2; i < args.Length; i++)
        {
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            string? v;
            switch (args[i])
            {
                case "--per-pair":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.PerPair) || o.PerPair < 1 || o.PerPair > 1000) return Usage($"--per-pair: a number 1-1000, not {v}");
                    break;
                case "--seed":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out o.Seed)) return Usage($"--seed: a whole number, not {v}");
                    break;
                case "--threads":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.Threads) || o.Threads < 1 || o.Threads > 512) return Usage($"--threads: a number 1-512, not {v}");
                    break;
                case "--out":
                    o.Out = Next();
                    if (o.Out == null) return Usage("--out needs a path");
                    break;
                case "--vault":
                    o.VaultPath = Next();
                    if (o.VaultPath == null) return Usage("--vault needs a path");
                    break;
                case "--date":
                    o.Date = Next();
                    if (o.Date == null || !DateTime.TryParseExact(o.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return Usage($"--date: YYYY-MM-DD, not {o.Date}");
                    break;
                case "--write": o.Write = true; break;
                case "--retry-errors": o.RetryErrors = true; break;
                default: return Usage($"--capsule-rate: unknown argument {args[i]}");
            }
        }
        var env = new Env
        {
            Root = root,
            Cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")),
            Scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts")),
        };
        return Rate(env, o, Console.WriteLine).Exit;
    }

    private static int Usage(string message)
    {
        Console.WriteLine(message);
        return 2;
    }

    /// <summary>The rating: load, resume, play the missing duels, fit, judge, and (--write) the elo lines.</summary>
    internal static Outcome Rate(Env env, Options o, Action<string> say)
    {
        var outcome = new Outcome();
        void Say(string line) { outcome.LastLine = line; say(line); }
        Outcome Refuse(string why) { Say(why); outcome.Exit = 2; return outcome; }
        Say($"--capsule-rate {o.Box}: {o.Threads} threads, {Environment.ProcessorCount} cores (the planner has no wall-clock budget: ComboSearch's 900 ms one is off here, so work beside a rating only slows it, the results stay the same)");

        var vaultPath = o.VaultPath ?? Path.Combine(env.Root, "campaign", "capsule-vault", o.Box + ".txt");
        outcome.VaultPath = vaultPath;
        if (!File.Exists(vaultPath)) return Refuse($"no vault file at {vaultPath} (make one with --capsule-vault {o.Box} --write)");
        var vault = CapsuleVault.Load(vaultPath, c => env.Cards.Get(c) != null);
        if (vault.Problems.Count > 0)
        {
            say($"{vaultPath}: {vault.Problems.Count} problems; fix the vault first:");
            foreach (var p in vault.Problems.Take(10)) say("  " + p);
            outcome.Exit = 2;
            return outcome;
        }
        if (vault.Box != o.Box) return Refuse($"{vaultPath} is box {vault.Box}, not {o.Box}");
        var pools = vault.Pools.OrderBy(p => p.Index).ToList();
        if (pools.Count < 2) return Refuse($"{vaultPath} has {pools.Count} pools: a rating needs at least 2");
        if (pools.Where((p, i) => p.Index != i).Any()) return Refuse($"{vaultPath}: pool indexes aren't 0..{pools.Count - 1}");
        int n = pools.Count;
        var decks = pools.Select(p => p.Deck).ToList();

        var outPath = o.Out ?? Path.Combine(env.Root, "build", "capsule", o.Box, $"rate-seed{F(o.Seed)}.csv");
        outcome.OutPath = outPath;
        string core = CoreVersion(), scripts = ScriptsCommit(env.Root);
        if (core == "-") Say("warning: can't read the core's version; the stamp and rated: say core -");
        if (scripts == "-") Say("warning: can't read vendor/CardScripts' commit; the stamp and rated: say scripts -");
        var stamp = Stamp(vault, o.Seed, core, scripts);
        var rows = new List<DuelRow>();
        var refused = ReadCsv(outPath, stamp, n, o.Seed, rows, out long keep, out bool haveHeader, out int dropped);
        if (refused != null) return Refuse(refused);
        outcome.Found = rows.Count;
        outcome.Dropped = dropped;
        outcome.ErrorRows = rows.Count(r => r.Error);

        // With --retry-errors an errored duel is not done: it is played again and its new row replaces it.
        var have = new HashSet<(int, int, int)>(rows.Where(r => !(o.RetryErrors && r.Error)).Select(r => (r.A, r.B, r.Game)));
        var jobs = Jobs(n, o.PerPair, o.Seed);
        var missing = jobs.Where(j => !have.Contains((j.A, j.B, j.Game))).ToList();
        outcome.ToPlay = missing.Count;
        Say($"--capsule-rate {o.Box}: {n} pools, {o.PerPair} a pair, seed {o.Seed}: {jobs.Count} duels; {outPath}: {rows.Count} rows found"
            + (dropped > 0 ? $" (a cut-off last line dropped)" : "") + $", {outcome.ErrorRows} with an engine error"
            + (outcome.ErrorRows > 0 ? (o.RetryErrors ? " (replayed: --retry-errors)" : " (kept; --retry-errors replays them)") : "")
            + $", {missing.Count} to play on {o.Threads} threads");

        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var gate = new object();
        int played = 0, started = 0;
        int errors() => rows.Count(r => r.Error);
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
                $"  {rows.Count}/{jobs.Count} done ({timer.Elapsed:hh\\:mm\\:ss}), {played / Math.Max(1e-9, timer.Elapsed.TotalHours):F0} duels an hour this run, {errors()} errors";
            using var tick = new Timer(_ => { lock (gate) Say(Progress()); }, null, 60000, 60000);
            if (missing.Count > 0)
                Parallel.ForEach(Partitioner.Create(missing, EnumerablePartitionerOptions.NoBuffering),
                    new ParallelOptions { MaxDegreeOfParallelism = o.Threads },
                    (job, state) =>
                    {
                        if (o.StopAfter >= 0 && Interlocked.Increment(ref started) > o.StopAfter) { state.Stop(); return; }
                        var row = Play(env, decks, job, gate, Say);
                        lock (gate)
                        {
                            writer.WriteLine(row.Line);
                            writer.Flush();
                            rows.RemoveAll(r => r.A == row.A && r.B == row.B && r.Game == row.Game);   // a retried error row
                            rows.Add(row);
                            played++;
                            sumMs += row.Ms;
                        }
                    });
            tick.Change(Timeout.Infinite, Timeout.Infinite);
            lock (gate) Say(Progress());
        }
        var wall = timer.Elapsed;
        outcome.Played = played;
        Say($"wall {wall:hh\\:mm\\:ss}, {played} duels played this run, {played / Math.Max(1e-9, wall.TotalHours):F0} duels an hour, "
            + $"mean {(played == 0 ? 0 : sumMs / played / 1000):F2} s a duel, cores busy {100 * sumMs / Math.Max(1e-9, wall.TotalMilliseconds * o.Threads):F0}%");

        // The fit and the table, over the rows of this --per-pair.
        var fitted = rows.Where(r => r.Game < o.PerPair).ToList();
        outcome.Missing = jobs.Count - fitted.Count;
        if (outcome.Missing > 0) Say($"{outcome.Missing} of {jobs.Count} duels still missing: the table below is partial");
        if (fitted.Count == 0) { outcome.Exit = o.Write ? 2 : 1; Say("no duels to fit"); return outcome; }
        var ratings = CapsuleFit.Fit(n, fitted.Select(ToFitRow).ToList(), out bool converged);
        bool judged = o.PerPair >= 2;
        var flags = Table(o.Box, fitted, ratings, judged, Say);
        if (!converged)
        {
            Say($"warning: the fit did not converge (a gradient above {CapsuleFit.GradientTolerance:E0} after {CapsuleFit.MaxIterations} Newton steps)");
            flags.Add("fit did not converge");
        }

        if (o.Write)
        {
            if (outcome.Missing > 0) return Refuse($"--write: {outcome.Missing} duels are missing from {outPath}; finish the run first (nothing written)");
            if (!judged) return Refuse("--write: --per-pair under 2 has no halves; nothing written");
            if (flags.Count > 0 && o.VaultPath == null)
            {
                Say($"--write: a flagged box is only written with --vault <path>, never to {vaultPath}; nothing written");
                Say($"box {o.Box}: FLAG ({string.Join(", ", flags)})");
                outcome.Exit = 1;
                return outcome;
            }
            for (int i = 0; i < n; i++)
            {
                var p = pools[i];
                var r = ratings[i];
                p.Rated = true;
                p.Elo = Whole(r.Elo); p.Se = Whole(r.Se); p.HalfA = Whole(r.HalfA); p.HalfB = Whole(r.HalfB);
                p.FirstPct = Whole(r.FirstPct); p.SecondPct = Whole(r.SecondPct); p.Turns = Tenth(r.Turns); p.Games = r.Games;
            }
            var date = o.Date ?? DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            vault.RatedStamp = $"{date} {F(fitted.Count)} duels skilled seed {F(o.Seed)} fit {CapsuleFit.Version} core {core} scripts {scripts}";
            var text = vault.Write();
            // Checked before the vault is replaced: on a failure the original stays as it was.
            var tmp = vaultPath + ".tmp";
            File.WriteAllText(tmp, text);
            var back = CapsuleVault.Parse(File.ReadAllText(tmp), c => env.Cards.Get(c) != null);
            if (back.Problems.Count > 0 || back.Write() != text)
            {
                File.Delete(tmp);
                Say($"WRITE FAILED: the new vault text doesn't read back ({back.Problems.Count} problems{(back.Write() != text ? ", Write(Parse(text)) differs" : "")}); {vaultPath} left as it was");
                foreach (var p in back.Problems.Take(10)) Say("  " + p);
                outcome.Exit = 2;
                return outcome;
            }
            File.Move(tmp, vaultPath, overwrite: true);
            Say($"wrote the elo lines and rated: {vault.RatedStamp} into {vaultPath}");
        }

        if (!judged)
        {
            Say($"box {o.Box}: not judged (per-pair < 2)");
            outcome.Exit = 0;
            return outcome;
        }
        Say(flags.Count == 0 ? $"box {o.Box}: pass" : $"box {o.Box}: FLAG ({string.Join(", ", flags)})");
        outcome.Exit = flags.Count == 0 ? 0 : 1;
        return outcome;
    }

    private static double Whole(double d) => Math.Round(d, MidpointRounding.AwayFromZero);
    private static double Tenth(double d) => double.Parse(d.ToString("0.0", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>An errored duel's turns are left out (Turns 0: "no turn count" to the fit).</summary>
    private static CapsuleFit.Row ToFitRow(DuelRow r) => new CapsuleFit.Row { A = r.A, B = r.B, Score = r.Score, AFirst = r.AFirst, Game = r.Game, Turns = r.Error ? 0 : r.Turns };

    /// <summary>The core's version ("11.0"), or "-" when the native library can't be asked.</summary>
    internal static string CoreVersion()
    {
        try { return Duel.CoreVersion.ToString(); }
        catch (Exception) { return "-"; }
    }

    /// <summary>One duel, exactly as the pilot's loop: skilled seats, the planner, no playbook. An exception is error=1, winner=2.</summary>
    private static DuelRow Play(Env env, List<Deck> decks, Job job, object gate, Action<string> say)
    {
        var sw = Stopwatch.StartNew();
        var row = new DuelRow { A = job.A, B = job.B, Game = job.Game, Seed = job.Seed, AFirst = job.AFirst, Winner = 2, Raw = -9 };
        try
        {
            int first = job.AFirst ? job.A : job.B, second = job.AFirst ? job.B : job.A;
            var recipe = new DuelRecipe { Cards = env.Cards, Scripts = env.Scripts, Settings = new DuelSettings { Seed = (ulong)job.Seed }, Deck0 = decks[first], Deck1 = decks[second] };
            using var duel = recipe.Create();
            var context = new Ygo.Engine.AI.DuelContext(duel, env.Cards);
            var answers = new ResponseLog();
            IDuelist Bot(int seat)
            {
                var style = new Personality { Name = $"p{seat}", Skill = 1.0 };
                var planner = new TurnPlanner(recipe, answers, style, () => null);
                return new SmartDuelist(style.Name, job.Seed * 2 + seat, context, null, style, null, planner);
            }
            var runner = new DuelRunner(duel, Bot(0), Bot(1), answers);
            runner.MessageReceived += context.Observe;
            var result = runner.Run(6000);
            row.Turns = result.Turns;
            row.Raw = result.Winner;
            row.Prompts = result.Prompts;
            row.Winner = result.Winner is 0 or 1 ? ((result.Winner == 0) == job.AFirst ? 0 : 1) : 2;
        }
        catch (Exception ex)
        {
            lock (gate) say($"  error: pools {job.A} vs {job.B} game {job.Game} (seed {job.Seed}): {ex.GetType().Name}: {ex.Message}");
            row.Error = true;
            row.Winner = 2;
        }
        row.Ms = sw.Elapsed.TotalMilliseconds;
        return row;
    }

    /// <summary>
    /// Reads an existing CSV for a resume. Returns null when it can be continued (rows filled, <paramref name="keep"/> the bytes
    /// to keep, a cut-off last line dropped), or the reason it is refused (the file is then untouched).
    /// </summary>
    internal static string? ReadCsv(string path, string stamp, int decks, int seed, List<DuelRow> rows, out long keep, out bool haveHeader, out int dropped)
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

        var first = Text(segs[0]);
        if (!segs[0].nl)
        {
            if (stamp.StartsWith(first, StringComparison.Ordinal)) { dropped = 1; return null; }
            return $"{path}: its first line isn't this run's stamp (\"{Short(first)}\", this run: \"{stamp}\"); refusing, the file is untouched";
        }
        if (first != stamp)
            return $"{path} was made for another run (\"{Short(first)}\", this run: \"{stamp}\"); refusing, the file is untouched (use another --out)";
        keep = segs[0].e + 1;
        if (segs.Count < 2) return null;
        var head = Text(segs[1]);
        if (!segs[1].nl)
        {
            if (CsvHeader.StartsWith(head, StringComparison.Ordinal)) { dropped = 1; return null; }
            return $"{path}: line 2 isn't the header \"{CsvHeader}\"; refusing, the file is untouched";
        }
        if (head != CsvHeader) return $"{path}: line 2 is \"{Short(head)}\", not the header \"{CsvHeader}\"; refusing, the file is untouched";
        haveHeader = true;
        keep = segs[1].e + 1;
        var seen = new Dictionary<(int, int, int), int>();   // key -> index in rows
        for (int k = 2; k < segs.Count; k++)
        {
            // Only an unterminated last line is the cut-off case (dropped); a terminated line that can't be read is refused.
            if (!segs[k].nl) { dropped = 1; break; }   // only the last segment can lack a line end
            var line = Text(segs[k]);
            var row = ParseRow(line);
            if (row == null) return $"{path}: line {k + 1} can't be read (\"{Short(line)}\"); refusing, the file is untouched";
            if (row.A < 0 || row.B <= row.A || row.B >= decks || row.Game < 0)
                return $"{path}: line {k + 1} names pools {row.A} vs {row.B} game {row.Game}, outside {decks} pools; refusing, the file is untouched";
            bool replaces = false;
            if (seen.TryGetValue((row.A, row.B, row.Game), out var earlier))
            {
                // A later row replaces an earlier error row (--retry-errors appends the replay); any other repeat is refused.
                if (!rows[earlier].Error)
                    return $"{path}: line {k + 1} repeats pools {row.A} vs {row.B} game {row.Game}; refusing, the file is untouched";
                replaces = true;
            }
            if (row.Seed != SeedOf(seed, row.A, row.B, row.Game) || row.AFirst != AFirstOf(seed, row.A, row.B, row.Game))
                return $"{path}: line {k + 1}'s seed or first player isn't the one derived for pools {row.A} vs {row.B} game {row.Game}; refusing, the file is untouched";
            if (replaces) rows[seen[(row.A, row.B, row.Game)]] = row;
            else
            {
                seen[(row.A, row.B, row.Game)] = rows.Count;
                rows.Add(row);
            }
            keep = segs[k].e + 1;
        }
        return null;
    }

    private static string Short(string s) => s.Length <= 70 ? s : s.Substring(0, 67) + "...";

    /// <summary>A CSV row, or null when it isn't 11 readable fields.</summary>
    private static DuelRow? ParseRow(string line)
    {
        var f = line.Split(',');
        if (f.Length != 11) return null;
        var n = new int[10];
        for (int i = 0; i < 10; i++)
            if (!int.TryParse(f[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return null;
        if (!double.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms)) return null;
        if (n[4] is not (0 or 1) || n[5] is < 0 or > 2 || n[9] is not (0 or 1)) return null;
        return new DuelRow { A = n[0], B = n[1], Game = n[2], Seed = n[3], AFirst = n[4] == 1, Winner = n[5], Raw = n[6], Turns = n[7], Prompts = n[8], Error = n[9] == 1, Ms = ms };
    }

    /// <summary>
    /// The box's table and gates; returns the gates that failed. Errored duels are left out of every turn number. Without
    /// <paramref name="judgeHalves"/> (per-pair under 2: no odd games) the halves gates print n/a and aren't judged.
    /// </summary>
    private static List<string> Table(string box, List<DuelRow> rows, CapsuleFit.Rating[] ratings, bool judgeHalves, Action<string> say)
    {
        int n = rows.Count;
        say("");
        say($"box {box}: {ratings.Length} pools, {n} duels, fit {CapsuleFit.Version}");
        say("  pool    elo   se  halves     first second  turns  games");
        foreach (var (r, i) in ratings.Select((r, i) => (r, i)).OrderByDescending(x => x.r.Elo).ThenBy(x => x.i))
            say($"  {i,4}  {r.Elo,5:F0}  {r.Se,3:F0}  {r.HalfA,4:F0}/{r.HalfB,-4:F0}  {r.FirstPct,4:F0}%  {r.SecondPct,4:F0}%  {r.Turns,5:F1}  {r.Games,5}");
        var flags = new List<string>();
        void Gate(string name, string shown, string limit, bool ok)
        {
            say($"  {name,-34} {shown,-10} limit {limit,-8} {(ok ? "pass" : "FAIL")}");
            if (!ok) flags.Add(name);
        }
        double Share(int k) => n == 0 ? 0 : (double)k / n;
        int errors = rows.Count(r => r.Error), timeouts = rows.Count(r => !r.Error && r.Raw == -1), draws = rows.Count(r => r.Raw == 2);
        var played = rows.Where(r => !r.Error).ToList();
        double meanTurns = played.Count == 0 ? 0 : played.Average(r => r.Turns);
        int longOnes = played.Count(r => r.Turns >= LongTurns);
        double LongShare() => played.Count == 0 ? 0 : (double)longOnes / played.Count;
        var elos = ratings.Select(r => r.Elo).ToList();
        double mean = elos.Average();
        double sd = Math.Sqrt(elos.Sum(e => (e - mean) * (e - mean)) / elos.Count);
        double rHalves = Pearson(ratings.Select(r => r.HalfA).ToList(), ratings.Select(r => r.HalfB).ToList());
        int apart = ratings.Count(r => Math.Abs(r.HalfA - r.HalfB) > HalvesGap);
        say("");
        Gate("engine errors", $"{errors} ({100 * Share(errors):F2}%)", $"<= {100 * MaxErrorShare:F0}%", Share(errors) <= MaxErrorShare);
        Gate("prompt-cap timeouts", $"{timeouts} ({100 * Share(timeouts):F2}%)", $"<= {100 * MaxTimeoutShare:F0}%", Share(timeouts) <= MaxTimeoutShare);
        Gate("draws", $"{draws} ({100 * Share(draws):F2}%)", $"<= {100 * MaxDrawShare:F0}%", Share(draws) <= MaxDrawShare);
        Gate("mean turns", $"{meanTurns:F1}", $"<= {MaxMeanTurns:F0}", meanTurns <= MaxMeanTurns);
        Gate($"duels at {LongTurns}+ turns", $"{longOnes} ({100 * LongShare():F2}%)", $"<= {100 * MaxLongShare:F0}%", LongShare() <= MaxLongShare);
        Gate("rating SD", $"{sd:F0}", $">= {MinRatingSd:F0}", sd >= MinRatingSd);
        if (judgeHalves)
        {
            Gate("halves r", double.IsNaN(rHalves) ? "n/a" : $"{rHalves:F2}", $">= {MinHalvesR:F1}", rHalves >= MinHalvesR);
            Gate($"pools with halves > {HalvesGap:F0} apart", $"{apart} of {ratings.Length}", $"<= {100 * MaxHalvesGapShare:F0}%",
                apart <= MaxHalvesGapShare * ratings.Length);
        }
        else
        {
            say($"  {"halves r",-34} {"n/a",-10} limit {$">= {MinHalvesR:F1}",-8} not judged (per-pair < 2)");
            say($"  {$"pools with halves > {HalvesGap:F0} apart",-34} {"n/a",-10} limit {$"<= {100 * MaxHalvesGapShare:F0}%",-8} not judged (per-pair < 2)");
        }
        var decided = rows.Where(r => r.Winner is 0 or 1).ToList();
        int firstWins = decided.Count(r => (r.Winner == 0) == r.AFirst);
        var longest = played.DefaultIfEmpty(rows[0]).OrderByDescending(r => r.Turns).ThenBy(r => r.A).ThenBy(r => r.B).ThenBy(r => r.Game).First();
        var ms = rows.Select(r => r.Ms).OrderBy(x => x).ToList();
        say("");
        say($"  going first wins {(decided.Count == 0 ? 0 : 100.0 * firstWins / decided.Count):F1}% of {decided.Count} decided duels");
        say($"  mean se {ratings.Average(r => r.Se):F1}, Elo {elos.Min():F0}..{elos.Max():F0}");
        say($"  longest duel {longest.Turns} turns (pools {longest.A} vs {longest.B} game {longest.Game}, seed {longest.Seed})");
        say($"  95th percentile {ms[Math.Min(ms.Count - 1, (int)(ms.Count * 0.95))] / 1000:F1} s a duel");
        return flags;
    }

    private static double Pearson(List<double> x, List<double> y)
    {
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < x.Count; i++)
        {
            sxy += (x[i] - mx) * (y[i] - my);
            sxx += (x[i] - mx) * (x[i] - mx);
            syy += (y[i] - my) * (y[i] - my);
        }
        return sxx <= 0 || syy <= 0 ? double.NaN : sxy / Math.Sqrt(sxx * syy);
    }

    /// <summary>vendor/CardScripts' commit, 8 hex digits, read through its git dir; "-" when it can't be read.</summary>
    internal static string ScriptsCommit(string root)
    {
        try
        {
            var work = Path.Combine(root, "vendor", "CardScripts");
            var dotGit = Path.Combine(work, ".git");
            string gitDir;
            if (Directory.Exists(dotGit)) gitDir = dotGit;
            else if (File.Exists(dotGit))
            {
                var t = File.ReadAllText(dotGit).Trim();
                if (!t.StartsWith("gitdir:", StringComparison.Ordinal)) return "-";
                gitDir = Path.GetFullPath(Path.Combine(work, t.Substring(7).Trim()));
            }
            else return "-";
            var head = File.ReadAllText(Path.Combine(gitDir, "HEAD")).Trim();
            var hash = head;
            if (head.StartsWith("ref:", StringComparison.Ordinal))
            {
                var name = head.Substring(4).Trim();
                var file = Path.Combine(gitDir, name);
                hash = "";
                if (File.Exists(file)) hash = File.ReadAllText(file).Trim();
                else if (File.Exists(Path.Combine(gitDir, "packed-refs")))
                    foreach (var line in File.ReadAllLines(Path.Combine(gitDir, "packed-refs")))
                    {
                        var parts = line.Split(' ');
                        if (parts.Length == 2 && parts[1] == name) { hash = parts[0]; break; }
                    }
            }
            return hash.Length >= 40 && hash.All(Uri.IsHexDigit) ? hash.Substring(0, 8) : "-";
        }
        catch (Exception)
        {
            return "-";
        }
    }

    // ---------------------------------------------------------------- --fit <csv>

    /// <summary>A per-duel CSV read for a fit: deck names (index order) and rows.</summary>
    internal sealed class CsvFit { public List<string> Names = new List<string>(); public List<CapsuleFit.Row> Rows = new List<CapsuleFit.Row>(); }

    /// <summary>
    /// Reads any per-duel CSV with a, b, winner (optionally aFirst, turns, error, game or round); throws FormatException. Names
    /// are indexed in sorted order: numeric when every name is a whole number (ties such as "007" and "7" stay two names, in
    /// ordinal order), else ordinal; never by a number's value. The halves are the parity of the `game` column, or with only a
    /// `round` column the round's parity (as analyse.py), not each pair's game; with neither, the row's count within its pair.
    /// A row with error=1 has no turn count.
    /// </summary>
    internal static CsvFit ReadAnyCsv(string path)
    {
        var lines = File.ReadAllLines(path).Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("#", StringComparison.Ordinal)).ToList();
        if (lines.Count == 0) throw new FormatException("no header line");
        var cols = lines[0].Trim().Split(',').Select(c => c.Trim()).ToList();
        int Col(string name) => cols.IndexOf(name);
        int ca = Col("a"), cb = Col("b"), cw = Col("winner"), cf = Col("aFirst"), ct = Col("turns"), ce = Col("error"), cg = Col("game") >= 0 ? Col("game") : Col("round");
        if (ca < 0 || cb < 0 || cw < 0) throw new FormatException($"the header needs a, b and winner (it has {string.Join(",", cols)})");
        var raw = new List<(string a, string b, int w, bool first, int turns, int? game)>();
        for (int i = 1; i < lines.Count; i++)
        {
            var f = lines[i].Trim().Split(',');
            if (f.Length != cols.Count) throw new FormatException($"line {i + 1}: {f.Length} fields, the header has {cols.Count}");
            int I(int c, string what) => int.TryParse(f[c].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : throw new FormatException($"line {i + 1}: {what} \"{f[c]}\"");
            int w = I(cw, "winner");
            if (w is < 0 or > 2) throw new FormatException($"line {i + 1}: winner {w} (0 = a, 1 = b, 2 = neither)");
            bool first = cf >= 0 && (f[cf].Trim() == "1" || f[cf].Trim().Equals("true", StringComparison.OrdinalIgnoreCase));
            bool error = ce >= 0 && f[ce].Trim() == "1";
            raw.Add((f[ca].Trim(), f[cb].Trim(), w, first, ct >= 0 && !error ? I(ct, "turns") : 0, cg >= 0 ? I(cg, "game") : null));
        }
        var result = new CsvFit();
        var all = raw.SelectMany(r => new[] { r.a, r.b }).Distinct().ToList();
        static bool Digits(string s) => s.Length > 0 && s.All(ch => ch >= '0' && ch <= '9');
        static string Value(string s) { var t = s.TrimStart('0'); return t.Length == 0 ? "0" : t; }
        result.Names = all.All(Digits)
            ? all.OrderBy(s => Value(s).Length).ThenBy(s => Value(s), StringComparer.Ordinal).ThenBy(s => s, StringComparer.Ordinal).ToList()
            : all.OrderBy(s => s, StringComparer.Ordinal).ToList();
        var index = result.Names.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i);
        var perPair = new Dictionary<(int, int), int>();
        foreach (var r in raw)
        {
            int a = index[r.a], b = index[r.b];
            if (a == b) throw new FormatException($"a duel of {r.a} against itself");
            var key = (Math.Min(a, b), Math.Max(a, b));
            int count = perPair.TryGetValue(key, out var c) ? c : 0;
            perPair[key] = count + 1;
            result.Rows.Add(new CapsuleFit.Row { A = a, B = b, Score = r.w == 0 ? 1 : r.w == 1 ? 0 : 0.5, AFirst = r.first, Turns = r.turns, Game = r.game ?? count });
        }
        return result;
    }

    private static int FitCsv(string path)
    {
        if (!File.Exists(path)) return Usage($"--fit: no file {path}");
        CsvFit csv;
        try { csv = ReadAnyCsv(path); }
        catch (FormatException e) { return Usage($"--fit {path}: {e.Message}"); }
        var ratings = CapsuleFit.Fit(csv.Names.Count, csv.Rows, out bool converged);
        if (!converged) Console.WriteLine($"# warning: the fit did not converge (a gradient above {CapsuleFit.GradientTolerance:E0})");
        Console.WriteLine($"# {path}: {csv.Rows.Count} duels, {csv.Names.Count} decks, fit {CapsuleFit.Version}: name elo se halfA halfB");
        for (int i = 0; i < ratings.Length; i++)
        {
            var r = ratings[i];
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1:F1} {2:F1} {3:F1} {4:F1}", csv.Names[i], r.Elo, r.Se, r.HalfA, r.HalfB));
        }
        return 0;
    }

    // ---------------------------------------------------------------- --self-test

    /// <summary>The names `--break` takes: each feeds its group's checks a wrong input or expectation, so they FAIL.</summary>
    public static readonly string[] Breaks =
    {
        "recover", "regulariser", "order", "extreme", "converge", "se", "halves", "draws", "counts", "csv-names", "pilot",
        "gen-repeat", "gen-parse", "gen-piles", "gen-limit", "jobs", "resume", "repair", "refuse", "retry", "judge", "rate-repeat", "rate-write",
    };

    /// <summary>Reference numbers from build/capsule-pilot/analyse.py's bt on c2002-seed1.csv (python3, 2026-12-05): elo and halfA.</summary>
    private static readonly (string name, double elo, double halfA)[] PilotPins =
    {
        ("cap-c2002-00", 1412.9, 1369.1), ("cap-c2002-09", 1178.0, 1148.7), ("cap-c2002-17", 1315.7, 1336.6),
        ("cap-c2002-20", 1499.0, 1490.7), ("cap-c2002-11", 1689.3, 1714.6),
    };

    private static int SelfTest(string root, string[] args)
    {
        var broken = new HashSet<string>();
        for (int i = 2; i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
            else { Console.WriteLine($"--capsule-rate --self-test: unknown argument {args[i]}"); return 2; }
        var unknown = broken.Where(b => !Breaks.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown name {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 2; }
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0, skipped = 0, row = 0;
        void Check(string what, bool ok)
        {
            row++;
            Console.WriteLine($"  {row,2}. {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        void Skip(string what)
        {
            row++;
            skipped++;
            Console.WriteLine($"  {row,2}. skip {what}");
        }
        if (broken.Count > 0) Console.WriteLine($"--capsule-rate --self-test with deliberately wrong expectations for: {string.Join(", ", broken)} (those lines must FAIL)");
        var timer = Stopwatch.StartNew();
        var dir = Path.Combine(root, "build", "capsule-t2", "selftest");
        Directory.CreateDirectory(dir);

        Console.WriteLine("\nthe fit");
        try { FitTests(root, dir, Check, Skip, Br); }
        catch (Exception e) { Check($"the fit's tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        var env = new Env
        {
            Root = root,
            Cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")),
            Scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts")),
        };
        string? vaultPath = null;
        Console.WriteLine("\nthe generator");
        try { vaultPath = GeneratorTests(root, dir, env, Check, Br); }
        catch (Exception e) { Check($"the generator's tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        Console.WriteLine($"\nthe rater (real duels on {Math.Min(4, Environment.ProcessorCount)} threads of {Environment.ProcessorCount} cores)");
        try
        {
            if (vaultPath == null) Check("the rater has a vault to rate (the generator's tests made none)", false);
            else RaterTests(dir, vaultPath, env, Check, Br);
        }
        catch (Exception e) { Check($"the rater's tests ran to the end (threw {e.GetType().Name}: {e.Message})", false); }

        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:F1} s{(skipped > 0 ? $", {skipped} skipped" : "")})");
        int total = passed + failures;
        Console.WriteLine(failures == 0 ? $"\nCapsule T2 test: all {total} checks passed." : $"\nCapsule T2 test: {failures} of {total} checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void FitTests(string root, string dir, Action<string, bool> Check, Action<string> Skip, Func<string, bool> Br)
    {
        // Synthetic results from known ratings: 16 decks, SD 100, 20 games a pair (300 a deck), seeded with SeedRng.
        var rng = new SeedRng(0xF17u);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        const int n = 16, perPair = 20;
        var truth = Enumerable.Range(0, n).Select(_ => 100 * Normal()).ToArray();
        double tm = truth.Average();
        for (int i = 0; i < n; i++) truth[i] = 1500 + truth[i] - tm;
        var rows = new List<CapsuleFit.Row>();
        for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                for (int g = 0; g < perPair; g++)
                {
                    double p = 1 / (1 + Math.Pow(10, (truth[b] - truth[a]) / 400));
                    rows.Add(new CapsuleFit.Row { A = a, B = b, Game = g, AFirst = (g & 1) == 0, Score = rng.NextDouble() < p ? 1 : 0, Turns = 5 + rng.Next(20) });
                }
        var fit = CapsuleFit.Fit(n, rows, out bool convRecover);
        var against = Br("recover") ? truth.Select(t => t + 100).ToArray() : truth;   // break: a wrong truth
        double worst = Enumerable.Range(0, n).Max(i => Math.Abs(fit[i].Elo - against[i]) / fit[i].Se);
        double meanErr = Enumerable.Range(0, n).Average(i => Math.Abs(fit[i].Elo - against[i])), meanSe = fit.Average(r => r.Se);
        double mean = fit.Average(r => r.Elo);
        Check($"fit: 16 decks of known ratings (SD 100, 300 games each): every deck within 3.5 se of its truth (worst {worst:F2} se)", worst <= 3.5);
        Check($"fit: the mean |error| {meanErr:F1} is near the mean se {meanSe:F1} (0.5-1.5 times)", meanErr >= 0.5 * meanSe && meanErr <= 1.5 * meanSe);
        Check($"fit: the mean rating is 1500 ({mean:F9})", Math.Abs(mean - (Br("recover") ? 1600 : 1500)) < 1e-6);

        var bare = CapsuleFit.Fit(n, rows, Br("regulariser") ? 40 : 1e-6);   // break: compare against a heavy regulariser
        double moved = Enumerable.Range(0, n).Max(i => Math.Abs(fit[i].Elo - bare[i].Elo));
        Check($"fit: the regulariser ({CapsuleFit.RegulariserGames} of a virtual drawn game) moves a 300-game deck by {moved:F2} Elo at most (under 1)", moved < 1);

        var shuffled = rows.Select(r => r).ToList();
        var sr = new SeedRng(77);
        for (int i = shuffled.Count - 1; i > 0; i--) { int j = sr.Next(i + 1); (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]); }
        if (Br("order")) shuffled[0] = new CapsuleFit.Row { A = shuffled[0].A, B = shuffled[0].B, Game = shuffled[0].Game, AFirst = shuffled[0].AFirst, Score = 1 - shuffled[0].Score, Turns = shuffled[0].Turns };
        var refit = CapsuleFit.Fit(n, shuffled);
        bool same = Enumerable.Range(0, n).All(i => Same(fit[i], refit[i]));
        Check("fit: the same rows shuffled give bit-identical ratings, se, halves and counts", same);

        // A deck that won everything and one that lost everything (20 games against each deck).
        var ext = rows.Select(r => r).ToList();
        double topScore = Br("extreme") ? 0 : 1;   // break: the "winner" loses everything
        for (int a = 0; a < n; a++)
            for (int g = 0; g < perPair; g++)
            {
                ext.Add(new CapsuleFit.Row { A = n, B = a, Game = g, Score = topScore, AFirst = (g & 1) == 0, Turns = 8 });
                ext.Add(new CapsuleFit.Row { A = a, B = n + 1, Game = g, Score = 1, AFirst = (g & 1) == 0, Turns = 8 });
            }
        for (int g = 0; g < perPair; g++) ext.Add(new CapsuleFit.Row { A = n, B = n + 1, Game = g, Score = topScore, AFirst = (g & 1) == 0, Turns = 8 });
        var ef = CapsuleFit.Fit(n + 2, ext, out bool convExtreme);
        bool finite = ef.All(r => double.IsFinite(r.Elo) && double.IsFinite(r.Se) && double.IsFinite(r.HalfA) && double.IsFinite(r.HalfB));
        double othersMean = Enumerable.Range(0, n).Average(i => ef[i].Elo);
        double baseScale = Br("extreme") ? 2 : 1;   // break: compared with ratings twice as spread
        double shift = Enumerable.Range(0, n).Max(i => Math.Abs((ef[i].Elo - othersMean) - baseScale * (fit[i].Elo - 1500)));
        double topOther = Enumerable.Range(0, n).Max(i => ef[i].Elo), lowOther = Enumerable.Range(0, n).Min(i => ef[i].Elo);
        Check($"fit: a deck that won everything ({ef[n].Elo:F0} se {ef[n].Se:F0}) and one that lost everything ({ef[n + 1].Elo:F0} se {ef[n + 1].Se:F0}) get finite ratings and se, above the best other",
            finite && ef[n].Elo > topOther + 100);
        Check($"fit: they sit at the right ends (best other {topOther:F0}, worst other {lowOther:F0})", ef[n].Elo > topOther + 100 && ef[n + 1].Elo < lowOther - 100);
        Check($"fit: the other decks barely move against each other ({shift:F2} Elo at most, under 5)", shift < 5);
        var none = CapsuleFit.Fit(Br("extreme") ? 2 : 3, new List<CapsuleFit.Row> { new CapsuleFit.Row { A = 0, B = 1, Score = 1 } });   // break: no third deck
        Check($"fit: a deck with no games gets 1500 and a finite se ({(none.Length > 2 ? $"{none[2].Elo:F1} se {none[2].Se:F0}, games {none[2].Games}" : "missing")})",
            none.Length > 2 && double.IsFinite(none[2].Se) && Math.Abs(none[2].Elo - 1500) < 1 && none[2].Games == 0);

        // Convergence: the gradient, not the step, decides; starved of steps the fit must say so.
        CapsuleFit.Fit(n + 2, ext, CapsuleFit.RegulariserGames, Br("converge") ? CapsuleFit.MaxIterations : 1, out bool convStarved);
        Check($"fit: converged on the synthetic cases ({convRecover}, {convExtreme}) and not when starved of Newton steps (1 step: converged {convStarved})",
            convRecover && convExtreme && !convStarved);

        // Doubling the rows: se shrinks about as 1/sqrt(2).
        var doubled = rows.Concat(rows.Select(r => new CapsuleFit.Row { A = r.A, B = r.B, Score = r.Score, AFirst = r.AFirst, Game = r.Game + perPair, Turns = r.Turns }))
            .Take(Br("se") ? rows.Count + 1 : 2 * rows.Count).ToList();   // break: hardly any more games
        var df = CapsuleFit.Fit(n, doubled);
        var ratios = Enumerable.Range(0, n).Select(i => df[i].Se / fit[i].Se).ToList();
        Check($"fit: twice the games gives se times {ratios.Min():F3}-{ratios.Max():F3} (1/sqrt 2 = 0.707)", ratios.All(x => x > 0.68 && x < 0.74));

        // Halves: deck 0 wins every even game and loses every odd one.
        var hr = new List<CapsuleFit.Row>();
        for (int a = 0; a < 6; a++)
            for (int b = a + 1; b < 6; b++)
                for (int g = 0; g < 10; g++)
                    hr.Add(new CapsuleFit.Row { A = a, B = b, Game = g, AFirst = (g & 1) == 0, Score = a == 0 ? ((g & 1) == (Br("halves") ? 1 : 0) ? 1 : 0) : ((a + b + g) & 1) });
        var hf = CapsuleFit.Fit(6, hr, out bool convHalves);
        Check($"fit: halves are the even and odd games (deck 0 wins the even ones: halves {hf[0].HalfA:F0}/{hf[0].HalfB:F0}, whole {hf[0].Elo:F0})",
            hf[0].HalfA > hf[0].HalfB + 300 && Math.Abs(hf[0].Elo - 1500) < 60);
        double centre = Br("halves") ? 1600 : 1500;
        Check($"fit: each half is centred on 1500 ({hf.Average(r => r.HalfA):F6}, {hf.Average(r => r.HalfB):F6}), converged {convHalves}",
            Math.Abs(hf.Average(r => r.HalfA) - centre) < 1e-6 && Math.Abs(hf.Average(r => r.HalfB) - centre) < 1e-6 && convHalves);

        // Draws count as half.
        var dr = new List<CapsuleFit.Row>();
        for (int a = 0; a < 6; a++)
            for (int b = a + 1; b < 6; b++)
                for (int g = 0; g < 4; g++) dr.Add(new CapsuleFit.Row { A = a, B = b, Game = g, AFirst = (g & 1) == 0, Score = Br("draws") && a == 0 ? 1 : 0.5 });
        var drf = CapsuleFit.Fit(6, dr);
        double drift = drf.Max(r => Math.Max(Math.Abs(r.Elo - 1500), Math.Max(Math.Abs(r.HalfA - 1500), Math.Abs(r.HalfB - 1500))));
        Check($"fit: all draws give every deck 1500 (largest drift {drift:E1})", drift < 1e-9);

        // Draws through the two real readers: the rater's own CSV (ReadCsv, DuelRow.Score) and --fit's (ReadAnyCsv). Deck 0
        // and 1 split their games; every game against deck 2 ends with winner 2 (a draw, raw 2, or the prompt cap, raw -1).
        string drawWinner = Br("draws") ? "1" : "2";   // break: the "draws" are b's wins
        var rateCsv = Path.Combine(dir, "draws-rate.csv");
        const string drawStamp = "# capsule-rate box test seed 1 decks 00000000 core - scripts -";
        var rl = new List<string> { drawStamp, CsvHeader };
        foreach (var j in Jobs(3, 2, 1))
        {
            bool draw = j.B == 2;
            string winner = draw ? drawWinner : (j.Game == 0 ? "0" : "1");
            string raw = draw ? (j.A == 0 ? "2" : "-1") : (winner == "0") == j.AFirst ? "0" : "1";
            rl.Add(string.Join(",", F(j.A), F(j.B), F(j.Game), F(j.Seed), j.AFirst ? "1" : "0", winner, raw, "9", "100", "0", "1000"));
        }
        File.WriteAllText(rateCsv, string.Join("\n", rl) + "\n");
        var rateRows = new List<DuelRow>();
        var why = ReadCsv(rateCsv, drawStamp, 3, 1, rateRows, out _, out _, out _);
        var rateFit = rateRows.Count == 6 ? CapsuleFit.Fit(3, rateRows.Select(ToFitRow).ToList()) : Array.Empty<CapsuleFit.Rating>();
        bool rateOk = why == null && rateRows.Where(r => r.B == 2).All(r => r.Score == 0.5) && rateRows.Where(r => r.B != 2).Sum(r => r.Score) == 1
            && rateFit.Length == 3 && rateFit.All(r => Math.Abs(r.Elo - 1500) < 1e-6);
        Check($"fit: the rater's CSV reader scores winner 2 (raw 2 and raw -1) as half each ({why ?? "read"}, scores {string.Join(" ", rateRows.Select(r => r.Score))}, Elo {string.Join(" ", rateFit.Select(r => r.Elo.ToString("F1", CultureInfo.InvariantCulture)))})", rateOk);
        var fitCsv = Path.Combine(dir, "draws-fit.csv");
        File.WriteAllText(fitCsv, $"a,b,winner\nx,y,0\ny,x,0\nx,z,{drawWinner}\nz,y,{drawWinner}\n");
        var fc = ReadAnyCsv(fitCsv);
        var ff = CapsuleFit.Fit(fc.Names.Count, fc.Rows);
        bool fitOk = fc.Rows.Select(r => r.Score).SequenceEqual(new[] { 1, 1, 0.5, 0.5 }) && ff.All(r => Math.Abs(r.Elo - 1500) < 1e-6);
        Check($"fit: --fit's CSV reader scores winner 2 as half (scores {string.Join(" ", fc.Rows.Select(r => r.Score))}, Elo {string.Join(" ", ff.Select(r => r.Elo.ToString("F1", CultureInfo.InvariantCulture)))})", fitOk);
        File.WriteAllText(fitCsv, $"a,b,winner\nx,y,0\nx,z,{(Br("draws") ? "2" : "3")}\n");   // break: a valid winner
        string? badWinner = null;
        try { ReadAnyCsv(fitCsv); } catch (FormatException e) { badWinner = e.Message; }
        Check($"fit: --fit refuses a winner that isn't 0, 1 or 2 ({badWinner ?? "accepted"})", badWinner != null && badWinner.Contains("line 3"));

        // first%, second%, turns and games on a hand-made case.
        var hand = new List<CapsuleFit.Row>
        {
            new CapsuleFit.Row { A = 0, B = 1, Score = 1, AFirst = true, Game = 0, Turns = 10 },
            new CapsuleFit.Row { A = 0, B = 1, Score = 0.5, AFirst = false, Game = 1, Turns = 20 },
            new CapsuleFit.Row { A = 1, B = 2, Score = 0, AFirst = !Br("counts"), Game = 0, Turns = 6 },   // break: the wrong side first
            new CapsuleFit.Row { A = 2, B = 0, Score = 1, AFirst = false, Game = 0, Turns = 8 },
        };
        var hd = CapsuleFit.Fit(3, hand);
        bool counts = Near(hd[0].FirstPct, 50) && Near(hd[0].SecondPct, 50) && Near(hd[0].Turns, 38.0 / 3) && hd[0].Games == 3
            && Near(hd[1].FirstPct, 25) && Near(hd[1].SecondPct, 0) && Near(hd[1].Turns, 12) && hd[1].Games == 3
            && Near(hd[2].FirstPct, 0) && Near(hd[2].SecondPct, 100) && Near(hd[2].Turns, 7) && hd[2].Games == 2;
        Check($"fit: first%/second%/turns/games on a hand-made case (deck 0: {hd[0].FirstPct:F0}/{hd[0].SecondPct:F0}/{hd[0].Turns:F2}/{hd[0].Games}, "
            + $"1: {hd[1].FirstPct:F0}/{hd[1].SecondPct:F0}/{hd[1].Turns:F1}/{hd[1].Games}, 2: {hd[2].FirstPct:F0}/{hd[2].SecondPct:F0}/{hd[2].Turns:F1}/{hd[2].Games})", counts);
        // An errored duel (Turns 0: no turn count) counts as a game but not in the turns.
        var withError = hand.Concat(new[] { new CapsuleFit.Row { A = 0, B = 2, Score = 0.5, AFirst = true, Game = 1, Turns = Br("counts") ? 5 : 0 } }).ToList();
        var he = CapsuleFit.Fit(3, withError);
        Check($"fit: an errored duel (no turn count) is a game but not in the turns (deck 0: {he[0].Turns:F2} turns of {he[0].Games} games, deck 2: {he[2].Turns:F1} of {he[2].Games})",
            Near(he[0].Turns, hd[0].Turns) && Near(he[2].Turns, hd[2].Turns) && he[0].Games == hd[0].Games + 1 && he[2].Games == hd[2].Games + 1);

        // --fit's CSV reader: names in sorted order, never by a number's value; "007" and "7" stay two names.
        var namesCsv = Path.Combine(dir, "names.csv");
        File.WriteAllText(namesCsv, "# a comment\na,b,winner\n10,9,0\n9,007,1\n7,007,2\n10,7,0\n");
        var nc = ReadAnyCsv(namesCsv);
        var wantNames = Br("csv-names") ? new[] { "7", "007", "9", "10" } : new[] { "007", "7", "9", "10" };
        Check($"fit: --fit reads names in sorted order ({string.Join(" ", nc.Names)}), not by value, with games counted within each pair ({string.Join(",", nc.Rows.Select(r => r.Game))})",
            nc.Names.SequenceEqual(wantNames) && nc.Rows.Select(r => r.Game).SequenceEqual(new[] { 0, 0, 0, 0 }));

        // Pinned against analyse.py's bt on the pilot's c2002 seed-1 CSV (not committed: skipped when absent).
        var pilot = Path.Combine(root, "build", "capsule-pilot", "c2002-seed1.csv");
        if (!File.Exists(pilot))
        {
            if (Br("pilot")) Check($"fit: pinned to analyse.py on {pilot}: the file is missing (a break of a skipped row fails)", false);
            else Skip($"fit: pinned to analyse.py on {pilot} (the file isn't here)");
            return;
        }
        var csv = ReadAnyCsv(pilot);
        var pf = CapsuleFit.Fit(csv.Names.Count, Br("pilot") ? csv.Rows.Where(r => r.Game % 3 != 0).ToList() : csv.Rows);   // break: a third of the duels dropped
        double far = 0;
        foreach (var (name, elo, halfA) in PilotPins)
        {
            int i = csv.Names.IndexOf(name);
            if (i < 0) { far = double.PositiveInfinity; break; }
            far = Math.Max(far, Math.Max(Math.Abs(pf[i].Elo - elo), Math.Abs(pf[i].HalfA - halfA)));
        }
        Check($"fit: on the pilot's c2002-seed1.csv, {PilotPins.Length} decks' elo and even half within 3 of analyse.py's bt (largest gap {far:F2})", far <= 3);
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

    private static bool Same(CapsuleFit.Rating x, CapsuleFit.Rating y) =>
        x.Elo.Equals(y.Elo) && x.Se.Equals(y.Se) && x.HalfA.Equals(y.HalfA) && x.HalfB.Equals(y.HalfB) && x.FirstPct.Equals(y.FirstPct)
        && x.SecondPct.Equals(y.SecondPct) && x.Turns.Equals(y.Turns) && x.Games == y.Games;

    /// <summary>The generator's tests; returns the path of a 4-pool c2002 vault for the rater's tests.</summary>
    private static string? GeneratorTests(string root, string dir, Env env, Action<string, bool> Check, Func<string, bool> Br)
    {
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, env.Cards);
        var row = CapsuleVault.Boxes(File.ReadAllText(Path.Combine(root, "campaign", "capsules.txt"))).FirstOrDefault(b => b.id == "c2002");
        if (row.id == null) { Check("campaign/capsules.txt has a c2002 box line", false); return null; }
        const string date = "2026-12-05";
        var g1 = CapsuleVaultGen.Generate(env.Cards, catalog, "c2002", row.years, row.mix, 4, 7, date);
        var g2 = CapsuleVaultGen.Generate(env.Cards, catalog, "c2002", row.years, row.mix, 4, 7, Br("gen-repeat") ? "2026-12-06" : date);   // break: another date
        var g3 = CapsuleVaultGen.Generate(env.Cards, catalog, "c2002", row.years, row.mix, 4, Br("gen-repeat") ? 7 : 8, date);           // break: the same seed
        Check($"generator: the same arguments give the same text twice ({g1.Text.Length} chars)", g1.Text == g2.Text);
        Check("generator: another seed gives another text", g1.Text != g3.Text);
        // The reject limit (15%, owner 2026-12-05), through the pure pass/flag decision: at or under passes, above flags.
        double limit = Br("gen-limit") ? 0.02 : 0.15;   // break: the old 2% expected
        Check($"generator: the reject limit is {100 * CapsuleVaultGen.MaxRejectShare:F0}%: a box passes at 15 of 100 and 3 of 20 rejects, 0 of 0, and flags at 16 of 100 and 4 of 20",
            CapsuleVaultGen.MaxRejectShare.Equals(limit) && CapsuleVaultGen.RejectsPass(15, 100) && CapsuleVaultGen.RejectsPass(3, 20) && CapsuleVaultGen.RejectsPass(0, 0)
            && CapsuleVaultGen.RejectsPass(0, 48) && !CapsuleVaultGen.RejectsPass(16, 100) && !CapsuleVaultGen.RejectsPass(4, 20));
        var parsedText = Br("gen-parse") ? g1.Text.Replace("\ndeck 1: ", "\ndeck 1: 1x1 ") : g1.Text;   // break: a card the packs don't hold
        var v = CapsuleVault.Parse(parsedText, c => env.Cards.Get(c) != null);
        Check($"generator: the text parses with zero Problems and the 4 pools asked ({v.Problems.Count} problems, {v.Pools.Count} pools, {g1.Rejected} rejected of {g1.Attempts})",
            v.Problems.Count == 0 && v.Pools.Count == 4 && g1.Complete);
        // Every pack opened from its own seed: no two packs of a pool are the same pulls (a per-pack seed that ignored the
        // pack's index would open the same pack over and over within a set).
        int twins = v.Pools.Sum(p => p.Packs.Select(k => string.Join(" ", k.Pulls.Select(x => $"{x.Code}@{x.Rarity}"))).GroupBy(t => t).Sum(t => t.Count() - 1));
        if (Br("gen-parse")) twins += 1;   // break: one twin expected away
        Check($"generator: no two packs of a pool are the same pulls ({twins} repeated packs in {v.Pools.Count} pools)", twins == 0);
        Check("generator: every deck passes the gate",
            v.Pools.All(p => AutoDeck.Gate((Br("gen-parse") ? p.Cards.Skip(PackCatalog.PackSize) : p.Cards).ToList(), p.Deck, env.Cards).Ok));   // break: a pack short
        var lines = parsedText.Split('\n');
        Check($"generator: no elo line and no rated: line; made: \"{v.Made}\"",
            !lines.Any(l => l.StartsWith("elo ", StringComparison.Ordinal) || l.StartsWith("rated:", StringComparison.Ordinal))
            && v.Made == $"{date} seed 7 builder {AutoDeck.SealedVersion} pools 4 rejected {g1.Rejected}" && v.Problems.Count == 0);

        // Piles mode: three piles written as files (the pilot's format), built both ways.
        var pilesDir = Path.Combine(dir, "piles");
        Directory.CreateDirectory(pilesDir);
        foreach (var f in Directory.GetFiles(pilesDir, "*.txt")) File.Delete(f);
        for (int i = 0; i < 3; i++)
            File.WriteAllText(Path.Combine(pilesDir, $"pile-{i:D2}.txt"),
                string.Concat(v.Pools[i].Packs.Select(p => p.Set + " " + string.Join(" ", p.Pulls.Select(x => $"{x.Code}@{x.Rarity}")) + "\n")));
        var piles = Directory.GetFiles(pilesDir, "*.txt").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal)
            .Select(f => (Path.GetFileNameWithoutExtension(f), CapsuleVaultGen.ReadPile(File.ReadAllText(f)))).ToList();
        var both = CapsuleVaultGen.FromPiles(env.Cards, "c2002", row.years, row.mix, piles, Br("gen-piles") ? "sealed" : "both", 7, date);   // break: one builder
        var bv = CapsuleVault.Parse(both.Text, c => env.Cards.Get(c) != null);
        int offset = bv.Pools.Count - 3;
        int Shift(int i) => Br("gen-piles") ? (i + 1) % 3 : i;   // break: compared with the next pile's deck
        bool sealedSame = bv.Pools.Count >= 3 && Enumerable.Range(0, 3).All(i => bv.Pools[offset + i].Deck.Main.OrderBy(c => c).SequenceEqual(v.Pools[Shift(i)].Deck.Main.OrderBy(c => c))
            && bv.Pools[offset + i].Deck.Extra.OrderBy(c => c).SequenceEqual(v.Pools[Shift(i)].Deck.Extra.OrderBy(c => c)));
        Check($"generator: --piles with both builders gives 2n pools ({bv.Pools.Count} of 3 piles, {bv.Problems.Count} problems, made: \"{bv.Made}\")",
            bv.Pools.Count == 6 && bv.Problems.Count == 0 && bv.Made.Contains("builder plain+" + AutoDeck.SealedVersion));
        Check("generator: the sealed half rebuilds the same decks as the packs did", sealedSame);

        var path = Path.Combine(dir, "vault4.txt");
        File.WriteAllText(path, g1.Text);
        return path;
    }

    private static void RaterTests(string dir, string vaultPath, Env env, Action<string, bool> Check, Func<string, bool> Br)
    {
        const int pools = 4, perPair = 2;
        // The job list.
        var jobs = Jobs(pools, perPair, 1);
        var pairs = (Br("jobs") ? Jobs(pools, 3, 1) : jobs).GroupBy(j => (j.A, j.B)).ToList();   // break: an odd per-pair can't split evenly
        bool everyPair = pairs.Count == pools * (pools - 1) / 2 && pairs.All(p => p.Count() == perPair && p.Count(j => j.AFirst) == perPair / 2);
        bool pure = jobs.Select(j => j.Seed).SequenceEqual(Jobs(pools, perPair, 1).Select(j => j.Seed))
            && jobs.All(j => j.Seed == SeedOf(1, j.A, j.B, j.Game) && j.Seed > 0 && j.Seed < (1 << 30));
        bool distinct = jobs.Select(j => j.Seed).Distinct().Count() == jobs.Count;
        bool otherSeed = !jobs.Select(j => j.Seed).SequenceEqual(Jobs(pools, perPair, Br("jobs") ? 1 : 2).Select(j => j.Seed));   // break: the same seed
        bool ordered = jobs.Select(j => (j.Game, j.A, j.B)).SequenceEqual(jobs.Select(j => (j.Game, j.A, j.B)).OrderBy(x => x));
        Check($"rater: the job list has every pair, {perPair} games each, half with each side first ({jobs.Count} duels, by game then pair)", everyPair && ordered);
        Check("rater: duel seeds are a pure function of the arguments, distinct, 30 bits and positive; another --seed gives others", pure && distinct && otherSeed);
        // 48 pools, 6 a pair: every pair 3 games each way, and each half (even games, odd games) split 2-1, never 3-0. The old
        // pattern (game + flip) & 1 put one side first in all of a pair's even games, so it fails here.
        Func<int, int, int, int, bool> first = Br("jobs") ? (s, a, b, g) => ((g + (int)(Hash.Mix(Hash.Mix((uint)s, 0xF125u), (uint)a, (uint)b) & 1u)) & 1) == 0 : AFirstOf;
        var big = Enumerable.Range(0, 48).SelectMany(a => Enumerable.Range(a + 1, 47 - a).Select(b => (a, b))).ToList();
        bool bigHalf = big.All(p => Enumerable.Range(0, 6).Count(g => first(1, p.a, p.b, g)) == 3);
        int oneSided = big.Count(p => new[] { 0, 1 }.Any(par => Enumerable.Range(0, 6).Where(g => g % 2 == par).Select(g => first(1, p.a, p.b, g)).Distinct().Count() == 1));
        Check($"rater: 48 pools, 6 a pair: every pair 3 games each way ({bigHalf}), and no pair's even or odd half has one side first in all three ({oneSided} do)",
            bigHalf && oneSided == 0);

        var quiet = new List<string>();
        void Say(string s) { lock (quiet) quiet.Add(s); }
        int threads = Math.Min(4, Environment.ProcessorCount);
        Outcome RateTo(string csv, int seed = 1, int stopAfter = -1, bool write = false, string? vault = null, bool retry = false, int per = perPair) =>
            Rate(env, new Options
            {
                Box = "c2002", PerPair = per, Seed = seed, Threads = threads, Out = csv, VaultPath = vault ?? vaultPath, Date = "2026-12-05",
                Write = write, StopAfter = stopAfter, RetryErrors = retry,
            }, Say);
        List<string> Rows(string csv) => File.ReadAllLines(csv).Skip(2).ToList();
        List<string> Played(string csv) => Rows(csv).Select(l => string.Join(",", l.Split(',').Take(10))).OrderBy(x => x, StringComparer.Ordinal).ToList();
        string Fresh(string name)
        {
            var p = Path.Combine(dir, name);
            if (File.Exists(p)) File.Delete(p);
            return p;
        }
        var all = new HashSet<string>(jobs.Select(j => $"{j.A},{j.B},{j.Game}"));
        bool FullSet(string csv, int extra = 0)
        {
            var keys = Rows(csv).Select(l => string.Join(",", l.Split(',').Take(3))).ToList();
            return keys.Count == jobs.Count + extra && keys.Distinct().Count() == keys.Count && keys.All(all.Contains);
        }
        var stamp = Stamp(CapsuleVault.Load(vaultPath), 1, CoreVersion(), ScriptsCommit(env.Root));

        // A: one full run.
        var a = Fresh("a.csv");
        var ra = RateTo(a);
        Check($"rater: a full run plays all {jobs.Count} duels into a.csv (played {ra.Played}, exit {ra.Exit}, {Rows(a).Count} rows; stamp \"{File.ReadLines(a).First()}\")",
            ra.Exit != 2 && ra.Played == jobs.Count && FullSet(a)
            && File.ReadLines(a).First() == (Br("rate-repeat") ? Stamp(CapsuleVault.Load(vaultPath), 2, CoreVersion(), ScriptsCommit(env.Root)) : stamp));   // break: another seed's stamp expected

        // B: stopped after 5, then resumed.
        var b = Fresh("b.csv");
        var rb1 = RateTo(b, stopAfter: 5);
        var rb2 = RateTo(b, stopAfter: Br("resume") ? 3 : -1);   // break: the resume is cut short
        Check($"rater: a run stopped after 5 duels then resumed plays exactly the missing ones (first {rb1.Played}, then found {rb2.Found}, played {rb2.Played})",
            rb1.Played == 5 && rb2.Found == 5 && rb2.Played == jobs.Count - 5);
        Check("rater: the resumed file ends with exactly the full set of duels, none twice", FullSet(b));

        // Two full runs (A, and B in two parts) agree on every row but ms.
        var pa = Played(a);
        var pb = Br("rate-repeat") ? Played(a).Skip(1).Append("0,1,0,1,1,0,1,9,99,0").OrderBy(x => x, StringComparer.Ordinal).ToList() : Played(b);   // break: a doctored row
        int differ = pa.Zip(pb).Count(x => x.First != x.Second);
        Check($"rater: two full runs give identical rows apart from ms ({differ} of {pa.Count} rows differ)", pa.Count == pb.Count && differ == 0);

        // C: a copy of A with its last row cut off mid-row.
        var c = Fresh("c.csv");
        var aBytes = File.ReadAllBytes(a);
        File.WriteAllBytes(c, Br("repair") ? aBytes : aBytes.Take(aBytes.Length - 6).ToArray());   // break: nothing cut off, nothing to repair
        var rc = RateTo(c);
        var pc = Played(c);
        Check($"rater: a CSV with a cut-off last row is repaired and finished (dropped {rc.Dropped}, found {rc.Found}, played {rc.Played})",
            rc.Dropped == 1 && rc.Found == jobs.Count - 1 && rc.Played == 1 && FullSet(c));
        Check("rater: the replayed duel matches the first run's row", pc.SequenceEqual(Br("repair") ? pa.Skip(1) : pa));

        // Refused inputs leave the file untouched.
        bool Refused(string csv, Func<Outcome> run)
        {
            var before = File.ReadAllBytes(csv);
            var o = run();
            return o.Exit == 2 && o.Played == 0 && File.ReadAllBytes(csv).SequenceEqual(before);
        }
        var aText = File.ReadAllText(a);
        bool brk = Br("refuse");   // break: each refused file is the good one instead
        var d = Fresh("d-other-seed.csv");
        File.WriteAllText(d, aText);
        bool seedRefused = Refused(d, () => RateTo(d, seed: brk ? 1 : 2));
        var e = Fresh("e-other-box.csv");
        File.WriteAllText(e, brk ? aText : aText.Replace("# capsule-rate box c2002 ", "# capsule-rate box c2004 "));
        bool boxRefused = Refused(e, () => RateTo(e));
        var s = Fresh("s-other-scripts.csv");
        var firstLine = aText.Substring(0, aText.IndexOf('\n'));
        File.WriteAllText(s, brk ? aText : aText.Replace(firstLine, firstLine.Substring(0, firstLine.IndexOf(" core ", StringComparison.Ordinal)) + " core 10.9 scripts 00000000"));
        bool scriptsRefused = Refused(s, () => RateTo(s));
        var f = Fresh("f-duplicate.csv");
        File.WriteAllText(f, aText + (brk ? "" : Rows(a)[3] + "\n"));
        bool dupRefused = Refused(f, () => RateTo(f));
        var g = Fresh("g-wrong-seed.csv");
        var gl = File.ReadAllLines(a).ToList();
        var parts = gl[4].Split(',');
        if (!brk) parts[3] = (int.Parse(parts[3], CultureInfo.InvariantCulture) ^ 1).ToString(CultureInfo.InvariantCulture);
        gl[4] = string.Join(",", parts);
        File.WriteAllText(g, string.Join("\n", gl) + "\n");
        bool seedRowRefused = Refused(g, () => RateTo(g));
        var h = Fresh("h-header.csv");
        File.WriteAllText(h, brk ? aText : aText.Replace(CsvHeader, "a,b,game,seed"));
        bool headerRefused = Refused(h, () => RateTo(h));
        Check($"rater: refused and untouched: another seed's stamp {seedRefused}, another box's {boxRefused}, another core and scripts commit {scriptsRefused}",
            seedRefused && boxRefused && scriptsRefused);
        var t = Fresh("t-bad-last-line.csv");
        File.WriteAllText(t, aText + (brk ? "" : "1,2,3\n"));   // a terminated last line of 3 fields
        bool badLastRefused = Refused(t, () => RateTo(t));
        Check($"rater: refused and untouched: a duplicate row {dupRefused}, a row whose seed isn't derived {seedRowRefused}, a wrong header {headerRefused}, "
            + $"a terminated last line that can't be read {badLastRefused}",
            dupRefused && seedRowRefused && headerRefused && badLastRefused);

        // --retry-errors: an error row is kept without it, replayed with it (the new row replaces it on reading).
        var r = Fresh("r-retry.csv");
        var rl = File.ReadAllLines(a).ToList();
        var rp = rl[6].Split(',');
        string retriedKey = string.Join(",", rp.Take(3));
        rp[5] = "2"; rp[6] = "-9"; rp[7] = "0"; rp[8] = "0"; rp[9] = Br("retry") ? "0" : "1";   // winner 2, raw -9, turns 0, prompts 0, error 1 (break: error 0)
        rl[6] = string.Join(",", rp);
        File.WriteAllText(r, string.Join("\n", rl) + "\n");
        var rk = RateTo(r);
        bool kept = rk.Exit != 2 && rk.ErrorRows == 1 && rk.Played == 0 && Rows(r).Count == jobs.Count;
        var rr = RateTo(r, retry: !Br("retry"));   // break: no --retry-errors
        var again = RateTo(r);
        var lastFor = Rows(r).Where(l => l.StartsWith(retriedKey + ",", StringComparison.Ordinal)).ToList();
        bool replayed = rr.ErrorRows == 1 && rr.Played == 1 && Rows(r).Count == jobs.Count + 1 && lastFor.Count == 2 && lastFor[1].Split(',')[9] == "0"
            && again.Exit != 2 && again.ErrorRows == 0 && again.Found == jobs.Count && again.Played == 0;
        Check($"rater: an error row is kept without --retry-errors (found {rk.ErrorRows}, played {rk.Played})", kept);
        Check($"rater: with --retry-errors it is replayed and its new row replaces it on reading (played {rr.Played}, then {again.ErrorRows} error rows, {again.Found} rows found)", replayed);

        // --per-pair 1: the halves can't be judged.
        int before1 = quiet.Count;
        var r1 = RateTo(a, per: Br("judge") ? 2 : 1);   // break: a judged per-pair
        string last1 = r1.LastLine;
        var wv = Path.Combine(dir, "vault4-written.txt");
        File.Copy(vaultPath, wv, overwrite: true);
        var w1 = RateTo(a, per: 1, write: true, vault: wv);
        Check($"rater: --per-pair 1 is not judged (\"{last1}\", exit {r1.Exit}) and --write is then refused (exit {w1.Exit})",
            r1.Exit == 0 && last1 == "box c2002: not judged (per-pair < 2)" && quiet.Skip(before1).Any(l => l.Contains("not judged (per-pair < 2)") && l.Contains("halves r")) && w1.Exit == 2);

        // --write on a scratch copy of the vault, from the complete CSV (no duels).
        File.Copy(vaultPath, wv, overwrite: true);
        var rw = RateTo(a, write: true, vault: wv);
        var text = File.ReadAllText(wv);
        var back = CapsuleVault.Parse(Br("rate-write") ? text.Replace("\nrated: ", "\n# rated: ") : text, cc => env.Cards.Get(cc) != null);   // break: the rated: line lost
        bool written = rw.Exit != 2 && rw.Played == 0 && back.RatedStamp.StartsWith($"2026-12-05 {jobs.Count} duels skilled seed 1 fit {CapsuleFit.Version} core ", StringComparison.Ordinal)
            && back.Pools.Count == pools && back.Pools.All(p => p.Rated && p.Games == (pools - 1) * perPair) && back.Problems.Count == 0 && back.Write() == text
            && back.Playable == (pools >= CapsuleVault.MinPools);
        Check($"rater: --write on a scratch copy: rated: \"{back.RatedStamp}\", every pool rated, {back.Problems.Count} problems, Write(Parse(x)) == x", written);
        var partial = Fresh("i-partial.csv");
        File.WriteAllLines(partial, File.ReadAllLines(a).Take(Br("rate-write") ? 2 + jobs.Count : 2 + 5));   // break: nothing missing
        File.Copy(vaultPath, wv, overwrite: true);
        var before = File.ReadAllBytes(wv);
        var rpw = RateTo(partial, write: true, vault: wv, stopAfter: 0);
        Check($"rater: --write with duels missing is refused and the vault untouched (exit {rpw.Exit}, missing {rpw.Missing})",
            rpw.Exit == 2 && rpw.Missing == jobs.Count - 5 && File.ReadAllBytes(wv).SequenceEqual(before));
    }
}
