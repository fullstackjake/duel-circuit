using System.Globalization;
using System.Security.Cryptography;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// --score-test: part (a)'s self-test for audio S3 (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 8.1): the pilot
/// scores parse, have the right lengths, loop without a seam, stay under the peak limit, sit at their loudness targets,
/// and render the same twice; the band-limited saw doesn't alias (and today's naive saw, scanned the same way, does:
/// the scan is shown to catch it); the room's RT60; the Table bed's stereo; the Bell only in the intro; today's audio
/// unchanged (AudioHash). Exit 1 on any FAIL. Muted: nothing is played.
/// </summary>
public static class ScoreTest
{
    private static int _fails, _warns, _oks;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static void Ok(string what) { _oks++; Console.WriteLine($"score test: ok {what}"); }
    private static void Fail(string what) { _fails++; Console.WriteLine($"score test: FAIL {what}"); }
    private static void Warn(string what) { _warns++; Console.WriteLine($"score test: warn {what}"); }
    private static void Check(bool ok, string what) { if (ok) Ok(what); else Fail(what); }
    private static string F(double x, string format = "F2") => x.ToString(format, Inv);

    /// <summary>The bars each section must have (plan 2.2-2.6).</summary>
    private static readonly Dictionary<string, (string section, int bars)[]> Shape = new()
    {
        ["home.morning"] = new[] { ("intro", 2), ("A", 8), ("B", 8), ("A2", 8) },
        ["table"] = new[] { ("intro", 4), ("A", 16), ("B", 16), ("tension", 8), ("win", 2), ("lose", 2) },
        ["home.morning.h2"] = new[] { ("A", 8), ("B", 8) },
        ["table.t2"] = new[] { ("A", 8), ("B", 8) },
        ["colours"] = new[] { ("accordion", 2), ("harmonica", 2), ("harpsichord", 2) },
    };

    private static readonly Dictionary<string, int> LoopBars = new()
    {
        ["home.morning"] = 24, ["table"] = 32, ["home.morning.h2"] = 16, ["table.t2"] = 16, ["colours"] = 0,
    };

