using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// `--pilot-pack [--audition &lt;dir&gt;] [--no-c]` (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 1.2, 5): the blind,
/// level-matched listening set. Everything that holds C, or says which code is which source, is written only in the
/// audition folder: the coded files, the sheets, the key, the extras and the check files. build/audio-pilot/ gets the
/// named A and B1 renders, copies of the sheets (codes only) and pack-report.txt (codes, loudness, true peak, length).
/// </summary>
public static partial class AudioPilot
{
    internal sealed record Entry(int Piece, string Source, string SourceFile, Stereo Raw, double Fade);

    internal sealed class PackFile
    {
        public Entry Entry = null!;
        public Matched M = null!;
        public string[] Codes = new string[2];        // session 1, session 2
        public int[] Positions = new int[2];
        // Per session: each written file measured on its own (their bytes differ by the per-code dither).
        public double[] FinalLufs = new double[2], FinalTp = new double[2];
        public double Seconds;
        public (double lufs, double peakDb)?[] Ffmpeg = new (double, double)?[2];
        public string[] Sha = new string[2];
        public bool Ok => Enumerable.Range(0, 2).All(s => Math.Abs(FinalLufs[s] - TargetLufs) <= ToleranceLu && FinalTp[s] <= CeilingDbtp);
    }

    private static readonly string[] PieceTitles =
    {
        "",
        "Piece 1: the shop in the morning",
        "Piece 2: an everyday duel (the music changes once, about 40 s in: someone's strongest card came out)",
        "Piece 3: a whole visit: shop, versus screen, a duel (strong card, low LP, a winning attack), the last hit,\n         results, back to the map",
    };

    public static int Pack(string[] args)
    {
        string root = FindRoot();
        string audition;
        try { audition = AuditionFolder(root, Arg(args, "--audition")); }
        catch (InvalidOperationException e) { Console.WriteLine($"pilot-pack: refused: {e.Message}"); return 1; }
        return PackInto(root, audition, Path.Combine(root, "build", "audio-pilot"), args.Contains("--no-c"), Console.Out, renders: true);
    }

    private static string NewCode(HashSet<string> taken)
    {
        if (taken.Count >= 9000) throw new InvalidOperationException("out of codes");
        while (true)
        {
            string code = "p-" + RandomNumberGenerator.GetInt32(10000).ToString("D4");
            if (taken.Add(code)) return code;
        }
    }

