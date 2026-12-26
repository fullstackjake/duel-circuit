using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Ygo.Engine.Audio
{
    /// <summary>
    /// Renders a <see cref="Score"/> with the polished voices (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md sections 2.1
    /// and 3): the main loop per layer, wrapping without a seam, and every other section per layer. Stereo, 44.1 kHz.
    /// Each layer is its dry parts plus its own room (the room is linear, so the layers' rooms add up to one shared
    /// room). One gain for everything: the score's everyday layers at <see cref="Score.MixRms"/>, never letting a layer
    /// set the game can play together reach 0.95.
    /// </summary>
    public static class ScoreRenderer
    {
        private const int Rate = Sfx.Rate;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>The layer sets the game can play at full (copied from the harness's AudioCheck.Allowed).</summary>
        internal static readonly string[][] Allowed =
        {
            new[] { "bed", "drums" }, new[] { "bed", "drums", "drive", "dread" }, new[] { "bed", "drums", "drive", "hope" },
            new[] { "bed", "drums", "lead" }, new[] { "bed", "drums", "lead", "drive", "dread" }, new[] { "bed", "drums", "lead", "drive", "hope" },
            new[] { "lethal" },
        };

        /// <summary>The peak no allowed layer set may reach (the test's limit is 0.95; this leaves rounding room).</summary>
        private const double PeakLimit = 0.94;

        /// <summary>
        /// Pure, deterministic, safe off the main thread. Throws FormatException naming the score, section, part and bar
        /// for a bar that doesn't sum to 8 eighths, an unknown chord or token, or a section without chords.
        /// </summary>
        public static ScoreMusic Render(Score score, int transpose = 0) => RenderCore(score, transpose, out _);

        private static ScoreMusic RenderCore(Score score, int transpose, out double gain)
        {
            var plan = Plan.Of(score);
            var layers = plan.Layers;
            var music = new ScoreMusic
            {
                Score = score, BarSeconds = plan.BarSeconds, BarSamples = plan.BarSamples, LoopBars = plan.LoopBars,
                LoopMap = plan.LoopMap, Layers = layers,
            };

            // The main loop: its sections one after another, everything wrapping around the loop's end.
            int loopLength = plan.LoopBars * plan.BarSamples;
            var loopDry = layers.ToDictionary(l => l, l => new Stereo(loopLength));
            var loopSend = layers.ToDictionary(l => l, l => new Stereo(loopLength));
            foreach (var (name, bar) in plan.LoopMap)
            {
                var section = plan.Section(name);
                for (int p = 0; p < section.Parts.Count; p++)
                {
                    var part = section.Parts[p];
                    var audio = RenderPart(score, plan, section, p, transpose, loopLength, bar * plan.BarSamples, wrap: true);
                    loopDry[part.Layer].Add(audio, 0);
                    if (part.Room > 0) loopSend[part.Layer].Add(audio, 0, part.Room);
                }
            }
            foreach (var l in layers) music.Loop[l] = WithRoom(loopDry[l], loopSend[l], wrap: true);

            // The other sections, each on its own.
            foreach (var section in score.Sections.Where(s => !score.Loop.Contains(s.Name)))
            {
                int length = SectionLength(plan, section);
                var dry = layers.ToDictionary(l => l, l => new Stereo(length));
                var send = layers.ToDictionary(l => l, l => new Stereo(length));
                for (int p = 0; p < section.Parts.Count; p++)
                {
                    var part = section.Parts[p];
                    var audio = RenderPart(score, plan, section, p, transpose, length, 0, wrap: section.Loops);
                    dry[part.Layer].Add(audio, 0);
                    if (part.Room > 0) send[part.Layer].Add(audio, 0, part.Room);
                }
                music.Sections[section.Name] = layers.ToDictionary(l => l, l => WithRoom(dry[l], send[l], section.Loops));
            }

            gain = Gain(score, music);
            foreach (var s in music.Loop.Values) ScaleInPlace(s, gain);
            foreach (var sec in music.Sections.Values)
                foreach (var s in sec.Values) ScaleInPlace(s, gain);
            return music;
        }

        /// <summary>
        /// Every part of one section on its own (for --stems), by part index, layer and instrument ("03-bed-guitar"), at
        /// the same gain as <see cref="Render"/>. Each stem includes its own share of the room. A section of the loop or a
        /// looping section wraps around its own length; one that doesn't loop rings out for its tail.
        /// </summary>
        public static IReadOnlyList<(string name, Stereo audio)> Stems(Score score, string section, int transpose = 0)
        {
            var plan = Plan.Of(score);
            var sec = plan.Section(section);
            bool wrap = sec.Loops || score.Loop.Contains(sec.Name);
            int length = wrap ? sec.Bars * plan.BarSamples : SectionLength(plan, sec);
            RenderCore(score, transpose, out double gain);
            var stems = new List<(string, Stereo)>();
            for (int p = 0; p < sec.Parts.Count; p++)
            {
                var part = sec.Parts[p];
                var audio = RenderPart(score, plan, sec, p, transpose, length, 0, wrap);
                var send = new Stereo(length);
                if (part.Room > 0) send.Add(audio, 0, part.Room);
                var stem = WithRoom(audio, send, wrap);
                ScaleInPlace(stem, gain);
                stems.Add(($"{p:D2}-{part.Layer}-{part.Instrument.ToString().ToLowerInvariant()}", stem));
            }
            return stems;
        }

        // ---- The score's shape --------------------------------------------------------------------------------------

        /// <summary>A score checked and measured: bar length, layers, the loop's map, and each section's parsed chords.</summary>
        internal sealed class Plan
        {
            public Score Score = new Score();
            public double BarSeconds;
            public int BarSamples;
            public int LoopBars;
            public List<(string section, int bar)> LoopMap = new List<(string, int)>();
            public List<string> Layers = new List<string>();
            public Dictionary<string, List<Chord[]>> Chords = new Dictionary<string, List<Chord[]>>();

            public Section Section(string name) =>
                Score.Sections.FirstOrDefault(s => s.Name == name) ?? throw new FormatException($"Score {Score.Name}: no section \"{name}\"");

            public static Plan Of(Score score)
            {
                if (score.Bpm <= 0) throw new FormatException($"Score {score.Name}: tempo {score.Bpm} bpm");
                var plan = new Plan { Score = score, BarSeconds = 240.0 / score.Bpm };
                plan.BarSamples = (int)Math.Round(plan.BarSeconds * Rate);
                var names = new HashSet<string>();
                foreach (var s in score.Sections)
                {
                    if (!names.Add(s.Name)) throw new FormatException($"Score {score.Name}: two sections named \"{s.Name}\"");
                    if (string.IsNullOrWhiteSpace(s.Chords)) throw new FormatException($"Score {score.Name}, section {s.Name}: no chords");
                    plan.Chords[s.Name] = s.Chords.Split('|').Select((bar, b) =>
                    {
                        var chords = bar.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (chords.Length < 1 || chords.Length > 2)
                            throw new FormatException($"Score {score.Name}, section {s.Name}, bar {b + 1}: {chords.Length} chords (one or two a bar)");
                        return chords.Select(c => Chord.Parse(c, $"Score {score.Name}, section {s.Name}, bar {b + 1}")).ToArray();
                    }).ToList();
                }
                int at = 0;
                foreach (var name in score.Loop)
                {
                    var s = plan.Section(name);
                    plan.LoopMap.Add((name, at));
                    at += s.Bars;
                }
                plan.LoopBars = at;
                var used = score.Sections.SelectMany(s => s.Parts).Select(p => p.Layer).Concat(score.Everyday).Distinct().ToList();
                plan.Layers = Sfx.LayerNames.Where(used.Contains).Concat(used.Where(l => !Sfx.LayerNames.Contains(l))).ToList();
                return plan;
            }
        }

        private static int SectionLength(Plan plan, Section section) =>
            section.Bars * plan.BarSamples + (section.Loops ? 0 : (int)Math.Round(Math.Max(0, section.TailSeconds) * Rate));

        /// <summary>A chord: its root's pitch class and its intervals.</summary>
        internal readonly struct Chord
        {
            public readonly int Root;
            public readonly int[] Intervals;
            public Chord(int root, int[] intervals) { Root = root; Intervals = intervals; }

            public int Third => Intervals[1];
            public int Fifth => Intervals[2];
            public int Seventh => Intervals.Length > 3 ? Intervals[3] : 12;

            public static Chord Parse(string text, string where)
            {
                int i = 0;
                int root = PitchClass(text, ref i, where);
                var intervals = text.Substring(i) switch
                {
                    "" => new[] { 0, 4, 7 },
                    "m" => new[] { 0, 3, 7 },
                    "7" => new[] { 0, 4, 7, 10 },
                    "m7" => new[] { 0, 3, 7, 10 },
                    "maj7" => new[] { 0, 4, 7, 11 },
                    "dim" => new[] { 0, 3, 6 },
                    "sus" => new[] { 0, 5, 7 },
                    _ => throw new FormatException($"{where}: unknown chord \"{text}\""),
                };
                return new Chord(Mod(root, 12), intervals);
            }
        }

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        private static int PitchClass(string text, ref int i, string where)
        {
            if (i >= text.Length) throw new FormatException($"{where}: not a note: \"{text}\"");
            int pc = "C.D.EF.G.A.B".IndexOf(char.ToUpperInvariant(text[i]));
            if (pc < 0 || text[i] == '.') throw new FormatException($"{where}: not a note: \"{text}\"");
            i++;
            for (; i < text.Length && (text[i] == '#' || text[i] == 'b'); i++) pc += text[i] == '#' ? 1 : -1;
            return pc;
        }

        // ---- Parsing a part -----------------------------------------------------------------------------------------

        /// <summary>One thing to play: where in the section (bar, eighths into it), how long, which notes, how hard.</summary>
        private struct Event
        {
            public int Bar;
            public double Pos, Length, Velocity;
            public double[] Midi;
            public bool Tock;
        }

        /// <summary>A token's notes: absolute (Notes) or chord-relative (Pattern).</summary>
        private struct Token
        {
            public double Start, Length;     // in eighths from the top of the written bars
            public string Text;
        }

        /// <summary>
        /// Splits written bars into tokens with their positions. Each bar must sum to 8 eighths; a bar holding one lone
        /// note may be a whole number of bars long ("E4+F4:16"). Returns the tokens and the bars written.
        /// </summary>
        private static (List<Token> tokens, int bars) Tokens(string text, string where)
        {
            var tokens = new List<Token>();
            double at = 0;
            int written = 0;
            var chunks = text.Split('|');
            for (int c = 0; c < chunks.Length; c++)
            {
                var items = chunks[c].Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                if (items.Length == 0) throw new FormatException($"{where}, bar {written + 1}: empty bar");
                double sum = 0;
                foreach (var item in items)
                {
                    int colon = item.LastIndexOf(':');
                    if (colon <= 0 || colon == item.Length - 1) throw new FormatException($"{where}, bar {written + 1}: \"{item}\" has no length");
                    if (!double.TryParse(item.Substring(colon + 1), NumberStyles.Float, Inv, out double length) || length <= 0)
                        throw new FormatException($"{where}, bar {written + 1}: bad length in \"{item}\"");
                    tokens.Add(new Token { Start = at + sum, Length = length, Text = item.Substring(0, colon) });
                    sum += length;
                }
                bool lone = items.Length == 1 && sum > 8 && Math.Abs(sum / 8 - Math.Round(sum / 8)) < 1e-9;
                if (Math.Abs(sum - 8) > 1e-9 && !lone)
                    throw new FormatException($"{where}, bar {written + 1}: {sum.ToString(Inv)} eighths, not 8");
                int bars = (int)Math.Round(sum / 8);
                at += bars * 8;
                written += bars;
            }
            return (tokens, written);
        }

        private static double NoteMidi(string text, string where)
        {
            int i = 0;
            int pc = PitchClass(text, ref i, where);
            if (!int.TryParse(text.Substring(i), NumberStyles.Integer, Inv, out int octave))
                throw new FormatException($"{where}: no octave in \"{text}\"");
            return 12 * (octave + 1) + pc;
        }

        private static double[] PatternNotes(string text, Chord chord, int octave, int transpose, string where)
        {
            var notes = new List<double>();
            foreach (var t in text.Split('+'))
            {
                int root = 12 * (octave + 1) + chord.Root + transpose;
                switch (t)
                {
                    case "1": notes.Add(root); break;
                    case "3": notes.Add(root + chord.Third); break;
                    case "5": notes.Add(root + chord.Fifth); break;
                    case "7": notes.Add(root + chord.Seventh); break;
                    case "8": notes.Add(root + 12); break;
                    case "10": notes.Add(root + chord.Third + 12); break;
                    case "12": notes.Add(root + chord.Fifth + 12); break;
                    case "15": notes.Add(root + 24); break;
                    case "s":
                    {
                        // The shell: third and seventh (or third and fifth), voiced between E3 and D#4.
                        int top = chord.Intervals.Length > 3 ? chord.Seventh : chord.Fifth;
                        foreach (var iv in new[] { chord.Third, top }) notes.Add(52 + Mod(chord.Root + iv + transpose - 4, 12));
                        break;
                    }
                    case "c":
                        // The whole chord, close voiced between G3 and F#4 (today's voicing).
                        foreach (var iv in chord.Intervals) notes.Add(55 + Mod(chord.Root + iv + transpose - 7, 12));
                        break;
                    default: throw new FormatException($"{where}: unknown pattern token \"{t}\"");
                }
            }
            return notes.OrderBy(m => m).ToArray();
        }

        private static HashSet<int>? BarFilter(string bars, string where)
        {
            if (string.IsNullOrWhiteSpace(bars)) return null;
            var set = new HashSet<int>();
            foreach (var item in bars.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var range = item.Split('-');
                if (range.Length > 2 || !int.TryParse(range[0], NumberStyles.Integer, Inv, out int a) ||
                    !int.TryParse(range[range.Length - 1], NumberStyles.Integer, Inv, out int b) || a < 1 || b < a)
                    throw new FormatException($"{where}: bad bar list \"{bars}\"");
                for (int x = a; x <= b; x++) set.Add(x);
            }
            return set;
        }

        /// <summary>The part's events over the section, its written bars repeating to fill it.</summary>
        private static List<Event> Events(Score score, Plan plan, Section section, int index, int transpose)
        {
            var part = section.Parts[index];
            string where = $"Score {score.Name}, section {section.Name}, part {index + 1} ({part.Instrument})";
            int kinds = (part.Notes.Trim().Length > 0 ? 1 : 0) + (part.Pattern.Trim().Length > 0 ? 1 : 0) + (part.Grid.Trim().Length > 0 ? 1 : 0);
            if (kinds != 1) throw new FormatException($"{where}: give exactly one of Notes, Pattern and Grid");
            bool drum = Polish.IsDrum(part.Instrument);
            var chords = plan.Chords[section.Name];
            int bars = chords.Count;
            var only = BarFilter(part.Bars, where);
            var events = new List<Event>();

            if (part.Grid.Trim().Length > 0)
            {
                if (!drum) throw new FormatException($"{where}: a grid needs a drum");
                var grid = part.Grid.Split('|').Select(g => g.Trim()).ToArray();
                for (int g = 0; g < grid.Length; g++)
                    if (grid[g].Length != 16) throw new FormatException($"{where}, bar {g + 1}: the grid has {grid[g].Length} steps, not 16");
                for (int b = 0; b < bars; b++)
                {
                    if (only != null && !only.Contains(b + 1)) continue;
                    var row = grid[b % grid.Length];
                    for (int x = 0; x < 16; x++)
                    {
                        double v = row[x] switch
                        {
                            'x' => 1.0, 'o' => 0.6, 'g' => 0.35, '.' => 0,
                            _ => throw new FormatException($"{where}, bar {b % grid.Length + 1}: unknown grid step '{row[x]}'"),
                        };
                        if (v > 0) events.Add(new Event { Bar = b, Pos = x / 2.0, Length = 0.5, Velocity = v, Midi = new double[0], Tock = (x / 4) % 2 == 1 });
                    }
                }
                return events;
            }

            bool pattern = part.Pattern.Trim().Length > 0;
            var (tokens, written) = Tokens(pattern ? part.Pattern : part.Notes, where);
            foreach (var tk in tokens)
            {
                // Check every token once (even ones the bar list skips).
                if (tk.Text == "r") continue;
                if (pattern) PatternNotes(tk.Text, chords[0][0], part.Octave, transpose, where);
                else foreach (var n in tk.Text.Split('+')) NoteMidi(n, where);
            }
            for (int b = 0; b < bars; b++)
            {
                if (only != null && !only.Contains(b + 1)) continue;
                int wb = b % written;
                foreach (var tk in tokens)
                {
                    int tb = (int)Math.Floor(tk.Start / 8 + 1e-9);
                    if (tb != wb || tk.Text == "r") continue;
                    double pos = tk.Start - wb * 8;
                    double[] midi;
                    if (pattern)
                    {
                        var bar = chords[b];
                        var chord = bar.Length == 2 && pos >= 4 - 1e-9 ? bar[1] : bar[0];
                        midi = PatternNotes(tk.Text, chord, part.Octave, transpose, where);
                    }
                    else midi = tk.Text.Split('+').Select(n => NoteMidi(n, where) + transpose).OrderBy(m => m).ToArray();
                    events.Add(new Event { Bar = b, Pos = pos, Length = tk.Length, Velocity = 1, Midi = midi });
                }
            }
            return events;
        }

        // ---- Rendering a part ---------------------------------------------------------------------------------------

        /// <summary>
        /// One part over its section, placed at <paramref name="offset"/> samples in a buffer of <paramref name="length"/>
        /// (wrapping around its end when <paramref name="wrap"/>): dry and panned. Seeded variation per note: velocity
        /// ±6%, timing ±4 ms for Keys and Guitar, drum takes rotating.
        /// </summary>
        private static Stereo RenderPart(Score score, Plan plan, Section section, int index, int transpose, int length, int offset, bool wrap)
        {
            var part = section.Parts[index];
            var events = Events(score, plan, section, index, transpose);
            double eighth = plan.BarSeconds / 8;
            bool chorus = part.Chorus > 0;
            var mono = chorus ? new float[length] : null;
            var outBuf = new Stereo(length);
            bool jitterTime = part.Instrument == Instrument.Keys || part.Instrument == Instrument.Guitar;
            bool pitchPan = part.Instrument == Instrument.Keys && part.Notes.Trim().Length > 0;
            int drumHits = 0;

            // The gain ramp: from Gain at a bar's first event to GainRampTo at its last.
            var firstLast = events.GroupBy(e => e.Bar).ToDictionary(g => g.Key, g => (first: g.Min(e => e.Pos), last: g.Max(e => e.Pos)));

            for (int k = 0; k < events.Count; k++)
            {
                var e = events[k];
                int seed = Polish.Fnv($"{score.Name}/{section.Name}/{index}/{k}");
                double gain = part.Gain;
                if (part.GainRampTo >= 0)
                {
                    var (first, last) = firstLast[e.Bar];
                    double u = last > first ? (e.Pos - first) / (last - first) : 1;
                    gain = part.Gain + (part.GainRampTo - part.Gain) * u;
                }
                double velocity = e.Velocity * (1 + 0.06 * Polish.Uniform(seed, 1));
                double swing = Math.Abs(e.Pos - Math.Floor(e.Pos)) < 1e-9 && ((int)e.Pos) % 2 == 1 ? score.Swing * eighth / 2 : 0;
                double seconds = e.Pos * eighth + swing + (jitterTime ? 0.004 * Polish.Uniform(seed, 2) : 0);
                int at = offset + e.Bar * plan.BarSamples + (int)Math.Round(seconds * Rate);
                // A section that doesn't wrap has nothing before its start: a note jittered early at its very top starts
                // at 0 instead, kept whole (its attack would otherwise be cut off).
                if (!wrap && at < 0) at = 0;

                if (Polish.IsDrum(part.Instrument))
                {
                    var hit = Polish.HitTake(part.Instrument, velocity, drumHits++, e.Tock);
                    AddMono(outBuf, mono, hit, at, gain, part.Pan, wrap);
                    continue;
                }
                double hold = e.Length * eighth;
                bool swell = part.Instrument == Instrument.Pad && e.Length >= 16 - 1e-9;
                for (int m = 0; m < e.Midi.Length; m++)
                {
                    int start = at + (int)Math.Round(m * part.Strum * Rate);
                    int noteSeed = Polish.Fnv($"{score.Name}/{section.Name}/{index}/{k}/{m}");
                    double pan = part.Pan + (pitchPan ? (e.Midi[m] - 71) / 60.0 : 0);
                    if (part.Instrument == Instrument.Pad && !chorus)
                    {
                        var pad = Polish.NoteStereo(Instrument.Pad, e.Midi[m], hold, velocity, noteSeed, part.Pan, swell);
                        outBuf.Add(pad, start, gain, wrap);
                        continue;
                    }
                    var note = Polish.Note(part.Instrument, e.Midi[m], hold, velocity, noteSeed);
                    AddMono(outBuf, mono, note, start, gain, pan, wrap);
                }
            }

            if (chorus && mono != null)
            {
                var ch = Polish.Chorus(mono, part.Chorus);
                var (l, r) = Polish.Pan(part.Pan);
                for (int i = 0; i < length; i++)
                {
                    outBuf.L[i] += (float)(ch.L[i] * l);
                    outBuf.R[i] += (float)(ch.R[i] * r);
                }
            }

            if (part.Tremolo > 0)
            {
                // Locked to the bar, so a loop's seam stays clean: 0.2 to 1.0, Tremolo times a bar.
                for (int i = 0; i < length; i++)
                {
                    double ph = (double)(Mod(i - offset, Math.Max(1, length))) / plan.BarSamples * part.Tremolo;
                    float g = (float)(0.6 + 0.4 * Math.Sin(2 * Math.PI * ph));
                    outBuf.L[i] *= g;
                    outBuf.R[i] *= g;
                }
            }
            return outBuf;
        }

        private static void AddMono(Stereo stereo, float[]? mono, float[] s, int at, double gain, double pan, bool wrap)
        {
            int n = stereo.Length;
            if (n == 0) return;
            if (mono != null)
            {
                for (int i = 0; i < s.Length; i++)
                {
                    int j = at + i;
                    if (wrap) j = Mod(j, n); else if (j < 0) continue; else if (j >= n) break;
                    mono[j] += (float)(s[i] * gain);
                }
                return;
            }
            var (l, r) = Polish.Pan(pan);
            float gl = (float)(gain * l), gr = (float)(gain * r);
            for (int i = 0; i < s.Length; i++)
            {
                int j = at + i;
                if (wrap) j = Mod(j, n); else if (j < 0) continue; else if (j >= n) break;
                stereo.L[j] += s[i] * gl;
                stereo.R[j] += s[i] * gr;
            }
        }

        private static Stereo WithRoom(Stereo dry, Stereo send, bool wrap)
        {
            bool any = false;
            for (int i = 0; i < send.Length && !any; i++) any = send.L[i] != 0 || send.R[i] != 0;
            if (!any) return dry;
            var room = Polish.Room(send, wrap);
            dry.Add(room, 0);
            return dry;
        }

        // ---- Level --------------------------------------------------------------------------------------------------

        /// <summary>The one gain: the everyday layers of the loop at MixRms (RMS over both channels), lowered if any set of
        /// layers the game can play together (or any other section, all its layers) would reach the peak limit.</summary>
        private static double Gain(Score score, ScoreMusic music)
        {
            var everyday = Sum(music.Loop, score.Everyday);
            double rms = Rms(everyday);
            double gain = rms > 0 ? score.MixRms / rms : 1;
            double loudest = 0;
            bool duel = music.Layers.Any(l => Sfx.LayerNames.Contains(l));
            var sets = duel ? Allowed : new[] { music.Layers.ToArray() };
            foreach (var set in sets) loudest = Math.Max(loudest, Peak(Sum(music.Loop, set)));
            foreach (var sec in music.Sections.Values)
            {
                foreach (var set in sets) loudest = Math.Max(loudest, Peak(Sum(sec, set)));
                loudest = Math.Max(loudest, Peak(Sum(sec, music.Layers)));
            }
            if (loudest > 0) gain = Math.Min(gain, PeakLimit / loudest);
            return gain;
        }

        internal static Stereo Sum(Dictionary<string, Stereo> layers, IEnumerable<string> names)
        {
            int n = layers.Count == 0 ? 0 : layers.Values.First().Length;
            var s = new Stereo(n);
            foreach (var name in names)
                if (layers.TryGetValue(name, out var l)) s.Add(l, 0);
            return s;
        }

        private static double Rms(Stereo s)
        {
            if (s.Length == 0) return 0;
            double sum = 0;
            for (int i = 0; i < s.Length; i++) sum += (double)s.L[i] * s.L[i] + (double)s.R[i] * s.R[i];
            return Math.Sqrt(sum / (2.0 * s.Length));
        }

        private static double Peak(Stereo s)
        {
            double p = 0;
            for (int i = 0; i < s.Length; i++) p = Math.Max(p, Math.Max(Math.Abs(s.L[i]), Math.Abs(s.R[i])));
            return p;
        }

        private static void ScaleInPlace(Stereo s, double gain)
        {
            float g = (float)gain;
            for (int i = 0; i < s.Length; i++) { s.L[i] *= g; s.R[i] *= g; }
        }
    }
}
