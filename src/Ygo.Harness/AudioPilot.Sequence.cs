using System.Globalization;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// The sequence (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 4.2, 4.3): a state script (fixtures/pilot-sequence.txt)
/// played by each set's own rules. A follows today's code (Sounds.cs, DuelController.UpdateMusic); B1 follows spec 5.2
/// and 5.5 with the pilot Table and Home Morning; C plays the owner's files, which can't react; CB1 is C's Home with
/// B1's duel. The effects are today's renders, mono, centred, at gain x 0.8: the same track in every set.
/// </summary>
public static partial class AudioPilot
{
    public sealed record Cue(double At, string Kind, string[] Args, int Line);

    public static readonly string[] Sets = { "A", "B1", "CB1", "C" };

    /// <summary>Reads a state script. An unknown event, a bad argument or an unknown effect name is a FormatException
    /// naming the line; so is a script without an `end`.</summary>
    public static List<Cue> ParseScript(string text)
    {
        var cues = new List<Cue>();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        double last = double.NegativeInfinity;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) continue;
            int n = i + 1;
            if (!double.TryParse(p[0], NumberStyles.Float, Inv, out double at) || at < 0)
                throw new FormatException($"script line {n}: '{p[0]}' is not a time in seconds");
            if (at < last) throw new FormatException($"script line {n}: {p[0]} s comes before the line above");
            last = at;
            if (p.Length < 2) throw new FormatException($"script line {n}: no event");
            string kind = p[1];
            var a = p.Skip(2).ToArray();
            string? why = kind switch
            {
                "place" => a.Length == 1 && a[0] is "home" or "map" ? null : "place takes home or map",
                "versus" or "duel" or "results" => a.Length == 0 ? null : $"{kind} takes nothing",
                "ace" or "lethal" => a.Length == 1 && a[0] is "on" or "off" ? null : $"{kind} takes on or off",
                "low" => a.Length == 1 && a[0] is "me" or "them" or "none" ? null : "low takes me, them or none",
                "final" or "end" => a.Length == 1 && double.TryParse(a[0], NumberStyles.Float, Inv, out var s) && s >= 0 ? null : $"{kind} takes seconds",
                "ending" => a.Length == 1 && a[0] is "win" or "lose" ? null : "ending takes win or lose",
                "sfx" => a.Length is 1 or 2 && (Sfx.Effects.ContainsKey(a[0]) || Broken("script")) && (a.Length == 1 || double.TryParse(a[1], NumberStyles.Float, Inv, out _))
                    ? null : a.Length == 0 ? "sfx takes an effect name" : $"no effect named '{a[0]}' (or a bad gain)",
                _ => $"unknown event '{kind}'",
            };
            if (why != null)
            {
                if (Broken("script")) continue;   // the mutant: unknown lines skipped
                throw new FormatException($"script line {n}: {why}");
            }
            cues.Add(new Cue(at, kind, a, n));
        }
        if (!cues.Any(c => c.Kind == "end")) throw new FormatException("script: no end line");
        return cues;
    }

    internal static string ScriptPath(string root) => Path.Combine(root, "src", "Ygo.Harness", "fixtures", "pilot-sequence.txt");

    // ---- Clips: a piece of audio placed in the bus, with fades and an optional moving low-pass ---------------------

    private sealed class Clip
    {
        public Stereo Src = new Stereo(0);
        public bool Loop;
        public long From;            // position in Src at Start
        public int Start, End = int.MaxValue, FadeIn, FadeOut;
        public double Gain = 1;
        public bool LowPass;
        public double LpFrom = 1500, LpTo = 1500;
        public int LpStart = int.MaxValue, LpLength = 1;

        public void Stop(int at, int fade)
        {
            if (End != int.MaxValue && End <= at + fade) return;
            End = Math.Max(Start, at + fade);
            FadeOut = Math.Max(1, fade);
        }

        public double Cutoff(int t) =>
            t < LpStart ? LpFrom : t >= LpStart + LpLength ? LpTo : LpFrom * Math.Pow(LpTo / LpFrom, (t - LpStart) / (double)LpLength);
    }

    private static void Render(Stereo bus, Clip c)
    {
        int n = c.Src.Length;
        if (n == 0) return;
        int end = Math.Min(bus.Length, c.End);
        double b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
        double xl1 = 0, xl2 = 0, yl1 = 0, yl2 = 0, xr1 = 0, xr2 = 0, yr1 = 0, yr2 = 0;
        for (int t = Math.Max(0, c.Start); t < end; t++)
        {
            long p = c.From + (t - c.Start);
            if (c.Loop) p = ((p % n) + n) % n;
            else if (p >= n) break;
            if (p < 0) continue;
            double g = c.Gain;
            if (c.FadeIn > 0 && t - c.Start < c.FadeIn) g *= (t - c.Start) / (double)c.FadeIn;
            if (c.End != int.MaxValue && c.FadeOut > 0 && t >= c.End - c.FadeOut) g *= Math.Max(0, c.End - t) / (double)c.FadeOut;
            double l = c.Src.L[p], r = c.Src.R[p];
            if (c.LowPass)
            {
                if (((t - c.Start) & 15) == 0)
                {
                    // A 2-pole Butterworth low-pass (RBJ), its cutoff moving with the clip.
                    double w = 2 * Math.PI * Math.Min(c.Cutoff(t), 0.45 * Rate) / Rate, alpha = Math.Sin(w) / (2 * Math.Sqrt(0.5)), cw = Math.Cos(w);
                    double a0 = 1 + alpha;
                    b0 = (1 - cw) / 2 / a0; b1 = (1 - cw) / a0; b2 = b0; a1 = -2 * cw / a0; a2 = (1 - alpha) / a0;
                }
                double yl = b0 * l + b1 * xl1 + b2 * xl2 - a1 * yl1 - a2 * yl2;
                xl2 = xl1; xl1 = l; yl2 = yl1; yl1 = yl;
                double yr = b0 * r + b1 * xr1 + b2 * xr2 - a1 * yr1 - a2 * yr2;
                xr2 = xr1; xr1 = r; yr2 = yr1; yr1 = yr;
                l = yl; r = yr;
            }
            bus.L[t] += (float)(g * l);
            bus.R[t] += (float)(g * r);
        }
    }

    private static double Db(double db) => Math.Pow(10, db / 20);

    // ---- The owner's files ---------------------------------------------------------------------------------------

    internal sealed class CSources
    {
        public Stereo? Home, Table, Win;
        public bool HomeLoops, TableLoops;
        public string HomeFile = "", TableFile = "", WinFile = "";
        public List<string> Notes = new();
        public bool Any => Home != null || Table != null;
    }

    /// <summary>The C files the pack reads (masters/pilot-c/home-morning, table, table-win; .wav, or another format through
    /// ffmpeg), at 44.1 kHz (converted through ffmpeg into work/ if not). Each loops only if its seam is seamless.</summary>
    internal static CSources LoadC(string audition)
    {
        var c = new CSources();
        string masters = Path.Combine(audition, "masters", "pilot-c"), work = Path.Combine(audition, "work");
        string? Find(string slot) => !Directory.Exists(masters) ? null
            : Directory.GetFiles(masters).Where(f => Path.GetFileNameWithoutExtension(f).Equals(slot, StringComparison.OrdinalIgnoreCase) && IsAudio(f))
                .OrderBy(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? 0 : 1).FirstOrDefault();
        foreach (var slot in new[] { "home-morning", "table", "table-win" })
        {
            var path = Find(slot);
            if (path == null) continue;
            var (audio, _, _, why) = ReadAny(path, work, need44k: true);
            if (audio == null) throw new InvalidOperationException(why);
            string name = Path.GetFileName(path);
            if (!Broken("silentc") && SilentWhy(audio, Rate) is { } silent)
                throw new InvalidOperationException($"masters/pilot-c/{name} is {silent}: the pack needs the music itself. Check the export, or move the file out.");
            string seam = AudioMeter.Seam(audio).verdict;
            switch (slot)
            {
                case "home-morning": c.Home = audio; c.HomeLoops = seam == "seamless"; c.HomeFile = name; break;
                case "table": c.Table = audio; c.TableLoops = seam == "seamless"; c.TableFile = name; break;
                default: c.Win = audio; c.WinFile = name; break;
            }
            string plays = slot switch
            {
                "home-morning" => seam == "seamless" ? ", looped" : ", played once then silence",
                "table" => ", played as given",   // the Table's C is never looped (piece 2 plays the file through)
                _ => "",
            };
            c.Notes.Add($"{name}: {F(audio.Length / (double)Rate, "F1")} s, seam {seam} (judged at 44.1 kHz){plays}");
        }
        return c;
    }

    // ---- One set's sequence ----------------------------------------------------------------------------------------

    internal sealed class SequenceResult
    {
        public Stereo Music = new Stereo(0), Effects = new Stereo(0);
        public List<string> Trace = new();
        public double MusicLufs;
        public double FadeSeconds = AudioPilot.FadeSeconds;
    }

    /// <summary>The effects track: every `sfx` line, today's render, mono, centred, at gain x 0.8 (the default effects
    /// volume), unscaled.</summary>
    private static Stereo EffectsTrack(List<Cue> script, int length)
    {
        var bus = new Stereo(length);
        var cache = new Dictionary<string, Stereo>();
        foreach (var c in script.Where(c => c.Kind == "sfx"))
        {
            if (!cache.TryGetValue(c.Args[0], out var s)) cache[c.Args[0]] = s = Stereo.FromMono(Sfx.Effects[c.Args[0]]());
            double gain = c.Args.Length > 1 ? double.Parse(c.Args[1], Inv) : 1;
            bus.Add(s, FileSample(c.At), 0.8 * gain);
        }
        return bus;
    }

    private static int FileSample(double scriptSeconds) => Samples(LeadInSeconds + scriptSeconds);

    internal static int SequenceLength(List<Cue> script)
    {
        var end = script.Last(c => c.Kind == "end");
        return FileSample(end.At + double.Parse(end.Args[0], Inv));
    }

    /// <summary>
    /// A set's music bus for the script, before scaling. A: today's tracks at Music 0.5, the `win` effect at 0.8.
    /// B1, CB1, C: spec 7.1's relative levels (place music 2 LU under the duel's bed + drums + lead; the ending's
    /// short-term maximum 4 LU over it). Trace lines say what the set did at each event.
    /// </summary>
    internal static (Stereo bus, List<string> trace) MusicBus(List<Cue> script, string set, CSources c)
    {
        int length = SequenceLength(script);
        var clips = new List<Clip>();
        var trace = new List<string>();
        void Say(Cue cue, string what) => trace.Add($"{F(cue.At, "F1"),6} {cue.Kind}{(cue.Args.Length > 0 ? " " + string.Join(" ", cue.Args) : "")}: {what}");
        if (set == "A") ScriptA(script, clips, Say);
        else
        {
            bool cHome = set is "CB1" or "C", cDuel = set == "C";
            if (cHome && c.Home == null) throw new InvalidOperationException($"set {set} needs masters/pilot-c/home-morning.wav");
            if (cDuel && c.Table == null) throw new InvalidOperationException("set C needs masters/pilot-c/table.wav");
            ScriptNew(script, clips, Say, set, c);
        }
        var bus = new Stereo(length);
        foreach (var clip in clips) Render(bus, clip);
        return (bus, trace);
    }

    /// <summary>Set A: today's behaviour, from the code.</summary>
    private static void ScriptA(List<Cue> script, List<Clip> clips, Action<Cue, string> say)
    {
        const double music = 0.5;   // MusicVolume's default: every track at 0.5
        var duel = Theme("duel");
        var menuAudio = Stereo.FromMono(Menu());
        var layers = Sfx.LayerNames.ToDictionary(n => n, n => Stereo.FromMono(duel.Layers[n]));
        Clip? menu = null;
        var open = new Dictionary<string, Clip>();
        int duelStart = 0;
        bool ace = false, lethal = false;
        string low = "none";
        int second = Rate, fast = Rate / 6;
        void On(string layer, int at, int fade)
        {
            if (open.ContainsKey(layer)) return;
            var clip = new Clip { Src = layers[layer], Loop = true, From = at - duelStart, Start = at, FadeIn = fade, Gain = music };
            clips.Add(clip);
            open[layer] = clip;
        }
        void Off(string layer, int at, int fade) { if (open.Remove(layer, out var clip)) clip.Stop(at, fade); }
        void Targets(int at, int fade)
        {
            // Sounds.LayerTargets: lethal alone; else bed and drums, the lead with the ace, drive with any low, dread (you) or hope (them).
            var want = lethal ? new[] { "lethal" }
                : new[] { "bed", "drums" }.Concat(ace ? new[] { "lead" } : Array.Empty<string>())
                    .Concat(low == "me" ? new[] { "drive", "dread" } : low == "them" ? new[] { "drive", "hope" } : Array.Empty<string>()).ToArray();
            foreach (var l in open.Keys.Except(want).ToList()) Off(l, at, fade);
            foreach (var l in want) On(l, at, fade);
        }
        bool inDuel = false, ended = false;
        foreach (var cue in script)
        {
            int t = FileSample(cue.At);
            switch (cue.Kind)
            {
                case "place":
                    if (menu == null) { menu = new Clip { Src = menuAudio, Loop = true, Start = t, Gain = music }; clips.Add(menu); say(cue, "`menu` from the top"); }
                    else say(cue, "`menu` carries on");
                    break;
                case "versus": say(cue, "`menu` carries on: no sting for an everyday opponent"); break;
                case "duel":
                    menu?.Stop(t, second);
                    menu = null;
                    duelStart = t;
                    inDuel = true;
                    Targets(t, second);
                    say(cue, "the `duel` theme from the top, bed + drums, crossfading from `menu` over 1 s (Sounds.Switch)");
                    break;
                case "ace":
                    ace = cue.Args[0] == "on";
                    if (inDuel && !ended) Targets(t, second);
                    say(cue, ended ? "nothing: the state is frozen once there is a winner" : $"the lead {(ace ? "fades in" : "fades out")} over 1 s at once");
                    break;
                case "low":
                    low = cue.Args[0];
                    if (inDuel && !ended) Targets(t, second);
                    say(cue, low == "none" ? "drive and dread/hope fade out over 1 s" : $"drive + {(low == "me" ? "dread" : "hope")} fade in over 1 s at once (LP 2000 or less)");
                    break;
                case "lethal":
                    lethal = cue.Args[0] == "on";
                    if (inDuel && !ended) Targets(t, fast);
                    say(cue, lethal ? "the lethal heartbeat alone; the other layers fade in 1/6 s (Sounds.DuelState speeds layer fades to 6 per second for 0.5 s around a lethal change, Sounds.cs:566)" : "the layers come back in 1/6 s");
                    break;
                case "final":
                    ended = true;
                    say(cue, "nothing: UpdateMusic returns before DuelState once there is a winner (DuelController.cs, the `_board.Winner >= 0` return), so the heartbeat carries on");
                    break;
                case "ending":
                    clips.Add(new Clip { Src = Stereo.FromMono(Sfx.Effects[cue.Args[0]]()), Start = t, Gain = 0.8 });
                    say(cue, $"the `{cue.Args[0]}` effect at 0.8 (an everyday theme has no ending: Sounds.Ending returns false for the everyday theme); the heartbeat carries on under it");
                    break;
                case "results":
                    foreach (var l in open.Keys.ToList()) Off(l, t, second);
                    inDuel = false;
                    menu = new Clip { Src = menuAudio, Loop = true, Start = t, FadeIn = second, Gain = music };
                    clips.Add(menu);
                    say(cue, "`menu` from the top, 1 s crossfade (assumed: the results show over the campaign screen, which UpdateMusic counts as a menu; not run)");
                    break;
                case "end": say(cue, "the file fades out"); break;
            }
        }
    }

    /// <summary>Sets B1, CB1 and C (spec 5.2, 5.5; plan 4.3).</summary>
    private static void ScriptNew(List<Cue> script, List<Clip> clips, Action<Cue, string> say, string set, CSources c)
    {
        bool cHome = set is "CB1" or "C", cDuel = set == "C";
        var table = B1("table");
        var home = B1("home.morning");
        int bar = table.BarSamples;
        int ms20 = Samples(0.02), ms30 = Samples(0.03), second = Rate;

        // Levels: place music 2 LU under the duel's everyday mix; the ending's short-term max 4 LU over it.
        double duelRef = cDuel ? AudioMeter.Integrated(c.Table!, Rate) : AudioMeter.Integrated(LoopMix(table, "bed", "drums", "lead"), Rate);
        var homeLoop = cHome ? c.Home! : LoopMix(home, home.Score.Everyday);
        double homeLufs = AudioMeter.Integrated(homeLoop, Rate);
        double gHome = double.IsInfinity(homeLufs) || double.IsInfinity(duelRef) ? 1 : Db(duelRef - 2 - homeLufs);
        Stereo? ending(string which) => cDuel ? (which == "win" ? c.Win : null) : table.Sections.ContainsKey(which) ? SectionMix(table, which) : null;
        double gEnd(Stereo e)
        {
            double st = AudioMeter.ShortTermMax(e, Rate);
            return double.IsInfinity(st) || double.IsInfinity(duelRef) ? 1 : Db(duelRef + 4 - st);
        }

        // Home: B1's intro then its loop, or C's file (looped if its seam passed).
        var homeClips = new List<Clip>();
        int homeStart = -1, homeLeft = 0;   // where Home was when it faded (timeline samples), to resume there
        int introLen = (home.Score.Sections.FirstOrDefault(s => s.Name == "intro")?.Bars ?? 0) * home.BarSamples;
        void HomeFrom(int at, int position, int fadeIn)
        {
            homeStart = at - position;
            if (cHome)
            {
                var clip = new Clip { Src = c.Home!, Loop = c.HomeLoops, From = position, Start = at, FadeIn = fadeIn, Gain = gHome };
                clips.Add(clip); homeClips.Add(clip);
                return;
            }
            if (position < introLen && home.Sections.ContainsKey("intro"))
            {
                var intro = new Clip { Src = SectionMix(home, "intro"), From = position, Start = at, FadeIn = fadeIn, Gain = gHome };
                clips.Add(intro); homeClips.Add(intro);
            }
            int loopAt = at + Math.Max(0, introLen - position);
            var loop = new Clip { Src = homeLoop, Loop = true, From = Math.Max(0, position - introLen), Start = loopAt, FadeIn = position >= introLen ? fadeIn : 0, Gain = gHome };
            clips.Add(loop); homeClips.Add(loop);
        }

        // The Table (B1): the intro under a low-pass, then the loop's layers, then tension; or C's file.
        Clip? intro = null, cTable = null;
        int introStart = 0, loopStart = -1, tensionStart = -1, opening = -1;
        var open = new Dictionary<string, Clip>();
        bool ace = false, lethal = false, ended = false;
        string low = "none";
        Stereo LayerAudio(string layer) => tensionStart >= 0 ? table.Sections["tension"][layer] : table.Loop[layer];
        int Position(int at) => tensionStart >= 0 ? at - tensionStart : at - loopStart;
        bool Has(string layer) => tensionStart >= 0 ? table.Sections.TryGetValue("tension", out var ts) && ts.ContainsKey(layer) : table.Loop.ContainsKey(layer);
        void On(string layer, int at, int fade)
        {
            if (open.ContainsKey(layer) || !Has(layer)) return;
            var clip = new Clip { Src = LayerAudio(layer), Loop = true, From = Position(at), Start = at, FadeIn = fade };
            if (opening >= 0 && at < opening + bar) { clip.LowPass = true; clip.LpStart = opening; clip.LpLength = bar; clip.LpTo = 20000; }
            clips.Add(clip);
            open[layer] = clip;
        }
        void Off(string layer, int at, int fade) { if (open.Remove(layer, out var clip)) clip.Stop(at, fade); }
        string[] Want() => lethal ? new[] { "lethal" }
            : new[] { "bed", "drums" }.Concat(ace ? new[] { "lead" } : Array.Empty<string>())
                .Concat(low == "me" ? new[] { "drive", "dread" } : low == "them" ? new[] { "drive", "hope" } : Array.Empty<string>()).ToArray();
        void Targets(int at, int fade)
        {
            var want = Want();
            foreach (var l in open.Keys.Except(want).ToList()) Off(l, at, fade);
            foreach (var l in want) On(l, at, fade);
        }
        int NextBar(int t) => loopStart + (int)Math.Ceiling((t - loopStart) / (double)bar) * bar;
        // The loop's phrase starts: every 4 bars in A, every 8 in B (plan 2.4); `four` asks for the 4-bar grid everywhere.
        int NextPhrase(int t, bool four)
        {
            int b = (int)Math.Ceiling((t - loopStart) / (double)bar);
            for (; ; b++)
            {
                int inLoop = ((b % table.LoopBars) + table.LoopBars) % table.LoopBars;
                var (section, start) = table.LoopMap.Last(x => x.bar <= inLoop);
                int phrase = four || !section.StartsWith("B") ? 4 : 8;
                if ((inLoop - start) % phrase == 0) return loopStart + b * bar;
            }
        }

        foreach (var cue in script)
        {
            int t = FileSample(cue.At);
            switch (cue.Kind)
            {
                case "place":
                    if (homeStart < 0) { HomeFrom(t, 0, 0); say(cue, cHome ? "C's Home from its start" : "`home.morning` from its intro"); }
                    else if (homeClips.Count == 0) { HomeFrom(t, homeLeft, 2 * second); say(cue, $"Home resumes where it left ({F(homeLeft / (double)Rate)} s in), fading in over 2 s"); }
                    else say(cue, "Home carries on");
                    break;
                case "versus":
                    homeLeft = t - homeStart;
                    foreach (var h in homeClips) h.Stop(t, second);
                    homeClips.Clear();
                    if (cDuel)
                    {
                        cTable = new Clip { Src = c.Table!, Loop = c.TableLoops, Start = t, LowPass = true };
                        clips.Add(cTable);
                        say(cue, "Home fades over 1 s; C's Table from its start through a 1.5 kHz low-pass");
                    }
                    else
                    {
                        introStart = t;
                        var introAudio = table.Sections.TryGetValue("intro", out var ia) ? (ia.TryGetValue("bed", out var bed) ? bed : SectionMix(table, "intro")) : new Stereo(0);
                        intro = new Clip { Src = introAudio, Loop = true, Start = t, LowPass = true };
                        clips.Add(intro);
                        say(cue, "Home fades over 1 s; the Table's intro (bed) loops through a 1.5 kHz low-pass");
                    }
                    break;
                case "duel":
                    if (cDuel && cTable != null)
                    {
                        cTable.LpStart = t; cTable.LpLength = second; cTable.LpTo = 20000;
                        say(cue, "the low-pass opens over 1 s; the file plays on");
                        break;
                    }
                    if (intro != null)
                    {
                        intro.LpStart = t; intro.LpLength = bar; intro.LpTo = 20000;
                        // Section A at the next bar line after the cue (plan 4.3); the low-pass keeps opening over
                        // the rest of its bar on A's layers too.
                        int introBar = introStart + (int)Math.Ceiling((t - introStart) / (double)bar) * bar;
                        opening = t;
                        intro.Stop(introBar - ms20, ms20);
                        loopStart = introBar;
                    }
                    else loopStart = t;
                    Targets(loopStart, 0);
                    say(cue, $"the low-pass opens over one bar; section A (bed + drums) at the next bar line after the cue, {F(loopStart / (double)Rate - LeadInSeconds, "F2")} s");
                    break;
                case "ace":
                    ace = cue.Args[0] == "on";
                    if (cDuel || ended) { say(cue, "nothing" + (cDuel ? ": a full mix can't react" : "")); break; }
                    {
                        int at = NextPhrase(t, four: true);
                        if (at - t > 2 * bar) at = NextBar(t);
                        if (tensionStart < 0 || at >= tensionStart) Targets(at, ms20);
                        say(cue, $"the lead {(ace ? "enters" : "leaves")} at {F(at / (double)Rate - LeadInSeconds, "F2")} s (the next 4-bar phrase start, or the next bar if that is over 2 bars away)");
                    }
                    break;
                case "low":
                    low = cue.Args[0];
                    if (cDuel || ended) { say(cue, "nothing" + (cDuel ? ": a full mix can't react" : "")); break; }
                    {
                        int atBar = NextBar(t), atPhrase = NextPhrase(t, four: false);
                        if (atBar < atPhrase) Targets(atBar, ms20);
                        if (low != "none" && table.Sections.ContainsKey("tension") && tensionStart < 0)
                        {
                            foreach (var l in open.Keys.ToList()) Off(l, atPhrase, ms20);
                            tensionStart = atPhrase;
                            foreach (var l in Want()) On(l, atPhrase, 0);
                            say(cue, $"drive + {(low == "me" ? "dread" : "hope")} at the next bar ({F(atBar / (double)Rate - LeadInSeconds, "F2")} s); `tension` replaces A/B at the next phrase start ({F(atPhrase / (double)Rate - LeadInSeconds, "F2")} s)");
                        }
                        else { Targets(atBar, ms20); say(cue, $"the layers change at the next bar ({F(atBar / (double)Rate - LeadInSeconds, "F2")} s)"); }
                    }
                    break;
                case "lethal":
                    lethal = cue.Args[0] == "on";
                    if (cDuel || ended) { say(cue, "nothing" + (cDuel ? ": a full mix can't react" : "")); break; }
                    Targets(t, Rate / 6);
                    say(cue, lethal ? "at once: `lethal` alone, the others fade in 1/6 s" : "the layers come back in 1/6 s");
                    break;
                case "final":
                    ended = true;
                    foreach (var l in open.Keys.ToList()) Off(l, t, ms30);
                    intro?.Stop(t, ms30);
                    cTable?.Stop(t, ms30);
                    foreach (var h in homeClips) h.Stop(t, ms30);
                    say(cue, $"every layer cut to silence in 30 ms; silence for {cue.Args[0]} s");
                    break;
                case "ending":
                    {
                        var e = ending(cue.Args[0]);
                        if (e == null) { say(cue, cDuel ? $"nothing: no table-{cue.Args[0]}.wav" : $"nothing: no {cue.Args[0]} section"); break; }
                        clips.Add(new Clip { Src = e, Start = t, Gain = gEnd(e) });
                        say(cue, cDuel ? $"C's table-{cue.Args[0]}.wav at once" : $"the Table's `{cue.Args[0]}` section at once, from the top");
                    }
                    break;
                case "results": say(cue, "the ending rings out; then silence until `place`"); break;
                case "end": say(cue, "the file fades out"); break;
            }
        }
    }

    /// <summary>
    /// Every set's sequence for one script: the music buses (each scaled to -24 LUFS integrated) and the one effects track
    /// (scaled by the factor that took set A's bus, at Music 0.5, to -24, so A keeps the game's balance), summed. The
    /// fade at the end is the level matcher's (the script's `end` seconds).
    /// </summary>
    internal static Dictionary<string, SequenceResult> Sequences(List<Cue> script, IEnumerable<string> sets, CSources c)
    {
        var results = new Dictionary<string, SequenceResult>();
        int length = SequenceLength(script);
        var (aBus, aTrace) = MusicBus(script, "A", c);
        double aLufs = AudioMeter.Integrated(aBus, Rate);
        double k = double.IsInfinity(aLufs) ? 1 : Db(BusLufs - aLufs);
        var effects = EffectsTrack(script, length);
        var fx = new Stereo(length);
        fx.Add(effects, 0, k);
        double fade = double.Parse(script.Last(x => x.Kind == "end").Args[0], Inv);
        foreach (var set in sets)
        {
            var (bus, trace) = set == "A" ? (aBus, aTrace) : MusicBus(script, set, c);
            double lufs = AudioMeter.Integrated(bus, Rate);
            var music = new Stereo(length);
            music.Add(bus, 0, double.IsInfinity(lufs) ? 1 : Db(BusLufs - lufs));
            results[set] = new SequenceResult { Music = music, Effects = fx, Trace = trace, MusicLufs = lufs, FadeSeconds = fade };
        }
        return results;
    }

    internal static Stereo Sum(Stereo a, Stereo b)
    {
        var s = new Stereo(a.Length);
        s.Add(a, 0);
        s.Add(b, 0);
        return s;
    }

    /// <summary>`--render-sequence &lt;script&gt; --set &lt;A|B1|CB1|C&gt; [--out &lt;file&gt;] [--audition &lt;dir&gt;]`. A and B1
    /// default to build/audio-pilot/renders/&lt;a|b1&gt;/sequence.wav; CB1 and C read the C files and write only to
    /// &lt;audition&gt;/work/ (or another place outside every repository).</summary>
    public static int RenderSequence(string[] args)
    {
        string root = FindRoot();
        int at = Array.IndexOf(args, "--render-sequence");
        string scriptPath = at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("--") ? args[at + 1] : ScriptPath(root);
        string set = Arg(args, "--set") ?? "";
        if (!Sets.Contains(set)) { Console.WriteLine($"render-sequence: --set takes {string.Join(", ", Sets)}"); return 1; }
        List<Cue> script;
        try { script = ParseScript(File.ReadAllText(scriptPath)); }
        catch (FormatException e) { Console.WriteLine($"render-sequence: {e.Message}"); return 1; }
        var c = new CSources();
        string? outPath = Arg(args, "--out");
        // No default: a named render beside the pack (or in build/) is something a listener could compare against.
        if (outPath == null) { Console.WriteLine("render-sequence: give --out <file> (outside the listener's pilot folder; for CB1 and C, outside every repository)"); return 1; }
        outPath = Path.GetFullPath(outPath);
        string? auditionUsed = null;
        try
        {
            if (set is "CB1" or "C")
            {
                string audition = AuditionFolder(root, Arg(args, "--audition"));
                auditionUsed = audition;
                GuardPrivate(root, outPath, "the output");
                if (IsUnder(outPath, Path.Combine(audition, "work"))) throw new InvalidOperationException($"the output {outPath} is in work/, which is emptied after every run");
                c = LoadC(audition);
            }
            var result = Sequences(script, set == "A" ? new[] { "A" } : new[] { "A", set }, c)[set];
            var audio = WithFade(Sum(result.Music, result.Effects), result.FadeSeconds);
            WavFile.Write(outPath, audio, bits: 32);   // unlimited: its effects peak over 0 dBFS
            foreach (var line in result.Trace) Console.WriteLine($"  {line}");
            Console.WriteLine($"render-sequence: set {set}: {outPath}: {Numbers(audio)} (music bus {F(result.MusicLufs, "F1")} LUFS before scaling to {F(BusLufs)})");
            return 0;
        }
        catch (InvalidOperationException e) { Console.WriteLine($"render-sequence: refused: {e.Message}"); return 1; }
        finally { if (auditionUsed != null && !Broken("keepwork")) EmptyWork(auditionUsed); }
    }
}