    public static int Run()
    {
        _fails = _warns = _oks = 0;
        var started = DateTime.UtcNow;
        int rate = Sfx.Rate;

        // ---- Parse -------------------------------------------------------------------------------------------------
        var rendered = new Dictionary<string, ScoreMusic>();
        foreach (var (name, score) in PilotScores.All)
        {
            try
            {
                rendered[name] = ScoreRenderer.Render(score);
                var shape = Shape.TryGetValue(name, out var s) ? s : Array.Empty<(string section, int bars)>();
                var wrong = shape.Where(x => score.Sections.FirstOrDefault(y => y.Name == x.section)?.Bars != x.bars)
                    .Select(x => $"{x.section} has {score.Sections.FirstOrDefault(y => y.Name == x.section)?.Bars.ToString() ?? "none"}, not {x.bars}").ToList();
                if (shape.Length != score.Sections.Count) wrong.Add($"{score.Sections.Count} sections, not {shape.Length}");
                Check(wrong.Count == 0, $"parse {name}: every bar sums to 8 eighths; sections {string.Join(", ", score.Sections.Select(x => $"{x.Name} {x.Bars}"))}"
                    + (wrong.Count > 0 ? $" ({string.Join("; ", wrong)})" : ""));
            }
            catch (FormatException e) { Fail($"parse {name}: {e.Message}"); }
        }
        // The parser's teeth: a bar of 7 eighths and an unknown chord must be refused, naming where.
        foreach (var (what, broken) in new[]
                 {
                     ("a 7-eighth bar", Broken(notes: "C5:3 G4:3 r:1 | C5:8")),
                     ("an unknown chord", Broken(chords: "F | Fqq")),
                     ("an unknown pattern token", Broken(pattern: "1:4 9:4")),
                 })
        {
            try { ScoreRenderer.Render(broken); Fail($"parse refuses {what}: it was accepted"); }
            catch (FormatException e) { Check(e.Message.Contains("broken") && e.Message.Contains("section A"), $"parse refuses {what}: \"{e.Message}\""); }
        }

        // ---- Lengths -----------------------------------------------------------------------------------------------
        foreach (var (name, m) in rendered)
        {
            int want = m.LoopBars * m.BarSamples;
            var lengths = m.Loop.Select(p => (p.Key, p.Value.Length)).ToList();
            bool ok = lengths.All(x => x.Length == want) && m.LoopBars == LoopBars[name];
            foreach (var sec in m.Score.Sections.Where(s => !m.Score.Loop.Contains(s.Name)))
            {
                int len = sec.Bars * m.BarSamples + (sec.Loops ? 0 : (int)Math.Round(sec.TailSeconds * rate));
                ok &= m.Sections[sec.Name].Values.All(x => x.Length == len);
            }
            Check(ok, $"lengths {name}: loop {m.LoopBars} bars (want {LoopBars[name]}) x {m.BarSamples} samples = {want} ({F(want / (double)rate, "F1")} s), "
                + $"{m.Loop.Count} layers all that long; other sections Bars x BarSamples (+ tail when they don't loop)");
        }

        // ---- Seams -------------------------------------------------------------------------------------------------
        foreach (var (name, m) in rendered)
        {
            var bad = new List<string>();
            double worst = 0;
            void Seam(string what, Stereo s)
            {
                foreach (var (ch, x) in new[] { ("L", s.L), ("R", s.R) })
                {
                    var (jump, typical) = SeamJump(x);
                    if (x.Length > 0 && typical > 0) worst = Math.Max(worst, jump / typical);
                    if (jump > typical) bad.Add($"{what} {ch} jump {F(jump, "F5")} > {F(typical, "F5")}");
                }
            }
            foreach (var (layer, s) in m.Loop) Seam($"loop/{layer}", s);
            foreach (var sec in m.Score.Sections.Where(x => x.Loops))
                foreach (var (layer, s) in m.Sections[sec.Name]) Seam($"{sec.Name}/{layer}", s);
            Check(bad.Count == 0, $"seams {name}: every loop layer (room included), L and R, jump at most the 99.9th percentile step "
                + $"(worst {F(worst * 100, "F0")}% of it)" + (bad.Count > 0 ? ": " + string.Join("; ", bad.Take(6)) : ""));
        }
        // The room's own seam: Room(loop, wrap) must be what the room gives over the loop's middle copy when the loop
        // plays three times in a row (the end's reverb rings into the start). The sample-jump rule alone can't see a
        // missing room tail at the start (it is quiet next to the drums' steps), so this checks it directly.
        {
            var loop = rendered["table"].Loop["bed"];
            int n = loop.Length;
            var wrapped = Polish.Room(loop, wrap: true);
            var thrice = new Stereo(3 * n);
            for (int k = 0; k < 3; k++) thrice.Add(loop, k * n);
            var played = Polish.Room(thrice, wrap: false);
            double worst = 0, level = 0;
            for (int i = 0; i < n; i++)
            {
                worst = Math.Max(worst, Math.Max(Math.Abs(wrapped.L[i] - played.L[n + i]), Math.Abs(wrapped.R[i] - played.R[n + i])));
                level = Math.Max(level, Math.Abs(played.L[n + i]));
            }
            Check(worst <= 1e-4 * Math.Max(1e-9, level), $"seams room: Room(table bed loop, wrap) matches the middle of three plays within {F(worst, "E1")} (peak {F(level, "F3")})");
        }

        // ---- Peaks -------------------------------------------------------------------------------------------------
        {
            var table = rendered["table"];
            var peaks = ScoreRendererAllowed.Select(set => (set, peak: Peak(Sum(table.Loop, set)))).ToList();
            var tension = ScoreRendererAllowed.Select(set => Peak(Sum(table.Sections["tension"], set))).Max();
            double worst = Math.Max(peaks.Max(p => p.peak), tension);
            Check(worst < 0.95, $"peaks table: every allowed layer set under 0.95 (loop: {string.Join(", ", peaks.Select(p => $"{string.Join("+", p.set)} {F(p.peak)}"))}; tension worst {F(tension)})");
            foreach (var name in new[] { "home.morning", "home.morning.h2", "table.t2" })
            {
                var m = rendered[name];
                var sets = name.StartsWith("table") ? ScoreRendererAllowed : new[] { new[] { "mix" } };
                double p = sets.Max(set => Peak(Sum(m.Loop, set)));
                Check(p < 0.95, $"peaks {name}: {F(p)} (under 0.95)");
            }
        }

        // ---- Loudness ----------------------------------------------------------------------------------------------
        {
            double home = StereoLufs(rendered["home.morning"].Loop["mix"], rate);
            Check(Math.Abs(home - -25) <= 1, $"loudness home.morning: mix {F(home, "F1")} LUFS (want -25 +-1)");
            var t = rendered["table"];
            double table = StereoLufs(Sum(t.Loop, t.Score.Everyday), rate);
            Check(Math.Abs(table - -23) <= 1, $"loudness table: bed+drums+lead {F(table, "F1")} LUFS (want -23 +-1)");
            foreach (var name in new[] { "home.morning.h2", "table.t2" })
            {
                var m = rendered[name];
                double l = StereoLufs(Sum(m.Loop, m.Score.Everyday), rate);
                Console.WriteLine($"score test: info loudness {name}: {F(l, "F1")} LUFS");
            }
        }

        // ---- Aliasing ----------------------------------------------------------------------------------------------
        {
            var saw = Polish.Saw(1568, 0.5);
            var naive = Sfx.Tone(1568, 1568, 0.5, Sfx.Wave.Saw, 0.002, 0.5, 0.5);
            var (polishDb, polishAt) = WorstAlias(saw, 1568, rate);
            var (naiveDb, naiveAt) = WorstAlias(naive, 1568, rate);
            Check(polishDb < -50, $"aliasing Polish.Saw(1568): strongest off-harmonic component {F(polishDb, "F1")} dB at {F(polishAt, "F0")} Hz (want under -50)");
            Check(naiveDb > -50, $"aliasing scan has teeth: today's naive saw (Sfx.Tone) reads {F(naiveDb, "F1")} dB at {F(naiveAt, "F0")} Hz (want over -50)");
        }

        // ---- Room --------------------------------------------------------------------------------------------------
        {
            var impulse = new Stereo(3 * rate);
            impulse.L[0] = 1;
            impulse.R[0] = 1;
            var room = Polish.Room(impulse, wrap: false);
            double rt = Rt60(room, rate);
            Check(rt >= 0.65 && rt <= 0.95, $"room RT60 {F(rt)} s (Schroeder, -5 to -35 dB fit; want 0.65-0.95)");
        }

        // ---- Stereo ------------------------------------------------------------------------------------------------
        // The Table's bed must be truly stereo (under 0.98) and mono-safe; Home's mix must be mono-safe (spec 7.3:
        // correlation over 0, mono-sum drop under 1.5 LU). Home is mostly centred Keys, so it has no upper bound.
        foreach (var (what, audio, stereoWanted) in new[]
                 {
                     ("table bed", rendered["table"].Loop["bed"], true),
                     ("home.morning mix", rendered["home.morning"].Loop["mix"], false),
                 })
        {
            var (corr, drop) = MonoSafety(audio, rate);
            if (stereoWanted) Check(corr > 0 && corr < 0.98, $"stereo {what}: L/R correlation {F(corr, "F3")} (want over 0, under 0.98)");
            else Check(corr > 0, $"stereo {what}: L/R correlation {F(corr, "F3")} (want over 0)");
            Check(drop < 1.5, $"stereo {what}: mono-sum drop {F(drop)} LU (want under 1.5)");
        }

        // ---- Lost attack ---------------------------------------------------------------------------------------------
        // A note jittered early at the very top of a section that doesn't wrap must start at 0, whole, not lose its
        // attack. Twenty one-note scores (the seeds differ by name): each render's first sample must be the note's quiet
        // start (under 2% of the peak), and at least one of them must have been pulled early (it starts at sample 0).
        {
            int early = 0;
            double worst = 0;
            for (int k = 0; k < 20; k++)
            {
                var score = new Score
                {
                    Name = $"attack-{k}", Bpm = 92, Everyday = new[] { "mix" }, MixRms = 0.05,
                    Sections = new List<Section>
                    {
                        new() { Name = "intro", Chords = "F", Loops = false, TailSeconds = 0.5,
                                Parts = { new Part { Layer = "mix", Instrument = Instrument.Keys, Notes = "C5:8" } } },
                    },
                };
                var x = ScoreRenderer.Render(score).Sections["intro"]["mix"];
                double peak = 0;
                int first = -1;
                for (int i = 0; i < x.Length; i++)
                {
                    double v = Math.Max(Math.Abs(x.L[i]), Math.Abs(x.R[i]));
                    peak = Math.Max(peak, v);
                    if (first < 0 && v > 0) first = i;
                }
                if (first == 0) early++;
                worst = Math.Max(worst, Math.Max(Math.Abs(x.L[0]), Math.Abs(x.R[0])) / Math.Max(1e-9, peak));
            }
            Check(worst < 0.02 && early > 0, $"lost attack: a note jittered early at the top of a non-looping section starts whole at 0 "
                + $"({early} of 20 pulled early; first sample at most {F(worst * 100, "F2")}% of the peak, want under 2%)");
        }

        // ---- Stems -------------------------------------------------------------------------------------------------
        // Sections that are not in the loop render the same way as stems and as the mix, so their stems must add up to
        // the section's layers (to float rounding). Loop sections can't be compared: in the mix a section's notes and room
        // ring on into the next section, while a stem wraps around its own section. For those, only the length is checked.
        {
            var bad = new List<string>();
            var done = new List<string>();
            foreach (var (name, sectionName) in new[] { ("home.morning", "intro"), ("table", "tension"), ("table", "win"), ("table", "lose"), ("colours", "harmonica") })
            {
                var m = rendered[name];
                var mix = Sum(m.Sections[sectionName], m.Layers);
                var stems = ScoreRenderer.Stems(m.Score, sectionName);
                var sum = new Stereo(mix.Length);
                foreach (var (_, audio) in stems)
                {
                    if (audio.Length != mix.Length) bad.Add($"{name}/{sectionName} stem length {audio.Length} != {mix.Length}");
                    else sum.Add(audio, 0);
                }
                double diff = 0, peak = Peak(mix);
                for (int i = 0; i < mix.Length; i++) diff = Math.Max(diff, Math.Max(Math.Abs(sum.L[i] - mix.L[i]), Math.Abs(sum.R[i] - mix.R[i])));
                if (diff > 1e-5 * Math.Max(1e-9, peak) + 1e-7) bad.Add($"{name}/{sectionName} differs by {F(diff, "E1")} (peak {F(peak, "F3")})");
                done.Add($"{name}/{sectionName} {stems.Count} stems, {F(diff, "E1")}");
            }
            foreach (var (name, sectionName) in new[] { ("home.morning", "A"), ("table", "B") })
            {
                var m = rendered[name];
                int want = m.Score.Sections.First(s => s.Name == sectionName).Bars * m.BarSamples;
                var stems = ScoreRenderer.Stems(m.Score, sectionName);
                if (stems.Count != m.Score.Sections.First(s => s.Name == sectionName).Parts.Count || stems.Any(s => s.audio.Length != want))
                    bad.Add($"{name}/{sectionName}: stems aren't one per part, {want} samples each");
                done.Add($"{name}/{sectionName} {stems.Count} stems of {want}");
            }
            Check(bad.Count == 0, $"stems: non-loop sections' stems sum to the mix within 1e-5 of its peak; loop sections' stems one per part, Bars x BarSamples long ({string.Join("; ", done)})"
                + (bad.Count > 0 ? ": " + string.Join("; ", bad) : ""));
        }

        // ---- Determinism -------------------------------------------------------------------------------------------
        {
            var diff = new List<string>();
            var hashes = new List<(string name, string hash)>();
            foreach (var (name, score) in PilotScores.All)
            {
                string a = HashAll(rendered[name]), b = HashAll(ScoreRenderer.Render(score));
                if (a != b) diff.Add($"{name} {a} != {b}");
                hashes.Add((name, a));
            }
            Check(diff.Count == 0, "determinism: two renders of each score hash the same in this process (SHA-256 of every layer and section)"
                + (diff.Count > 0 ? ": " + string.Join("; ", diff) : ""));

            // Pinned across processes: the hashes against the fixture (a seed from string.GetHashCode would differ run to run).
            string path = HashFixturePath(FindRoot());
            if (Environment.GetCommandLineArgs().Contains("--write-hashes"))
            {
                WriteHashes(path, hashes);
                Console.WriteLine($"score test: wrote {hashes.Count} hashes to {path}");
            }
            var want = ReadHashes(path);
            var mismatch = hashes.Where(h => !want.TryGetValue(h.name, out var w) || w != h.hash)
                .Select(h => $"{h.name} {h.hash} (fixture {(want.TryGetValue(h.name, out var w) ? w : "none")})").ToList();
            mismatch.AddRange(want.Keys.Where(k => hashes.All(h => h.name != k)).Select(k => $"{k} in the fixture but not rendered"));
            Check(want.Count > 0 && mismatch.Count == 0, $"determinism pinned: every score's render hash matches fixtures/score-render-hashes.txt ({string.Join(", ", hashes.Select(h => $"{h.name} {h.hash}"))})"
                + (want.Count == 0 ? ": no fixture (write it with --score-test --write-hashes)" : mismatch.Count > 0 ? ": " + string.Join("; ", mismatch) : ""));
        }

        // ---- Motif rule --------------------------------------------------------------------------------------------
        {
            var hits = BellsInLoops(PilotScores.All.Values);
            Check(hits.Count == 0, "motif rule: no Bell part in any loop section (M1 in the intro only)" + (hits.Count > 0 ? ": " + string.Join(", ", hits) : ""));
            var planted = Broken(notes: "C5:8");
            planted.Sections[0].Parts[0].Instrument = Instrument.Bell;
            planted.Loop = new[] { "A" };
            Check(BellsInLoops(new[] { planted }).Count == 1, "motif rule has teeth: a Bell planted in a loop section is found");
        }

        // ---- Spec 8.7 warnings -------------------------------------------------------------------------------------
        {
            var tune = PilotScores.HomeMorning.Sections.Where(s => PilotScores.HomeMorning.Loop.Contains(s.Name))
                .SelectMany(s => s.Parts.Where(p => p.Instrument == Instrument.Keys && p.Notes.Length > 0).Select(p => p.Notes)).ToList();
            var bars = tune.SelectMany(n => n.Split('|')).Select(NotesIn).ToList();
            var pitches = bars.SelectMany(b => b).ToList();
            int maxPerBar = bars.Max(b => b.Count), range = pitches.Max() - pitches.Min();
            string what = $"8.7 home.morning lead: at most {maxPerBar} notes a bar (want 1-4 family 0-4), range {range} semitones (want 5-19)";
            if (maxPerBar <= 4 && range >= 5 && range <= 19) Ok(what); else Warn(what);
            var riff = PilotScores.Table.Sections.Where(s => s.Name == "A" || s.Name == "B")
                .SelectMany(s => s.Parts.Where(p => p.Layer == "bed" && p.Instrument == Instrument.Guitar).Select(p => p.Notes))
                .SelectMany(n => n.Split('|')).Select(b => NotesIn(b).Count).ToList();
            what = $"8.7 table riff: {riff.Min()}-{riff.Max()} notes a bar in A and B (want 2-8)";
            if (riff.Min() >= 2 && riff.Max() <= 8) Ok(what); else Warn(what);
        }

        // ---- A unchanged -------------------------------------------------------------------------------------------
        {
            var log = new StringWriter();
            bool same = AudioHash.Check(FindRoot(), log);
            Check(same, "A unchanged: AudioHash.Check (every theme, effect, menu and the rain bed against fixtures/audio-render-hashes.txt)"
                + (same ? "" : ": " + log.ToString().Trim().Replace("\n", "; ")));
        }

        Console.WriteLine($"score test: {_oks} ok, {_fails} FAIL, {_warns} warn ({F((DateTime.UtcNow - started).TotalSeconds, "F0")} s)");
        return _fails > 0 ? 1 : 0;
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------------

    /// <summary>Today's allowed layer sets (AudioCheck.Allowed, copied: the game's Sounds.LayerTargets).</summary>
    private static readonly string[][] ScoreRendererAllowed =
    {
        new[] { "bed", "drums" }, new[] { "bed", "drums", "drive", "dread" }, new[] { "bed", "drums", "drive", "hope" },
        new[] { "bed", "drums", "lead" }, new[] { "bed", "drums", "lead", "drive", "dread" }, new[] { "bed", "drums", "lead", "drive", "hope" },
        new[] { "lethal" },
    };

    /// <summary>A one-section score with one Keys part, for the parser's and the motif rule's teeth.</summary>
    private static Score Broken(string notes = "", string chords = "F | F", string pattern = "") => new()
    {
        Name = "broken", Bpm = 92, Everyday = new[] { "mix" },
        Sections = new List<Section>
        {
            new() { Name = "A", Chords = chords, Parts = { new Part { Layer = "mix", Instrument = Instrument.Keys,
                Notes = notes.Length == 0 && pattern.Length == 0 ? "C5:8" : notes, Pattern = pattern, Octave = 2 } } },
        },
    };

    private static List<string> BellsInLoops(IEnumerable<Score> scores) =>
        scores.SelectMany(s => s.Sections.Where(x => s.Loop.Contains(x.Name) || x.Loops)
            .SelectMany(x => x.Parts.Where(p => p.Instrument == Instrument.Bell).Select(_ => $"{s.Name}/{x.Name}"))).ToList();

    private static List<int> NotesIn(string bar)
    {
        var o = new List<int>();
        foreach (var token in bar.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = token.Split(':')[0];
            if (name == "r") continue;
            foreach (var n in name.Split('+'))
            {
                int pc = "C.D.EF.G.A.B".IndexOf(n[0]), i = 1;
                for (; i < n.Length && (n[i] == '#' || n[i] == 'b'); i++) pc += n[i] == '#' ? 1 : -1;
                o.Add(12 * (int.Parse(n.Substring(i), Inv) + 1) + pc);
            }
        }
        return o;
    }

    /// <summary>The loop's seam jump |x[0] - x[N-1]| and the 99.9th percentile of |x[i] - x[i-1]| inside it (plan 4.5).</summary>
    private static (double jump, double typical) SeamJump(float[] x)
    {
        if (x.Length < 2) return (0, 0);
        var steps = new float[x.Length - 1];
        for (int i = 1; i < x.Length; i++) steps[i - 1] = Math.Abs(x[i] - x[i - 1]);
        Array.Sort(steps);
        double typical = steps[Math.Min(steps.Length - 1, (int)(steps.Length * 0.999))];
        return (Math.Abs(x[0] - x[^1]), typical);
    }

    private static Stereo Sum(Dictionary<string, Stereo> layers, IEnumerable<string> names)
    {
        int n = layers.Values.First().Length;
        var s = new Stereo(n);
        foreach (var name in names)
            if (layers.TryGetValue(name, out var l)) s.Add(l, 0);
        return s;
    }

    private static double Peak(Stereo s)
    {
        double p = 0;
        for (int i = 0; i < s.Length; i++) p = Math.Max(p, Math.Max(Math.Abs(s.L[i]), Math.Abs(s.R[i])));
        return p;
    }

    /// <summary>Stereo loudness from today's mono meter: 10 log10(10^(L/10) + 10^(R/10)) (plan 8.1, an approximation).</summary>
    private static double StereoLufs(Stereo s, int rate)
    {
        double l = Loudness.Integrated(s.L, rate), r = Loudness.Integrated(s.R, rate);
        return 10 * Math.Log10(Math.Pow(10, l / 10) + Math.Pow(10, r / 10));
    }

    /// <summary>
    /// The strongest component off the harmonic series: Goertzel every 25 Hz from 100 Hz to 20 kHz over the whole sound
    /// (Hann), skipping ±30 Hz around each harmonic, in dB against the fundamental.
    /// </summary>
    private static (double db, double at) WorstAlias(float[] s, double f0, int rate)
    {
        double reference = Loudness.Goertzel(s, 0, s.Length, f0, rate);
        double worst = double.NegativeInfinity, at = 0;
        for (double f = 100; f <= 20000; f += 25)
        {
            double nearest = Math.Round(f / f0) * f0;
            if (nearest >= f0 && Math.Abs(f - nearest) <= 30) continue;
            double db = 10 * Math.Log10(Math.Max(1e-30, Loudness.Goertzel(s, 0, s.Length, f, rate)) / Math.Max(1e-30, reference));
            if (db > worst) { worst = db; at = f; }
        }
        return (worst, at);
    }

    /// <summary>RT60 from an impulse response: Schroeder backward integration of L+R energy, a line fit from -5 to -35 dB.</summary>
    private static double Rt60(Stereo ir, int rate)
    {
        int n = ir.Length;
        var energy = new double[n];
        double total = 0;
        for (int i = n - 1; i >= 0; i--)
        {
            total += (double)ir.L[i] * ir.L[i] + (double)ir.R[i] * ir.R[i];
            energy[i] = total;
        }
        if (total <= 0) return 0;
        var xs = new List<double>();
        var ys = new List<double>();
        for (int i = 0; i < n; i++)
        {
            double db = 10 * Math.Log10(Math.Max(1e-30, energy[i] / total));
            if (db <= -5 && db >= -35) { xs.Add((double)i / rate); ys.Add(db); }
        }
        if (xs.Count < 2) return 0;
        double mx = xs.Average(), my = ys.Average(), sxy = 0, sxx = 0;
        for (int i = 0; i < xs.Count; i++) { sxy += (xs[i] - mx) * (ys[i] - my); sxx += (xs[i] - mx) * (xs[i] - mx); }
        double slope = sxy / sxx;
        return slope < 0 ? -60 / slope : 0;
    }

    private static double Correlation(float[] a, float[] b)
    {
        double sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0;
        int n = a.Length;
        for (int i = 0; i < n; i++) { sa += a[i]; sb += b[i]; saa += (double)a[i] * a[i]; sbb += (double)b[i] * b[i]; sab += (double)a[i] * b[i]; }
        double cov = sab - sa * sb / n, va = saa - sa * sa / n, vb = sbb - sb * sb / n;
        return va <= 0 || vb <= 0 ? 0 : cov / Math.Sqrt(va * vb);
    }

    private static string HashAll(ScoreMusic m)
    {
        using var sha = SHA256.Create();
        void Feed(Stereo s)
        {
            var bytes = new byte[s.Length * 8];
            for (int i = 0; i < s.Length; i++)
            {
                BitConverter.TryWriteBytes(bytes.AsSpan(i * 8), s.L[i]);
                BitConverter.TryWriteBytes(bytes.AsSpan(i * 8 + 4), s.R[i]);
            }
            sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
        }
        foreach (var l in m.Layers) Feed(m.Loop[l]);
        foreach (var sec in m.Sections.OrderBy(x => x.Key, StringComparer.Ordinal))
            foreach (var l in m.Layers) Feed(sec.Value[l]);
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!).ToLowerInvariant()[..16];
    }