    private static int[] Shuffle(int n)
    {
        var a = Enumerable.Range(0, n).ToArray();
        for (int i = n - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }

    /// <summary>A random order with no item where it was (for n of 2 or more).</summary>
    private static int[] Derangement(int[] before)
    {
        int n = before.Length;
        if (n < 2) return (int[])before.Clone();
        while (true)
        {
            var order = Shuffle(n).Select(i => before[i]).ToArray();
            if (Enumerable.Range(0, n).All(i => order[i] != before[i])) return order;
        }
    }

    internal static int PackInto(string root, string audition, string buildDir, bool noC, TextWriter log, bool renders, string? scriptPath = null)
    {
        var started = DateTime.UtcNow;
        var stamp = new DateTime(started.Year, started.Month, started.Day, started.Hour, started.Minute, started.Second, DateTimeKind.Utc);
        if (IsUnder(audition, root) || (!Broken("guard") && GitTopLevel(audition) != null))
        {
            log.WriteLine($"pilot-pack: refused: {audition} is inside a repository");
            return 1;
        }
        string pilot = Path.Combine(audition, "pilot");
        foreach (var d in new[] { Path.Combine(audition, "masters", "pilot-c"), Path.Combine(pilot, "check"), Path.Combine(pilot, "session-1"),
                     Path.Combine(pilot, "session-2"), Path.Combine(pilot, "extras"), Path.Combine(audition, "work"), Path.Combine(buildDir, "sheets") })
            Directory.CreateDirectory(d);
        // The mutant (--break keyloss): the old behaviour, the previous pack deleted before any input is checked.
        if (Broken("keyloss"))
        {
            foreach (var s in new[] { "session-1", "session-2" })
                foreach (var f in Directory.GetFiles(Path.Combine(pilot, s)).Where(f => Regex.IsMatch(Path.GetFileName(f), @"^p-\d{4}\.wav$") || Path.GetFileName(f) == "SHEET.txt"))
                    File.Delete(f);
            File.Delete(Path.Combine(pilot, "KEY-open-after-session-2.txt"));
        }

        // ---- The owner's files ----
        CSources c;
        try { c = noC ? new CSources() : LoadC(audition); }
        catch (InvalidOperationException e) { log.WriteLine($"pilot-pack: FAIL {e.Message}"); return 1; }
        string cNote = noC ? "built with --no-c: A and B1 only"
            : !c.Any ? $"no C files in {Path.Combine(audition, "masters", "pilot-c")}: A and B1 only"
            : "C files: " + string.Join("; ", c.Notes);
        log.WriteLine($"pilot-pack: {cNote}");

        // ---- The pieces, raw ----
        List<Cue> script;
        try { script = ParseScript(File.ReadAllText(scriptPath ?? ScriptPath(root))); }
        catch (FormatException e) { log.WriteLine($"pilot-pack: FAIL {e.Message}"); return 1; }
        var entries = new List<Entry>();
        var homeB1 = HomeB1();
        var tableB1 = TableB1();
        entries.Add(new Entry(1, "A", "menu, looped", HomeA(), FadeSeconds));
        entries.Add(new Entry(1, "B1", "home.morning (intro, loop, loop again)", homeB1.audio, FadeSeconds));
        if (c.Home != null) entries.Add(new Entry(1, "C", "masters/pilot-c/" + c.HomeFile + (c.HomeLoops ? ", looped" : ", once"), FromC(c.Home, c.HomeLoops), FadeSeconds));
        entries.Add(new Entry(2, "A", "duel theme, bed+drums, lead from 40 s", TableA(), FadeSeconds));
        entries.Add(new Entry(2, "B1", $"table (intro, A, B; lead from {F(tableB1.lead - LeadInSeconds, "F1")} s)", tableB1.audio, FadeSeconds));
        if (c.Table != null) entries.Add(new Entry(2, "C", "masters/pilot-c/" + c.TableFile + ", as given", FromC(c.Table, false), FadeSeconds));
        var sets = new List<string> { "A", "B1" };
        if (c.Home != null) sets.Add("CB1");
        if (c.Home != null && c.Table != null) sets.Add("C");
        var sequences = Sequences(script, sets, c);
        foreach (var set in sets)
        {
            var r = sequences[set];
            string file = set switch { "A" => "today's behaviour", "B1" => "home.morning + table", "CB1" => $"{c.HomeFile} + table", _ => $"{c.HomeFile} + {c.TableFile}" + (c.Win != null ? $" + {c.WinFile}" : "") };
            entries.Add(new Entry(3, set, "sequence: " + file, Sum(r.Music, r.Effects), r.FadeSeconds));
        }

        // ---- Level matching ----
        var files = entries.Select(e => new PackFile { Entry = e }).ToList();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
            f => f.M = LevelMatch(f.Entry.Raw, f.Entry.Fade));

        // ---- Codes and orders ----
        var taken = new HashSet<string>();
        foreach (var f in files) { f.Codes[0] = NewCode(taken); f.Codes[1] = NewCode(taken); }
        var order1 = new Dictionary<int, int[]>();
        var order2 = new Dictionary<int, int[]>();
        foreach (var piece in new[] { 1, 2, 3 })
        {
            var idx = files.Select((f, i) => (f, i)).Where(x => x.f.Entry.Piece == piece).Select(x => x.i).ToArray();
            order1[piece] = Shuffle(idx.Length).Select(i => idx[i]).ToArray();
            order2[piece] = Derangement(order1[piece]);
            for (int p = 0; p < idx.Length; p++) { files[order1[piece][p]].Positions[0] = p + 1; files[order2[piece][p]].Positions[1] = p + 1; }
        }

        // ---- Every input is checked and every file built: only now does the previous pack move aside ----
        // A rebuild makes all new codes. The previous coded files, sheets, key and c-report go to pilot/.old/<UTC stamp>/,
        // never deleted: after session 1 that key is the only record of what was heard.
        string? archived = Archive(pilot, started);
        if (archived != null) log.WriteLine($"pilot-pack: the previous pack is kept in {archived}");

        // ---- The coded files: each session written in a fresh random order (so inode and "date added" order say
        // nothing), each file dithered from its own code (so no two share their bytes) ----
        var written = new List<string>();
        for (int s = 0; s < 2; s++)
        {
            var order = Broken("order") ? Enumerable.Range(0, files.Count).ToArray() : Shuffle(files.Count);
            foreach (var i in order)
            {
                var f = files[i];
                string path = Path.Combine(pilot, $"session-{s + 1}", f.Codes[s] + ".wav");
                WavFile.Write(path, f.M.Audio, ditherSeed: Broken("samebytes") ? null : Seed(f.Codes[s]));
                written.Add(path);
            }
        }
        Parallel.ForEach(files.SelectMany(f => new[] { (f, s: 0), (f, s: 1) }), x =>
        {
            var (f, s) = x;
            string path = Path.Combine(pilot, $"session-{s + 1}", f.Codes[s] + ".wav");
            var back = WavFile.Read(path, out _);
            f.FinalLufs[s] = AudioMeter.Integrated(back, Rate);
            f.FinalTp[s] = AudioMeter.TruePeakDb(back, Rate);
            f.Seconds = back.Length / (double)Rate;
            f.Ffmpeg[s] = AudioMeter.Ffmpeg(path);
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var stream = File.OpenRead(path);
            f.Sha[s] = Convert.ToHexString(sha.ComputeHash(stream));
        });

        // ---- Sheets and the key ----
        string Sheet(int session)
        {
            var lines = new List<string>
            {
                $"Duel Circuit listening pilot, session {session} (date: ____)",
                "Play the files in this order, at the volume you set with check/pink-23.wav. Don't skip ahead: let each one play",
                "to the end at least once (one full loop) before you answer.",
            };
            if (!c.Any) lines.Add("(This set has no files from outside the game yet: it is for checking the pack, not for the real sessions.)");
            foreach (var piece in session == 1 ? new[] { 1, 2, 3 } : new[] { 3, 2, 1 })
            {
                var order = (session == 1 ? order1 : order2)[piece].Select(i => files[i].Codes[session - 1]).ToList();
                lines.Add("");
                lines.Add(PieceTitles[piece]);
                lines.Add($"  Files: {string.Join(", ", order)}");
                lines.Add($"  1. Which do you prefer? Rank the codes, best first: {string.Join("  ", order.Select(_ => "____"))}");
                lines.Add($"  2. Could you stand an hour of it?  {string.Join("   ", order.Select(x => $"{x} yes/maybe/no"))}");
                lines.Add($"  3. Does it sound like the same game as the rest you've heard today?  {string.Join("   ", order.Select(x => $"{x} yes/no"))}");
                if (piece == 3) lines.Add("  (question 3 matters most here)");
            }
            lines.Add("");
            lines.Add("Notes (anything: speakers or headphones, what you liked, what grated): ______________________");
            return string.Join("\n", lines) + "\n";
        }
        for (int s = 1; s <= 2; s++)
        {
            var text = Sheet(s);
            var sheetPath = Path.Combine(pilot, $"session-{s}", "SHEET.txt");
            File.WriteAllText(sheetPath, text);
            written.Add(sheetPath);
            File.WriteAllText(Path.Combine(buildDir, "sheets", $"session-{s}.txt"), text);
        }
        var key = new List<string>
        {
            "# The key to the listening pilot. Open after session 2. Written by --pilot-pack; never copied into a repository.",
            $"# Built {stamp:yyyy-MM-dd HH:mm:ss} UTC. {cNote}.",
            "# code  session  position  piece  source  gain dB  before LUFS / dBTP  after LUFS / dBTP (as written)  limiter dB  rounds  threshold  ffmpeg LUFS / dBTP  source file",
        };
        foreach (var f in files.SelectMany(f => new[] { (f, s: 0), (f, s: 1) }).OrderBy(x => x.s).ThenBy(x => x.f.Entry.Piece).ThenBy(x => x.f.Positions[x.s]))
            key.Add($"{f.f.Codes[f.s]}  {f.s + 1}  {f.f.Positions[f.s]}  {f.f.Entry.Piece}  {f.f.Entry.Source,-3}  {F(f.f.M.GainDb, "+0.00;-0.00")}  {F(f.f.M.BeforeLufs, "F2")} / {F(f.f.M.BeforeTp, "F2")}  {F(f.f.FinalLufs[f.s], "F2")} / {F(f.f.FinalTp[f.s], "F2")}  {F(f.f.M.LimiterDb, "F2")}{(f.f.M.LimiterDb > 2 ? " (over 2 dB: warn)" : "")}  {f.f.M.Rounds}  {F(f.f.M.Threshold, "F3")}  {(f.f.Ffmpeg[f.s] is { } ff ? $"ffmpeg {F(ff.lufs, "F1")} / {F(ff.peakDb, "F1")}" : "ffmpeg -")}  {f.f.Entry.SourceFile}");
        var keyPath = Path.Combine(pilot, "KEY-open-after-session-2.txt");
        File.WriteAllText(keyPath, string.Join("\n", key) + "\n");

        // ---- Extras and the check files (no codes) ----
        var extras = Extras();
        var named = new List<(string path, Matched m)>();
        foreach (var (name, raw, fade, folder) in extras.Concat(CheckFiles()))
        {
            var m = name.StartsWith("pink") || name.StartsWith("channels") || name.StartsWith("loop") ? Plain(raw) : LevelMatch(raw, fade);
            string path = Path.Combine(pilot, folder, name + ".wav");
            WavFile.Write(path, m.Audio);
            named.Add((path, m));
        }

        foreach (var p in written) { File.SetCreationTimeUtc(p, stamp); File.SetLastWriteTimeUtc(p, stamp); }

        // ---- The report (codes only) ----
        var failures = files.Where(f => !f.Ok).ToList();
        var lengthProblems = files.GroupBy(f => f.Entry.Piece).Where(g => g.Select(f => f.M.Audio.Length).Distinct().Count() > 1).Select(g => g.Key).ToList();
        string? ffmpeg = AudioMeter.FfmpegPath();
        var all = files.SelectMany(f => new[] { (f, s: 0), (f, s: 1) }).ToList();
        bool FfOk((PackFile f, int s) x) => x.f.Ffmpeg[x.s] is not { } y || (Math.Abs(y.lufs - x.f.FinalLufs[x.s]) <= 0.3 && Math.Abs(y.peakDb - x.f.FinalTp[x.s]) <= 0.3);
        // Per code only what every file of a piece shares (pass or fail, the piece's length): a figure per code would
        // pair a session-1 code with its session-2 twin. The figures are ranges over all files; each file's are in the key.
        var report = new List<string>
        {
            "# Duel Circuit listening pilot: pack report (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 5). Codes only: no",
            "# sources, no gains, and no per-code figures (they would pair the two sessions' codes); the key, in the audition",
            "# folder, has every file's numbers.",
            $"# Built {stamp:yyyy-MM-dd HH:mm:ss} UTC. Target {F(TargetLufs)} LUFS ±{F(ToleranceLu)}, true peak at most {F(CeilingDbtp)} dBTP, measured on each file as written (16-bit, dithered per code).",
            $"# Cross-check: {(ffmpeg == null ? "ffmpeg not found: a note, not a failure" : "ffmpeg ebur128 (" + ffmpeg + ")")}.",
            $"# {(c.Any ? $"{(c.Home != null ? 1 : 0) + (c.Table != null ? 1 : 0) + (c.Win != null ? 1 : 0)} outside files used" : cNote)}.",
            "",
            "code    session  piece  seconds",
        };
        foreach (var (f, s) in all.OrderBy(x => x.f.Codes[x.s], StringComparer.Ordinal))
        {
            if (Broken("reportfigures"))
                report.Add($"{f.Codes[s]}  {s + 1,-7}  {f.Entry.Piece,-5}  {F(f.FinalLufs[s], "F2")} LUFS {F(f.FinalTp[s], "F2")} dBTP  {F(f.Seconds, "F1"),-7}");
            else
                report.Add($"{f.Codes[s]}  {s + 1,-7}  {f.Entry.Piece,-5}  {F(f.Seconds, "F1")}");
        }
        // Counts only: a pass, fail or "differs" beside a code would mark both codes of one file.
        int ffDiffer = all.Count(x => !FfOk(x));
        report.Add("");
        report.Add(failures.Count == 0
            ? $"Levels: all {all.Count} coded files within ±{F(ToleranceLu)} LU of {F(TargetLufs)} and at most {F(CeilingDbtp)} dBTP: "
              + $"{F(all.Min(x => x.f.FinalLufs[x.s]), "F2")} to {F(all.Max(x => x.f.FinalLufs[x.s]), "F2")} LUFS, true peak {F(all.Min(x => x.f.FinalTp[x.s]), "F1")} to {F(all.Max(x => x.f.FinalTp[x.s]), "F1")} dBTP over all files."
            : $"Levels: FAIL {failures.Count * 2} of {all.Count} coded files (which ones, and their figures, are in the key).");
        report.Add(lengthProblems.Count == 0 ? "Lengths: every file of a piece the same length." : $"Lengths: FAIL pieces {string.Join(", ", lengthProblems)} have files of different lengths");
        int limited = files.Count(f => f.M.LimiterDb > 2);
        report.Add($"Limiter: {limited} of {files.Count} files had over 2 dB of gain reduction{(limited > 0 ? " (warn; which ones is in the key)" : "")}.");
        report.Add($"Bytes: {all.Select(x => x.f.Sha[x.s]).Distinct().Count()} different SHA-256 over {all.Count} coded files.");
        report.Add(ffmpeg == null ? "ffmpeg: not found, not cross-checked." : ffDiffer == 0 ? "ffmpeg: every file within 0.3 LU and 0.3 dB of this tool's meter." : $"ffmpeg: warn {ffDiffer} of {all.Count} files differ from this tool's meter by over 0.3 (which ones is in the key).");
        report.Add("");
        report.Add("Extras and check files (named, in the audition folder's pilot/extras and pilot/check; no codes):");
        foreach (var (path, m) in named)
            report.Add($"  {Path.GetRelativePath(pilot, path)}: {F(m.AfterLufs, "F2")} LUFS, {F(m.AfterTp, "F2")} dBTP, {F(m.Audio.Length / (double)Rate, "F1")} s{(m.Ok ? "" : " (" + m.Why + ")")}");
        report.Add("");
        report.Add("What each sequence does at each event (plan 4.3). Set A is today's behaviour read from the code (Sounds.cs,");
        report.Add("DuelController.UpdateMusic), not run in the game:");
        foreach (var set in sets.Where(s => s is "A" or "B1"))
        {
            report.Add($"  set {set}:");
            report.AddRange(sequences[set].Trace.Select(t => "    " + t));
        }
        var reportPath = Path.Combine(buildDir, "pack-report.txt");
        File.WriteAllText(reportPath, string.Join("\n", report) + "\n");

        // ---- Named renders of A and B1 (no C); the sequences, unlimited, peak over 0 dBFS, so they are float ----
        if (renders)
        {
            string a = Path.Combine(buildDir, "renders", "a"), b = Path.Combine(buildDir, "renders", "b1");
            WavFile.Write(Path.Combine(a, "home.wav"), HomeA());
            WavFile.Write(Path.Combine(a, "table.wav"), TableA());
            WavFile.Write(Path.Combine(a, "sequence.wav"), WithFade(Sum(sequences["A"].Music, sequences["A"].Effects), sequences["A"].FadeSeconds), bits: 32);
            WavFile.Write(Path.Combine(b, "home.wav"), homeB1.audio);
            WavFile.Write(Path.Combine(b, "table.wav"), tableB1.audio);
            WavFile.Write(Path.Combine(b, "sequence.wav"), WithFade(Sum(sequences["B1"].Music, sequences["B1"].Effects), sequences["B1"].FadeSeconds), bits: 32);
            RenderScore("home.morning", b, 0, stems: true, only: null, bars: 0);
            RenderScore("table", b, 0, stems: true, only: null, bars: 0);
        }
        EmptyWork(audition);

        // ---- The pack checks itself ----
        var blind = Blindness(root, audition, buildDir);
        foreach (var f in failures) log.WriteLine($"pilot-pack: FAIL a file of piece {f.Entry.Piece} (its codes are in the key): {F(f.FinalLufs[0], "F2")} LUFS, {F(f.FinalTp[0], "F2")} dBTP{(f.M.Why.Length > 0 ? " (" + f.M.Why + ")" : "")}");
        foreach (var p in lengthProblems) log.WriteLine($"pilot-pack: FAIL piece {p}: files of different lengths");
        foreach (var p in blind) log.WriteLine($"pilot-pack: FAIL blindness: {p}");
        if (ffDiffer > 0) log.WriteLine($"pilot-pack: warn {ffDiffer} files differ from ffmpeg by over 0.3 (see the key)");
        log.WriteLine($"pilot-pack: {files.Count} files x 2 sessions in {pilot}; key {keyPath}; report {reportPath}; {(DateTime.UtcNow - started).TotalSeconds:F0} s");
        bool ok = failures.Count == 0 && lengthProblems.Count == 0 && blind.Count == 0;
        log.WriteLine(ok ? "pilot-pack: ok" : "pilot-pack: FAIL");
        return ok ? 0 : 1;
    }

