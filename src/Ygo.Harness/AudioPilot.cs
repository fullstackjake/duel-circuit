using System.Globalization;
using System.Text;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// Audio S3, the listening pilot, part (b) (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md sections 4-6): the render tool,
/// the number checks on any WAV, the checks on the owner's outside files ("C") and the blind pack. This file: the
/// audition folder and its guard, the A and B1 renders, the pieces, level matching, `--render-music`, `--pilot-measure`
/// and `--pilot-check-c`. The sequence is in AudioPilot.Sequence.cs, the pack in AudioPilot.Pack.cs.
///
/// The one rule: C files, and anything that says which code is which source, never go under a repository folder
/// (`build/` included). They live in the audition folder beside the repositories; <see cref="AuditionFolder"/> refuses
/// any folder inside the project or inside any git work tree.
/// </summary>
public static partial class AudioPilot
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const int Rate = Sfx.Rate;
    public const double TargetLufs = -23.0, ToleranceLu = 0.5, CeilingDbtp = -1.0, BusLufs = -24.0;
    public const double LeadInSeconds = 0.5, FadeSeconds = 3.0, PieceSeconds = 100.0;
    private const float LimiterThreshold = 0.80f;

    // ---- Test hooks: --pilot-test --break <name,...> feeds each guard a broken version to show its line fails ------

    internal static readonly HashSet<string> Breaks = new();
    internal static bool Broken(string name) => Breaks.Contains(name);

    private static string F(double x, string format = "F1") =>
        double.IsNegativeInfinity(x) ? "-inf" : double.IsPositiveInfinity(x) ? "inf" : x.ToString(format, Inv);

    internal static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "vendor"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not find the project root (folder containing vendor/)");
    }

    private static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    // ---- The audition folder (4.1) ---------------------------------------------------------------------------------

    private static StringComparison PathCase =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>True when <paramref name="path"/> is <paramref name="dir"/> or inside it.</summary>
    internal static bool IsUnder(string path, string dir)
    {
        string p = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar), d = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar);
        return p.Equals(d, PathCase) || p.StartsWith(d + Path.DirectorySeparatorChar, PathCase);
    }

    /// <summary>The path with every existing component's symbolic link followed (/tmp -> /private/tmp on a Mac).</summary>
    internal static string Real(string path)
    {
        string full = Path.GetFullPath(path);
        string root = Path.GetPathRoot(full) ?? "/";
        string current = root;
        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            string next = Path.Combine(current, part);
            for (int hops = 0; hops < 32; hops++)
            {
                FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
                if (!info.Exists || info.LinkTarget == null) break;
                next = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(next) ?? root, info.LinkTarget));
            }
            current = next;
        }
        return current;
    }

    /// <summary>
    /// The git work tree holding <paramref name="dir"/>, or null when it is in none. First a walk up the parents for a
    /// `.git` entry (a folder, or the file a worktree or submodule has), which needs no git; then `git rev-parse
    /// --show-toplevel` from the nearest existing parent. Only git's own "not a git repository" counts as outside: any
    /// other git failure returns a description, so the caller refuses rather than guessing. No git installed: the walk
    /// alone decides.
    /// </summary>
    internal static string? GitTopLevel(string dir)
    {
        var full = new DirectoryInfo(Path.GetFullPath(dir));
        if (!Broken("gitwalk"))
            for (var d = full; d != null; d = d.Parent)
            {
                string dotGit = Path.Combine(d.FullName, ".git");
                if (Directory.Exists(dotGit) || File.Exists(dotGit)) return d.FullName;
            }
        var probe = full;
        while (probe != null && !probe.Exists) probe = probe.Parent;
        if (probe == null) return null;
        try
        {
            var (code, output) = AudioMeter.RunTool("git", "-C", probe.FullName, "rev-parse", "--show-toplevel");
            string text = output.Trim();
            if (code == 0) return text.Length > 0 ? text.Split('\n')[^1].Trim() : $"(git says {probe.FullName} is in a work tree)";
            if (text.Contains("not a git repository", StringComparison.OrdinalIgnoreCase)) return null;
            return $"(unknown: git failed on {probe.FullName} with exit {code}: {text.Split('\n')[0]})";
        }
        catch (System.ComponentModel.Win32Exception) { return null; }   // no git installed: the walk above decided
    }

    /// <summary>
    /// The audition folder: <paramref name="given"/>, or `&lt;project root&gt;/../audio-audition`, as a full path. Throws
    /// InvalidOperationException if it is inside the project root or inside any git work tree (C may never sit there).
    /// </summary>
    public static string AuditionFolder(string root, string? given)
    {
        string dir = Path.GetFullPath(given ?? Path.Combine(root, "..", "audio-audition"));
        if (Broken("guard")) return dir;
        if (IsUnder(dir, root) || IsUnder(Real(dir), Real(root)))
            throw new InvalidOperationException($"the audition folder {dir} is inside the project folder {root}: the owner's outside files and the key may never be under a repository. Use a folder beside it (default {Path.GetFullPath(Path.Combine(root, "..", "audio-audition"))}).");
        var top = GitTopLevel(dir);
        if (top != null)
            throw new InvalidOperationException($"the audition folder {dir} is inside the git repository {top}, or git can't tell: the owner's outside files and the key may never be under a repository. Use a folder outside every repository.");
        return dir;
    }

    /// <summary>Refuses an output path for C material that is under the project or any git work tree.</summary>
    private static void GuardPrivate(string root, string path, string what)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(path)) ?? path;
        if (IsUnder(path, root) || IsUnder(Real(dir), Real(root)) || GitTopLevel(dir) != null)
            throw new InvalidOperationException($"{what} {path} would be inside a repository: refused (it holds the owner's outside audio)");
    }

    // ---- Renders of A (today) and B1 (the pilot scores) ------------------------------------------------------------

    private static readonly Dictionary<string, ThemeMusic> ThemeCache = new();
    private static readonly Dictionary<string, ScoreMusic> ScoreCache = new();
    private static float[]? _menu;

    internal static ThemeMusic Theme(string name)
    {
        lock (ThemeCache)
        {
            if (!ThemeCache.TryGetValue(name, out var m)) ThemeCache[name] = m = Sfx.Render(Sfx.Themes[name]);
            return m;
        }
    }

    internal static ScoreMusic B1(string name)
    {
        lock (ScoreCache)
        {
            if (!ScoreCache.TryGetValue(name, out var m)) ScoreCache[name] = m = ScoreRenderer.Render(PilotScores.All[name]);
            return m;
        }
    }

    internal static float[] Menu() => _menu ??= Sfx.Music["menu"]();

    private static int Samples(double seconds) => (int)Math.Round(seconds * Rate);

    /// <summary>The sum of some layers of a B1 loop (the layers that exist).</summary>
    internal static Stereo LoopMix(ScoreMusic m, params string[] layers)
    {
        var s = new Stereo(m.LoopBars * m.BarSamples);
        foreach (var l in layers.Where(m.Loop.ContainsKey)) s.Add(m.Loop[l], 0);
        return s;
    }

    /// <summary>The sum of every layer of a non-loop section (its tail included).</summary>
    internal static Stereo SectionMix(ScoreMusic m, string section, params string[] layers)
    {
        var parts = m.Sections[section];
        int n = parts.Values.Select(s => s.Length).DefaultIfEmpty(0).Max();
        var s = new Stereo(n);
        foreach (var (layer, audio) in parts)
            if (layers.Length == 0 || layers.Contains(layer)) s.Add(audio, 0);
        return s;
    }

    /// <summary>The sum of some layers of a today's theme (mono).</summary>
    internal static float[] ThemeMix(ThemeMusic m, params string[] layers)
    {
        var s = new float[m.Layers["bed"].Length];
        foreach (var l in layers)
        {
            var x = m.Layers[l];
            for (int i = 0; i < s.Length && i < x.Length; i++) s[i] += x[i];
        }
        return s;
    }

    /// <summary>Adds src (looping when asked) into dst from sample <paramref name="at"/> on, reading from position from.</summary>
    private static void Lay(Stereo dst, Stereo src, int at, long from = 0, bool loop = false, int until = int.MaxValue, double gain = 1)
    {
        int n = src.Length;
        if (n == 0) return;
        int end = Math.Min(dst.Length, until);
        for (int t = Math.Max(0, at); t < end; t++)
        {
            long p = from + (t - at);
            if (loop) p = ((p % n) + n) % n;
            else if (p >= n) break;
            if (p < 0) continue;
            dst.L[t] += (float)(src.L[p] * gain);
            dst.R[t] += (float)(src.R[p] * gain);
        }
    }

    // ---- The pieces (1.1): raw, before level matching, every file of a piece the same length ----------------------

    internal static int PieceLength => Samples(PieceSeconds);

    /// <summary>Piece 1, A: `menu` looped to 100 s after the lead-in.</summary>
    internal static Stereo HomeA()
    {
        var s = new Stereo(PieceLength);
        Lay(s, Stereo.FromMono(Menu()), Samples(LeadInSeconds), loop: true);
        return s;
    }

    /// <summary>Piece 1, B1: the 2-bar intro once, then the 24-bar loop, then the loop again from its top. Returns the seam
    /// time (where the loop is crossed) too.</summary>
    internal static (Stereo audio, double seam) HomeB1()
    {
        var m = B1("home.morning");
        var s = new Stereo(PieceLength);
        int at = Samples(LeadInSeconds);
        if (m.Sections.ContainsKey("intro")) Lay(s, SectionMix(m, "intro"), at);
        int introBars = m.Score.Sections.FirstOrDefault(x => x.Name == "intro")?.Bars ?? 0;
        int loopAt = at + introBars * m.BarSamples;
        Lay(s, LoopMix(m, m.Score.Everyday), loopAt, loop: true);
        return (s, (loopAt + m.LoopBars * m.BarSamples) / (double)Rate);
    }

    /// <summary>Piece 2, A: the `duel` theme, bed + drums, the lead fading in over 1 s from 40 s (the ace), as the game does.</summary>
    internal static Stereo TableA()
    {
        var m = Theme("duel");
        var s = new Stereo(PieceLength);
        int at = Samples(LeadInSeconds), ace = Samples(40), fade = Rate;
        var bedDrums = ThemeMix(m, "bed", "drums");
        var lead = m.Layers["lead"];
        int n = bedDrums.Length;
        for (int t = at; t < s.Length; t++)
        {
            int p = (t - at) % n;
            double g = t < ace ? 0 : Math.Min(1, (t - ace) / (double)fade);
            float x = (float)(bedDrums[p] + g * lead[p]);
            s.L[t] = x;
            s.R[t] = x;
        }
        return s;
    }

    /// <summary>Piece 2, B1: the 4-bar intro once, the loop (A then B) with bed + drums, the lead entering at the first
    /// 4-bar phrase start after 40 s, the loop crossed once. Returns the lead's entry and the seam time.</summary>
    internal static (Stereo audio, double lead, double seam) TableB1()
    {
        var m = B1("table");
        var s = new Stereo(PieceLength);
        int at = Samples(LeadInSeconds);
        int introBars = m.Score.Sections.FirstOrDefault(x => x.Name == "intro")?.Bars ?? 0;
        int loopAt = at + introBars * m.BarSamples;
        if (m.Sections.ContainsKey("intro"))
        {
            // The looping intro stops at the loop's start with the sequence's 20 ms fade (no hard cut).
            Lay(s, SectionMix(m, "intro"), at, until: loopAt);
            int fade = Samples(0.02);
            for (int t = Math.Max(at, loopAt - fade); t < loopAt; t++)
            {
                float g = (loopAt - t) / (float)fade;
                s.L[t] *= g;
                s.R[t] *= g;
            }
        }
        Lay(s, LoopMix(m, "bed", "drums"), loopAt, loop: true);
        int phrase = 4 * m.BarSamples, ace = Samples(40);
        int leadAt = loopAt + (int)Math.Ceiling(Math.Max(0, ace - loopAt) / (double)phrase) * phrase;
        if (m.Loop.TryGetValue("lead", out var lead))
            for (int t = leadAt; t < s.Length; t++)
            {
                long p = (t - loopAt) % lead.Length;
                double g = Math.Min(1, (t - leadAt) / (0.02 * Rate));   // 20 ms: no click at the entry
                s.L[t] += (float)(g * lead.L[p]);
                s.R[t] += (float)(g * lead.R[p]);
            }
        return (s, leadAt / (double)Rate, (loopAt + m.LoopBars * m.BarSamples) / (double)Rate);
    }

    /// <summary>A C file as a piece: looped when asked (its seam passed), else played once and padded with silence.</summary>
    internal static Stereo FromC(Stereo c, bool loop)
    {
        var s = new Stereo(PieceLength);
        Lay(s, c, Samples(LeadInSeconds), loop: loop);
        return s;
    }

    // ---- Level matching (4.4) --------------------------------------------------------------------------------------

    internal sealed record Matched(Stereo Audio, double GainDb, double BeforeLufs, double BeforeTp, double AfterLufs, double AfterTp,
        double LimiterDb, int Rounds, bool Ok, string Why, double Threshold = LimiterThreshold);

    /// <summary>The 3 s fade at the end (raised cosine), on a copy.</summary>
    internal static Stereo WithFade(Stereo raw, double seconds = FadeSeconds)
    {
        var s = new Stereo((float[])raw.L.Clone(), (float[])raw.R.Clone());
        int n = Math.Min(s.Length, Samples(seconds));
        for (int i = 0; i < n; i++)
        {
            int t = s.Length - n + i;
            float g = (float)(0.5 + 0.5 * Math.Cos(Math.PI * (i + 1) / n));
            s.L[t] *= g;
            s.R[t] *= g;
        }
        return s;
    }

    /// <summary>The gain, then the engine's own Limiter (threshold 0.80, lookahead 2 ms, release 120 ms, stereo linked),
    /// its delay taken out so the file stays aligned. Returns the limiter's largest reduction in dB.</summary>
    internal static (Stereo audio, double reductionDb) Limit(Stereo s, double gainDb, float threshold = LimiterThreshold)
    {
        var limiter = new Limiter(Rate, 2, threshold, 2f, 120f);
        int lat = limiter.LatencyFrames, n = s.Length;
        float g = (float)Math.Pow(10, gainDb / 20);
        var data = new float[2 * (n + lat)];
        for (int i = 0; i < n; i++) { data[2 * i] = s.L[i] * g; data[2 * i + 1] = s.R[i] * g; }
        limiter.Process(data, 2);
        var l = new float[n];
        var r = new float[n];
        for (int i = 0; i < n; i++) { l[i] = data[2 * (i + lat)]; r[i] = data[2 * (i + lat) + 1]; }
        return (new Stereo(l, r), -20 * Math.Log10(Math.Max(1e-9, limiter.MinGain)));
    }

    /// <summary>
    /// Level matching: gain = target - measured, the limiter, measure again, correct by the residual, at most 3 rounds.
    /// The fade goes on first so the file is measured as it will be heard. Fails outside ±0.5 LU or over -1.0 dBTP.
    /// The limiter starts at the plan's threshold (0.80); only if the true peak still ends within 0.1 dB of the ceiling
    /// (intersample overs the sample-peak limiter can't see) is the threshold lowered by the excess and the rounds run
    /// again, up to 3 times. The key records the threshold used.
    /// </summary>
    internal static Matched LevelMatch(Stereo raw, double fadeSeconds = FadeSeconds)
    {
        var src = fadeSeconds > 0 ? WithFade(raw, fadeSeconds) : raw;
        double before = AudioMeter.Integrated(src, Rate), beforeTp = AudioMeter.TruePeakDb(src, Rate);
        if (double.IsNegativeInfinity(before))
            return new Matched(src, 0, before, beforeTp, before, beforeTp, 0, 0, false, "silent: nothing to measure");
        double gain = Broken("match") ? 0 : TargetLufs - before, applied = 0, after = before, reduction = 0, tp = beforeTp;
        Stereo output = src;
        int rounds = 0;
        float threshold = LimiterThreshold;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            for (int r = 0; r < 3; r++)
            {
                (output, reduction) = Limit(src, gain, threshold);
                applied = gain;
                after = AudioMeter.Integrated(output, Rate);
                rounds++;
                if (Broken("match") || Math.Abs(after - TargetLufs) <= 0.02) break;
                gain += TargetLufs - after;   // the next round's gain; recorded only once it is applied
            }
            tp = AudioMeter.TruePeakDb(output, Rate);
            if (Broken("match") || tp <= CeilingDbtp - 0.1) break;
            threshold = (float)(threshold * Math.Pow(10, (CeilingDbtp - 0.2 - tp) / 20));
        }
        var why = new List<string>();
        if (!(Math.Abs(after - TargetLufs) <= ToleranceLu)) why.Add($"{F(after, "F2")} LUFS outside {F(TargetLufs)} ±{F(ToleranceLu)}");
        if (!(tp <= CeilingDbtp)) why.Add($"true peak {F(tp, "F2")} dBTP over {F(CeilingDbtp)}");
        return new Matched(output, applied, before, beforeTp, after, tp, reduction, rounds, why.Count == 0, string.Join("; ", why), threshold);
    }

    /// <summary>A file's integrated loudness, true peak and length, as one line.</summary>
    internal static string Numbers(Stereo s) =>
        $"{F(AudioMeter.Integrated(s, Rate), "F2")} LUFS, {F(AudioMeter.TruePeakDb(s, Rate), "F2")} dBTP, {F(s.Length / (double)Rate, "F2")} s";

    // ---- --render-music ----------------------------------------------------------------------------------------------

    /// <summary>`--render-music &lt;name&gt; [--out &lt;dir&gt;] [--transpose N] [--stems] [--section &lt;name&gt;] [--bars N]`.</summary>
    public static int RenderMusic(string[] args)
    {
        string root = FindRoot();
        string? name = args.FirstOrDefault(a => !a.StartsWith("--"));
        int at = Array.IndexOf(args, "--render-music");
        if (at >= 0 && at + 1 < args.Length) name = args[at + 1];
        if (name == null) { Console.WriteLine("render: give a name: a pilot score (" + string.Join(", ", PilotScores.All.Keys) + ") or a theme"); return 1; }
        int transpose = int.TryParse(Arg(args, "--transpose"), out var tr) ? tr : 0;
        bool stems = args.Contains("--stems");
        string? section = Arg(args, "--section");
        int bars = int.TryParse(Arg(args, "--bars"), out var b) ? b : 0;
        bool pilot = PilotScores.All.ContainsKey(name);
        if (!pilot && !Sfx.Themes.ContainsKey(name)) { Console.WriteLine($"render: no pilot score or theme named {name}"); return 1; }
        if (Arg(args, "--out") == null) { Console.WriteLine("render: give --out <dir> (named renders stay out of build/audio-pilot/, where a listener could compare against them)"); return 1; }
        string dir = Path.GetFullPath(Arg(args, "--out")!);
        var written = pilot ? RenderScore(name, dir, transpose, stems, section, bars) : RenderTheme(name, dir, transpose, stems);
        foreach (var (path, audio, seamOf) in written)
        {
            string seam = seamOf == null ? "" : $", loop seam {AudioMeter.Seam(seamOf).verdict}";
            Console.WriteLine($"render: {path}: {Numbers(audio)}{seam}");
        }
        return 0;
    }

    /// <summary>A pilot score: the everyday mix (the loop once, then the intro and the other sections after a second of
    /// silence each) and, with stems, each layer of each section and each part.</summary>
    internal static List<(string path, Stereo audio, Stereo? loop)> RenderScore(string name, string dir, int transpose, bool stems, string? only, int bars)
    {
        var score = PilotScores.All[name];
        var m = transpose == 0 ? B1(name) : ScoreRenderer.Render(score, transpose);
        var written = new List<(string, Stereo, Stereo?)>();
        var pieces = new List<Stereo>();
        Stereo? loop = null;
        if (m.LoopBars > 0 && (only == null || score.Loop.Contains(only)))
        {
            loop = LoopMix(m, score.Everyday);
            if (only != null)
            {
                int from = m.LoopMap.First(x => x.section == only).bar * m.BarSamples;
                int len = score.Sections.First(x => x.Name == only).Bars * m.BarSamples;
                loop = new Stereo(loop.L.AsSpan(from, len).ToArray(), loop.R.AsSpan(from, len).ToArray());
            }
            if (bars > 0) loop = new Stereo(loop.L.AsSpan(0, Math.Min(loop.Length, bars * m.BarSamples)).ToArray(), loop.R.AsSpan(0, Math.Min(loop.Length, bars * m.BarSamples)).ToArray());
            pieces.Add(loop);
        }
        foreach (var s in score.Sections.Where(s => !score.Loop.Contains(s.Name) && (only == null || only == s.Name)))
            if (m.Sections.ContainsKey(s.Name)) pieces.Add(SectionMix(m, s.Name, s.Name is "win" or "lose" ? Array.Empty<string>() : score.Everyday.Concat(new[] { "bed" }).Distinct().ToArray()));
        var mix = Join(pieces, Rate);
        string path = Path.Combine(dir, name + ".wav");
        WavFile.Write(path, mix);
        written.Add((path, mix, loop));
        if (stems)
        {
            foreach (var (layer, audio) in m.Loop.Where(_ => only == null || score.Loop.Contains(only)))
            {
                var p = Path.Combine(dir, name, "loop", layer + ".wav");
                WavFile.Write(p, audio);
                written.Add((p, audio, audio));
            }
            foreach (var (sec, layers) in m.Sections.Where(x => only == null || x.Key == only))
                foreach (var (layer, audio) in layers)
                {
                    var p = Path.Combine(dir, name, sec, layer + ".wav");
                    WavFile.Write(p, audio);
                    written.Add((p, audio, null));
                }
            foreach (var s in score.Sections.Where(s => only == null || only == s.Name))
                foreach (var (stem, audio) in ScoreRenderer.Stems(score, s.Name, transpose))
                {
                    var p = Path.Combine(dir, name, s.Name, "parts", stem + ".wav");
                    WavFile.Write(p, audio);
                    written.Add((p, audio, null));
                }
        }
        return written;
    }

    /// <summary>Today's theme: bed + drums + lead (the loop once), then the sting, victory and defeat after a second each;
    /// with stems, each layer.</summary>
    internal static List<(string path, Stereo audio, Stereo? loop)> RenderTheme(string name, string dir, int transpose, bool stems)
    {
        var m = transpose == 0 ? Theme(name) : Sfx.Render(Sfx.Themes[name], transpose);
        var loop = Stereo.FromMono(ThemeMix(m, "bed", "drums", "lead"));
        var mix = Join(new List<Stereo> { loop, Stereo.FromMono(m.Sting), Stereo.FromMono(m.Victory), Stereo.FromMono(m.Defeat) }, Rate);
        var written = new List<(string, Stereo, Stereo?)>();
        string path = Path.Combine(dir, name + ".wav");
        WavFile.Write(path, mix);
        written.Add((path, mix, loop));
        if (stems)
            foreach (var (layer, samples) in m.Layers)
            {
                var p = Path.Combine(dir, name, layer + ".wav");
                var audio = Stereo.FromMono(samples);
                WavFile.Write(p, audio);
                written.Add((p, audio, audio));
            }
        return written;
    }

    /// <summary>Pieces one after another, a gap of silence between.</summary>
    internal static Stereo Join(List<Stereo> pieces, int gap)
    {
        int n = pieces.Sum(p => p.Length) + Math.Max(0, pieces.Count - 1) * gap;
        var s = new Stereo(n);
        int at = 0;
        foreach (var p in pieces) { s.Add(p, at); at += p.Length + gap; }
        return s;
    }

    // ---- --pilot-measure and --pilot-check-c (section 6) ---------------------------------------------------------

    /// <summary>Why a file can't be used as music: "silent" (nothing above the -70 LUFS gate) or "nearly silent"
    /// (integrated under -50 LUFS, or sample peak under -50 dBFS); null when it is fine.</summary>
    internal static string? SilentWhy(Stereo s, int rate)
    {
        double lufs = AudioMeter.Integrated(s, rate), peak = AudioMeter.SamplePeakDb(s);
        if (double.IsNegativeInfinity(lufs) || double.IsNaN(lufs) || double.IsNegativeInfinity(peak))
            return "silent (nothing above the -70 LUFS gate)";
        if (lufs < -50 || peak < -50)
            return $"nearly silent ({F(lufs, "F1")} LUFS integrated, sample peak {F(peak, "F1")} dBFS; music for the pilot sits around -14 to -23 LUFS)";
        return null;
    }

    /// <summary>The number checks of section 6 on one file, as a block of lines. Estimates say so. The loop seam is
    /// judged on <paramref name="seamAudio"/> when given (the file at 44.1 kHz, as the pack plays it).</summary>
    internal static List<string> MeasureBlock(string path, Stereo s, int rate, WavFile.Format? format, double? barsAt, (double min, double max)? intended,
        Stereo? seamAudio = null, string seamHow = "the file as given")
    {
        var lines = new List<string> { path };
        double seconds = s.Length / (double)rate;
        lines.Add(format is { } f
            ? $"  format: {f.Rate} Hz, {(f.Float ? "float " : "")}{f.Bits}-bit{(f.Float ? "" : " PCM")}, {f.Channels} channel{(f.Channels == 1 ? "" : "s")}, {F(seconds, "F2")} s; chunks {string.Join(" ", f.Chunks)}"
            : $"  format: {rate} Hz, {F(seconds, "F2")} s");
        double lufs = AudioMeter.Integrated(s, rate), tp = AudioMeter.TruePeakDb(s, rate);
        var ff = File.Exists(path) && !(format == null) ? AudioMeter.Ffmpeg(path) : null;
        // A mono file: this tool plays it in both ears (L = R), as the pack does, and BS.1770 sums the two channels, so it
        // reads 3.01 LU over ffmpeg, which measures the single channel once. The cross-check allows for that.
        bool mono = format is { Channels: 1 };
        double expectFf = mono ? lufs - 3.01 : lufs;
        string cross = ff is { } x
            ? $" (ffmpeg {F(x.lufs)} LUFS, {F(x.peakDb)} dBTP{(mono ? $"; a mono file: ffmpeg measures its one channel, this tool plays it in both ears as the pack does, so reads 3.0 LU more by the BS.1770 channel sum (ffmpeg + 3.0 = {F(x.lufs + 3.01)})" : "")}{(Math.Abs(x.lufs - expectFf) > 0.3 || Math.Abs(x.peakDb - tp) > 0.3 ? "; differs by over 0.3: warn" : "")})"
            : AudioMeter.FfmpegPath() == null ? " (no ffmpeg: not cross-checked)" : "";
        lines.Add($"  loudness: {F(lufs, "F2")} LUFS integrated, short-term max {F(AudioMeter.ShortTermMax(s, rate), "F1")}; the pack would apply {F(TargetLufs - lufs, "+0.0;-0.0")} dB{cross}");
        lines.Add($"  true peak: {F(tp, "F2")} dBTP before gain; sample peak {F(AudioMeter.SamplePeakDb(s), "F2")} dBFS");
        int clipped = 0;
        double dcL = 0, dcR = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (Math.Abs(s.L[i]) >= 0.999f) clipped++;
            if (Math.Abs(s.R[i]) >= 0.999f) clipped++;
            dcL += s.L[i]; dcR += s.R[i];
        }
        dcL /= Math.Max(1, s.Length); dcR /= Math.Max(1, s.Length);
        lines.Add($"  clipping: {clipped} samples at ±0.999 or more; DC L {F(100 * dcL, "F3")}% R {F(100 * dcR, "F3")}%");
        var (verdict, jump, typical) = seamAudio != null ? AudioMeter.Seam(seamAudio, Rate) : AudioMeter.Seam(s, rate);
        lines.Add($"  loop seam ({seamHow}, as a loop): {verdict} (jump {F(jump, "F4")}, 99.9% of steps under {F(typical, "F4")})");
        var tempo = AudioMeter.Tempo(s, rate);
        lines.Add("  tempo (estimate): " + (tempo.Count == 0 ? "too short" : string.Join(", ", tempo.Select(t => $"{F(t.bpm)} bpm ({F(t.strength, "F2")})"))));
        double? bpm = barsAt ?? (tempo.Count > 0 ? tempo[0].bpm : null);
        string barsText = "";
        if (bpm is { } bp)
        {
            double bars = seconds * bp / 240;
            double off = Math.Abs(bars - 4 * Math.Round(bars / 4));
            barsText = $"; at {F(bp)} bpm{(barsAt == null ? " (estimated)" : "")} {F(bars, "F2")} bars, {(off <= 0.25 ? "within" : "not within")} 0.25 bar of a multiple of 4";
        }
        string intendedText = intended is { } iv ? $", intended {F(iv.min, "F0")}-{F(iv.max, "F0")} s: {(seconds >= iv.min && seconds <= iv.max ? "ok" : "outside")}" : "";
        lines.Add($"  length: {F(seconds, "F2")} s{intendedText}{barsText}");
        var key = AudioMeter.Key(s, rate);
        if (key.Count == 2) lines.Add($"  key (estimate): {key[0].key} r {F(key[0].r, "F2")}, runner-up {key[1].key} r {F(key[1].r, "F2")} (margin {F(key[0].r - key[1].r, "F2")})");
        var (corr, drop) = AudioMeter.Mono(s, rate);
        lines.Add($"  mono: L/R correlation {F(corr, "F2")} ({(corr > 0 ? "pass" : "warn")}), mono-sum drop {F(drop, "F2")} LU ({(drop < 1.5 ? "pass" : "warn")})");
        double Quiet(bool end)
        {
            int count = 0;
            for (int k = 0; k < s.Length; k++)
            {
                int i = end ? s.Length - 1 - k : k;
                if (Math.Abs(s.L[i]) >= 0.001f || Math.Abs(s.R[i]) >= 0.001f) break;
                count++;
            }
            return count / (double)rate;
        }
        lines.Add($"  silence at the ends (under -60 dBFS): start {F(Quiet(false), "F2")} s, end {F(Quiet(true), "F2")} s");
        return lines;
    }

    /// <summary>Reads any audio file: a WAV directly; another format, or (when asked) another rate, through ffmpeg into
    /// <paramref name="work"/>. Null with a reason when it can't.</summary>
    internal static (Stereo? audio, int rate, WavFile.Format? format, string why) ReadAny(string path, string? work, bool need44k = false)
    {
        bool wav = path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".wave", StringComparison.OrdinalIgnoreCase);
        if (wav)
        {
            try
            {
                var s = WavFile.Read(path, out int rate, out var format);
                if (!need44k || rate == Rate) return (s, rate, format, "");
            }
            catch (InvalidDataException e) { if (AudioMeter.FfmpegPath() == null) return (null, 0, null, e.Message); }
        }
        var ff = AudioMeter.FfmpegPath();
        if (ff == null) return (null, 0, null, $"{path}: {(wav ? "not at 44.1 kHz" : "not a WAV")}, and converting needs ffmpeg, which isn't on the PATH");
        if (work == null) return (null, 0, null, $"{path}: needs converting, and there is no work folder");
        Directory.CreateDirectory(work);
        string outPath = Path.Combine(work, Path.GetFileNameWithoutExtension(path) + ".converted.wav");
        var args = new List<string> { "-hide_banner", "-loglevel", "error", "-y", "-i", path };
        if (need44k) args.AddRange(new[] { "-ar", "44100" });
        args.AddRange(new[] { "-c:a", "pcm_f32le", outPath });
        var (code, output) = AudioMeter.RunTool(ff, args.ToArray());
        if (code != 0) return (null, 0, null, $"{path}: ffmpeg couldn't convert it: {output.Trim()}");
        var c = WavFile.Read(outPath, out int r2, out var f2);
        return (c, r2, f2, "");
    }

    /// <summary>`--pilot-measure &lt;file&gt; [...] [--bars-at &lt;bpm&gt;] [--intended &lt;min&gt;-&lt;max&gt;]`.</summary>
    public static int Measure(string[] args)
    {
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--bars-at" or "--intended" or "--audition") { i++; continue; }
            if (args[i] == "--pilot-measure" || args[i].StartsWith("--")) continue;
            files.Add(args[i]);
        }
        double? barsAt = double.TryParse(Arg(args, "--bars-at"), NumberStyles.Float, Inv, out var bb) ? bb : null;
        var intended = ParseRange(Arg(args, "--intended"));
        if (files.Count == 0) { Console.WriteLine("measure: give one or more audio files"); return 1; }
        int bad = 0;
        foreach (var f in files)
        {
            var (audio, rate, format, why) = ReadAny(f, work: null);
            if (audio == null) { bad++; Console.WriteLine($"measure: FAIL {why}"); continue; }
            foreach (var l in MeasureBlock(Path.GetFullPath(f), audio, rate, format, barsAt, intended)) Console.WriteLine(l);
        }
        return bad > 0 ? 1 : 0;
    }

    private static (double, double)? ParseRange(string? text)
    {
        if (text == null) return null;
        var p = text.Split('-');
        return p.Length == 2 && double.TryParse(p[0], NumberStyles.Float, Inv, out var a) && double.TryParse(p[1], NumberStyles.Float, Inv, out var b) ? (a, b) : null;
    }

    /// <summary>A take's intended length from its name (the request sheets: Home and the Table 60-90 s; a Table ending a
    /// few seconds), or null when the name says neither.</summary>
    internal static (double, double)? Intended(string name)
    {
        name = name.ToLowerInvariant();
        if (name.StartsWith("table-win") || name.StartsWith("table-lose")) return (2, 12);
        if (name.StartsWith("home") || name.StartsWith("table")) return (60, 90);
        return null;
    }

    /// <summary>
    /// `--pilot-check-c [--audition &lt;dir&gt;] [file ...]`: the number checks of section 6 on the owner's files: every
    /// audio file in &lt;audition&gt;/masters/pilot-c/, or the files given (any take, anywhere outside a repository, so each
    /// can be checked before one is chosen). Writes &lt;audition&gt;/pilot/c-report.txt and prints it. Exit 1 only when a
    /// file can't be read.
    /// </summary>
    public static int CheckC(string[] args)
    {
        string root = FindRoot();
        string audition;
        try { audition = AuditionFolder(root, Arg(args, "--audition")); }
        catch (InvalidOperationException e) { Console.WriteLine($"check-c: refused: {e.Message}"); return 1; }
        var given = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--audition" or "--intended" or "--bars-at") { i++; continue; }
            if (!args[i].StartsWith("--")) given.Add(Path.GetFullPath(args[i]));
        }
        string masters = Path.Combine(audition, "masters", "pilot-c");
        var files = given.Count > 0 ? given
            : Directory.Exists(masters) ? Directory.GetFiles(masters).Where(IsAudio).OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string>();
        var report = new List<string>
        {
            "# Number checks on the owner's outside files (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 6).",
            $"# Written {DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", Inv)} UTC. Tempo and key are estimates; failures here are warnings for the owner, except an unreadable file.",
            "",
        };
        if (files.Count == 0) report.Add($"No audio files in {masters} (and none given).");
        int bad = 0;
        double? barsAt = double.TryParse(Arg(args, "--bars-at"), NumberStyles.Float, Inv, out var bb) ? bb : null;
        var intendedArg = ParseRange(Arg(args, "--intended"));
        foreach (var f in files)
        {
            if (IsUnder(f, root) || GitTopLevel(Path.GetDirectoryName(f) ?? f) != null)
            {
                bad++;
                report.Add($"{f}\n  refused: it is inside a repository. Outside audio stays in {audition}/masters/ and never under a repository.\n");
                continue;
            }
            var (audio, rate, format, why) = ReadAny(f, Path.Combine(audition, "work"));
            if (audio == null) { bad++; report.Add($"{f}\n  FAIL: {why}\n"); continue; }
            if (!Broken("silentc") && SilentWhy(audio, rate) is { } silent)
            {
                bad++;
                report.Add($"{f}\n  FAIL: the file is {silent}. The pack refuses it; check the export.\n");
                continue;
            }
            (double, double)? intended = intendedArg ?? Intended(Path.GetFileNameWithoutExtension(f));
            // The seam is judged on the audio the pack plays: the file at 44.1 kHz (resampled through ffmpeg if not).
            Stereo? at44 = null;
            string seamHow = "the file as given";
            if (rate != Rate && !Broken("seamnative"))
            {
                var (r44, _, _, why44) = ReadAny(f, Path.Combine(audition, "work"), need44k: true);
                if (r44 != null) { at44 = r44; seamHow = $"judged at 44.1 kHz, as the pack plays it (resampled from {rate} Hz)"; }
                else seamHow = $"judged at {rate} Hz: {why44}";
            }
            report.AddRange(MeasureBlock(f, audio, rate, format, barsAt, intended, at44, seamHow));
            report.Add("");
        }
        EmptyWork(audition);
        string outPath = Path.Combine(audition, "pilot", "c-report.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllText(outPath, string.Join("\n", report) + "\n");
        foreach (var l in report) Console.WriteLine(l);
        Console.WriteLine($"check-c: wrote {outPath} ({files.Count} file{(files.Count == 1 ? "" : "s")}{(bad > 0 ? $", {bad} unreadable or refused" : "")})");
        return bad > 0 ? 1 : 0;
    }

    private static bool IsAudio(string f) =>
        new[] { ".wav", ".wave", ".mp3", ".m4a", ".aac", ".flac", ".ogg", ".aif", ".aiff" }.Contains(Path.GetExtension(f).ToLowerInvariant());

    /// <summary>Empties &lt;audition&gt;/work/ (temporary conversions of C) after each run.</summary>
    internal static void EmptyWork(string audition)
    {
        string work = Path.Combine(audition, "work");
        if (!Directory.Exists(work)) return;
        foreach (var f in Directory.GetFiles(work)) File.Delete(f);
    }
}
