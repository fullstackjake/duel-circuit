using System.Diagnostics;
using System.Globalization;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-sim <box> --level N [--runs 500] [--gap E] [--duels] [--seed S] [--vault <path>] [--rating-error] [--threads T]
/// [--career K] [--pick first|best|worst]` (JAK-54 T5 part B; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5, CAPSULE-LEVEL
/// sections 3-5): whole capsules played through the real <see cref="CapsulePlay"/> rules (shelf, payment, packs, deck, five
/// seats from <see cref="CapsulePlay.Next"/>, the toss from <see cref="CapsulePlay.FirstPlayer"/>, every result through
/// <see cref="CapsulePlay.RecordDuel"/>) by an Auto-build pilot. Nothing here pairs, seats or tosses on its own.
/// <para>The Elo model (default): each round is won with <see cref="TossCall"/>'s chance for the pool's rated deck at
/// <c>Par + gap</c> (coin: <c>TossCall.P(..., Random)</c>; a CPU's call: the side it picked). `--rating-error` plays the model
/// on true strengths drawn once a run from N(elo, se) while the rules pair on the rated ones. `--duels` (default 50 runs)
/// plays real duels as the rater does: the seat's CPU is <see cref="CapsulePlay.Opponent"/> from the roster, the pilot a
/// neutral skilled CPU, both with the planner and no playbook, `runner.Run(6000)`; a draw is recorded and replayed, an error
/// or a timeout is a loss counted apart.</para>
/// <para>Each run is a fresh scratch save (independent, parallel, deterministic from `--seed` and the run index); `--career K`
/// plays K capsules in a row on one save for the seat-repeat metric. With no vault file the box plays on the in-memory
/// fixture vault (made-up ratings), and says so.</para>
/// `--capsule-sim --self-test [--break name,...]`: this file's checks. Exit 0 ran (or passed), 1 an invariant failed, 2 bad
/// arguments or an unusable vault.
/// </summary>
public static class CapsuleSim
{
    public const string FixtureBanner = "FIXTURE VAULT: made-up ratings (seeded spread, SD 100). These numbers test the machinery, not the game's balance.";

    /// <summary>The Level pass's predicted rows (CAPSULE-LEVEL section 4): Auto-build mean / 5-0 % / 4+ %, Builder +100 mean / 5-0 %.</summary>
    private static readonly (double mean, double five, double four, double bMean, double bFive)[] Predicted =
    {
        (3.15, 9.6, 40, 3.73, 23), (2.99, 6.3, 33, 3.56, 17), (2.79, 4.5, 26, 3.35, 11), (2.50, 2.7, 17, 3.13, 8), (2.39, 1.7, 14, 2.99, 7),
    };
    public const double BandLo = 2.8, BandHi = 3.3;
    /// <summary>A round drawn this many times in a row is recorded as a loss (counted apart), so a sim can't loop.</summary>
    public const int MaxReplays = 5;
    /// <summary>The model's runs that also run the real Auto-build (all of them when --runs is no larger).</summary>
    public const int AutoBuildSample = 20;

    internal sealed class Options
    {
        public string Box = "";
        public int Level = -1, Runs = -1, Seed = 1, Threads = Environment.ProcessorCount, Career = 1, MaxPrompts = 6000;
        public double Gap;
        public bool Duels, RatingError;
        public string? VaultPath;
        public string Pick = "first";
        /// <summary>Test seams (self-test break names): each sabotages one input.</summary>
        public HashSet<string> Sabotage = new HashSet<string>();
        public bool Sab(string name) => Sabotage.Contains(name);
    }

    internal sealed class Env
    {
        public string Root = "";
        public ICardDataProvider Cards = null!;
        public IScriptProvider Scripts = null!;
        public List<Personality> Roster = new List<Personality>();
        private PackCatalog? _catalog;
        public PackCatalog Catalog => _catalog ??= new PackCatalog(PrintingIndex.Load(Path.Combine(Root, "unity", "Assets", "StreamingAssets", "printings.bin")), Cards);

        public static Env Load(string root) => new Env
        {
            Root = root,
            Cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")),
            Scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts")),
            Roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList(),
        };
    }

    /// <summary>Where the vault came from and whether it is a fixture (made-up ratings).</summary>
    internal sealed class VaultInfo { public string Source = ""; public bool Fixture; }

    internal sealed class RoundRow
    {
        public int Round, Pool, Draws;
        public bool Gus, Won, Timeout, Error;
        public double Chance;
        public int? First;
    }

    internal sealed class CapsuleRow
    {
        public int Run, Index, Pool, Wins, Results, SeatRepeats, GusEarly, ChanceChecked, ChanceMismatch, NotNeutral;
        public bool FinishedOk, DpOk, DpMoved, AutoChecked, DeckMismatch, SetDeckRefused, HasPrev;
        public double RepeatShare, RepeatAny;
        public List<int> Seats = new List<int>();
        public List<RoundRow> Rounds = new List<RoundRow>();
        public int Duels, Draws, Errors, Timeouts, DrawCaps;
        public double DuelMs;
        /// <summary>JAK-153: the sitting's pay by the table (round pay, finish share, prizes; the deposit back not counted) and its DP change.</summary>
        public int Pay, Net;
        /// <summary>JAK-153, level 0: what the free seat would have paid for this record less what this paid seat netted (the free seat's edge).</summary>
        public int FreeEdge;
    }

    internal sealed class Outcome
    {
        public int Exit;
        public double Mean, Se;
        public string Signature = "";
        public List<CapsuleRow> Capsules = new List<CapsuleRow>();
        public int ChanceChecked, ChanceMismatch, SeatRepeats, GusEarly, GusSeen, FinishedOk, DpOk, NotNeutral, DeckMismatch, AutoChecked, CleanDuels;
        public List<string> Lines = new List<string>();
    }

    private static string F(double d, string fmt) => d.ToString(fmt, CultureInfo.InvariantCulture);

    // ---- Entry ------------------------------------------------------------------------------------------------------

    public static int Run(string root, string[] args)
    {
        if (args.Length >= 2 && args[1] == "--self-test") return SelfTest(root, args);
        return Main(root, args, null, Console.WriteLine);
    }