    /// <summary>The dither seed of a code (FNV-1a 32-bit of its text: never string.GetHashCode, which changes per process).</summary>
    internal static uint Seed(string code)
    {
        uint h = 2166136261;
        foreach (char ch in code) { h ^= ch; h *= 16777619; }
        return h;
    }

    /// <summary>Moves the previous pack (coded files, sheets, key, c-report) to pilot/.old/&lt;UTC stamp&gt;/, keeping its
    /// layout. Returns that folder, or null when there was nothing to move. Never deletes.</summary>
    internal static string? Archive(string pilot, DateTime when)
    {
        var moves = new List<(string from, string rel)>();
        foreach (var s in new[] { "session-1", "session-2" })
        {
            string dir = Path.Combine(pilot, s);
            if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.GetFiles(dir).Where(f => Regex.IsMatch(Path.GetFileName(f), @"^p-\d{4}\.wav$") || Path.GetFileName(f) == "SHEET.txt"))
                moves.Add((f, Path.Combine(s, Path.GetFileName(f))));
        }
        foreach (var name in new[] { "KEY-open-after-session-2.txt", "c-report.txt" })
            if (File.Exists(Path.Combine(pilot, name))) moves.Add((Path.Combine(pilot, name), name));
        if (moves.Count == 0) return null;
        string target = Path.Combine(pilot, ".old", when.ToString("yyyyMMdd'T'HHmmss'Z'"));
        for (int n = 2; Directory.Exists(target); n++) target = Path.Combine(pilot, ".old", when.ToString("yyyyMMdd'T'HHmmss'Z'") + "-" + n);
        foreach (var (from, rel) in moves)
        {
            string to = Path.Combine(target, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(from, to);
        }
        return target;
    }

