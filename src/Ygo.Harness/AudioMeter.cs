using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// The listening pilot's meter (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 4.4, 4.5, 6), in C# so it runs with no tool
/// installed. Loudness after ITU-R BS.1770-4: Loudness.cs's K-weighting (the same two biquads, built per sample rate),
/// channel weights 1.0 for L and R, 400 ms blocks with 75% overlap, the -70 LUFS absolute and -10 LU relative gates.
/// True peak after BS.1770-4 Annex 2: 4x oversampling through a windowed-sinc interpolator (Kaiser beta 8), 32 taps per
/// phase (128 in all). The plan's 48 taps (12 a phase) read 0.4 dB under ffmpeg's ebur128 on the limited sequence files
/// (-1.43 against -1.10 dBTP); 32 a phase read -1.03, so the -1.0 dBTP ceiling is judged on the longer filter. The tempo and key estimators are estimates and say so; they are tested on music whose answer is
/// known (AudioPilotTest). ffmpeg's ebur128 is an optional cross-check, never needed.
/// </summary>
public static class AudioMeter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---- K-weighting (as Loudness.cs, which keeps its filters private) ---------------------------------------------

    private readonly struct Biquad
    {
        public readonly double B0, B1, B2, A1, A2;
        public Biquad(double b0, double b1, double b2, double a1, double a2) { B0 = b0; B1 = b1; B2 = b2; A1 = a1; A2 = a2; }
    }

    private static Biquad Shelf(int rate)
    {
        const double f0 = 1681.974450955533, gain = 3.999843853973347, q = 0.7071752369554196;
        double k = Math.Tan(Math.PI * f0 / rate);
        double vh = Math.Pow(10, gain / 20), vb = Math.Pow(vh, 0.4996667741545416);
        double a0 = 1 + k / q + k * k;
        return new Biquad((vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0,
            2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
    }

    private static Biquad Rlb(int rate)
    {
        const double f0 = 38.13547087602444, q = 0.5003270373238773;
        double k = Math.Tan(Math.PI * f0 / rate);
        double a0 = 1 + k / q + k * k;
        return new Biquad(1, -2, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
    }

    /// <summary>One channel, K-weighted and squared.</summary>
    private static double[] WeightedSquares(float[] x, int rate)
    {
        var s = Shelf(rate);
        var h = Rlb(rate);
        var y = new double[x.Length];
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0, u1 = 0, u2 = 0, z1 = 0, z2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double v = s.B0 * x[i] + s.B1 * x1 + s.B2 * x2 - s.A1 * y1 - s.A2 * y2;
            x2 = x1; x1 = x[i]; y2 = y1; y1 = v;
            double w = h.B0 * v + h.B1 * u1 + h.B2 * u2 - h.A1 * z1 - h.A2 * z2;
            u2 = u1; u1 = v; z2 = z1; z1 = w;
            y[i] = w * w;
        }
        return y;
    }

    /// <summary>The running sum of the channels' weighted squares (channel weights 1.0), for block means.</summary>
    private static double[] Prefix(int rate, params float[][] channels)
    {
        int n = channels.Length == 0 ? 0 : channels[0].Length;
        var prefix = new double[n + 1];
        var sums = new double[n];
        foreach (var c in channels)
        {
            var sq = WeightedSquares(c, rate);
            for (int i = 0; i < n; i++) sums[i] += sq[i];
        }
        for (int i = 0; i < n; i++) prefix[i + 1] = prefix[i] + sums[i];
        return prefix;
    }

    private static double Lufs(double meanSquare) => meanSquare <= 0 ? double.NegativeInfinity : -0.691 + 10 * Math.Log10(meanSquare);

    private static double Gated(double[] prefix, int rate)
    {
        int n = prefix.Length - 1;
        int window = (int)Math.Round(0.4 * rate), step = (int)Math.Round(0.1 * rate);
        var blocks = new List<double>();
        for (int start = 0; start + window <= n; start += step) blocks.Add((prefix[start + window] - prefix[start]) / window);
        var loud = AudioPilot.Broken("noabsgate") ? blocks.Where(b => b > 0).ToList() : blocks.Where(b => Lufs(b) > -70).ToList();
        if (loud.Count == 0) return double.NegativeInfinity;
        if (AudioPilot.Broken("nogate")) return Lufs(blocks.Average());
        double gate = Lufs(loud.Average()) - 10;
        var gated = loud.Where(b => Lufs(b) > gate).ToList();
        return gated.Count == 0 ? double.NegativeInfinity : Lufs(gated.Average());
    }

    /// <summary>Integrated loudness, LUFS (BS.1770-4), of a stereo signal.</summary>
    public static double Integrated(Stereo s, int rate) => Gated(Prefix(rate, s.L, s.R), rate);

    /// <summary>Integrated loudness of one channel alone (the mono reference against Loudness.Integrated).</summary>
    public static double IntegratedMono(float[] mono, int rate) => Gated(Prefix(rate, mono), rate);

    private static double WindowMax(Stereo s, int rate, double seconds)
    {
        var prefix = Prefix(rate, s.L, s.R);
        int n = s.Length, window = (int)Math.Round(seconds * rate), step = (int)Math.Round(0.1 * rate);
        if (n == 0) return double.NegativeInfinity;
        if (n < window) return Lufs(prefix[n] / window);
        double best = double.NegativeInfinity;
        for (int end = window; end <= n; end += step) best = Math.Max(best, Lufs((prefix[end] - prefix[end - window]) / window));
        return best;
    }

    /// <summary>The loudest short-term (3 s) loudness, windows every 100 ms.</summary>
    public static double ShortTermMax(Stereo s, int rate) => WindowMax(s, rate, 3.0);

    /// <summary>The loudest momentary (400 ms) loudness, windows every 100 ms.</summary>
    public static double MomentaryMax(Stereo s, int rate) => WindowMax(s, rate, 0.4);

    /// <summary>The loudness of a stretch (all of it in one block, ungated), for the seam's level step.</summary>
    private static double Block(Stereo s, int from, int length, int rate)
    {
        from = Math.Max(0, from);
        length = Math.Min(length, s.Length - from);
        if (length <= 0) return double.NegativeInfinity;
        var part = new Stereo(s.L.AsSpan(from, length).ToArray(), s.R.AsSpan(from, length).ToArray());
        var prefix = Prefix(rate, part.L, part.R);
        return Lufs(prefix[length] / length);
    }

    // ---- True peak ---------------------------------------------------------------------------------------------------

    private const int Over = 4, TapsPerPhase = 32;
    private static double[][]? _phases;
    private static string _phasesFor = "";
    private static string PhaseKey() => AudioPilot.Broken("tpsign") ? "sign" : "";

    /// <summary>The interpolator's phases 1-3 (phase 0 is the sample itself), each normalised to a gain of 1 at DC.</summary>
    private static double[][] Phases()
    {
        if (_phases != null && _phasesFor == PhaseKey()) return _phases;
        _phasesFor = PhaseKey();
        // 4 phases of 32 taps: the output at input index n + p/4 sums input samples n + k, k = -15 .. 16, each weighted
        // by sinc(k - p/4) under a Kaiser window (beta 8) spanning the 32 taps.
        const double beta = 8;
        var phases = new double[Over][];
        for (int p = 0; p < Over; p++)
        {
            var c = new double[TapsPerPhase];
            for (int j = 0; j < TapsPerPhase; j++)
            {
                double t = j - (TapsPerPhase / 2 - 1) - (AudioPilot.Broken("tpsign") ? -1 : 1) * p / (double)Over;   // input sample offset from the output point
                double sinc = Math.Abs(t) < 1e-12 ? 1 : Math.Sin(Math.PI * t) / (Math.PI * t);
                double r = t / (TapsPerPhase / 2.0);
                c[j] = sinc * BesselI0(beta * Math.Sqrt(Math.Max(0, 1 - r * r))) / BesselI0(beta);
            }
            double sum = c.Sum();
            for (int j = 0; j < c.Length; j++) c[j] /= sum;
            phases[p] = c;
        }
        return _phases = phases;
    }

    private static double BesselI0(double x)
    {
        double sum = 1, term = 1;
        for (int k = 1; k < 50; k++)
        {
            term *= (x / (2 * k)) * (x / (2 * k));
            sum += term;
            if (term < 1e-12 * sum) break;
        }
        return sum;
    }

    private static double ChannelTruePeak(float[] x)
    {
        var ph = Phases();
        double peak = 0;
        int n = x.Length, half = TapsPerPhase / 2 - 1;   // taps reach input n - 15 .. n + 16 for the point n + p/4
        for (int i = 0; i < n; i++)
        {
            peak = Math.Max(peak, Math.Abs(x[i]));
            for (int p = 1; p < Over; p++)
            {
                double a = Math.Abs(At(x, ph[p], i, p, half));
                if (a > peak) peak = a;
            }
        }
        return peak;
    }

    /// <summary>The interpolated value at the point i + p/4 (p 1..3), as the true-peak meter computes it. For tests: a
    /// sign or alignment error in the offset leaves the peak over a whole signal the same (i + p/4 and i - p/4 are the
    /// same lattice of points), so only the values at given points can show it.</summary>
    internal static double InterpolateAt(float[] x, int i, int p) => At(x, Phases()[p], i, p, TapsPerPhase / 2 - 1);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static double At(float[] x, double[] c, int i, int p, int half)
    {
        int n = x.Length;
        double y = 0;
        // Output at i + p/4: input sample i + k contributes sinc(k - p/4); tap j has t = j - half - p/4, so k = j - half.
        int lo = i - half + (AudioPilot.Broken("tpshift") && p == 2 ? 1 : 0), hi = lo + TapsPerPhase - 1;
        if (lo >= 0 && hi < n) for (int j = 0; j < TapsPerPhase; j++) y += c[j] * x[lo + j];
        else for (int j = 0; j < TapsPerPhase; j++) { int k = lo + j; if (k >= 0 && k < n) y += c[j] * x[k]; }
        return y;
    }

    /// <summary>True peak, dBTP (4x oversampled; the larger channel).</summary>
    public static double TruePeakDb(Stereo s, int rate)
    {
        if (AudioPilot.Broken("truepeak")) return SamplePeakDb(s);
        double a = 0, b = 0;
        Parallel.Invoke(() => a = ChannelTruePeak(s.L), () => b = ChannelTruePeak(s.R));
        double peak = Math.Max(a, b);
        return peak <= 0 ? double.NegativeInfinity : 20 * Math.Log10(peak);
    }

    /// <summary>The largest |sample|, dBFS.</summary>
    public static double SamplePeakDb(Stereo s)
    {
        double peak = 0;
        for (int i = 0; i < s.Length; i++) peak = Math.Max(peak, Math.Max(Math.Abs(s.L[i]), Math.Abs(s.R[i])));
        return peak <= 0 ? double.NegativeInfinity : 20 * Math.Log10(peak);
    }

    // ---- The loop seam (4.5) -------------------------------------------------------------------------------------

    /// <summary>
    /// The seam of a loop: `seamless`, `click` (the wrap's sample jump over the 99.9th percentile of the loop's own
    /// steps), `gap` (over 50 ms under -60 dBFS at either end), `fade` (the last 400 ms over 12 dB under the loop's mean)
    /// or `level step` (the last and first 3 s over 3 LU apart, short-term). Jump and typical step are the worse channel's.
    /// </summary>
    public static (string verdict, double jump, double typical) Seam(Stereo loop) => Seam(loop, Sfx.Rate);

    public static (string verdict, double jump, double typical) Seam(Stereo loop, int rate)
    {
        int n = loop.Length;
        if (n < 2) return ("gap", 0, 0);
        double jump = 0, typical = 0;
        bool click = false;
        foreach (var x in new[] { loop.L, loop.R })
        {
            var steps = new float[n - 1];
            for (int i = 1; i < n; i++) steps[i - 1] = Math.Abs(x[i] - x[i - 1]);
            Array.Sort(steps);
            double t = steps[(int)(0.999 * (steps.Length - 1))];
            double j = Math.Abs(x[0] - x[n - 1]);
            if (j > t + 1e-6) click = true;
            if (j - t > jump - typical || (jump == 0 && typical == 0)) { jump = j; typical = t; }
        }
        if (AudioPilot.Broken("seam")) return ("seamless", jump, typical);
        const float quiet = 0.001f;   // -60 dBFS
        int Quiet(bool fromEnd)
        {
            int count = 0;
            for (int k = 0; k < n; k++)
            {
                int i = fromEnd ? n - 1 - k : k;
                if (Math.Abs(loop.L[i]) >= quiet || Math.Abs(loop.R[i]) >= quiet) break;
                count++;
            }
            return count;
        }
        int gapLimit = (int)(0.05 * rate);
        if (Quiet(false) > gapLimit || Quiet(true) > gapLimit) return ("gap", jump, typical);
        int w = (int)Math.Round(0.4 * rate);
        double meanSq = 0, lastSq = 0;
        for (int i = 0; i < n; i++) meanSq += (loop.L[i] * (double)loop.L[i] + loop.R[i] * (double)loop.R[i]) / 2;
        meanSq /= n;
        for (int i = Math.Max(0, n - w); i < n; i++) lastSq += (loop.L[i] * (double)loop.L[i] + loop.R[i] * (double)loop.R[i]) / 2;
        lastSq /= Math.Min(w, n);
        if (meanSq > 0 && 10 * Math.Log10(Math.Max(1e-20, lastSq) / meanSq) < -12) return ("fade", jump, typical);
        if (click) return ("click", jump, typical);
        // The level step compares short-term (3 s) loudness, BS.1770's meaning of the word: 400 ms windows (the plan's
        // first reading) flagged today's beginner and alley themes and any loop whose bar 1 starts on an accent.
        int st = Math.Min(n / 2, 3 * rate);
        double first = Block(loop, 0, st, rate), last = Block(loop, n - st, st, rate);
        bool step = double.IsNegativeInfinity(first) != double.IsNegativeInfinity(last)
                    || (!double.IsNegativeInfinity(first) && Math.Abs(first - last) > 3);
        return (step ? "level step" : "seamless", jump, typical);
    }

    // ---- Mono compatibility --------------------------------------------------------------------------------------

    /// <summary>Pearson correlation of L and R, and the loudness drop LUFS(L, R) - LUFS(M, M) with M = (L + R) / 2.</summary>
    public static (double correlation, double monoDropLu) Mono(Stereo s, int rate)
    {
        double ml = 0, mr = 0;
        int n = s.Length;
        for (int i = 0; i < n; i++) { ml += s.L[i]; mr += s.R[i]; }
        ml /= Math.Max(1, n); mr /= Math.Max(1, n);
        double sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < n; i++)
        {
            double a = s.L[i] - ml, b = s.R[i] - mr;
            sxy += a * b; sxx += a * a; syy += b * b;
        }
        double corr = sxx <= 0 || syy <= 0 ? (sxx == syy ? 1 : 0) : sxy / Math.Sqrt(sxx * syy);
        var m = new float[n];
        for (int i = 0; i < n; i++) m[i] = (s.L[i] + s.R[i]) / 2;
        double drop = Integrated(s, rate) - Integrated(new Stereo(m, m), rate);
        return (corr, drop);
    }

    // ---- Spectra -------------------------------------------------------------------------------------------------

    /// <summary>An in-place radix-2 FFT (length a power of two).</summary>
    private static void Fft(Complex[] a)
    {
        int n = a.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            var wl = new Complex(Math.Cos(ang), Math.Sin(ang));
            for (int i = 0; i < n; i += len)
            {
                var w = Complex.One;
                for (int k = 0; k < len / 2; k++)
                {
                    var u = a[i + k];
                    var v = a[i + k + len / 2] * w;
                    a[i + k] = u + v;
                    a[i + k + len / 2] = u - v;
                    w *= wl;
                }
            }
        }
    }

    private static float[] MonoMix(Stereo s)
    {
        var m = new float[s.Length];
        for (int i = 0; i < m.Length; i++) m[i] = (s.L[i] + s.R[i]) / 2;
        return m;
    }

    /// <summary>Magnitude spectra of Hann-windowed frames (size points, every hop samples).</summary>
    private static List<double[]> Stft(float[] x, int size, int hop)
    {
        var window = new double[size];
        for (int i = 0; i < size; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / size);
        var frames = new List<double[]>();
        var buf = new Complex[size];
        for (int start = 0; start + size <= x.Length; start += hop)
        {
            for (int i = 0; i < size; i++) buf[i] = new Complex(x[start + i] * window[i], 0);
            Fft(buf);
            var mag = new double[size / 2 + 1];
            for (int k = 0; k <= size / 2; k++) mag[k] = buf[k].Magnitude;
            frames.Add(mag);
        }
        return frames;
    }

    /// <summary>
    /// Tempo, an estimate: the half-wave rectified log-magnitude spectral flux of a 2048-point STFT (hop 512),
    /// autocorrelated over 60-200 bpm and weighted by a log-normal around 110 bpm (sigma one octave). The top two
    /// peaks, strongest first, with their weighted strengths (0-1).
    /// </summary>
    public static IReadOnlyList<(double bpm, double strength)> Tempo(Stereo s, int rate)
    {
        const int size = 2048, hop = 512;
        var frames = Stft(MonoMix(s), size, hop);
        if (frames.Count < 16) return new List<(double, double)>();
        var flux = new double[frames.Count];
        double[]? prev = null;
        foreach (var (mag, f) in frames.Select((m, i) => (m, i)))
        {
            var log = mag.Select(v => Math.Log(1 + 1000 * v)).ToArray();
            if (prev != null)
            {
                double sum = 0;
                for (int k = 1; k < log.Length; k++) sum += Math.Max(0, log[k] - prev[k]);
                flux[f] = sum;
            }
            prev = log;
        }
        double mean = flux.Average();
        for (int i = 0; i < flux.Length; i++) flux[i] -= mean;
        double fps = rate / (double)hop;
        int minLag = (int)Math.Floor(60 * fps / 200), maxLag = (int)Math.Ceiling(60 * fps / 60);
        var ac = new double[maxLag + 2];
        double zero = flux.Sum(v => v * v);
        for (int lag = Math.Max(1, minLag - 1); lag <= maxLag + 1 && lag < flux.Length; lag++)
        {
            double sum = 0;
            for (int i = lag; i < flux.Length; i++) sum += flux[i] * flux[i - lag];
            ac[lag] = zero <= 0 ? 0 : sum / zero;
        }
        var peaks = new List<(double bpm, double strength)>();
        for (int lag = Math.Max(2, minLag); lag <= maxLag && lag + 1 < ac.Length; lag++)
        {
            if (!(ac[lag] > ac[lag - 1] && ac[lag] >= ac[lag + 1])) continue;
            double a = ac[lag - 1], b = ac[lag], c = ac[lag + 1];
            double denom = a - 2 * b + c, shift = denom == 0 ? 0 : 0.5 * (a - c) / denom;
            double bpm = 60 * fps / (lag + shift);
            if (bpm < 60 || bpm > 200) continue;
            double weight = Math.Exp(-0.5 * Math.Pow(Math.Log2(bpm / 110), 2));
            peaks.Add((bpm, Math.Max(0, b) * weight));
        }
        return peaks.OrderByDescending(p => p.strength).Take(2).ToList();
    }

    private static readonly double[] MajorProfile = { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 };
    private static readonly double[] MinorProfile = { 6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17 };
    private static readonly string[] PitchNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };

    /// <summary>
    /// Key, an estimate: the mean chroma of a 4096-point STFT (65 Hz-2.1 kHz, each bin's magnitude to its nearest pitch
    /// class) against the Krumhansl-Kessler major and minor profiles in all 24 keys. The best two, with their correlations.
    /// </summary>
    public static IReadOnlyList<(string key, double r)> Key(Stereo s, int rate)
    {
        const int size = 4096, hop = 2048;
        var chroma = new double[12];
        foreach (var mag in Stft(MonoMix(s), size, hop))
            for (int k = 1; k < mag.Length; k++)
            {
                double f = k * rate / (double)size;
                if (f < 65 || f > 2100) continue;
                int pc = (((int)Math.Round(12 * Math.Log2(f / 440.0)) + 69) % 12 + 12) % 12;
                chroma[pc] += mag[k];
            }
        var scores = new List<(string key, double r)>();
        for (int tonic = 0; tonic < 12; tonic++)
        {
            scores.Add(($"{PitchNames[tonic]} major", Correlate(chroma, MajorProfile, tonic)));
            scores.Add(($"{PitchNames[tonic]} minor", Correlate(chroma, MinorProfile, tonic)));
        }
        return scores.OrderByDescending(x => x.r).Take(2).ToList();
    }

    private static double Correlate(double[] chroma, double[] profile, int tonic)
    {
        double mc = chroma.Average(), mp = profile.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < 12; i++)
        {
            double a = chroma[(i + tonic) % 12] - mc, b = profile[i] - mp;
            sxy += a * b; sxx += a * a; syy += b * b;
        }
        return sxx <= 0 || syy <= 0 ? 0 : sxy / Math.Sqrt(sxx * syy);
    }

    // ---- ffmpeg, optional ------------------------------------------------------------------------------------------

    /// <summary>The ffmpeg on the PATH (or Homebrew's usual places), or null. YGO_NO_FFMPEG=1 hides it (to test the tool
    /// without it).</summary>
    public static string? FfmpegPath()
    {
        if (Environment.GetEnvironmentVariable("YGO_NO_FFMPEG") == "1") return null;
        var name = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).ToList();
        if (!OperatingSystem.IsWindows()) dirs.AddRange(new[] { "/opt/homebrew/bin", "/usr/local/bin" });
        foreach (var d in dirs.Where(d => d.Length > 0))
        {
            var p = Path.Combine(d, name);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    /// <summary>ffmpeg's ebur128 integrated loudness and true peak of a file, or null when ffmpeg isn't there (or fails).</summary>
    public static (double lufs, double peakDb)? Ffmpeg(string path)
    {
        var exe = FfmpegPath();
        if (exe == null) return null;
        var (code, output) = RunTool(exe, "-hide_banner", "-nostats", "-i", path, "-af", "ebur128=peak=true", "-f", "null", "-");
        if (code != 0) return null;
        int summary = output.LastIndexOf("Summary:", StringComparison.Ordinal);
        if (summary < 0) return null;
        var tail = output[summary..];
        var i = Regex.Match(tail, @"I:\s*(-?[\d.]+|-inf)\s*LUFS");
        var p = Regex.Match(tail, @"Peak:\s*(-?[\d.]+|-inf)\s*dBFS");
        if (!i.Success || !p.Success) return null;
        double Parse(string v) => v == "-inf" ? double.NegativeInfinity : double.Parse(v, Inv);
        return (Parse(i.Groups[1].Value), Parse(p.Groups[1].Value));
    }

    /// <summary>Runs a program with arguments (no shell), returning its exit code and its stdout and stderr together.</summary>
    public static (int code, string output) RunTool(string exe, params string[] args)
    {
        var info = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        var err = p.StandardError.ReadToEndAsync();
        var outText = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, outText + err.Result);
    }
}