    /// <summary>Parses, loads and runs; <paramref name="env"/> is loaded when null (after the cheap argument checks).</summary>
    internal static int Main(string root, string[] args, Env? env, Action<string> say)
    {
        int Usage(string why)
        {
            say(why);
            say("usage: --capsule-sim <box> --level 0-4 [--runs 500] [--gap E] [--duels] [--seed S] [--vault <path>] [--rating-error] [--threads T] [--career K] [--pick first|best|worst]");
            return 2;
        }
        if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal)) return Usage("--capsule-sim needs a box id first.");
        var o = new Options { Box = args[1] };
        for (int i = 2; i < args.Length; i++)
        {
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            string? v;
            switch (args[i])
            {
                case "--level":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.Level) || o.Level < 0 || o.Level > CapsuleState.MaxLevel) return Usage($"--level: 0-{CapsuleState.MaxLevel}, not {v}");
                    break;
                case "--runs":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out o.Runs) || o.Runs < 1 || o.Runs > 10_000_000) return Usage($"--runs: a number of at least 1, not {v}");
                    break;
                case "--gap":
                    v = Next();
                    if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out o.Gap) || double.IsNaN(o.Gap) || double.IsInfinity(o.Gap) || Math.Abs(o.Gap) > 2000) return Usage($"--gap: an Elo number within ±2000, not {v}");
                    break;
                case "--seed":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out o.Seed)) return Usage($"--seed: a whole number, not {v}");
                    break;
                case "--threads":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.Threads) || o.Threads < 1 || o.Threads > 512) return Usage($"--threads: a number 1-512, not {v}");
                    break;
                case "--career":
                    v = Next();
                    if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out o.Career) || o.Career < 1 || o.Career > 10000) return Usage($"--career: a number 1-10000, not {v}");
                    break;
                case "--pick":
                    v = Next();
                    if (v != "first" && v != "best" && v != "worst") return Usage($"--pick: first, best or worst, not {v}");
                    o.Pick = v;
                    break;
                case "--vault":
                    o.VaultPath = Next();
                    if (o.VaultPath == null) return Usage("--vault needs a path");
                    break;
                case "--duels": o.Duels = true; break;
                case "--rating-error": o.RatingError = true; break;
                default: return Usage($"--capsule-sim: unknown argument {args[i]}");
            }
        }
        if (o.Level < 0) return Usage("--capsule-sim needs --level 0-4.");
        if (o.Runs < 0) o.Runs = o.Duels ? 50 : 500;
        var capsPath = Path.Combine(root, "campaign", Capsules.FileName);
        if (!File.Exists(capsPath)) return Usage($"no {capsPath}");
        var capsText = File.ReadAllText(capsPath);
        var row = CapsuleVault.Boxes(capsText).FirstOrDefault(b => b.id == o.Box);
        if (row.id == null) return Usage($"no box {o.Box} in campaign/{Capsules.FileName} (boxes: {string.Join(", ", CapsuleVault.Boxes(capsText).Select(b => b.id))})");
        if (o.VaultPath != null && !File.Exists(o.VaultPath)) return Usage($"--vault: no file at {o.VaultPath}");

        env ??= Env.Load(root);
        var (data, info, why) = LoadData(env, capsText, o.Box, o.VaultPath, row.mix);
        if (data == null) { say(why ?? "the vault is unusable"); return 2; }
        if (data.Level(o.Level) == null) return Usage($"--level {o.Level}: campaign/{Capsules.FileName} has no such level");
        try { return Sim(env, data, info, o, say).Exit; }
        catch (AggregateException e)
        {
            foreach (var x in e.InnerExceptions.Take(5)) say($"SIM FAILED: {x.GetType().Name}: {x.Message}");
            return 1;
        }
        catch (InvalidOperationException e) { say($"SIM FAILED: {e.Message}"); return 1; }
    }

    /// <summary>The vault text: --vault, campaign/capsule-vault/&lt;box&gt;.txt, or the fixture (built once a process).</summary>
    private static readonly Dictionary<string, string> FixtureCache = new Dictionary<string, string>();

    internal static string FixtureText(Env env, string box, List<(string set, int packs)> mix)
    {
        lock (FixtureCache)
        {
            if (FixtureCache.TryGetValue(box, out var t)) return t;
            t = CapsuleFixtures.VaultText(env.Cards, env.Catalog, box, mix, 48, 1);
            FixtureCache[box] = t;
            return t;
        }
    }

    /// <summary>
    /// capsules.txt with <paramref name="box"/> shipping in memory and the vault given; null and the reason when the box can't be
    /// played (its vault missing, for another box, or under <see cref="CapsuleVault.MinPools"/> usable pools).
    /// </summary>
    internal static (Capsules? data, VaultInfo info, string? why) LoadData(Env env, string capsText, string box, string? vaultPath, List<(string set, int packs)> mix, string? vaultTextOverride = null)
    {
        var info = new VaultInfo();
        string vaultText;
        var defaultPath = Path.Combine(env.Root, "campaign", Capsules.VaultFolder, box + ".txt");
        if (vaultTextOverride != null) { vaultText = vaultTextOverride; info.Source = "in-memory vault (self-test)"; }
        else if (vaultPath != null) { vaultText = File.ReadAllText(vaultPath); info.Source = vaultPath; }
        else if (File.Exists(defaultPath)) { vaultText = File.ReadAllText(defaultPath); info.Source = defaultPath; }
        else
        {
            try { vaultText = FixtureText(env, box, mix); }
            catch (Exception e) { return (null, info, $"box {box}: no vault file at {defaultPath} and no fixture vault could be built ({e.Message})"); }
            info.Source = $"no {Path.Combine("campaign", Capsules.VaultFolder, box + ".txt")}: the in-memory fixture vault (CapsuleFixtures.VaultText, 48 pools, seed 1)";
            info.Fixture = true;
        }
        var lines = capsText.Split('\n').Select(l => l.StartsWith("box: " + box + " ", StringComparison.Ordinal) ? l.Replace("| ships no", "| ships yes") : l);
        var data = Capsules.Parse(string.Join("\n", lines), env.Roster, id => id == box ? vaultText : null, c => env.Cards.Get(c) != null);
        var b = data.Box(box);
        var mine = data.Problems.Where(p => p.Contains("box " + box + ":", StringComparison.Ordinal) || p.Contains("box " + box + " ", StringComparison.Ordinal)).ToList();
        if (b == null || !b.Vault.Playable || mine.Count > 0)
        {
            int usable = b == null ? 0 : CapsulePlay.Usable(b.Vault).Count;
            var why = $"box {box}: the vault ({info.Source}) is unusable: {usable} usable pools (at least {CapsuleVault.MinPools} needed), rated: \"{b?.Vault.RatedStamp}\"";
            foreach (var p in mine.Concat(b?.Vault.Problems ?? new List<string>()).Take(10)) why += "\n  " + p;
            return (null, info, why);
        }
        if (b.Vault.RatedStamp.Contains(" fit fixture", StringComparison.Ordinal)) info.Fixture = true;
        return (data, info, null);
    }

    // ---- The sim ----------------------------------------------------------------------------------------------------

    internal static Outcome Sim(Env env, Capsules data, VaultInfo info, Options o, Action<string> say)
    {
        var outcome = new Outcome();
        void Say(string line) { outcome.Lines.Add(line); say(line); }
        var box = data.Box(o.Box)!;
        var vault = box.Vault;
        var lvl = data.Level(o.Level)!;
        var usable = CapsulePlay.Usable(vault);
        double meanElo = usable.Average(x => x.Elo), sd = Math.Sqrt(usable.Average(x => (x.Elo - meanElo) * (x.Elo - meanElo)));

        if (info.Fixture) Say(FixtureBanner);
        Say($"--capsule-sim {o.Box} level {o.Level} (shift {lvl.Shift}, toss {lvl.Toss.ToString().ToLowerInvariant()}, gus {(lvl.Gus ? "yes" : "no")}, autobuild {(lvl.AutoBuild ? "yes" : "no")}): "
            + $"{o.Runs} runs{(o.Career > 1 ? $" x {o.Career} capsules a save" : "")}, "
            + (o.Duels ? $"real duels ({o.Threads} threads)" : "Elo model") + $", gap {F(o.Gap, "+0;-0;0")}, rating error {(o.RatingError ? "ON (true strengths drawn from N(elo, se) once a run)" : "off")}, "
            + $"pick {o.Pick}, seed {o.Seed}, vault {(info.Fixture ? "FIXTURE" : "measured")}");
        Say($"vault: {info.Source}");
        Say($"  {usable.Count} usable pools, rating SD {F(sd, "F1")}, min {F(vault.MinElo, "F0")}, max {F(vault.MaxElo, "F0")}, second edge {F(vault.SecondEdge, "+0.000;-0.000")}, rated: {vault.RatedStamp}");
        if (!lvl.AutoBuild) Say($"  level {o.Level} has autobuild no: that rule binds the player's editor, not the model; the pilot still plays the par deck (the pool's own sealed build).");
        if (o.Duels) Say($"  real duels: TurnPlanner's combo search stops on a 900 ms wall-clock budget, so duels can differ under load; run nothing else beside this ({Environment.ProcessorCount} cores).");

        var rows = new CapsuleRow[o.Runs][];
        var timer = Stopwatch.StartNew();
        var gate = new object();
        int done = 0;
        using (var tick = new Timer(_ => { if (o.Duels) lock (gate) say($"  {done}/{o.Runs} runs done ({timer.Elapsed:hh\\:mm\\:ss})"); }, null, 60000, 60000))
        {
            Parallel.For(0, o.Runs, new ParallelOptions { MaxDegreeOfParallelism = o.Threads }, r =>
            {
                rows[r] = PlayRun(env, data, o, r, gate, say);
                Interlocked.Increment(ref done);
            });
        }
        var wall = timer.Elapsed;
        var caps = rows.SelectMany(x => x).ToList();
        outcome.Capsules = caps;
        int n = caps.Count, R = data.Rules.Rounds;

        // ---- Numbers ----
        var wins = caps.Select(c => (double)c.Wins).ToList();
        double mean = wins.Average();
        // One capsule a save: capsules are independent. --career K: capsules on one save share its met-history and lap, so the se
        // comes from the per-save means (clustered by save), never from the K x runs capsules as if independent.
        double se;
        string seNote;
        if (o.Career > 1)
        {
            var saveMeans = caps.GroupBy(c => c.Run).Select(g => g.Average(c => (double)c.Wins)).ToList();
            se = saveMeans.Count > 1 ? Math.Sqrt(saveMeans.Sum(m => (m - mean) * (m - mean)) / (saveMeans.Count - 1) / saveMeans.Count) : double.NaN;
            seNote = $" (se clustered by save: from {saveMeans.Count} per-save means of {o.Career} capsules)";
        }
        else
        {
            se = n > 1 ? Math.Sqrt(wins.Sum(w => (w - mean) * (w - mean)) / (n - 1) / n) : double.NaN;
            seNote = " (se)";
        }
        outcome.Mean = mean; outcome.Se = se;
        double five = 100.0 * caps.Count(c => c.Wins >= R) / n, four = 100.0 * caps.Count(c => c.Wins >= data.Rules.OpenAt) / n;
        outcome.Signature = string.Join(";", caps.Select(c => $"{c.Pool}:{c.Wins}:{string.Join(",", c.Seats)}:{string.Join(",", c.Rounds.Select(x => F(x.Chance, "R")))}"));
        outcome.ChanceChecked = caps.Sum(c => c.ChanceChecked); outcome.ChanceMismatch = caps.Sum(c => c.ChanceMismatch);
        outcome.SeatRepeats = caps.Sum(c => c.SeatRepeats); outcome.GusEarly = caps.Sum(c => c.GusEarly);
        outcome.GusSeen = caps.Sum(c => c.Rounds.Count(x => x.Gus));
        outcome.FinishedOk = caps.Count(c => c.FinishedOk); outcome.DpOk = caps.Count(c => c.DpOk);
        outcome.NotNeutral = caps.Sum(c => c.NotNeutral); outcome.DeckMismatch = caps.Count(c => c.DeckMismatch); outcome.AutoChecked = caps.Count(c => c.AutoChecked);
        outcome.CleanDuels = caps.Sum(c => c.Rounds.Count(x => !x.Timeout && !x.Error));

        Say("");
        Say($"capsules: {n}   mean wins {F(mean, "F3")} ± {(double.IsNaN(se) ? (o.Career > 1 ? "n/a (one save)" : "n/a (one capsule)") : F(se, "F3"))}{seNote}   5-0 {F(five, "F1")}%   {data.Rules.OpenAt}-{R - data.Rules.OpenAt} or better {F(four, "F1")}% (opens the next level)");
        Say("wins     " + string.Join("  ", Enumerable.Range(0, R + 1).Select(w => $"{w}: {F(100.0 * caps.Count(c => c.Wins == w) / n, "F1")}%")));
        Say("round    predicted chance   realised win rate");
        for (int k = 1; k <= R; k++)
        {
            var rr = caps.SelectMany(c => c.Rounds).Where(x => x.Round == k).ToList();
            if (rr.Count == 0) continue;
            Say($"  {k}      {F(rr.Average(x => x.Chance), "F3")}              {F(rr.Average(x => x.Won ? 1.0 : 0.0), "F3")}   ({rr.Count} duels{(rr.Any(x => x.Gus) ? $", {rr.Count(x => x.Gus)} Gus" : "")})");
        }
        if (lvl.Gus)
        {
            var g = caps.SelectMany(c => c.Rounds).Where(x => x.Gus).ToList();
            Say(g.Count == 0 ? "Gus's round: Gus never sat (no pool met the rule)"
                : $"Gus's round ({g.Count} of {n} capsules): predicted {F(g.Average(x => x.Chance), "F3")}, realised {F(g.Average(x => x.Won ? 1.0 : 0.0), "F3")} (gus-floor {F(data.Rules.GusFloor, "F2")} on the rated decks)");
        }
        Say($"seat repeats inside a capsule: {outcome.SeatRepeats} (must be 0); Gus seated in rounds 1-{R - 1}: {outcome.GusEarly} (must be 0)");
        var prev = caps.Where(c => c.HasPrev).ToList();
        if (o.Career > 1)
            Say($"seats also met in the save's previous capsule of this box: {F(prev.Count == 0 ? 0 : 100 * prev.Average(c => c.RepeatShare), "F1")}% over {prev.Count} capsules (Level pass: 5.3% at 48 pools, window ±60, 20 in a row; target ≤ 6%); "
                + $"met in any earlier capsule of the save: {F(prev.Count == 0 ? 0 : 100 * prev.Average(c => c.RepeatAny), "F1")}%; distinct seats met in {o.Career} capsules: {F(caps.GroupBy(c => c.Run).Average(g => g.SelectMany(c => c.Seats).Distinct().Count()), "F1")} a save");
        else Say("seat repeats across capsules: not measured (--career 1: every run is a fresh save; use --career 20)");
        Say($"chance check (gap 0, rated decks) against CapsulePlay.Next's seat.Chance: {outcome.ChanceMismatch} mismatches of {outcome.ChanceChecked} rounds");
        int seatDp = CapsulePlay.Entry(data, o.Level), depositDp = CapsulePlay.Deposit(data, o.Level);
        Say($"capsules ended after exactly {R} results with Finished +1: {outcome.FinishedOk} of {n}; DP moved by exactly -seat {seatDp:N0} - deposit {depositDp:N0} + the table's round pay "
            + $"as each round landed, then the finish, the prizes and the deposit back at round 5 (capsule.round, capsule.finish, capsule.deposit.back, nothing else earned): {outcome.DpOk} of {n}");
        // The pay (JAK-153, CAPSULE-PAY-PROPOSAL R3's measure: net a sitting, all five rounds played; DP an hour at 70 and 50 minutes).
        {
            double payMean = caps.Average(c => (double)c.Pay), netMean = caps.Average(c => (double)c.Net);
            double netSe = n > 1 ? Math.Sqrt(caps.Sum(c => (c.Net - netMean) * (c.Net - netMean)) / (n - 1) / n) : double.NaN;
            Say($"pay a sitting: gross {F(payMean, "F0")} (round pay, finish, prizes), net {F(netMean, "+0;-0;0")} ± {(double.IsNaN(netSe) ? "n/a" : F(netSe, "F0"))} after the {seatDp:N0} seat "
                + $"(the {depositDp:N0} deposit back); {F(netMean * 60 / 70, "+0;-0;0")} DP an hour at 70 minutes, {F(netMean * 60 / 50, "+0;-0;0")} at 50; the most a sitting paid "
                + $"{caps.Max(c => c.Pay):N0} (pay-max {data.Rules.PayMax:N0})");
            if (o.Level == 0)
                Say($"the free seat (under {CapsulePlay.FreeBelow(data):N0} DP) on these records: it would pay {F(caps.Average(c => (double)(c.Net + c.FreeEdge)), "+0;-0;0")} a sitting, an edge of "
                    + $"{F(caps.Average(c => (double)c.FreeEdge), "F1")} DP a sitting over the paid seat (at most {caps.Max(c => c.FreeEdge)}; {caps.Count(c => c.FreeEdge > 0)} of {n} sittings, {caps.Count(c => c.FreeEdge > 0 && c.Wins == 0)} of them winless)");
            Say("pay by wins " + string.Join("  ", Enumerable.Range(0, R + 1).Where(w => caps.Any(c => c.Wins == w)).Select(w => $"{w}: {caps.Where(c => c.Wins == w).Average(c => (double)c.Pay):N0}")));
        }
        if (outcome.NotNeutral > 0) Say($"seat CPUs not at Skill {Capsules.Skill} with neutral knobs: {outcome.NotNeutral}");
        if (o.Duels)
        {
            int duels = caps.Sum(c => c.Duels), draws = caps.Sum(c => c.Draws), errors = caps.Sum(c => c.Errors), timeouts = caps.Sum(c => c.Timeouts), capsHit = caps.Sum(c => c.DrawCaps);
            double ms = caps.Sum(c => c.DuelMs);
            Say($"real duels: {duels} played ({draws} draws replayed{(capsHit > 0 ? $", {capsHit} rounds drawn {MaxReplays} times recorded as losses" : "")}), "
                + $"{errors} errors and {timeouts} timeouts (each recorded as a loss for the pilot); wall {wall:hh\\:mm\\:ss}, {F(duels / Math.Max(1e-9, wall.TotalHours), "F0")} duels an hour, "
                + $"mean {F(duels == 0 ? 0 : ms / duels / 1000, "F2")} s a duel");
            Say("  real duels are not guaranteed to repeat under load: the planner's combo search has a 900 ms real-time budget, so a busy machine can play other moves");
        }
        Say($"Auto-build equals the stored par deck: {outcome.AutoChecked - outcome.DeckMismatch} of {outcome.AutoChecked} "
            + (o.Duels ? "(every capsule: the duels play the Auto-build deck)" : $"(CapsulePlay.AutoBuild run for real on the first {Math.Min(o.Runs, AutoBuildSample)} runs; the rest play the stored par deck)")
            + "; every deck went through SetDeck and ToSeat");

        // ---- The reading ----
        if (o.Level < Predicted.Length)
        {
            var p = Predicted[o.Level];
            string measured = $"measured mean {F(mean, "F2")} / 5-0 {F(five, "F1")}% / {data.Rules.OpenAt}+ {F(four, "F1")}%";
            if (o.Gap == 0)
                Say($"Level pass (Elo sim, SD 100, rating error ±25), level {o.Level} Auto-build: mean {F(p.mean, "F2")} / 5-0 {F(p.five, "F1")}% / 4+ {F(p.four, "F0")}%; {measured}");
            else if (o.Gap == 100)
                Say($"Level pass, level {o.Level} Builder +100 Elo: mean {F(p.bMean, "F2")} / 5-0 {F(p.bFive, "F0")}%; {measured}");
            else Say($"Level pass has no row for gap {F(o.Gap, "+0;-0")} (it gives gap 0 and +100); {measured}");
            if (o.Level == 0 && o.Gap == 0)
                Say($"reading: level 0 mean {F(mean, "F2")} is {(mean >= BandLo && mean <= BandHi ? "INSIDE" : "OUTSIDE")} the {F(BandLo, "F1")}-{F(BandHi, "F1")} band a box must hit"
                    + (o.Duels ? " (real duels; the Level pass wants the model within ±0.3 of this)" : " (Elo model)") + (info.Fixture ? " -- FIXTURE numbers" : ""));
        }
        if (info.Fixture) Say(FixtureBanner);

        bool bad = outcome.SeatRepeats > 0 || outcome.GusEarly > 0 || outcome.ChanceMismatch > 0 || outcome.FinishedOk != n || outcome.DpOk != n || outcome.NotNeutral > 0
                   || outcome.DeckMismatch > 0;
        if (bad) Say("PROBLEM: an invariant above failed (seat repeats, Gus early, chance mismatch, an unfinished capsule, DP, the seat CPU's knobs, or Auto-build differing from the par deck)");
        outcome.Exit = bad ? 1 : 0;
        return outcome;
    }

    /// <summary>One save: <see cref="Options.Career"/> capsules in a row.</summary>
    private static CapsuleRow[] PlayRun(Env env, Capsules data, Options o, int r, object gate, Action<string> say)
    {
        var box = data.Box(o.Box)!;
        var vault = box.Vault;
        int R = data.Rules.Rounds;
        int entry = CapsulePlay.Entry(data, o.Level), deposit = data.Level(o.Level)?.Deposit ?? 0;
        var p = CapsuleCheck.NewSave(Hash.Mix((uint)o.Seed, (uint)r, 0x5A17u), Math.Max(20000, (entry + deposit + 100) * o.Career * 2));
        if (o.Sab("dp")) p.Dp = data.Rules.FreeBelow - 1;          // a free seat: the DP row must see it
        p.Capsule.LevelOpen = o.Level;
        var rng = new SeedRng(Hash.Mix((uint)o.Seed, (uint)r, 0x0C0Bu));
        var truth = new Dictionary<int, double>();
        var errRng = new SeedRng(Hash.Mix((uint)o.Seed, (uint)r, 0xE77u));
        foreach (var vp in vault.Pools.OrderBy(x => x.Index))
        {
            double u1 = 1.0 - errRng.NextDouble(), u2 = errRng.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
            truth[vp.Index] = o.RatingError ? vp.Elo + vp.Se * z : vp.Elo;
        }
        var list = new CapsuleRow[o.Career];
        List<int>? prevSeats = null;
        var everMet = new HashSet<int>();
        for (int k = 0; k < o.Career; k++)
        {
            var row = new CapsuleRow { Run = r, Index = k };
            var shelf = CapsulePlay.Shelf(p, data, o.Box, o.Level);
            if (shelf.Count == 0) throw new InvalidOperationException($"run {r} capsule {k}: an empty shelf");
            VaultPool PoolOf(int i) => vault.Pools.First(x => x.Index == i);
            var label = o.Pick switch
            {
                "best" => shelf.OrderByDescending(l => PoolOf(l.Pool).Elo).ThenBy(l => l.Pool).First(),
                "worst" => shelf.OrderBy(l => PoolOf(l.Pool).Elo).ThenBy(l => l.Pool).First(),
                _ => shelf[0],
            };
            int dpBefore = p.Dp, earnedBefore = p.DpEarned.Values.Sum(), finishedBefore = p.Capsule.Finished;
            int roundBefore = p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound), finishBefore = p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish);
            int backBefore = p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack), entrySpent = p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry), depSpent = p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit);
            var run = CapsulePlay.Start(p, data, o.Box, label.Pool, o.Level)
                      ?? throw new InvalidOperationException($"run {r} capsule {k}: Start refused pool {label.Pool}: {CapsulePlay.Blocked(p, data, o.Box, label.Pool, o.Level)}");
            row.Pool = run.Pool;
            int dpPaid = p.Dp;
            var me = PoolOf(run.Pool);
            var stored = me.Deck.Clone(); stored.Main.Sort(); stored.Extra.Sort();
            // The real deck path: every pack revealed, the deck through SetDeck (it must accept), then ToSeat. The duels and a
            // sample of the model's runs (the first AutoBuildSample) run the real Auto-build and compare it with the stored par deck;
            // the rest of the model plays the stored deck (the same list when the sample matches) for speed.
            while (run.Phase == CapsulePhase.Open) CapsulePlay.RevealPack(p.Capsule);
            if (run.Phase != CapsulePhase.Build) throw new InvalidOperationException($"run {r} capsule {k}: not at the build after the packs (phase {run.Phase})");
            var deck = stored;
            if (o.Duels || r < AutoBuildSample)
            {
                var built = CapsulePlay.AutoBuild(p.Capsule, env.Cards);
                var par = stored.Clone(); par.Main.Sort(); par.Extra.Sort();
                if (o.Sab("autobuild") && par.Main.Count > 0) par.Main.RemoveAt(par.Main.Count - 1);   // the break: a par deck one card short
                row.AutoChecked = true;
                row.DeckMismatch = !built.Main.SequenceEqual(par.Main) || !built.Extra.SequenceEqual(par.Extra);
                if (o.Duels) deck = built;
            }
            if (!CapsulePlay.SetDeck(p.Capsule, deck, env.Cards))
            {
                row.SetDeckRefused = true;
                throw new InvalidOperationException($"run {r} capsule {k}: SetDeck refused the {(deck == stored ? "stored par" : "Auto-build")} deck: {string.Join("; ", CapsulePlay.DeckProblems(p.Capsule, deck, env.Cards).Take(3))}");
            }
            CapsulePlay.ToSeat(p.Capsule);
            if (run.Phase != CapsulePhase.Seat || run.Deck == null) throw new InvalidOperationException($"run {r} capsule {k}: not at the seat after the deck (phase {run.Phase})");

            double edge = vault.SecondEdge;
            var toss = data.Level(o.Level)?.Toss ?? TossMode.Random;
            RatedDeck You(double elo) => new RatedDeck
            {
                Slug = me.Deck.Name, Elo = elo, Turns = me.Turns,
                FirstPct = o.Sab("chance") ? 50 : me.FirstPct, SecondPct = o.Sab("chance") ? 50 : me.SecondPct,
            };
            double Chance(RatedDeck you, RatedDeck them, int? first) =>
                first == null ? TossCall.P(you, them, TossMode.Random, edge) : first == 0 ? TossCall.PlayerFirst(you, them, edge) : TossCall.PlayerSecond(you, them, edge);

            int rounds = o.Sab("finish") ? R - 1 : R;
            for (int round = 1; round <= rounds && p.Capsule.Active == run; round++)
            {
                var seat = CapsulePlay.Next(p.Capsule, data, env.Roster);
                if (seat.Pool < 0) throw new InvalidOperationException($"run {r} capsule {k} round {round}: no seat");
                if (seat.Round != round) throw new InvalidOperationException($"run {r} capsule {k}: Next says round {seat.Round}, the sim is at {round}");
                int? first = CapsulePlay.FirstPlayer(p.Capsule, data);
                var them = PoolOf(seat.Pool);
                // The check: the rules' own inputs (your par, the seat's rated deck, gap 0) must give seat.Chance exactly.
                double rated = Chance(You(run.Par), them.AsRated, first);
                row.ChanceChecked++;
                if (Math.Abs(rated - seat.Chance) > 1e-12) row.ChanceMismatch++;
                if (first == null && toss != TossMode.Random || first != null && toss != TossMode.Cpu) row.ChanceMismatch++;
                // The model: true strengths (rated unless --rating-error) and the pilot's gap.
                var trueThem = them.AsRated; trueThem.Elo = truth[them.Index];
                double gap = o.Sab("gap") ? -o.Gap : o.Gap;
                double chance = Chance(You(truth[me.Index] + gap), trueThem, first);

                int seatRound = o.Sab("gus") ? round - 1 : round;
                if ((seat.IsGus || (run.GusPool != null && seat.Pool == run.GusPool)) && seatRound < R) row.GusEarly++;
                int sat = o.Sab("seats") && round == 2 ? row.Seats[0] : seat.Pool;   // the break records round 1's seat again
                if (row.Seats.Contains(sat)) row.SeatRepeats++;
                row.Seats.Add(sat);
                var opp = seat.Opponent;
                if (opp.Skill != Capsules.Skill || opp.Aggression != 0.5 || opp.Caution != 0.5 || opp.Patience != 0.5 || opp.Spending != 0.5) row.NotNeutral++;

                var rr = new RoundRow { Round = round, Pool = seat.Pool, Gus = seat.IsGus, Chance = chance, First = first };
                if (!o.Duels)
                {
                    rr.Won = rng.NextDouble() < chance;
                    CapsulePlay.BeginDuel(p.Capsule, data);
                    if (p.Capsule.Live == null) throw new InvalidOperationException($"run {r} capsule {k} round {round}: BeginDuel did nothing");
                    Record(p, data, rr.Won ? 0 : 1, r, k, round);
                }
                else
                {
                    for (int replay = 0; ; replay++)
                    {
                        CapsulePlay.BeginDuel(p.Capsule, data);
                        if (p.Capsule.Live == null) throw new InvalidOperationException($"run {r} capsule {k} round {round}: BeginDuel did nothing");
                        uint h = Hash.Mix(Hash.Mix((uint)o.Seed, (uint)r, (uint)(k * 16 + round)), (uint)replay, 0xD5EEu) & 0x3FFFFFFFu;
                        int duelSeed = h == 0 ? 1 : (int)h;
                        bool pilotFirst = first != null ? first == 0 : (Hash.Mix((uint)duelSeed, 0xC014u) & 1u) == 0;
                        var d = Duel(env, run.Deck!, seat.Deck, opp, pilotFirst, duelSeed, o.MaxPrompts, gate, say);
                        row.Duels++;
                        row.DuelMs += d.ms;
                        int winner;
                        if (d.error) { row.Errors++; rr.Error = true; winner = 1; }
                        else if (d.timeout) { row.Timeouts++; rr.Timeout = true; winner = 1; }
                        else if (d.winner == 2 && replay + 1 >= MaxReplays) { row.Draws++; row.DrawCaps++; winner = 1; }
                        else if (d.winner == 2) { row.Draws++; rr.Draws++; winner = 2; }
                        else winner = d.winner;
                        var res = Record(p, data, winner, r, k, round);
                        if (!res.Draw) { rr.Won = res.Won; break; }
                    }
                }
                // While the sitting runs, DP moves only by the table's round pay as each round lands (the harness's reading of R2).
                if (p.Capsule.Active == run && p.Dp != dpPaid + (run.Free ? 0 : CapsuleCheck.Table(data, o.Level, run.Results).Round)) row.DpMoved = true;
                row.Rounds.Add(rr);
            }
            row.Results = run.Results.Length;
            row.Wins = run.Wins;
            row.FinishedOk = p.Capsule.Active == null && run.Results.Length == R && p.Capsule.Finished == finishedBefore + 1;
            var table = CapsuleCheck.Table(data, o.Level, run.Results);
            row.Pay = table.Total;
            row.FreeEdge = CapsuleCheck.Table(data, o.Level, run.Results, free: true).Total - (table.Total - entry);
            row.Net = p.Dp - dpBefore;
            row.DpOk = !row.DpMoved && !run.Free && dpBefore - dpPaid == entry + deposit && p.Dp - dpBefore == table.Total - entry
                       && p.DpEarned.Values.Sum() - earnedBefore == table.Total + deposit
                       && p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - roundBefore == table.Round
                       && p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) - finishBefore == table.Bonus + table.Prizes
                       && p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - backBefore == deposit
                       && p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - entrySpent == entry && p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) - depSpent == deposit;
            if (p.Capsule.Active != null) CapsulePlay.Forfeit(p, data);   // a sabotaged capsule: leave it so the next can start
            if (prevSeats != null)
            {
                row.HasPrev = true;
                row.RepeatShare = row.Seats.Count == 0 ? 0 : (double)row.Seats.Count(prevSeats.Contains) / row.Seats.Count;
                row.RepeatAny = row.Seats.Count == 0 ? 0 : (double)row.Seats.Count(everMet.Contains) / row.Seats.Count;
            }
            everMet.UnionWith(row.Seats);
            prevSeats = row.Seats;
            list[k] = row;
        }
        return list;
    }

    private static CapsuleDuelResult Record(Profile p, Capsules data, int winner, int r, int k, int round)
    {
        var res = CapsulePlay.RecordDuel(p, data, winner, DuelEnd.Natural);
        if (!res.Recorded) throw new InvalidOperationException($"run {r} capsule {k} round {round}: RecordDuel matched no live duel (a sim bug)");
        return res;
    }

    /// <summary>One duel as the rater plays it: the pilot a neutral skilled CPU, the seat its capsule CPU, both with the planner and no playbook.</summary>
    private static (int winner, bool timeout, bool error, double ms) Duel(Env env, Deck mine, Deck theirs, Personality cpu, bool pilotFirst, int seed, int maxPrompts, object gate, Action<string> say)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var recipe = new DuelRecipe { Cards = env.Cards, Scripts = env.Scripts, Settings = new DuelSettings { Seed = (ulong)seed }, Deck0 = pilotFirst ? mine : theirs, Deck1 = pilotFirst ? theirs : mine };
            using var duel = recipe.Create();
            var context = new Ygo.Engine.AI.DuelContext(duel, env.Cards);
            var answers = new ResponseLog();
            int pilotSeat = pilotFirst ? 0 : 1;
            IDuelist Bot(int seat)
            {
                // The seat's CPU through the one seating rule (CapsulePlay.Opponent is at full strength already).
                var style = seat == pilotSeat ? new Personality { Id = "pilot", Name = "pilot", Skill = 1.0 } : cpu.AtFullStrength();
                var planner = new TurnPlanner(recipe, answers, style, () => null);
                return new SmartDuelist(style.Name, seed * 2 + seat, context, null, style, null, planner);
            }
            var runner = new DuelRunner(duel, Bot(0), Bot(1), answers);
            runner.MessageReceived += context.Observe;
            var result = runner.Run(maxPrompts);
            if (result.Winner == 2) return (2, false, false, sw.Elapsed.TotalMilliseconds);
            if (result.Winner is 0 or 1) return ((result.Winner == pilotSeat) ? 0 : 1, false, false, sw.Elapsed.TotalMilliseconds);
            return (1, true, false, sw.Elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            lock (gate) say($"  duel error (seed {seed}): {ex.GetType().Name}: {ex.Message}");
            return (1, false, true, sw.Elapsed.TotalMilliseconds);
        }
    }

    // ---- Self-test --------------------------------------------------------------------------------------------------

    /// <summary>Each name sabotages one input so its row fails.</summary>
    public static readonly string[] Breaks = { "repeat", "chance", "gap", "symmetric", "seats", "gus", "finish", "dp", "autobuild", "career-se", "args", "banner", "duels" };

    private static int SelfTest(string root, string[] args)
    {
        var broken = new HashSet<string>();
        for (int i = 2; i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
            else { Console.WriteLine($"--capsule-sim --self-test: unknown argument {args[i]}"); return 2; }
        var unknown = broken.Where(b => !Breaks.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown name {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 2; }
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0, rowNo = 0;
        void Check(string what, bool ok)
        {
            rowNo++;
            Console.WriteLine($"  {rowNo,2}. {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        if (broken.Count > 0) Console.WriteLine($"--capsule-sim --self-test with sabotaged inputs for: {string.Join(", ", broken)} (those rows must FAIL)");
        var timer = Stopwatch.StartNew();
        var scratch = Path.Combine(root, "build", "capsule-t5", "sim", $"selftest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(scratch);
        try
        {
            var env = Env.Load(root);
            var capsText = File.ReadAllText(Path.Combine(root, "campaign", Capsules.FileName));
            const string box = CapsuleCheck.FixtureBox;
            var mix = CapsuleVault.Boxes(capsText).First(b => b.id == box).mix;
            var fixture = FixtureText(env, box, mix);
            var (data, info, why) = LoadData(env, capsText, box, null, mix, fixture);
            if (data == null) { Check($"the fixture vault loads ({why})", false); return 1; }
            info.Fixture = true;
            void Quiet(string _) { }
            Options Opt(int level, int runs, double gap = 0, params string[] sab) =>
                new Options { Box = box, Level = level, Runs = runs, Gap = gap, Seed = 7, Threads = Environment.ProcessorCount, Sabotage = new HashSet<string>(sab) };
            string[] S(string name) => Br(name) ? new[] { name } : Array.Empty<string>();

            Console.WriteLine("\nthe Elo model on the fixture vault (c2002, made-up ratings)");
            // 1. Determinism.
            var a1 = Sim(env, data, info, Opt(2, 300), Quiet);
            var o2 = Opt(2, 300); if (Br("repeat")) o2.Seed = 8;
            var a2 = Sim(env, data, info, o2, Quiet);
            Check($"the same arguments give the same numbers twice (level 2, 300 runs: mean {F(a1.Mean, "F3")} and {F(a2.Mean, "F3")}, seats, picks and chances identical)",
                a1.Signature == a2.Signature && a1.Mean == a2.Mean && a1.Signature.Length > 0);
            var o4 = Opt(2, 300); o4.Threads = 1;
            var a4 = Sim(env, data, info, o4, Quiet);
            Check("one thread and all cores give the same numbers", a4.Signature == a1.Signature);

            // 2. The chance check, every level (toss random and cpu).
            int checkedAll = 0, mismatchAll = 0;
            for (int level = 0; level <= 4; level++)
            {
                var c = Sim(env, data, info, Opt(level, 200, 0, S("chance")), Quiet);
                checkedAll += c.ChanceChecked; mismatchAll += c.ChanceMismatch;
            }
            Check($"gap 0: the sim's chance equals CapsulePlay.Next's seat.Chance on every round, levels 0-4 ({mismatchAll} mismatches of {checkedAll} rounds)", mismatchAll == 0 && checkedAll == 5 * 200 * 5);

            // 3. The gap moves the mean monotonically.
            var gaps = new[] { -400.0, -200, 0, 200, 400 };
            var means = gaps.Select(g => Sim(env, data, info, Opt(1, 400, g, S("gap")), Quiet).Mean).ToList();
            bool mono = means.Zip(means.Skip(1), (x, y) => y > x).All(x => x);
            Check($"--gap -400/-200/0/+200/+400 at level 1: means {string.Join(" < ", means.Select(m => F(m, "F2")))}, rising and +400 above -400", mono && means[4] > means[0] + 1);

            // 4. A symmetric made-up vault, offsets zeroed: the mean is near 2.5.
            var sv = CapsuleVault.Parse(fixture, c => env.Cards.Get(c) != null);
            foreach (var vp in sv.Pools)
            {
                vp.Elo = 1500 + 4 * (2 * vp.Index - (sv.Pools.Count - 1));
                vp.HalfA = vp.HalfB = vp.Elo; vp.FirstPct = vp.SecondPct = 50; vp.Se = 20;
            }
            var symVault = sv.Write();
            var symCaps = string.Join("\n", capsText.Split('\n').Select(l =>
                !Br("symmetric") && l.StartsWith("rule:", StringComparison.Ordinal) && l.Contains("offset-start", StringComparison.Ordinal)
                    ? "rule: offset-start 0 | win-step 0 | loss-step 0 | offset-min -220 | offset-max 60" : l));
            var (symData, symInfo, symWhy) = LoadData(env, symCaps, box, null, mix, symVault);
            if (symData == null) Check($"the symmetric vault loads ({symWhy})", false);
            else
            {
                var sym = Sim(env, symData, symInfo, Opt(0, 2000), Quiet);
                Check($"a symmetric vault (48 pools 1312-1688 step 8, 50/50 splits) with offsets zeroed: mean {F(sym.Mean, "F3")} ± {F(sym.Se, "F3")} within 0.1 of 2.5 (offset {CapsulePlay.Offset(new CapsuleRun { Level = 0 }, symData)})",
                    Math.Abs(sym.Mean - 2.5) < 0.1);
            }

            // 5. Seats and Gus at a gus level.
            var g3 = Sim(env, data, info, Opt(3, 400, 0, S("seats").Concat(S("gus")).ToArray()), Quiet);
            Check($"level 3: no seat repeats inside a capsule ({g3.SeatRepeats}) over {g3.Capsules.Count} capsules", g3.SeatRepeats == 0);
            Check($"level 3: Gus never sits in rounds 1-4 ({g3.GusEarly}) and sits round 5 in {g3.GusSeen} of {g3.Capsules.Count}", g3.GusEarly == 0 && g3.GusSeen == g3.Capsules.Count);

            // 6. Five results, Finished +1; 7. DP.
            var f = Sim(env, data, info, Opt(0, 200, 0, S("finish")), Quiet);
            Check($"every capsule ends after exactly five results and Finished rises by one ({f.FinishedOk} of {f.Capsules.Count}; results {string.Join(",", f.Capsules.Select(c => c.Results).Distinct())})",
                f.FinishedOk == f.Capsules.Count && f.Capsules.All(c => c.Results == 5));
            var d = Sim(env, data, info, Opt(0, 200, 0, S("dp")), Quiet);
            Check($"DP moves by exactly -seat {CapsulePlay.Entry(data, 0)} - deposit {CapsulePlay.Deposit(data, 0)} + the table's pay (round pay as each lands; the finish, prizes and deposit at "
                  + $"round 5), each under its own capsule kind and nothing else ({d.DpOk} of {d.Capsules.Count}; mean net {F(d.Capsules.Average(c => (double)c.Net), "+0;-0;0")})", d.DpOk == d.Capsules.Count);
            var career = Sim(env, data, info, new Options { Box = box, Level = 0, Runs = 20, Career = 20, Seed = 7 }, Quiet);
            Check($"--career 20: 400 capsules on 20 saves, every one finished with DP right ({career.FinishedOk}, {career.DpOk}), no repeats inside a capsule ({career.SeatRepeats})",
                career.FinishedOk == 400 && career.DpOk == 400 && career.SeatRepeats == 0);

            // Auto-build on the model's sample.
            var ab = Sim(env, data, info, Opt(0, 30, 0, S("autobuild")), Quiet);
            Check($"the model runs CapsulePlay.AutoBuild on its first {AutoBuildSample} runs and it equals the stored par deck ({ab.AutoChecked - ab.DeckMismatch} of {ab.AutoChecked}; exit {ab.Exit}; every deck through SetDeck)",
                ab.AutoChecked == AutoBuildSample && ab.DeckMismatch == 0 && ab.Exit == 0);
            // Clustered se under --career.
            var cs = Sim(env, data, info, new Options { Box = box, Level = 0, Runs = 40, Career = Br("career-se") ? 1 : 10, Seed = 7 }, Quiet);
            var csMeans = cs.Capsules.GroupBy(c => c.Run).Select(g => g.Average(c => (double)c.Wins)).ToList();
            double csWant = Math.Sqrt(csMeans.Sum(m => (m - csMeans.Average()) * (m - csMeans.Average())) / (csMeans.Count - 1) / csMeans.Count);
            Check($"--career 10 --runs 40: the se ({F(cs.Se, "F4")}) is the per-save means' ({F(csWant, "F4")}), and the output says it is clustered",
                Math.Abs(cs.Se - csWant) < 1e-12 && cs.Lines.Any(l => l.Contains("clustered by save", StringComparison.Ordinal)));

            // 8. Bad arguments.
            var shortVault = Path.Combine(scratch, "short.txt");
            File.WriteAllText(shortVault, string.Join("\n", fixture.Split('\n').Where(l => !(l.StartsWith("elo ", StringComparison.Ordinal) && int.Parse(l.Substring(4, l.IndexOf(':') - 4), CultureInfo.InvariantCulture) >= 30))));
            var bad = new List<string[]>
            {
                new[] { "--capsule-sim" }, new[] { "--capsule-sim", "nosuchbox", "--level", "0" }, new[] { "--capsule-sim", box, "--level", "5" },
                new[] { "--capsule-sim", box, "--level", "-1" }, new[] { "--capsule-sim", box }, new[] { "--capsule-sim", box, "--level", "0", "--runs", "0" },
                new[] { "--capsule-sim", box, "--level", "0", "--bogus" }, new[] { "--capsule-sim", box, "--level", "0", "--gap", "x" },
                new[] { "--capsule-sim", box, "--level", "0", "--vault", Path.Combine(scratch, "missing.txt") },
                new[] { "--capsule-sim", box, "--level", "0", "--vault", shortVault, "--runs", "1" },
            };
            if (Br("args")) bad.Add(new[] { "--capsule-sim", box, "--level", "0", "--runs", "1" });
            var codes = bad.Select(x => Main(root, x, env, Quiet)).ToList();
            Check($"bad arguments and an unusable vault (30 usable pools) return 2 ({string.Join(" ", codes)})", codes.All(c => c == 2));
            var one = Main(root, new[] { "--capsule-sim", box, "--level", "0", "--runs", "1", "--threads", "1" }, env, Quiet);
            Check($"--runs 1 runs (exit {one})", one == 0);

            // 9. The fixture banner.
            var measured = Path.Combine(scratch, "measured.txt");
            File.WriteAllText(measured, string.Join("\n", fixture.Split('\n').Select(l =>
                !Br("banner") && l.StartsWith("rated: ", StringComparison.Ordinal) ? "rated: 2026-12-05 6768 duels skilled seed 1 fit bt-test core 11.0 scripts 0000000" : l)));
            var linesF = new List<string>(); var linesM = new List<string>();
            File.WriteAllText(Path.Combine(scratch, "fixture.txt"), fixture);
            int codeF = Main(root, new[] { "--capsule-sim", box, "--level", "0", "--runs", "20", "--vault", Path.Combine(scratch, "fixture.txt") }, env, linesF.Add);
            int codeM = Main(root, new[] { "--capsule-sim", box, "--level", "0", "--runs", "20", "--vault", measured }, env, linesM.Add);
            bool bannerF = linesF.Count(l => l == FixtureBanner) >= 2, bannerM = linesM.Any(l => l.Contains("FIXTURE", StringComparison.Ordinal));
            Check($"the fixture banner is printed (top and beside the result) for a vault rated \"fit fixture\" ({bannerF}, exit {codeF}) and not for one rated as measured ({!bannerM}, exit {codeM})",
                bannerF && !bannerM && codeF == 0 && codeM == 0);

            // 10. One real capsule.
            Console.WriteLine("\none capsule of real duels on the fixture vault");
            var od = new Options { Box = box, Level = 0, Runs = 1, Seed = 7, Threads = 1, Duels = true };
            if (Br("duels")) od.MaxPrompts = 1;
            var du = Sim(env, data, info, od, Quiet);
            var cap = du.Capsules.FirstOrDefault();
            Check($"one --duels capsule finishes with five results ({cap?.Results} results, {cap?.Wins} wins, {cap?.Duels} duels, {cap?.Draws} draws, {cap?.Errors} errors, {cap?.Timeouts} timeouts, "
                  + $"{du.CleanDuels} rounds ended cleanly, Auto-build {(cap?.DeckMismatch == false ? "equals" : "differs from")} the stored deck, seat CPUs neutral: {du.NotNeutral == 0})",
                cap != null && cap.Results == 5 && du.FinishedOk == 1 && du.CleanDuels > 0 && cap.Errors == 0 && cap.AutoChecked && !cap.DeckMismatch && !cap.SetDeckRefused && du.NotNeutral == 0);
        }
        catch (Exception e) { Check($"the self-test ran to the end (threw {e.GetType().Name}: {e.Message})", false); }
        finally { try { Directory.Delete(scratch, recursive: true); } catch { } }

        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:F1} s)");
        int total = passed + failures;
        Console.WriteLine(failures == 0 ? $"\nCapsule sim self-test: all {total} checks passed." : $"\nCapsule sim self-test: {failures} of {total} checks FAILED");
        return failures == 0 ? 0 : 1;
    }
}