    /// <summary>A named file at its own level (the check files), with the numbers filled in.</summary>
    private static Matched Plain(Stereo s)
    {
        double l = AudioMeter.Integrated(s, Rate), tp = AudioMeter.TruePeakDb(s, Rate);
        return new Matched(s, 0, l, tp, l, tp, 0, 0, true, "");
    }

    /// <summary>The extras (after session 2): the colour appendix and the four 16-bar sketches.</summary>
    private static List<(string name, Stereo raw, double fade, string folder)> Extras()
    {
        var list = new List<(string, Stereo, double, string)>();
        Stereo Lead(Stereo s)
        {
            var o = new Stereo(s.Length + Samples(LeadInSeconds));
            o.Add(s, Samples(LeadInSeconds));
            return o;
        }
        Stereo Bars(Stereo s, int bar, params (int from, int count)[] spans)
        {
            var parts = spans.Select(sp => new Stereo(s.L.AsSpan(sp.from * bar, Math.Min(sp.count * bar, Math.Max(0, s.Length - sp.from * bar))).ToArray(),
                s.R.AsSpan(sp.from * bar, Math.Min(sp.count * bar, Math.Max(0, s.Length - sp.from * bar))).ToArray())).ToList();
            return Join(parts, 0);
        }
        var colours = B1("colours");
        var sections = colours.Score.Sections.Where(s => colours.Sections.ContainsKey(s.Name)).Select(s => SectionMix(colours, s.Name)).ToList();
        list.Add(("colours", Lead(Join(sections, Rate)), 1.0, "extras"));
        var h1 = B1("home.morning");
        list.Add(("sketch-h1", Lead(Bars(LoopMix(h1, h1.Score.Everyday), h1.BarSamples, (0, 16))), 1.0, "extras"));
        var h2 = B1("home.morning.h2");
        list.Add(("sketch-h2", Lead(Bars(LoopMix(h2, h2.Score.Everyday), h2.BarSamples, (0, 16))), 1.0, "extras"));
        var t1 = B1("table");
        int bStart = t1.LoopMap.FirstOrDefault(x => x.section == "B").bar;
        list.Add(("sketch-t1", Lead(Bars(LoopMix(t1, "bed", "drums", "lead"), t1.BarSamples, (0, 8), (bStart, 8))), 1.0, "extras"));
        var t2 = B1("table.t2");
        list.Add(("sketch-t2", Lead(Bars(LoopMix(t2, "bed", "drums", "lead"), t2.BarSamples, (0, 16))), 1.0, "extras"));
        return list;
    }

