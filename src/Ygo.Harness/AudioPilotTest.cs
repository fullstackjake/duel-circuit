using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// `--pilot-test [--break name,...]` (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 8.2): part (b)'s self-test. Each line
/// fails without the thing it guards; `--break` feeds one a broken version to show it (guard, seam, script, truepeak,
/// match, list, hash, nogate). Every file it makes is synthetic (sines, pink noise, today's renders) and goes in a temp
/// folder outside the repository; no generated C file is ever read. Lines read "pilot test: ok|FAIL|note &lt;what&gt;".
/// </summary>
public static class AudioPilotTest
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static int _fails;
    private const int Rate = Sfx.Rate;

    private static void Line(bool ok, string what) { if (!ok) _fails++; Console.WriteLine($"pilot test: {(ok ? "ok" : "FAIL")} {what}"); }
    private static void Note(string what) => Console.WriteLine($"pilot test: note {what}");
    private static string F(double x, string f = "F2") => double.IsNegativeInfinity(x) ? "-inf" : x.ToString(f, Inv);

    public static int Run() => Run(Array.Empty<string>());

    /// <summary>The mutants `--break` knows; each breaks one guarded thing, and its own test lines should fail.</summary>
    internal static readonly string[] KnownBreaks =
    {
        "guard", "seam", "script", "truepeak", "match", "list", "hash", "nogate", "keyloss", "order", "samebytes", "reportfigures",
        "tpsign", "tpshift", "noabsgate", "gitwalk", "promotefailed", "silentc", "packextras", "scanall", "keeprenders", "keepwork",
        "creportmove", "seamnative",
    };

    /// <summary>The names in a --break list that aren't mutants (an unknown name would test nothing and pass).</summary>
    internal static List<string> UnknownBreaks(string[] args)
    {
        int b = Array.IndexOf(args, "--break");
        if (b < 0) return new List<string>();
        if (b + 1 >= args.Length) return new List<string> { "(none given)" };
        return args[b + 1].Split(',').Select(x => x.Trim()).Where(x => !KnownBreaks.Contains(x)).ToList();
    }

    public static int Run(string[] args)
    {
        var unknown = UnknownBreaks(args);
        if (unknown.Count > 0)
        {
            Console.WriteLine($"pilot test: --break {string.Join(",", unknown)}: not a mutant. Known: {string.Join(", ", KnownBreaks)}");
            return 2;
        }
        _fails = 0;
        AudioPilot.Breaks.Clear();
        AudioPilot.FailChecksForTest = false;
        int b = Array.IndexOf(args, "--break");
        if (b >= 0 && b + 1 < args.Length) foreach (var name in args[b + 1].Split(',')) AudioPilot.Breaks.Add(name.Trim());
        // Temp folders an earlier run left behind (a crash skips the cleanup): any ygo-pilot-test-* over a day old goes.
        foreach (var stale in Directory.GetDirectories(Path.GetTempPath(), "ygo-pilot-test-*"))
            if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(stale) > TimeSpan.FromDays(1))
                try { Directory.Delete(stale, recursive: true); Note($"removed a stale temp folder {stale}"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        if (AudioPilot.Breaks.Count > 0) Note($"broken on purpose: {string.Join(", ", AudioPilot.Breaks)} (the lines guarding them should FAIL)");
        string root = AudioPilot.FindRoot();
        string temp = Path.Combine(Path.GetTempPath(), "ygo-pilot-test-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(temp);
        if (AudioPilot.IsUnder(temp, root) || AudioPilot.GitTopLevel(temp) != null) { Line(false, $"temp folder {temp} is inside a repository: can't test safely"); return 1; }
        try
        {
            Meter();
            MeterVsToday();
            MeterVsFfmpeg(temp);
            TruePeak();
            Seam();
            Estimators();
            Script(root);
            Guard(root, temp);
            CheckC(root, temp);
            PackAndBlindness(root, temp);
            KeyKeeping(root, temp);
            Steps(root, temp);
            AUnchanged(root);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException or InvalidDataException or KeyNotFoundException)
        {
            Line(false, $"the test stopped on {e.GetType().Name}: {e.Message}");
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); } catch (IOException) { }
            AudioPilot.Breaks.Clear();
            AudioPilot.FailChecksForTest = false;
        }
        Console.WriteLine(_fails == 0 ? "pilot test: all ok" : $"pilot test: {_fails} FAIL");
        return _fails == 0 ? 0 : 1;
    }

    private static Stereo Sine(double hz, double amplitude, double seconds, double phase = 0)
    {
        int n = (int)(seconds * Rate);
        var x = new float[n];
        for (int i = 0; i < n; i++) x[i] = (float)(amplitude * Math.Sin(2 * Math.PI * hz * i / Rate + phase));
        return Stereo.FromMono(x);
    }

    // EBU Tech 3341 case 1: a stereo 1 kHz sine at -23 dBFS per channel, 20 s, reads -23.0 LUFS ±0.1.
    private static void Meter()
    {
        double lufs = AudioMeter.Integrated(Sine(1000, Math.Pow(10, -23 / 20.0), 20), Rate);
        Line(Math.Abs(lufs + 23) <= 0.1, $"meter: EBU Tech 3341 case 1 (1 kHz at -23 dBFS, stereo, 20 s) reads {F(lufs)} LUFS (-23.0 ±0.1)");
        // Tech 3341 case 3-style gating: 10 s at -36, 60 s at -23, 10 s at -36 still reads -23 (the relative gate drops the quiet parts).
        var gated = new Stereo(80 * Rate);
        gated.Add(Sine(1000, Math.Pow(10, -36 / 20.0), 10), 0);
        gated.Add(Sine(1000, Math.Pow(10, -23 / 20.0), 60), 10 * Rate);
        gated.Add(Sine(1000, Math.Pow(10, -36 / 20.0), 10), 70 * Rate);
        double g = AudioMeter.Integrated(gated, Rate);
        Line(Math.Abs(g + 23) <= 0.1, $"meter: gates (10 s at -36, 60 s at -23, 10 s at -36 dBFS) read {F(g)} LUFS (-23.0 ±0.1)");
        // The -70 LUFS absolute gate alone: 10 s at -60 and 10 s at -71 dBFS. The relative gate (-10 LU under the
        // ungated mean, about -72.7) would keep the quiet half; only the absolute gate drops it (without it: -62.7).
        var quiet = new Stereo(20 * Rate);
        quiet.Add(Sine(1000, Math.Pow(10, -60 / 20.0), 10), 0);
        quiet.Add(Sine(1000, Math.Pow(10, -71 / 20.0), 10), 10 * Rate);
        double q = AudioMeter.Integrated(quiet, Rate);
        Line(Math.Abs(q + 60) <= 0.1, $"meter: the absolute gate (10 s at -60, 10 s at -71 dBFS) reads {F(q)} LUFS (-60.0 ±0.1)");
    }

    private static float[] DuelMix()
    {
        var m = AudioPilot.Theme("duel");
        return AudioPilot.ThemeMix(m, "bed", "drums", "lead");
    }

    // The mono result on menu and duel (bed + drums + lead) equals Loudness.Integrated within 0.05 LU.
    private static void MeterVsToday()
    {
        foreach (var (name, s) in new[] { ("menu", AudioPilot.Menu()), ("duel bed+drums+lead", DuelMix()) })
        {
            double ours = AudioMeter.IntegratedMono(s, Rate), today = Loudness.Integrated(s, Rate);
            Line(Math.Abs(ours - today) < 0.05, $"meter vs today: {name} {F(ours, "F3")} LUFS against Loudness.Integrated {F(today, "F3")} (within 0.05)");
        }
    }

    private static void MeterVsFfmpeg(string temp)
    {
        if (AudioMeter.FfmpegPath() == null) { Note("meter vs ffmpeg: ffmpeg not found, skipped (not a failure)"); return; }
        foreach (var (name, s) in new[] { ("menu", Stereo.FromMono(AudioPilot.Menu())), ("duel", Stereo.FromMono(DuelMix())) })
        {
            string path = Path.Combine(temp, name + ".wav");
            WavFile.Write(path, s, bits: 32);
            var back = WavFile.Read(path, out _);
            double ours = AudioMeter.Integrated(back, Rate), tp = AudioMeter.TruePeakDb(back, Rate);
            var ff = AudioMeter.Ffmpeg(path);
            if (ff == null) { Line(false, $"meter vs ffmpeg: ffmpeg found but gave no reading for {name}"); continue; }
            Line(Math.Abs(ours - ff.Value.lufs) <= 0.3,
                $"meter vs ffmpeg: {name} (stereo) {F(ours)} LUFS against ebur128 {F(ff.Value.lufs, "F1")} (within 0.3); true peak {F(tp)} against {F(ff.Value.peakDb, "F1")} dBTP");
        }
    }

    // A sine at a quarter of the rate, phase pi/4, amplitude 1: samples at ±0.707, true peak 1.0 (0 dBTP ±0.5).
    private static void TruePeak()
    {
        var s = Sine(Rate / 4.0, 1.0, 1.0, Math.PI / 4);
        double tp = AudioMeter.TruePeakDb(s, Rate), sp = AudioMeter.SamplePeakDb(s);
        Line(Math.Abs(tp) <= 0.5, $"true peak: 11025 Hz at phase pi/4 (sample peak {F(sp)} dBFS) reads {F(tp)} dBTP (0.0 ±0.5)");
        // An asymmetric signal (two tones at odd phases and a one-sided decaying burst) against a reference: the same
        // 4x points, each from a 512-tap windowed sinc. A wrong offset or a misaligned phase reads a different peak.
        int n = (int)(0.3 * Rate);
        var x = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate, burst = i >= n / 2 ? Math.Exp(-(i - n / 2) / (0.002 * Rate)) : 0;
            x[i] = (float)(0.42 * Math.Sin(2 * Math.PI * 15500 * t + 0.37) + 0.38 * Math.Sin(2 * Math.PI * 9100 * t + 2.1)
                           + 0.3 * burst * Math.Sin(2 * Math.PI * 14000 * (i - n / 2) / Rate + 0.9));
        }
        double reference = ReferencePeakDb(x), ours = AudioMeter.TruePeakDb(Stereo.FromMono(x), Rate);
        Line(Math.Abs(reference - ours) <= 0.02, $"true peak: an asymmetric signal reads {F(ours, "F3")} dBTP against a 512-tap reference {F(reference, "F3")} (within 0.02)");
        // The peak over a whole signal can't see a sign or alignment error in the fractional offset (the points
        // i - p/4 are the lattice i + p/4 again), so check the values at given points: 3 phases at 40 points over the burst.
        double worst = 0;
        for (int k = 0; k < 40; k++)
            for (int p = 1; p < 4; p++)
            {
                int i = n / 2 - 20 + k;
                worst = Math.Max(worst, Math.Abs(AudioMeter.InterpolateAt(x, i, p) - ReferenceAt(x, i, p)));
            }
        Line(worst <= 0.005, $"true peak: interpolated values at i + p/4 (120 points over the one-sided burst) match the reference within {F(worst, "F4")} (at most 0.005)");
    }

    /// <summary>The 4x points n + p/4 from the 512-tap reference, and their largest |value|, dBTP.</summary>
    private static double ReferencePeakDb(float[] x)
    {
        double peak = x.Max(v => Math.Abs((double)v));
        for (int p = 1; p < 4; p++)
            for (int i = 0; i < x.Length; i++) peak = Math.Max(peak, Math.Abs(ReferenceAt(x, i, p)));
        return 20 * Math.Log10(peak);
    }

    private static readonly Dictionary<int, double[]> _refPhases = new();

    /// <summary>The value at i + p/4 from a 512-tap Kaiser-windowed sinc (beta 8), normalised.</summary>
    private static double ReferenceAt(float[] x, int i, int p)
    {
        const int half = 256;
        double[] c;
        lock (_refPhases)
            if (!_refPhases.TryGetValue(p, out c!))
            {
                double I0(double v) { double sum = 1, term = 1; for (int k = 1; k < 60; k++) { term *= v / (2 * k) * (v / (2 * k)); sum += term; } return sum; }
                c = new double[2 * half];
                for (int j = 0; j < c.Length; j++)
                {
                    double t = j - (half - 1) - p / 4.0, r = t / half;
                    c[j] = (Math.Abs(t) < 1e-12 ? 1 : Math.Sin(Math.PI * t) / (Math.PI * t)) * I0(8 * Math.Sqrt(Math.Max(0, 1 - r * r))) / I0(8);
                }
                double sum = c.Sum();
                for (int j = 0; j < c.Length; j++) c[j] /= sum;
                _refPhases[p] = c;
            }
        double y = 0;
        for (int j = 0; j < c.Length; j++) { int k = i - (half - 1) + j; if (k >= 0 && k < x.Length) y += c[j] * x[k]; }
        return y;
    }

    private static void Seam()
    {
        var m = AudioPilot.B1("home.morning");
        var clean = AudioPilot.LoopMix(m, m.Score.Everyday);
        foreach (var (what, loop) in new[] { ("B1 home.morning loop", clean), ("the check files' pad loop", AudioPilot.PadLoop()) })
        {
            var v0 = AudioMeter.Seam(loop).verdict;
            var click = new Stereo((float[])loop.L.Clone(), (float[])loop.R.Clone());
            click.L[^1] += 0.5f;
            click.R[^1] += 0.5f;
            var v1 = AudioMeter.Seam(click).verdict;
            var gap = new Stereo(loop.Length + (int)(0.2 * Rate));
            gap.Add(loop, 0);
            var v2 = AudioMeter.Seam(gap).verdict;
            Line(v0 == "seamless" && v1 == "click" && v2 == "gap", $"seam: {what} reads '{v0}' (seamless), with +0.5 on its last sample '{v1}' (click), with 0.2 s of silence after '{v2}' (gap)");
        }
        // No false alarms on loops known to be good: today's themes (bed + drums + lead).
        var notSeamless = Sfx.Themes.Keys.Select(name => (name, v: AudioMeter.Seam(Stereo.FromMono(AudioPilot.ThemeMix(AudioPilot.Theme(name), "bed", "drums", "lead"))).verdict))
            .Where(x => x.v != "seamless").ToList();
        Line(notSeamless.Count == 0, $"seam: today's {Sfx.Themes.Count} themes (bed+drums+lead) read seamless"
                                     + (notSeamless.Count > 0 ? ": not " + string.Join(", ", notSeamless.Select(x => $"{x.name} ({x.v})")) : ""));
        // A finding, not a test: today's menu loop ends with about 0.1 s under -60 dBFS, which the 50 ms gap rule reports.
        Note($"seam: today's menu loop reads '{AudioMeter.Seam(Stereo.FromMono(AudioPilot.Menu())).verdict}' (it ends with about 0.1 s under -60 dBFS)");
        // The B1 loop written, read back and played three times passes at both joins (plan 4.5).
        var tmp = Path.Combine(Path.GetTempPath(), "ygo-pilot-seam-" + Guid.NewGuid().ToString("N")[..8] + ".wav");
        try
        {
            WavFile.Write(tmp, clean, bits: 32);
            var back = WavFile.Read(tmp, out _);
            var three = new Stereo(back.Length * 3);
            for (int k = 0; k < 3; k++) three.Add(back, k * back.Length);
            bool joins = true;
            foreach (var at in new[] { back.Length, 2 * back.Length })
            {
                int w = Math.Min(back.Length, 4 * Rate);
                var around = new Stereo(three.L.AsSpan(at - w / 2, w).ToArray(), three.R.AsSpan(at - w / 2, w).ToArray());
                // Rotate so the join is the stretch's wrap point, then judge it as a seam.
                var rotated = new Stereo(around.Length);
                rotated.Add(around, around.Length / 2, wrap: true);
                joins &= AudioMeter.Seam(rotated).verdict == "seamless";
            }
            Line(joins && AudioMeter.Seam(back).verdict == "seamless", "seam: the B1 loop written, read back and concatenated 3 times is seamless at both joins");
        }
        finally { File.Delete(tmp); }
    }

    private static void Estimators()
    {
        var home = AudioPilot.B1("home.morning");
        var table = AudioPilot.B1("table");
        var h = AudioPilot.LoopMix(home, home.Score.Everyday);
        var t = AudioPilot.LoopMix(table, "bed", "drums", "lead");
        foreach (var (what, s, bpms, keys) in new[]
                 {
                     ("Home (B1)", h, new[] { 92.0, 46, 184 }, new[] { "F major", "D minor" }),
                     ("the Table (B1)", t, new[] { 112.0, 56, 224 }, new[] { "A minor", "D major", "E minor" }),
                 })
        {
            var tempo = AudioMeter.Tempo(s, Rate);
            var key = AudioMeter.Key(s, Rate);
            bool tOk = tempo.Count > 0 && bpms.Any(x => Math.Abs(tempo[0].bpm - x) <= 2);
            bool kOk = key.Count > 0 && keys.Contains(key[0].key);
            Line(tOk, $"estimators: {what} tempo (estimate) {(tempo.Count > 0 ? F(tempo[0].bpm, "F1") : "none")} bpm (within 2 of {string.Join(", ", bpms)})");
            Line(kOk, $"estimators: {what} key (estimate) {(key.Count > 0 ? key[0].key + " r " + F(key[0].r) : "none")} (one of {string.Join(", ", keys)})");
        }
    }

    private static void Script(string root)
    {
        bool fixture;
        try { fixture = AudioPilot.ParseScript(File.ReadAllText(AudioPilot.ScriptPath(root))).Count > 20; }
        catch (FormatException) { fixture = false; }
        Line(fixture, "script: fixtures/pilot-sequence.txt parses");
        foreach (var (what, text) in new[]
                 {
                     ("an unknown event", "0 place home\n5 dance\n10 end 3\n"),
                     ("an unknown effect name", "0 place home\n5 sfx kazoo\n10 end 3\n"),
                     ("a bad argument", "0 place home\n5 ace maybe\n10 end 3\n"),
                 })
        {
            bool refused;
            try { AudioPilot.ParseScript(text); refused = false; }
            catch (FormatException) { refused = true; }
            Line(refused, $"script: {what} is an error, not skipped");
        }
    }

    private static bool Refuses(string root, string dir)
    {
        try { AudioPilot.AuditionFolder(root, dir); return false; }
        catch (InvalidOperationException) { return true; }
    }

    private static void Guard(string root, string temp)
    {
        Line(Refuses(root, Path.Combine(root, "build", "audio-audition-test")), "folder guard: a folder inside the project root is refused");
        string repo = Path.Combine(temp, "a-repo");
        Directory.CreateDirectory(repo);
        var (code, _) = AudioMeter.RunTool("git", "init", "-q", repo);
        if (code != 0) { Line(false, "folder guard: git init failed"); return; }
        Line(Refuses(root, Path.Combine(repo, "audio-audition")), "folder guard: a folder inside a temp git repository is refused");
        Line(!Refuses(root, Path.Combine(temp, "plain", "audio-audition")), "folder guard: a plain temp folder outside every repository is accepted");
        // A parent with a `.git` entry git itself won't accept (an empty folder; a worktree-style file pointing nowhere):
        // refused by the walk up the parents, with no help from git.
        string fakeDir = Path.Combine(temp, "fake-dir"), fakeFile = Path.Combine(temp, "fake-file");
        Directory.CreateDirectory(Path.Combine(fakeDir, ".git"));
        Directory.CreateDirectory(fakeFile);
        File.WriteAllText(Path.Combine(fakeFile, ".git"), "gitdir: /nonexistent/elsewhere\n");
        Line(Refuses(root, Path.Combine(fakeDir, "sub", "audio-audition")) && Refuses(root, Path.Combine(fakeFile, "sub", "audio-audition")),
            "folder guard: a folder under a parent with a fake .git (an empty folder, or a file) is refused");
        // --pilot-pack itself refuses, exits non-zero, writes nothing there.
        var saved = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        int exit;
        try { exit = AudioPilot.Pack(new[] { "--pilot-pack", "--audition", Path.Combine(repo, "audio-audition"), "--no-c" }); }
        finally { Console.SetOut(saved); }
        bool nothing = !Directory.Exists(Path.Combine(repo, "audio-audition"));
        string message = output.ToString().Trim();
        Line(exit != 0 && nothing && message.Contains("inside the git repository"),
            $"folder guard: --pilot-pack --audition <inside a git repository> exits {exit}, writes nothing, says: {message.Split('\n')[0]}");
    }

    /// <summary>A WAV in any format, for stand-ins (24-bit, mono, 48 kHz...).</summary>
    private static void WriteAny(string path, float[] l, float[]? r, int rate, int bits, bool isFloat)
    {
        int ch = r == null ? 1 : 2, width = bits / 8, data = l.Length * width * ch;
        using var w = new BinaryWriter(File.Create(path));
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)(isFloat ? 3 : 1)); w.Write((short)ch); w.Write(rate); w.Write(rate * width * ch); w.Write((short)(width * ch)); w.Write((short)bits);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data);
        for (int i = 0; i < l.Length; i++)
            foreach (var x in r == null ? new[] { l[i] } : new[] { l[i], r[i] })
            {
                if (isFloat) w.Write(x);
                else if (bits == 16) w.Write((short)Math.Round(Math.Clamp(x, -1f, 1f) * 32767));
                else { int v = (int)Math.Round(Math.Clamp(x, -1f, 1f) * 8388607); w.Write((byte)v); w.Write((byte)(v >> 8)); w.Write((byte)(v >> 16)); }
            }
    }

    /// <summary>Pink-ish noise (seeded, independent per channel) at a given loudness.</summary>
    internal static Stereo PinkNoise(double seconds, double lufs, int seed)
    {
        int n = (int)(seconds * Rate);
        var s = new Stereo(n);
        foreach (var (x, k) in new[] { (s.L, 0), (s.R, 1) })
        {
            var rng = new Random(seed + k);
            double b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < n; i++)
            {
                double w = rng.NextDouble() * 2 - 1;
                b0 = 0.99765 * b0 + w * 0.0990460; b1 = 0.96300 * b1 + w * 0.2965164; b2 = 0.57000 * b2 + w * 1.0526913;
                x[i] = (float)((b0 + b1 + b2 + w * 0.1848) * 0.05);
            }
        }
        var o = new Stereo(n);
        o.Add(s, 0, Math.Pow(10, (lufs - AudioMeter.Integrated(s, Rate)) / 20));
        return o;
    }

    private static void CheckC(string root, string temp)
    {
        string audition = Path.Combine(temp, "check-audition");
        string masters = Path.Combine(audition, "masters", "pilot-c");
        Directory.CreateDirectory(masters);
        // Stand-ins: a 48 kHz 24-bit stereo sine pad, a 16-bit mono noise, a float file outside masters/ given by path.
        int n48 = 75 * 48000;
        var l = new float[n48];
        var r = new float[n48];
        for (int i = 0; i < n48; i++) { l[i] = (float)(0.2 * Math.Sin(2 * Math.PI * 220 * i / 48000.0)); r[i] = (float)(0.2 * Math.Sin(2 * Math.PI * 330 * i / 48000.0)); }
        WriteAny(Path.Combine(masters, "home-morning.wav"), l, r, 48000, 24, false);
        var noise = PinkNoise(64, -16, 5);
        WriteAny(Path.Combine(masters, "table.wav"), noise.L, null, Rate, 16, false);
        string take = Path.Combine(audition, "masters", "table-c-20261227-02.wav");
        WriteAny(take, noise.L, noise.R, Rate, 32, true);
        var saved = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        int all, one;
        try
        {
            all = AudioPilot.CheckC(new[] { "--pilot-check-c", "--audition", audition });
            one = AudioPilot.CheckC(new[] { "--pilot-check-c", "--audition", audition, take });
        }
        finally { Console.SetOut(saved); }
        string report = File.ReadAllText(Path.Combine(audition, "pilot", "c-report.txt"));
        string text = output.ToString();
        Line(all == 0 && text.Contains("48000 Hz, 24-bit PCM, 2 channels, 75.00 s") && text.Contains("44100 Hz, 16-bit PCM, 1 channel, 64.00 s")
             && Regex.IsMatch(text, @"intended 60-90 s: ok"),
            "C checks: masters/pilot-c/ stand-ins (48 kHz 24-bit stereo, 44.1 kHz 16-bit mono) read with their formats and lengths; c-report.txt written in the audition folder");
        Line(one == 0 && report.Contains("table-c-20261227-02.wav") && report.Contains("float 32-bit"),
            "C checks: a take given by path (the owner's naming, float 32) is checked and reported");
        if (AudioMeter.FfmpegPath() != null)
        {
            // check-c judges the seam on the audio the pack plays (44.1 kHz): the same verdict as the pack's note.
            Console.SetOut(new StringWriter());
            try { AudioPilot.CheckC(new[] { "--pilot-check-c", "--audition", audition }); }
            finally { Console.SetOut(saved); }
            report = File.ReadAllText(Path.Combine(audition, "pilot", "c-report.txt"));
            var c = AudioPilot.LoadC(audition);
            string? packSeam = c.Notes.Select(x => Regex.Match(x, @"^home-morning\.wav: .*? seam (\S+)")).FirstOrDefault(m => m.Success)?.Groups[1].Value;
            var checkSeam = Regex.Match(report, @"loop seam \(judged at 44\.1 kHz, as the pack plays it \(resampled from 48000 Hz\), as a loop\): (\S+)");
            Line(packSeam != null && checkSeam.Success && checkSeam.Groups[1].Value == packSeam,
                $"C checks: a 48 kHz file's seam is judged at 44.1 kHz, as the pack plays it: check-c says '{(checkSeam.Success ? checkSeam.Groups[1].Value : "?")}', the pack '{packSeam}'");
            AudioPilot.EmptyWork(audition);
            var monoLine = report.Split('\n').SkipWhile(x => !x.EndsWith("table.wav")).Skip(1).FirstOrDefault(x => x.TrimStart().StartsWith("loudness:")) ?? "";
            Line(monoLine.Contains("a mono file: ffmpeg measures its one channel") && !monoLine.Contains("warn"),
                "C checks: the mono file's ffmpeg cross-check explains the 3 LU single-channel difference instead of warning");
        }
        else Note("C checks: ffmpeg not found, so the 44.1 kHz seam and mono cross-check lines are skipped (not a failure)");
        // A silent take is refused with a plain message: no -inf or NaN in the report.
        string silentTake = Path.Combine(audition, "masters", "silent-take.wav");
        WavFile.Write(silentTake, new Stereo(70 * Rate));
        Console.SetOut(new StringWriter());
        int silentExit;
        try { silentExit = AudioPilot.CheckC(new[] { "--pilot-check-c", "--audition", audition, silentTake }); }
        finally { Console.SetOut(saved); }
        string silentReport = File.ReadAllText(Path.Combine(audition, "pilot", "c-report.txt"));
        Line(silentExit != 0 && silentReport.Contains("is silent") && !Regex.IsMatch(silentReport, @"inf\b|Infinity|∞|NaN"),
            "C checks: a silent take is refused with a plain message (no inf or NaN in the report)");
        if (AudioMeter.FfmpegPath() != null)
        {
            // --render-sequence --set CB1 with the 48 kHz Home: converted in work/, and work/ is empty afterwards.
            string seqOut = Path.Combine(temp, "seq-cb1.wav");
            Console.SetOut(new StringWriter());
            int noOut, seq;
            try
            {
                noOut = AudioPilot.RenderSequence(new[] { "--render-sequence", "--set", "CB1", "--audition", audition });
                seq = AudioPilot.RenderSequence(new[] { "--render-sequence", "--set", "CB1", "--audition", audition, "--out", seqOut });
            }
            finally { Console.SetOut(saved); }
            string work = Path.Combine(audition, "work");
            Line(noOut != 0 && seq == 0 && File.Exists(seqOut) && (!Directory.Exists(work) || !Directory.EnumerateFileSystemEntries(work).Any()),
                "render-sequence: --out is required; --set CB1 with a 48 kHz Home leaves work/ empty");
            File.Delete(seqOut);
        }
        // The meter at the file's own rate: the 48 kHz stand-in reads as the same signals made at 44.1 kHz (within 0.1 LU).
        var stand = WavFile.Read(Path.Combine(masters, "home-morning.wav"), out int rate48);
        double lufs48 = AudioMeter.Integrated(stand, rate48);
        var same = new Stereo(Sine(220, 0.2, 75).L, Sine(330, 0.2, 75).L);
        double lufs44 = AudioMeter.Integrated(same, Rate);
        Line(rate48 == 48000 && Math.Abs(lufs48 - lufs44) <= 0.1 && report.Contains("the pack would apply"),
            $"C checks: the 48 kHz stand-in measures {F(lufs48)} LUFS at its own rate, the same signals at 44.1 kHz {F(lufs44)} (within 0.1); the report gives the pack's gain");
        // A take inside a repository is refused before it is read (so the test needn't put audio there).
        string inRepo = Path.Combine(root, "build", "pilot-test-refuse-" + Guid.NewGuid().ToString("N")[..8] + ".wav");
        Console.SetOut(new StringWriter());
        int refused;
        try { refused = AudioPilot.CheckC(new[] { "--pilot-check-c", "--audition", audition, inRepo }); }
        finally { Console.SetOut(saved); }
        Line(refused != 0 && File.ReadAllText(Path.Combine(audition, "pilot", "c-report.txt")).Contains("refused"), "C checks: a file inside the repository is refused");
    }

    private static void PackAndBlindness(string root, string temp)
    {
        string audition = Path.Combine(temp, "pack-audition"), build = Path.Combine(temp, "pack-build");
        string masters = Path.Combine(audition, "masters", "pilot-c");
        Directory.CreateDirectory(masters);
        // The synthetic C: pink noise at -14 LUFS, stereo (as the plan asks), 70 s for Home and 80 s for the Table.
        WavFile.Write(Path.Combine(masters, "home-morning.wav"), PinkNoise(70, -14, 11));
        bool viaFfmpeg = AudioMeter.FfmpegPath() != null;
        var tableNoise = PinkNoise(80, -14, 12);
        if (viaFfmpeg) WriteAny(Path.Combine(masters, "table.wav"), tableNoise.L, tableNoise.R, 48000, 24, false);   // 48 kHz: the pack converts it through ffmpeg
        else
        {
            Note("pack: ffmpeg not found, so the 48 kHz stand-in C file is skipped (a 44.1 kHz one instead; not a failure)");
            WavFile.Write(Path.Combine(masters, "table.wav"), tableNoise);
        }
        var log = new StringWriter();
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int exit = AudioPilot.PackInto(root, AudioPilot.AuditionFolder(root, audition), build, noC: false, log, renders: null);
        Note($"pack with fixtures (A, B1, a pink-noise C): exit {exit}, {timer.Elapsed.TotalSeconds:F0} s");
        foreach (var l in log.ToString().Split('\n').Where(l => l.Contains("FAIL"))) Note(l.Trim());
        if (viaFfmpeg)
            Line(log.ToString().Contains("table.wav: 73.5 s") && !Directory.EnumerateFileSystemEntries(Path.Combine(audition, "work")).Any(),
                "pack: a 48 kHz 24-bit C file goes through ffmpeg (73.5 s at 44.1 kHz) and work/ is emptied after");
        string pilot = Path.Combine(audition, "pilot");
        if (!File.Exists(Path.Combine(pilot, "KEY-open-after-session-2.txt")))
        {
            Line(false, $"pack: the fixture pack exited {exit} and was not swapped in, so its level and blindness lines can't run");
            return;
        }
        var coded = Directory.GetFiles(Path.Combine(pilot, "session-1"), "*.wav").Concat(Directory.GetFiles(Path.Combine(pilot, "session-2"), "*.wav")).ToList();
        var levels = coded.Select(f =>
        {
            var s = WavFile.Read(f, out _);
            return (f, lufs: AudioMeter.Integrated(s, Rate), tp: AudioMeter.TruePeakDb(s, Rate));
        }).ToList();
        bool levelOk = coded.Count == 2 * (3 + 3 + 4) && levels.All(x => Math.Abs(x.lufs - AudioPilot.TargetLufs) <= AudioPilot.ToleranceLu && x.tp <= AudioPilot.CeilingDbtp);
        Line(levelOk, $"level match: {coded.Count} coded files (expected 20: pieces of 3, 3 and 4 in 2 sessions) read {F(levels.Select(x => x.lufs).DefaultIfEmpty(double.NaN).Min())} to {F(levels.Select(x => x.lufs).DefaultIfEmpty(double.NaN).Max())} LUFS (-23 ±0.5), true peak at most {F(levels.Select(x => x.tp).DefaultIfEmpty(double.NaN).Max())} dBTP (-1.0)");
        // Every coded file has its own bytes (the per-code dither), so no hash pairs the sessions.
        var hashes = coded.Select(f => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))).ToList();
        Line(hashes.Count > 0 && hashes.Distinct().Count() == hashes.Count, $"blindness: {hashes.Distinct().Count()} different SHA-256 over {hashes.Count} coded files");
        // Creation (inode) order says nothing: neither session's files were made in the sources' order.
        Line(InodeOrderHidden(audition), "blindness: neither session's inode order follows the sources' order (A, B1, C per piece)");
        // The report can't pair codes: within a piece, every code's line reads the same once the code and session go.
        var reportLines = File.ReadAllLines(Path.Combine(build, "pack-report.txt")).Where(l => Regex.IsMatch(l, @"^p-\d{4}\s")).ToList();
        var byPiece = reportLines.Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).GroupBy(p => p[2]).ToList();
        Line(reportLines.Count == coded.Count && byPiece.All(g => g.Select(p => string.Join(" ", p.Skip(3))).Distinct().Count() == 1),
            "blindness: pack-report.txt gives every code of a piece the same line (no figure pairs the sessions)");
        var blind = AudioPilot.Blindness(root, Path.Combine(audition, "pilot"), build);
        Line(blind.Count == 0, "blindness: names p-NNNN.wav only, no code twice, one length per piece, only fmt and data chunks, one timestamp, key in the audition folder, no source beside a code in the build folder"
                              + (blind.Count > 0 ? ": " + string.Join("; ", blind.Take(4)) : ""));
        // The checker itself catches a leak: a report line naming a source beside a code, and a stray file name.
        var code = Path.GetFileNameWithoutExtension(coded.FirstOrDefault() ?? "p-0000");
        File.AppendAllText(Path.Combine(build, "pack-report.txt"), $"{code} B1\n");
        File.Copy(coded.FirstOrDefault() ?? Path.Combine(temp, "none"), Path.Combine(pilot, "session-1", "home-b1.wav"));
        var caught = AudioPilot.Blindness(root, Path.Combine(audition, "pilot"), build);
        Line(caught.Any(p => p.Contains("source word")) && caught.Any(p => p.Contains("home-b1.wav")), "blindness: the checker catches a source beside a code and a telling file name");
        bool keyOk = File.Exists(Path.Combine(pilot, "KEY-open-after-session-2.txt")) && !Directory.GetFiles(build, "KEY*", SearchOption.AllDirectories).Any();
        Line(keyOk, "blindness: the key is in the audition folder only");
        // Session 2: new codes for the same files, pieces 3-2-1, each piece's order a derangement of session 1's.
        Line(Derangements(audition), "blindness: session 2 plays pieces 3, 2, 1, every file in a different position than in session 1");
    }

    /// <summary>The coded files' inode order, per session, mapped to (piece, source) through the key, against the order
    /// the sources are built in. True when neither session follows it.</summary>
    private static bool InodeOrderHidden(string audition)
    {
        string pilot = Path.Combine(audition, "pilot");
        var key = File.ReadAllLines(Path.Combine(pilot, "KEY-open-after-session-2.txt")).Where(l => l.StartsWith("p-"))
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToDictionary(k => k[0], k => (piece: int.Parse(k[3]), source: k[4]));
        string[] sourceOrder = { "A", "B1", "C", "CB1" };
        var built = key.Values.Distinct().OrderBy(v => v.piece).ThenBy(v => v.piece == 3 ? Array.IndexOf(new[] { "A", "B1", "CB1", "C" }, v.source) : Array.IndexOf(sourceOrder, v.source)).ToList();
        for (int s = 1; s <= 2; s++)
        {
            var files = Directory.GetFiles(Path.Combine(pilot, $"session-{s}"), "p-*.wav");
            var (code, output) = AudioMeter.RunTool("stat", new[] { OperatingSystem.IsMacOS() ? "-f" : "-c", OperatingSystem.IsMacOS() ? "%i %N" : "%i %n" }.Concat(files).ToArray());
            if (code != 0) return false;
            var order = output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(' ', 2))
                .OrderBy(p => long.Parse(p[0])).Select(p => key[Path.GetFileNameWithoutExtension(p[1].Trim())]).ToList();
            if (order.SequenceEqual(built)) return false;
        }
        return true;
    }

    /// <summary>A failing pack (bad input, a silent C, a check failing in staging) leaves the live pack as it was; a
    /// successful rebuild keeps the old key, coded files and extras under .old/, keeps the c-report live, ignores our own
    /// logs beside the report and leaves no named renders.</summary>
    private static void KeyKeeping(string root, string temp)
    {
        string audition = Path.Combine(temp, "keep-audition"), build = Path.Combine(temp, "keep-build");
        var log = new StringWriter();
        int first = AudioPilot.PackInto(root, AudioPilot.AuditionFolder(root, audition), build, noC: true, log, renders: null);
        string pilot = Path.Combine(audition, "pilot"), keyPath = Path.Combine(pilot, "KEY-open-after-session-2.txt");
        Line(first == 0 && !Directory.Exists(Path.Combine(pilot, "extras")) && !Directory.Exists(Path.Combine(build, "renders")),
            "pack: writes no extras (pilot/extras doesn't exist) and no named renders (none in the report folder) by default");
        Dictionary<string, string> Snapshot() => Directory.GetFiles(pilot, "*", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(pilot, f).StartsWith(".old") && !Path.GetRelativePath(pilot, f).StartsWith(".staging"))
            .ToDictionary(f => Path.GetRelativePath(pilot, f), f => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))));
        bool Same(Dictionary<string, string> x, Dictionary<string, string> y) => x.Count == y.Count && x.All(kv => y.TryGetValue(kv.Key, out var h) && h == kv.Value);
        bool NoStaging() => !Directory.Exists(Path.Combine(pilot, ".staging"));
        var before = Snapshot();
        string oldKey = File.Exists(keyPath) ? File.ReadAllText(keyPath) : "";
        // A broken input: a "table.wav" that isn't audio.
        string masters = Path.Combine(audition, "masters", "pilot-c");
        string bad = Path.Combine(masters, "table.wav");
        File.WriteAllText(bad, "not audio");
        int failed = AudioPilot.PackInto(root, audition, build, noC: false, new StringWriter(), renders: null);
        File.Delete(bad);
        Line(oldKeyExists(keyPath) && failed != 0 && Same(before, Snapshot()),
            $"rebuild: a failing input (a table.wav that isn't audio) exits {failed} and leaves the previous pack's {before.Count} files untouched");
        // A silent C file: refused at input, with a plain message.
        WavFile.Write(Path.Combine(masters, "home-morning.wav"), new Stereo(70 * Rate));
        var silentLog = new StringWriter();
        int silent = AudioPilot.PackInto(root, audition, build, noC: false, silentLog, renders: null);
        File.Delete(Path.Combine(masters, "home-morning.wav"));
        Line(silent != 0 && silentLog.ToString().Contains("home-morning.wav is silent") && Same(before, Snapshot()) && NoStaging(),
            $"rebuild: a silent C file is refused at input (\"{silentLog.ToString().Split('\n').FirstOrDefault(l => l.Contains("silent"))?.Trim()}\"), the live pack untouched");
        // A check failing after the whole pack is staged (as a level or a leak would): the live pack is untouched and
        // the staging folder deleted.
        AudioPilot.FailChecksForTest = true;
        var lateLog = new StringWriter();
        int late;
        try { late = AudioPilot.PackInto(root, audition, build, noC: true, lateLog, renders: null); }
        finally { AudioPilot.FailChecksForTest = false; }
        Line(late != 0 && Same(before, Snapshot()) && NoStaging() && lateLog.ToString().Contains("live pack") ,
            $"rebuild: a check failing in staging exits {late}, leaves the live pack's {before.Count} files untouched and deletes the staging folder");

        // Before the good rebuild: extras an earlier version left, a fresh c-report, our own logs beside the report, old renders.
        Directory.CreateDirectory(Path.Combine(pilot, "extras"));
        File.WriteAllText(Path.Combine(pilot, "extras", "sketch-h1.wav"), "an earlier pack's extra");
        var saved = Console.Out;
        Console.SetOut(new StringWriter());
        try { AudioPilot.CheckC(new[] { "--pilot-check-c", "--audition", audition }); }
        finally { Console.SetOut(saved); }
        string cReport = File.ReadAllText(Path.Combine(pilot, "c-report.txt"));
        Directory.CreateDirectory(Path.Combine(build, "qa", "mutants"));
        File.WriteAllText(Path.Combine(build, "qa", "mutants", "keyloss.log"), "p-1234  B1  a mutant's log line\n");
        File.WriteAllText(Path.Combine(build, "qa", "KEY-notes.txt"), "our notes\n");
        Directory.CreateDirectory(Path.Combine(build, "renders", "a"));
        File.WriteAllText(Path.Combine(build, "renders", "a", "home.wav"), "an earlier pack's render");

        var againLog = new StringWriter();
        int again = AudioPilot.PackInto(root, audition, build, noC: true, againLog, renders: null);
        string oldDir = Path.Combine(pilot, ".old");
        var keptKeys = Directory.Exists(oldDir) ? Directory.GetFiles(oldDir, "KEY-open-after-session-2.txt", SearchOption.AllDirectories) : Array.Empty<string>();
        int keptWavs = Directory.Exists(oldDir) ? Directory.GetFiles(oldDir, "p-*.wav", SearchOption.AllDirectories).Length : 0;
        Line(oldKey.Length > 0 && keptKeys.Any(k => File.ReadAllText(k) == oldKey) && keptWavs == before.Keys.Count(k => k.EndsWith(".wav") && Path.GetFileName(k).StartsWith("p-"))
             && File.Exists(keyPath) && File.ReadAllText(keyPath) != oldKey,
            $"rebuild: a successful rebuild moves the previous key and its {keptWavs} coded files to pilot/.old/ and writes a new key");
        Line(again == 0, "rebuild: our own files beside the report (qa/mutants/keyloss.log with a code beside a source, qa/KEY-notes.txt) don't fail the pack"
                         + (again == 0 ? "" : ": " + string.Join("; ", againLog.ToString().Split('\n').Where(l => l.Contains("FAIL")).Take(2))));
        bool extrasGone = !Directory.Exists(Path.Combine(pilot, "extras")) && Directory.Exists(oldDir)
                          && Directory.GetFiles(oldDir, "sketch-h1.wav", SearchOption.AllDirectories).Any();
        Line(extrasGone, "rebuild: the extras an earlier pack left in pilot/extras are moved to pilot/.old/, none in the listener's folder");
        Line(File.Exists(Path.Combine(pilot, "c-report.txt")) && File.ReadAllText(Path.Combine(pilot, "c-report.txt")) == cReport,
            "rebuild: the c-report written by --pilot-check-c just before stays live");
        Line(!Directory.Exists(Path.Combine(build, "renders")) && NoStaging(),
            "rebuild: the named renders an earlier pack left in the report folder are removed; no staging folder left");
    }

    /// <summary>The steps around the pack: --pilot-extras, --break names, the report and renders folders, --render-sequence.</summary>
    private static void Steps(string root, string temp)
    {
        string audition = Path.Combine(temp, "steps-audition");
        Directory.CreateDirectory(audition);
        var saved = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        int refused, wrote;
        try
        {
            refused = AudioPilot.PilotExtras(new[] { "--audition", audition });
            wrote = refused == 0 ? 0 : AudioPilot.PilotExtras(new[] { "--audition", audition, "--after-session-2" });
        }
        finally { Console.SetOut(saved); }
        string extras = Path.Combine(audition, "pilot", "extras");
        Line(refused != 0 && wrote == 0 && Directory.GetFiles(extras, "*.wav").Length == 5 && output.ToString().Contains("only after session 2"),
            "extras: --pilot-extras refuses without --after-session-2, and with it writes the 5 extras into pilot/extras");
        Line(UnknownBreaks(new[] { "--break", "nosuch" }).SequenceEqual(new[] { "nosuch" }) && UnknownBreaks(new[] { "--break", "guard,seam" }).Count == 0,
            "--break: an unknown mutant name is caught (the run exits 2 with the list of names)");
        Line(AudioPilot.ReportDirFor(root, Path.Combine(temp, "x-audition"), null) == Path.Combine(temp, "x-audition") + "-report"
             && AudioPilot.ReportDirFor(root, null, null) == Path.Combine(root, "build", "audio-pilot"),
            "report folder: a pack with --audition <dir> writes its report beside that folder, not in this repository's build/");
        bool rendersRefused;
        try { AudioPilot.RendersFolder(root, audition, Path.Combine(root, "build", "renders")); rendersRefused = false; }
        catch (InvalidOperationException) { rendersRefused = true; }
        Line(rendersRefused, "renders: --renders under the repository is refused (a listener could compare against named renders)");
    }

    private static bool oldKeyExists(string keyPath) => File.Exists(keyPath);

    private static bool Derangements(string audition)
    {
        string pilot = Path.Combine(audition, "pilot");
        var key = File.ReadAllLines(Path.Combine(pilot, "KEY-open-after-session-2.txt")).Where(l => l.StartsWith("p-")).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
        // code session position piece source ...: group by (piece, source file) through the source and the piece.
        var byFile = key.GroupBy(k => (piece: k[3], source: k[4])).ToList();
        if (byFile.Any(g => g.Count() != 2)) return false;
        foreach (var piece in byFile.GroupBy(g => g.Key.piece))
        {
            if (piece.Count() < 2) continue;
            if (piece.Any(g => g.First(k => k[1] == "1")[2] == g.First(k => k[1] == "2")[2])) return false;
        }
        var sheet2 = File.ReadAllText(Path.Combine(pilot, "session-2", "SHEET.txt"));
        int p3 = sheet2.IndexOf("Piece 3", StringComparison.Ordinal), p2 = sheet2.IndexOf("Piece 2", StringComparison.Ordinal), p1 = sheet2.IndexOf("Piece 1", StringComparison.Ordinal);
        return p3 >= 0 && p3 < p2 && p2 < p1;
    }

    private static void AUnchanged(string root)
    {
        var log = new StringWriter();
        bool ok = AudioHash.Check(root, log);
        Line(ok, "A unchanged: " + log.ToString().Trim().Split('\n').Last());
    }
}
