using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Ygo.Engine.Audio
{
    /// <summary>
    /// The polished voices for audio S3 (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 3): band-limited wavetable
    /// oscillators, exponential envelopes, additive Keys, Karplus-Strong strings, modal Glock, drums with rotating takes,
    /// a small Freeverb-style room, a chorus and constant-power panning. New code only: today's voices in
    /// <see cref="Sfx"/> are untouched (A must stay A). Pure computation, no clock, safe off the main thread; every noise
    /// source is seeded, so two renders are sample-identical.
    /// </summary>
    public static class Polish
    {
        private const int Rate = Sfx.Rate;
        private const double TwoPi = 2 * Math.PI;

        // ---- Public surface -----------------------------------------------------------------------------------------

        /// <summary>
        /// One note of a pitched instrument, held for <paramref name="seconds"/>, then released (the array runs on past
        /// it). <paramref name="velocity"/> about 1 is a normal note (it scales the level, and the Keys' brightness).
        /// A drum instrument here is a <see cref="Hit"/>. Mono; the Pad's three voices are summed.
        /// </summary>
        public static float[] Note(Instrument instrument, double midi, double seconds, double velocity, int seed)
        {
            if (IsDrum(instrument)) return Hit(instrument, velocity, seed);
            var s = NoteStereo(instrument, midi, seconds, velocity, seed, 0, false);
            if (instrument != Instrument.Pad) return s.L.Length == 0 ? s.L : Scale(s.L, Math.Sqrt(2));
            var mono = new float[s.Length];
            for (int i = 0; i < mono.Length; i++) mono[i] = (s.L[i] + s.R[i]) * (float)(Math.Sqrt(0.5));
            return mono;
        }

        /// <summary>
        /// One drum hit. <paramref name="seed"/> picks the take: Crash, Kick, Snare, Clap, Rim, Hat and OpenHat rotate
        /// over 4 takes, the Shaker over 2; each take has its own noise, a level within ±0.5 dB and a tuning within ±10
        /// cents. ArgumentException for a pitched instrument.
        /// </summary>
        public static float[] Hit(Instrument drum, double velocity, int seed) => HitTake(drum, velocity, seed, false);

        /// <summary>
        /// The small room (plan 3.2): the send summed to mono, a 12 ms pre-delay, 8 parallel damped combs and 4 series
        /// allpasses per channel (Freeverb's tunings, the right channel's delays 23 samples longer), room size 0.21
        /// (comb feedback 0.76), damping 0.5. Returns the wet signal only, as long as the send. With
        /// <paramref name="wrap"/> the send is a loop: the room runs over it twice and keeps the second pass, so the
        /// tail of the end rings into the start and the loop has no seam.
        /// </summary>
        public static Stereo Room(Stereo send, bool wrap)
        {
            int n = send.Length;
            var o = new Stereo(n);
            if (n == 0) return o;
            int pre = (int)Math.Round(0.012 * Rate);
            var mono = new float[n];
            for (int i = 0; i < n; i++) mono[i] = (send.L[i] + send.R[i]) * InputGain;
            var left = new Reverb(0);
            var right = new Reverb(StereoSpread);
            int passes = wrap ? 2 : 1;
            for (int pass = 0; pass < passes; pass++)
            {
                bool keep = pass == passes - 1;
                for (int i = 0; i < n; i++)
                {
                    int j = i - pre;
                    double x;
                    if (j >= 0) x = mono[j];
                    else if (wrap) x = mono[j + n];
                    else x = 0;
                    double l = left.Process(x), r = right.Process(x);
                    if (keep)
                    {
                        o.L[i] = (float)(l * WetGain);
                        o.R[i] = (float)(r * WetGain);
                    }
                }
            }
            return o;
        }

        /// <summary>
        /// A stereo chorus: the dry signal plus <paramref name="wet"/> times a tap 12 ms ± 3 ms late on each side, swept
        /// by an LFO near 0.6 Hz (left) and 0.8 Hz (right). The taps read around the end (the input is taken as a loop)
        /// and each LFO is rounded to whole cycles over the input's length, so a looping part stays seamless.
        /// </summary>
        public static Stereo Chorus(float[] mono, double wet)
        {
            int n = mono.Length;
            var o = new Stereo(n);
            if (n == 0) return o;
            double seconds = (double)n / Rate;
            double fl = Math.Max(1, Math.Round(0.6 * seconds)) / seconds, fr = Math.Max(1, Math.Round(0.8 * seconds)) / seconds;
            if (seconds < 1) { fl = 0.6; fr = 0.8; }
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double dl = (0.012 + 0.003 * Math.Sin(TwoPi * fl * t)) * Rate;
                double dr = (0.012 + 0.003 * Math.Sin(TwoPi * fr * t + Math.PI / 2)) * Rate;
                o.L[i] = (float)(mono[i] + wet * ReadCircular(mono, i - dl));
                o.R[i] = (float)(mono[i] + wet * ReadCircular(mono, i - dr));
            }
            return o;
        }

        /// <summary>Constant-power panning, <paramref name="pan"/> in -1 (left) .. 1 (right): L = cos((p+1)π/4), R = sin((p+1)π/4).</summary>
        public static (double left, double right) Pan(double pan)
        {
            double p = Math.Max(-1, Math.Min(1, pan));
            return (Math.Cos((p + 1) * Math.PI / 4), Math.Sin((p + 1) * Math.PI / 4));
        }

        /// <summary>The band-limited saw at a steady <paramref name="hz"/>, no envelope, peak about 1 (for the alias test).</summary>
        public static float[] Saw(double hz, double seconds)
        {
            int n = Math.Max(1, (int)(seconds * Rate));
            var s = new float[n];
            double phase = 0;
            var table = Wavetable.Saw(hz);
            for (int i = 0; i < n; i++)
            {
                s[i] = (float)Wavetable.Read(table, phase);
                phase += hz / Rate;
                if (phase >= 1) phase -= 1;
            }
            return s;
        }

        // ---- Internals the renderer uses ----------------------------------------------------------------------------

        internal static bool IsDrum(Instrument i) => i == Instrument.Kick || i == Instrument.Snare || i == Instrument.Clap ||
            i == Instrument.Rim || i == Instrument.Hat || i == Instrument.OpenHat || i == Instrument.Crash || i == Instrument.Shaker;

        internal static double Hz(double midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

        /// <summary>
        /// A note, panned: every instrument but the Pad is mono panned to <paramref name="pan"/>; the Pad's three voices
        /// sit at pan - 0.5, pan and pan + 0.5. <paramref name="swell"/> gives the Pad its 1 s swell attack.
        /// </summary>
        internal static Stereo NoteStereo(Instrument instrument, double midi, double seconds, double velocity, int seed, double pan, bool swell)
        {
            seconds = Math.Max(0.01, seconds);
            if (IsDrum(instrument)) return Panned(Hit(instrument, velocity, seed), pan);
            if (instrument == Instrument.Pad) return PadNote(midi, seconds, velocity, pan, swell);
            float[] mono = instrument switch
            {
                Instrument.Keys => KeysNote(midi, seconds, velocity, seed),
                Instrument.Guitar => PluckNote(midi, seconds, velocity, seed, harpsichord: false),
                Instrument.Harpsichord => PluckNote(midi, seconds, velocity, seed, harpsichord: true),
                Instrument.Bass => BassNote(midi, seconds, velocity),
                Instrument.Glock => GlockNote(midi, seconds, velocity, seed),
                Instrument.Bell => BellNote(midi, seconds, velocity),
                Instrument.Accordion => AccordionNote(midi, seconds, velocity),
                Instrument.Harmonica => HarmonicaNote(midi, seconds, velocity, seed),
                _ => throw new ArgumentException($"Polish: {instrument} is not a pitched instrument"),
            };
            return Panned(mono, pan);
        }

        /// <summary>A drum hit; for the Rim, <paramref name="tock"/> is the lower of the clock's two pitches (1500 Hz, not 1700).</summary>
        internal static float[] HitTake(Instrument drum, double velocity, int seed, bool tock)
        {
            if (!IsDrum(drum)) throw new ArgumentException($"Polish: {drum} is not a drum");
            int takes = drum == Instrument.Shaker ? 2 : 4;
            int take = ((seed % takes) + takes) % takes;
            var cached = Takes.GetOrAdd((drum, take, tock && drum == Instrument.Rim), k => Calibrated(k.drum, MakeHit(k.drum, k.take, k.tock)));
            return Scale(cached, velocity);
        }

        /// <summary>FNV-1a, 32 bits, over the string's UTF-16 code units' low bytes (the names are ASCII).</summary>
        internal static int Fnv(string text)
        {
            uint h = 2166136261;
            foreach (char c in text)
            {
                h ^= (byte)c;
                h *= 16777619;
                if (c > 0xFF)
                {
                    h ^= (byte)(c >> 8);
                    h *= 16777619;
                }
            }
            return unchecked((int)h);
        }

        /// <summary>A uniform number in -1..1 from a seed and a stream number (a 32-bit mix, no state).</summary>
        internal static double Uniform(int seed, int stream)
        {
            uint x = unchecked((uint)seed + 0x9E3779B9u * (uint)(stream + 1));
            x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16;
            return x / (double)uint.MaxValue * 2 - 1;
        }

        // ---- Oscillators --------------------------------------------------------------------------------------------

        /// <summary>
        /// Band-limited single-cycle tables: one per octave, 2048 samples, built additively with every harmonic up to
        /// 18 kHz for the octave's top note; read with 4-point Hermite interpolation.
        /// </summary>
        private static class Wavetable
        {
            private const int Size = 2048;
            private const double Lowest = 20;          // table k serves fundamentals up to Lowest * 2^(k+1)
            private const int Count = 11;
            private static readonly Lazy<double[][]> SawTables = new Lazy<double[][]>(BuildSaw, true);

            private static double[][] BuildSaw()
            {
                var tables = new double[Count][];
                for (int k = 0; k < Count; k++)
                {
                    double top = Lowest * Math.Pow(2, k + 1);
                    int harmonics = Math.Max(1, (int)Math.Floor(18000 / top));
                    var t = new double[Size];
                    for (int h = 1; h <= harmonics; h++)
                    {
                        double a = -2 / Math.PI / h;
                        for (int i = 0; i < Size; i++) t[i] += a * Math.Sin(TwoPi * h * i / Size);
                    }
                    tables[k] = t;
                }
                return tables;
            }

            public static double[] Saw(double hz)
            {
                int k = 0;
                while (k < Count - 1 && Lowest * Math.Pow(2, k + 1) < hz) k++;
                return SawTables.Value[k];
            }

            public static double Read(double[] t, double phase)
            {
                phase -= Math.Floor(phase);
                double x = phase * Size;
                int i = (int)x;
                double f = x - i;
                double y0 = t[(i - 1) & (Size - 1)], y1 = t[i & (Size - 1)], y2 = t[(i + 1) & (Size - 1)], y3 = t[(i + 2) & (Size - 1)];
                double c1 = 0.5 * (y2 - y0);
                double c2 = y0 - 2.5 * y1 + 2 * y2 - 0.5 * y3;
                double c3 = 0.5 * (y3 - y0) + 1.5 * (y1 - y2);
                return ((c3 * f + c2) * f + c1) * f + y1;
            }
        }

        /// <summary>A band-limited oscillator with its own phase: saw, or pulse = saw(t) - saw(t + width).</summary>
        private struct Osc
        {
            private double _phase;
            public Osc(double phase) { _phase = phase; }

            public double Saw(double hz)
            {
                double v = Wavetable.Read(Wavetable.Saw(hz), _phase);
                Advance(hz);
                return v;
            }

            public double Pulse(double hz, double width)
            {
                var t = Wavetable.Saw(hz);
                double v = 0.5 * (Wavetable.Read(t, _phase) - Wavetable.Read(t, _phase + width));
                Advance(hz);
                return v;
            }

            private void Advance(double hz)
            {
                _phase += hz / Rate;
                _phase -= Math.Floor(_phase);
            }
        }

        // ---- Filters ------------------------------------------------------------------------------------------------

        /// <summary>A 2-pole state-variable filter (topology-preserving transform), cutoff settable per sample.</summary>
        private struct Svf
        {
            private double _ic1, _ic2;

            public (double low, double band, double high) Run(double x, double cutoff, double q)
            {
                double g = Math.Tan(Math.PI * Math.Min(cutoff, Rate * 0.45) / Rate), k = 1 / q;
                double a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2;
                double v3 = x - _ic2;
                double v1 = a1 * _ic1 + a2 * v3;
                double v2 = _ic2 + a2 * _ic1 + a3 * v3;
                _ic1 = 2 * v1 - _ic1;
                _ic2 = 2 * v2 - _ic2;
                return (v2, v1, x - k * v1 - v2);
            }
        }

        /// <summary>A biquad (direct form I), RBJ cookbook designs.</summary>
        private sealed class Biquad
        {
            private readonly double _b0, _b1, _b2, _a1, _a2;
            private double _x1, _x2, _y1, _y2;

            private Biquad(double b0, double b1, double b2, double a0, double a1, double a2)
            {
                _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = a1 / a0; _a2 = a2 / a0;
            }

            public static Biquad Peaking(double f, double q, double db)
            {
                double a = Math.Pow(10, db / 40), w = TwoPi * f / Rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
                return new Biquad(1 + alpha * a, -2 * c, 1 - alpha * a, 1 + alpha / a, -2 * c, 1 - alpha / a);
            }

            public static Biquad HighPass(double f, double q)
            {
                double w = TwoPi * f / Rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
                return new Biquad((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + alpha, -2 * c, 1 - alpha);
            }

            public static Biquad LowPass(double f, double q)
            {
                double w = TwoPi * f / Rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
                return new Biquad((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + alpha, -2 * c, 1 - alpha);
            }

            public static Biquad BandPass(double f, double q)
            {
                double w = TwoPi * f / Rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
                return new Biquad(alpha, 0, -alpha, 1 + alpha, -2 * c, 1 - alpha);
            }

            public double Run(double x)
            {
                double y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
                _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
                return y;
            }

            public float[] Run(float[] s)
            {
                var o = new float[s.Length];
                for (int i = 0; i < s.Length; i++) o[i] = (float)Run(s[i]);
                return o;
            }
        }

        // ---- Envelopes ----------------------------------------------------------------------------------------------

        /// <summary>The time constant that falls 60 dB in <paramref name="t60"/> seconds.</summary>
        private static double Tau(double t60) => t60 / 6.9;

        /// <summary>
        /// Linear attack; exponential decay to <paramref name="sustain"/> (60 dB of the way in <paramref name="decay"/>);
        /// after <paramref name="hold"/>, an exponential release (-60 dB at <paramref name="release"/>).
        /// </summary>
        private static double Adsr(double t, double attack, double decay, double sustain, double hold, double release)
        {
            double level(double u) => u < attack ? u / attack
                : decay <= 0 ? sustain : sustain + (1 - sustain) * Math.Exp(-(u - attack) / Tau(decay));
            if (t <= hold) return level(t);
            return level(hold) * Math.Exp(-(t - hold) / Tau(release));
        }

        private static int Samples(double seconds) => Math.Max(1, (int)Math.Ceiling(seconds * Rate));

        // ---- The instruments ----------------------------------------------------------------------------------------

        /// <summary>
        /// Keys (a piano): partials 1-8 at 1/n^1.2, stretched (f_n = n f sqrt(1 + 0.0004 n²)), each decaying in
        /// T1 / n^0.7 with T1 = 2.4 s × sqrt(261.6 / f); two strings ±0.6 cents; a 6 ms hammer noise at 2.5 kHz, -24 dB;
        /// a 2 ms attack, the damper 0.25 s after the key is let go; partials above the 4th scaled by velocity^1.5.
        /// </summary>
        private static float[] KeysNote(double midi, double hold, double velocity, int seed)
        {
            double f = Hz(midi), t1 = 2.4 * Math.Sqrt(261.6 / f);
            int n = Samples(hold + 0.25);
            var s = new float[n];
            double v = Math.Max(0.05, velocity);
            var partials = new List<(double fa, double fb, double amp, double tau)>();
            for (int p = 1; p <= 8; p++)
            {
                double fp = p * f * Math.Sqrt(1 + 0.0004 * p * p);
                if (fp > 18000) break;
                double amp = Math.Pow(p, -1.2) * (p > 4 ? Math.Pow(Math.Min(1.2, v), 1.5) : 1);
                partials.Add((fp * Math.Pow(2, 0.6 / 1200), fp * Math.Pow(2, -0.6 / 1200), amp * 0.5, Tau(t1 / Math.Pow(p, 0.7))));
            }
            double damper = Tau(0.25);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate, x = 0;
                foreach (var (fa, fb, amp, tau) in partials)
                    x += amp * (Math.Sin(TwoPi * fa * t) + Math.Sin(TwoPi * fb * t)) * Math.Exp(-t / tau);
                double env = Math.Min(1, t / 0.002) * (t > hold ? Math.Exp(-(t - hold) / damper) : 1);
                s[i] = (float)(x * env);
            }
            // The hammer: 6 ms of seeded noise, band-passed at 2.5 kHz, -24 dB against the first partial.
            var bp = Biquad.BandPass(2500, 1.2);
            int hn = Samples(0.006);
            double hammer = Math.Pow(10, -24 / 20.0);
            for (int i = 0; i < hn && i < n; i++)
            {
                double w = 1 - (double)i / hn;
                s[i] += (float)(bp.Run(Uniform(seed, 1000 + i)) * hammer * w * 2);
            }
            return Calibrated(Instrument.Keys, Scale(s, v));
        }

        /// <summary>
        /// Karplus-Strong: a delay of Rate/f samples (an allpass for the fraction, so the tuning is within a cent), one
        /// period of seeded noise (low-passed for the guitar) with a pick-position comb, the two-point average in the loop
        /// and a loop gain giving the guitar's T60 of 1.2 s at A4 (longer down low). The guitar gets its body (peaks at
        /// 110, 220 and 3200 Hz); the harpsichord is brighter (no low-pass, loop gain 0.998, pick at 1/10), with a second
        /// string an octave up at -10 dB and a 10 ms thump when the key is let go.
        /// </summary>
        private static float[] PluckNote(double midi, double hold, double velocity, int seed, bool harpsichord)
        {
            double release = harpsichord ? 0.1 : 0.08;
            int n = Samples(hold + release);
            var s = String(Hz(midi), n, seed, harpsichord);
            if (harpsichord)
            {
                var octave = String(Hz(midi + 12), n, seed + 7, true);
                double g = Math.Pow(10, -10 / 20.0);
                for (int i = 0; i < n; i++) s[i] += (float)(octave[i] * g);
            }
            else
            {
                var body = new[] { Biquad.Peaking(110, 1.2, 4), Biquad.Peaking(220, 1.5, 3), Biquad.Peaking(3200, 0.8, 2) };
                foreach (var b in body) s = b.Run(s);
            }
            // The damper after the note's length.
            int off = Math.Min(n, Samples(hold));
            double tau = Tau(release);
            for (int i = off; i < n; i++) s[i] *= (float)Math.Exp(-(double)(i - off) / Rate / tau);
            if (harpsichord && off < n)
            {
                var lp = Biquad.LowPass(300, 0.7);
                int tn = Math.Min(n - off, Samples(0.01));
                for (int i = 0; i < tn; i++) s[off + i] += (float)(lp.Run(Uniform(seed, 5000 + i)) * 0.1 * (1 - (double)i / tn));
            }
            return Calibrated(harpsichord ? Instrument.Harpsichord : Instrument.Guitar, Scale(s, velocity));
        }

        private static float[] String(double f, int n, int seed, bool bright)
        {
            // Loop delay = whole samples + the average's half sample + the allpass's fraction (kept in 0.1..1.1).
            double period = (double)Rate / f;
            int whole = (int)Math.Floor(period - 0.5 - 0.1);
            double frac = period - 0.5 - whole;
            whole = Math.Max(2, whole);
            double a = (1 - frac) / (1 + frac);
            double t60 = bright ? 0 : 1.2 * Math.Sqrt(440 / f);
            double gain = bright ? 0.998 : Math.Min(0.9999, Math.Pow(0.001, 1 / (f * t60)) / Math.Cos(Math.PI * f / Rate));
            var line = new double[whole];
            double y = 0;
            int pick = Math.Max(1, (int)Math.Round(whole / (bright ? 10.0 : 7.0)));
            var raw = new double[whole];
            for (int i = 0; i < whole; i++)
            {
                double x = Uniform(seed, i);
                y = bright ? x : y + 0.5 * (x - y);
                raw[i] = y;
            }
            for (int i = 0; i < whole; i++) line[i] = raw[i] - (i >= pick ? raw[i - pick] : 0);
            var o = new float[n];
            int pos = 0;
            double prev = 0, apX1 = 0, apY1 = 0;
            for (int i = 0; i < n; i++)
            {
                double out0 = line[pos];
                o[i] = (float)out0;
                double avg = 0.5 * (out0 + prev);
                prev = out0;
                double ap = a * avg + apX1 - a * apY1;
                apX1 = avg; apY1 = ap;
                line[pos] = ap * gain;
                pos = (pos + 1) % whole;
            }
            return o;
        }

        /// <summary>
        /// Bass: a band-limited saw and a sine an octave down at -10 dB through two 2-pole low-passes (24 dB/oct), cutoff
        /// 900 Hz plus 600 Hz that dies away in 0.12 s, Q 0.7; attack 3 ms, decay 0.3 s to 0.6, release 60 ms.
        /// </summary>
        private static float[] BassNote(double midi, double hold, double velocity)
        {
            double f = Hz(midi);
            int n = Samples(hold + 0.06);
            var s = new float[n];
            var osc = new Osc(0);
            var f1 = new Svf();
            var f2 = new Svf();
            double sub = Math.Pow(10, -10 / 20.0), q = 0.7;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double x = osc.Saw(f) + sub * Math.Sin(Math.PI * f * t);
                double cutoff = 900 + 600 * Math.Exp(-t / Tau(0.12));
                double y = f2.Run(f1.Run(x, cutoff, q).low, cutoff, q).low;
                s[i] = (float)(y * Adsr(t, 0.003, 0.3, 0.6, hold, 0.06));
            }
            return Calibrated(Instrument.Bass, Scale(s, velocity));
        }

        /// <summary>
        /// Pad: three band-limited saws at -7, 0 and +7 cents, at pan - 0.5, pan and pan + 0.5, through a 1.4 kHz 2-pole
        /// low-pass; attack 0.4 s (1.0 s for a swell), release 1.0 s.
        /// </summary>
        private static Stereo PadNote(double midi, double hold, double velocity, double pan, bool swell)
        {
            double f = Hz(midi), attack = swell ? 1.0 : 0.4;
            int n = Samples(hold + 1.0);
            var o = new Stereo(n);
            var cents = new[] { -7.0, 0, 7.0 };
            double scale = PadScale.Value * velocity;
            for (int v = 0; v < 3; v++)
            {
                var osc = new Osc(v * 0.31);
                var lp = new Svf();
                double fv = f * Math.Pow(2, cents[v] / 1200);
                var (gl, gr) = Pan(pan + (v - 1) * 0.5);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Rate;
                    double y = lp.Run(osc.Saw(fv), 1400, 0.7).low * Adsr(t, attack, 0, 1, hold, 1.0) * scale;
                    o.L[i] += (float)(y * gl);
                    o.R[i] += (float)(y * gr);
                }
            }
            return o;
        }

        private static readonly Lazy<double> PadScale = new Lazy<double>(() =>
        {
            // The Pad's level: three voices of a middle A, centred, peaking at 0.5 in mono.
            double f = Hz(57), peak = 0;
            var oscs = new[] { new Osc(0), new Osc(0.31), new Osc(0.62) };
            var lps = new[] { new Svf(), new Svf(), new Svf() };
            var cents = new[] { -7.0, 0, 7.0 };
            for (int i = 0; i < Rate; i++)
            {
                double x = 0;
                for (int v = 0; v < 3; v++) x += lps[v].Run(oscs[v].Saw(f * Math.Pow(2, cents[v] / 1200)), 1400, 0.7).low;
                peak = Math.Max(peak, Math.Abs(x));
            }
            return 0.5 / Math.Max(1e-9, peak);
        }, true);

        /// <summary>Glock: modal partials 1, 2.756, 5.404, 8.933 (1, 0.25, 0.08, 0.03; 1.6, 0.5, 0.25, 0.12 s), a 1 ms
        /// attack and a 2 ms mallet click above 4 kHz at -30 dB. A struck bar rings on: the note's length is ignored.</summary>
        private static float[] GlockNote(double midi, double hold, double velocity, int seed)
        {
            double f = Hz(midi);
            int n = Samples(1.7);
            var s = new float[n];
            var modes = new[] { (1.0, 1.0, 1.6), (2.756, 0.25, 0.5), (5.404, 0.08, 0.25), (8.933, 0.03, 0.12) };
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate, x = 0;
                foreach (var (ratio, amp, t60) in modes)
                    if (f * ratio < 18000) x += amp * Math.Sin(TwoPi * f * ratio * t) * Math.Exp(-t / Tau(t60));
                s[i] = (float)(x * Math.Min(1, t / 0.001));
            }
            var hp = Biquad.HighPass(4000, 0.7);
            int cn = Samples(0.002);
            double click = Math.Pow(10, -30 / 20.0);
            for (int i = 0; i < cn; i++) s[i] += (float)(hp.Run(Uniform(seed, 3000 + i)) * click * 3);
            return Calibrated(Instrument.Glock, Scale(s, velocity));
        }

        /// <summary>
        /// The Bell (motif M1): today's four inharmonic partials struck, decaying in 0.6 s, crossfading over 0.4 s into a
        /// hum a fourth lower (a sine and its octave at -12 dB, decaying in 2.5 s, -6 dB): a bright struck note, then its
        /// ring settling a fourth lower.
        /// </summary>
        private static float[] BellNote(double midi, double hold, double velocity)
        {
            double f = Hz(midi), hum = Hz(midi - 5);
            int n = Samples(Math.Max(hold, 0.5) + 2.6);
            var s = new float[n];
            var partials = new[] { (1.0, 1.0, 0.6), (2.76, 0.5, 0.34), (5.4, 0.25, 0.19), (8.93, 0.12, 0.11) };
            double humGain = Math.Pow(10, -6 / 20.0), second = Math.Pow(10, -12 / 20.0);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate, struck = 0;
                foreach (var (ratio, amp, t60) in partials)
                    if (f * ratio < 18000) struck += amp * Math.Sin(TwoPi * f * ratio * t) * Math.Exp(-t / Tau(t60));
                double x = Math.Max(0, Math.Min(1, (t - 0.05) / 0.4));       // the crossfade, 0.05 to 0.45 s
                double h = (Math.Sin(TwoPi * hum * t) + second * Math.Sin(TwoPi * 2 * hum * t)) * Math.Exp(-t / Tau(2.5)) * humGain;
                s[i] = (float)((struck * (1 - x) + h * x) * Math.Min(1, t / 0.002));
            }
            return Calibrated(Instrument.Bell, Scale(s, velocity));
        }

        /// <summary>Accordion: two band-limited pulses (width 0.3), the second 8 cents sharp (musette), a formant at 1.1 kHz,
        /// the bellows' 5 Hz tremolo of ±1.5 dB, attack 40 ms, release 0.1 s.</summary>
        private static float[] AccordionNote(double midi, double hold, double velocity)
        {
            double f = Hz(midi), f2 = f * Math.Pow(2, 8 / 1200.0);
            int n = Samples(hold + 0.1);
            var s = new float[n];
            var a = new Osc(0);
            var b = new Osc(0.37);
            var formant = Biquad.BandPass(1100, 1.2);
            var lp = new Svf();
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double x = a.Pulse(f, 0.3) + b.Pulse(f2, 0.3);
                x = 0.5 * x + 1.2 * formant.Run(x);
                x = lp.Run(x, 6000, 0.7).low;
                double trem = Math.Pow(10, 1.5 * Math.Sin(TwoPi * 5 * t) / 20);
                s[i] = (float)(x * trem * Adsr(t, 0.04, 0, 1, hold, 0.1));
            }
            return Calibrated(Instrument.Accordion, Scale(s, velocity));
        }

        /// <summary>Harmonica: a band-limited pulse (width 0.2) and breath noise at 2 kHz (-26 dB), a formant at 1.6 kHz,
        /// vibrato 5.5 Hz ±0.3 semitone coming in after 0.3 s, attack 30 ms, release 80 ms.</summary>
        private static float[] HarmonicaNote(double midi, double hold, double velocity, int seed)
        {
            double f = Hz(midi);
            int n = Samples(hold + 0.08);
            var s = new float[n];
            var osc = new Osc(0);
            var formant = Biquad.BandPass(1600, 1.4);
            var breath = Biquad.BandPass(2000, 1.0);
            var lp = new Svf();
            double noise = Math.Pow(10, -26 / 20.0);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double depth = Math.Max(0, Math.Min(1, (t - 0.3) / 0.3)) * 0.3;
                double hz = f * Math.Pow(2, depth * Math.Sin(TwoPi * 5.5 * t) / 12);
                double x = osc.Pulse(hz, 0.2);
                x = 0.5 * x + 1.2 * formant.Run(x) + noise * 3 * breath.Run(Uniform(seed, i));
                x = lp.Run(x, 7000, 0.7).low;
                s[i] = (float)(x * Adsr(t, 0.03, 0, 1, hold, 0.08));
            }
            return Calibrated(Instrument.Harmonica, Scale(s, velocity));
        }

        // ---- Drums --------------------------------------------------------------------------------------------------

        private static readonly ConcurrentDictionary<(Instrument drum, int take, bool tock), float[]> Takes =
            new ConcurrentDictionary<(Instrument, int, bool), float[]>();

        private static float[] MakeHit(Instrument drum, int take, bool tock)
        {
            int seed = Fnv($"polish/{drum}/{take}");
            double level = Math.Pow(10, 0.5 * Uniform(seed, 1) / 20);            // ±0.5 dB a take
            double tune = Math.Pow(2, 10 * Uniform(seed, 2) / 1200);             // ±10 cents a take
            float[] s;
            switch (drum)
            {
                case Instrument.Kick:
                {
                    // A sine sweeping 120 to 48 Hz over 60 ms, decaying in 0.35 s; a 2 ms click; a tanh-saturated copy
                    // band-passed 100-200 Hz at -8 dB, so the pulse survives a small speaker.
                    int n = Samples(0.4);
                    s = new float[n];
                    var body = new float[n];
                    double phase = 0;
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate;
                        double hz = (48 + 72 * Math.Exp(-t / (0.06 / 4))) * tune;
                        phase += hz / Rate;
                        body[i] = (float)(Math.Sin(TwoPi * phase) * Math.Exp(-t / Tau(0.35)) * Math.Min(1, t / 0.001));
                    }
                    var hp = Biquad.HighPass(100, 0.7);
                    var lp = Biquad.LowPass(200, 0.7);
                    double sat = Math.Pow(10, -8 / 20.0);
                    int cn = Samples(0.002);
                    for (int i = 0; i < n; i++)
                    {
                        double grit = lp.Run(hp.Run(Math.Tanh(1.5 * body[i]))) * sat;
                        double click = i < cn ? Uniform(seed, 100 + i) * 0.3 * (1 - (double)i / cn) : 0;
                        s[i] = (float)(body[i] + grit + click);
                    }
                    break;
                }
                case Instrument.Snare:
                {
                    // Tones at 190 and 330 Hz decaying in 0.08 s; noise above 1.5 kHz decaying in 0.18 s.
                    int n = Samples(0.22);
                    s = new float[n];
                    var hp = Biquad.HighPass(1500, 0.7);
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate;
                        double tone = (0.5 * Math.Sin(TwoPi * 190 * tune * t) + 0.35 * Math.Sin(TwoPi * 330 * tune * t)) * Math.Exp(-t / Tau(0.08));
                        double noise = hp.Run(Uniform(seed, 100 + i)) * Math.Exp(-t / Tau(0.18)) * 0.8;
                        s[i] = (float)((tone + noise) * Math.Min(1, t / 0.001));
                    }
                    break;
                }
                case Instrument.Clap:
                {
                    // Three noise bursts 10 ms apart, band-passed at 1.2 kHz (Q 0.8), the last with a 0.12 s tail.
                    int n = Samples(0.18);
                    s = new float[n];
                    var bp = Biquad.BandPass(1200 * tune, 0.8);
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate, env = 0;
                        for (int k = 0; k < 3; k++)
                        {
                            double u = t - k * 0.01;
                            if (u < 0) continue;
                            env += k < 2 ? Math.Exp(-u / Tau(0.012)) : Math.Exp(-u / Tau(0.12));
                        }
                        s[i] = (float)(bp.Run(Uniform(seed, 100 + i)) * env);
                    }
                    break;
                }
                case Instrument.Rim:
                {
                    // Today's rim recipe through the band-limited oscillator: a square at 1700 Hz (the tock 1500 Hz),
                    // low-passed at 4 kHz, with a short bright noise.
                    double hz = (tock ? 1500 : 1700) * tune;
                    int n = Samples(0.045);
                    s = new float[n];
                    var osc = new Osc(0);
                    var lp = new Svf();
                    var nlp = new Svf();
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate;
                        double tone = lp.Run(osc.Pulse(hz, 0.5), 4000, 0.7).low * Math.Exp(-t / Tau(0.025));
                        double noise = nlp.Run(Uniform(seed, 100 + i), 3500, 0.7).low * Math.Exp(-t / Tau(0.03));
                        s[i] = (float)((tone + noise) * Math.Min(1, t / 0.001));
                    }
                    break;
                }
                case Instrument.Hat:
                case Instrument.OpenHat:
                case Instrument.Crash:
                {
                    // Noise high-passed at 7 kHz decaying in 40 ms (Hat) or 0.3 s (OpenHat); the Crash at 3 kHz, 1.6 s.
                    double cutoff = drum == Instrument.Crash ? 3000 : 7000;
                    double t60 = drum == Instrument.Hat ? 0.04 : drum == Instrument.OpenHat ? 0.3 : 1.6;
                    int n = Samples(t60 * 1.1 + 0.005);
                    s = new float[n];
                    var hp1 = Biquad.HighPass(cutoff, 0.7);
                    var hp2 = Biquad.HighPass(cutoff, 0.7);
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate;
                        s[i] = (float)(hp2.Run(hp1.Run(Uniform(seed, 100 + i))) * Math.Exp(-t / Tau(t60)) * Math.Min(1, t / 0.0015));
                    }
                    break;
                }
                case Instrument.Shaker:
                {
                    // Seeded noise band-passed at 7.5 kHz (Q 1.5); attack 8 ms, decay 60 ms.
                    int n = Samples(0.09);
                    s = new float[n];
                    var bp = new Svf();
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate;
                        double env = t < 0.008 ? t / 0.008 : Math.Exp(-(t - 0.008) / Tau(0.06));
                        s[i] = (float)(bp.Run(Uniform(seed, 100 + i), 7500, 1.5).band * env);
                    }
                    break;
                }
                default:
                    throw new ArgumentException($"Polish: {drum} is not a drum");
            }
            return Scale(s, level);
        }

        // ---- Levels -------------------------------------------------------------------------------------------------

        /// <summary>Each instrument's level, so a part's gain means the same for all of them: the reference note (or
        /// hit) peaks at 0.5.</summary>
        private static readonly ConcurrentDictionary<Instrument, double> Levels = new ConcurrentDictionary<Instrument, double>();
        [ThreadStatic] private static bool _calibrating;

        private static float[] Calibrated(Instrument instrument, float[] s)
        {
            if (_calibrating) return s;
            double scale = Levels.GetOrAdd(instrument, Reference);
            return Scale(s, scale);
        }

        private static double Reference(Instrument instrument)
        {
            _calibrating = true;
            try
            {
                float[] s = IsDrum(instrument) ? MakeHit(instrument, 0, false) : instrument switch
                {
                    Instrument.Keys => KeysNote(60, 0.5, 1, 1),
                    Instrument.Guitar => PluckNote(64, 0.5, 1, 1, false),
                    Instrument.Harpsichord => PluckNote(64, 0.5, 1, 1, true),
                    Instrument.Bass => BassNote(33, 0.5, 1),
                    Instrument.Glock => GlockNote(81, 0.5, 1, 1),
                    Instrument.Bell => BellNote(84, 0.5, 1),
                    Instrument.Accordion => AccordionNote(65, 0.5, 1),
                    Instrument.Harmonica => HarmonicaNote(65, 0.5, 1, 1),
                    _ => new float[] { 1 },
                };
                double peak = 0;
                foreach (var x in s) peak = Math.Max(peak, Math.Abs(x));
                return 0.5 / Math.Max(1e-9, peak);
            }
            finally { _calibrating = false; }
        }

        // ---- The room -----------------------------------------------------------------------------------------------

        private const int StereoSpread = 23;
        private const float InputGain = 0.015f;
        private const double WetGain = 1.0;

        /// <summary>One channel of the room: 8 damped combs in parallel, then 4 allpasses in series (Freeverb).</summary>
        private sealed class Reverb
        {
            private static readonly int[] CombTunings = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
            private static readonly int[] AllpassTunings = { 556, 441, 341, 225 };
            private const double Feedback = 0.7 + 0.21 * 0.28;       // room size 0.21 on Freeverb's scale: 0.7588
            private const double Damp = 0.5 * 0.4;                    // damping 0.5 on Freeverb's scale
            private readonly double[][] _combs, _allpasses;
            private readonly int[] _combPos, _allpassPos;
            private readonly double[] _store;

            public Reverb(int spread)
            {
                _combs = Array.ConvertAll(CombTunings, t => new double[t + spread]);
                _allpasses = Array.ConvertAll(AllpassTunings, t => new double[t + spread]);
                _combPos = new int[_combs.Length];
                _allpassPos = new int[_allpasses.Length];
                _store = new double[_combs.Length];
            }

            public double Process(double x)
            {
                double o = 0;
                for (int c = 0; c < _combs.Length; c++)
                {
                    var buf = _combs[c];
                    int p = _combPos[c];
                    double y = buf[p];
                    _store[c] = y * (1 - Damp) + _store[c] * Damp;
                    buf[p] = x + _store[c] * Feedback;
                    _combPos[c] = p + 1 == buf.Length ? 0 : p + 1;
                    o += y;
                }
                for (int a = 0; a < _allpasses.Length; a++)
                {
                    var buf = _allpasses[a];
                    int p = _allpassPos[a];
                    double b = buf[p];
                    buf[p] = o + b * 0.5;
                    o = b - o;
                    _allpassPos[a] = p + 1 == buf.Length ? 0 : p + 1;
                }
                return o;
            }
        }

        // ---- Helpers ------------------------------------------------------------------------------------------------

        private static float[] Scale(float[] s, double gain)
        {
            var o = new float[s.Length];
            for (int i = 0; i < s.Length; i++) o[i] = (float)(s[i] * gain);
            return o;
        }

        private static Stereo Panned(float[] mono, double pan)
        {
            var (l, r) = Pan(pan);
            var o = new Stereo(mono.Length);
            for (int i = 0; i < mono.Length; i++)
            {
                o.L[i] = (float)(mono[i] * l);
                o.R[i] = (float)(mono[i] * r);
            }
            return o;
        }

        private static double ReadCircular(float[] s, double index)
        {
            int n = s.Length;
            double fl = Math.Floor(index);
            double f = index - fl;
            int i0 = (int)(((long)fl % n + n) % n), i1 = i0 + 1 == n ? 0 : i0 + 1;
            return s[i0] * (1 - f) + s[i1] * f;
        }
    }
}