    /// <summary>The first five minutes (plan 9.3): no A, B1 or C music in any of them.</summary>
    internal static List<(string name, Stereo raw, double fade, string folder)> CheckFiles()
    {
        var list = new List<(string, Stereo, double, string)>();
        // 1. A soft tone left, then right, then both (440 Hz at -20 dBFS, 2 s each, 20 ms fades, 0.5 s apart).
        int tone = 2 * Rate, gap = Rate / 2, edge = Samples(0.02);
        var ch = new Stereo(Samples(0.5) + 3 * tone + 2 * gap + Samples(0.5));
        for (int k = 0; k < 3; k++)
        {
            int at = Samples(0.5) + k * (tone + gap);
            for (int i = 0; i < tone; i++)
            {
                double env = Math.Min(1, Math.Min(i, tone - 1 - i) / (double)edge);
                float x = (float)(0.1 * env * Math.Sin(2 * Math.PI * 440 * i / Rate));
                if (k != 1) ch.L[at + i] = x;
                if (k != 0) ch.R[at + i] = x;
            }
        }
        list.Add(("channels", ch, 0, "check"));
        // 2. Pink noise at -23 LUFS, 20 s, the same in both ears (Paul Kellet's filter on seeded white noise).
        var rng = new Random(23);
        var pink = new float[20 * Rate];
        double b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0;
        for (int i = 0; i < pink.Length; i++)
        {
            double w = rng.NextDouble() * 2 - 1;
            b0 = 0.99886 * b0 + w * 0.0555179; b1 = 0.99332 * b1 + w * 0.0750759; b2 = 0.96900 * b2 + w * 0.1538520;
            b3 = 0.86650 * b3 + w * 0.3104856; b4 = 0.55000 * b4 + w * 0.5329522; b5 = -0.7616 * b5 - w * 0.0168980;
            pink[i] = (float)((b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362) * 0.11);
            b6 = w * 0.115926;
            double env = Math.Min(1, Math.Min(i, pink.Length - 1 - i) / (double)Samples(0.05));
            pink[i] *= (float)env;
        }
        var pinkS = Stereo.FromMono(pink);
        double lufs = AudioMeter.Integrated(pinkS, Rate);
        var pinkOut = new Stereo(pink.Length);
        pinkOut.Add(pinkS, 0, Db(TargetLufs - lufs));
        list.Add(("pink-23", pinkOut, 0, "check"));
        // 3. A pad crossing a seam four times, clean, then with a click at each seam.
        var loop = PadLoop();
        list.Add(("loop-clean", Repeat(loop, 5), 0, "check"));
        var clicky = new Stereo((float[])loop.L.Clone(), (float[])loop.R.Clone());
        clicky.L[^1] = 0.5f;
        clicky.R[^1] = 0.5f;
        list.Add(("loop-click", Repeat(clicky, 5), 0, "check"));
        return list;
    }