    private static (double corr, double drop) MonoSafety(Stereo s, int rate)
    {
        double corr = Correlation(s.L, s.R);
        var mid = new float[s.Length];
        for (int i = 0; i < mid.Length; i++) mid[i] = (s.L[i] + s.R[i]) / 2;
        double drop = StereoLufs(s, rate) - StereoLufs(new Stereo(mid, (float[])mid.Clone()), rate);
        return (corr, drop);
    }

    public static string HashFixturePath(string root) => Path.Combine(root, "src", "Ygo.Harness", "fixtures", "score-render-hashes.txt");

    private static void WriteHashes(string path, List<(string name, string hash)> hashes)
    {
        var lines = new List<string>
        {
            "# The audio S3 pilot scores' render hashes (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 8.1), checked by",
            "# --score-test and rewritten by --score-test --write-hashes. One line a score: score <name> <hash>, the hash the",
            "# first 16 hex characters of SHA-256 over every loop layer, then every other section's layers (by name), as",
            "# little-endian float32 L, R interleaved, at transpose 0. Float rendering is deterministic on one machine and",
            "# runtime, not across CPUs: these hold for the machine and .NET they were written on (an Apple-silicon Mac,",
            "# .NET 7), like audio-render-hashes.txt. Elsewhere, write a local copy first and compare against that.",
        };
        lines.AddRange(hashes.Select(h => $"score {h.name} {h.hash}"));
        File.WriteAllText(path, string.Join("\n", lines) + "\n");
    }

    private static Dictionary<string, string> ReadHashes(string path)
    {
        var o = new Dictionary<string, string>();
        if (!File.Exists(path)) return o;
        foreach (var line in File.ReadAllLines(path))
        {
            var t = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (t.Length == 3 && t[0] == "score") o[t[1]] = t[2];
        }
        return o;
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "vendor"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not find the project root (folder containing vendor/)");
    }
}