    /// <summary>A 3 s pad (an A minor triad of sines, each a whole number of cycles in the loop, so it wraps cleanly),
    /// with a slow swell that wraps too (loudest at the seam, so its two sides match).</summary>
    internal static Stereo PadLoop()
    {
        int n = 3 * Rate;
        var s = new Stereo(n);
        foreach (var (cycles, pan) in new[] { (660, -0.3), (785, 0.0), (990, 0.3) })   // 220, 261.7, 330 Hz
            for (int i = 0; i < n; i++)
            {
                double ph = 2 * Math.PI * cycles * i / n, swell = 0.75 + 0.25 * Math.Cos(2 * Math.PI * i / n);
                float x = (float)(0.06 * swell * Math.Cos(ph));   // cosines: the seam sits on a crest, where the wave is flattest
                s.L[i] += (float)(x * Math.Cos((pan + 1) * Math.PI / 4));
                s.R[i] += (float)(x * Math.Sin((pan + 1) * Math.PI / 4));
            }
        return s;
    }

    private static Stereo Repeat(Stereo s, int times)
    {
        var o = new Stereo(s.Length * times);
        for (int k = 0; k < times; k++) o.Add(s, k * s.Length);
        return o;
    }

    /// <summary>
    /// The pack's blindness, checked from the files alone: in each session folder only p-NNNN.wav files and SHEET.txt;
    /// the sheet's codes are the folder's files; no code twice across sessions; every file of a piece the same length;
    /// each WAV only `fmt ` and `data` chunks, 44.1 kHz 16-bit stereo; one timestamp for all; the key in the audition
    /// folder and not under the project; nothing in the build folder with a source word (A, B1, CB1, C) beside a code,
    /// and no key there.
    /// </summary>
    internal static List<string> Blindness(string root, string audition, string buildDir)
    {
        var problems = new List<string>();
        string pilot = Path.Combine(audition, "pilot");
        var seen = new HashSet<string>();
        var stamps = new HashSet<DateTime>();
        for (int s = 1; s <= 2; s++)
        {
            string dir = Path.Combine(pilot, $"session-{s}");
            var wavs = new HashSet<string>();
            foreach (var f in Directory.GetFiles(dir))
            {
                string name = Path.GetFileName(f);
                stamps.Add(File.GetLastWriteTimeUtc(f));
                if (name == "SHEET.txt") continue;
                if (!Regex.IsMatch(name, @"^p-\d{4}\.wav$")) { problems.Add($"session {s}: a file named {name}"); continue; }
                if (!seen.Add(name)) problems.Add($"code {name} twice");
                wavs.Add(name[..^4]);
                var fmt = WavFile.Inspect(f);
                if (!fmt.Chunks.SequenceEqual(new[] { "fmt ", "data" })) problems.Add($"{name}: chunks {string.Join(",", fmt.Chunks)}");
                if (fmt.Rate != 44100 || fmt.Bits != 16 || fmt.Channels != 2 || fmt.Float) problems.Add($"{name}: {fmt.Rate} Hz {fmt.Bits}-bit {fmt.Channels} ch");
            }
            string sheet = Path.Combine(dir, "SHEET.txt");
            if (!File.Exists(sheet)) { problems.Add($"session {s}: no SHEET.txt"); continue; }
            var listed = new List<List<string>>();
            foreach (var line in File.ReadAllLines(sheet).Where(l => l.TrimStart().StartsWith("Files:")))
                listed.Add(Regex.Matches(line, @"p-\d{4}").Select(m => m.Value).ToList());
            var all = listed.SelectMany(x => x).ToList();
            if (!all.ToHashSet().SetEquals(wavs) || all.Count != wavs.Count) problems.Add($"session {s}: the sheet's codes aren't the folder's files");
            foreach (var group in listed)
            {
                var lengths = group.Where(wavs.Contains).Select(code => WavFile.Inspect(Path.Combine(dir, code + ".wav")).Frames).Distinct().ToList();
                if (lengths.Count > 1) problems.Add($"session {s}: {string.Join(", ", group)} differ in length");
            }
        }
        if (stamps.Count > 1) problems.Add($"the session files carry {stamps.Count} different timestamps");
        // No two coded files share their bytes (a hash, as SHA256SUMS has, would pair a file across the sessions).
        var hashes = new Dictionary<string, string>();
        for (int s = 1; s <= 2; s++)
            foreach (var f in Directory.GetFiles(Path.Combine(pilot, $"session-{s}"), "p-*.wav"))
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                using var stream = File.OpenRead(f);
                string h = Convert.ToHexString(sha.ComputeHash(stream));
                if (hashes.TryGetValue(h, out var other)) problems.Add($"{Path.GetFileName(other)} and {Path.GetFileName(f)} have the same bytes");
                else hashes[h] = f;
            }
        string key = Path.Combine(pilot, "KEY-open-after-session-2.txt");
        if (!File.Exists(key)) problems.Add("no key file in the audition folder");
        if (IsUnder(key, root) || IsUnder(Real(key), Real(root))) problems.Add($"the key {key} is under the project root");
        if (Directory.Exists(buildDir))
            foreach (var f in Directory.GetFiles(buildDir, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(f);
                if (name.StartsWith("KEY", StringComparison.OrdinalIgnoreCase)) problems.Add($"a key file in the build folder: {f}");
                if (Regex.IsMatch(name, @"p-\d{4}")) problems.Add($"a coded file in the build folder: {f}");
                if (!name.EndsWith(".txt") && !name.EndsWith(".md")) continue;
                foreach (var line in File.ReadAllLines(f))
                    if (Regex.IsMatch(line, @"p-\d{4}") && Regex.IsMatch(line, @"(?<![\w-])(A|B1|CB1|C)(?![\w-])"))
                        problems.Add($"{Path.GetRelativePath(buildDir, f)}: a source word beside a code: {line.Trim()}");
            }
        return problems;
    }
}
