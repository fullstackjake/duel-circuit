using System;

namespace Ygo.Engine.Audio
{
    /// <summary>
    /// The Album's sounds (docs/dev/ALBUM-NEXT-AUDIO-2026-11-29.md): a pocket page turning, in three variants and two
    /// short ones for flipping through, and a rubber stamp. Paper and plastic, so not tuned to the music.
    /// </summary>
    public static partial class Sfx
    {
        /// <summary>Noise between two one-pole low-passes from the same seed: a soft band from lo to hi (6 dB/oct each side).</summary>
        private static float[] Band(double seconds, double lo0, double lo1, double hi0, double hi1, double attack, double decay,
            double volume, int seed, bool crackle = false) =>
            Mix(Noise(seconds, hi0, hi1, attack, decay, volume, crackle, seed), Noise(seconds, lo0, lo1, attack, decay, -volume, crackle, seed));

        // Per variant: length scale, band scale, seed, peak (the peaks even out the variants' loudness to 0.3 LU).
        private static readonly double[] TurnLength = { 1.00, 0.92, 1.08 };
        private static readonly double[] TurnBand = { 1.00, 1.06, 0.95 };
        private static readonly int[] TurnSeed = { 311, 523, 797 };
        private static readonly double[] TurnPeak = { 0.35, 0.31, 0.34 };
        private static readonly double[] FastPeak = { 0.22, 0.18 };

        /// <summary>A pocket page turning: the sleeve lifts (a crackle), the sheet swings (a band of air rising), it lands (a soft flap and a tick).</summary>
        private static float[] PageTurn(int v)
        {
            double k = TurnLength[v], b = TurnBand[v];
            int seed = TurnSeed[v];
            double swing = 0.24 * k, landAt = 0.012 + swing * 0.80;
            var lift = Noise(0.04, 5000 * b, 3000 * b, 0.002, 0.038, 0.10, true, seed + 1);
            var air = Delay(Band(swing, 300 * b, 700 * b, 1100 * b, 3000 * b, swing * 0.4, swing * 0.6, 0.55, seed), 0.012);
            var land = Delay(Mix(Thud(0.07, 120, 0.30), Band(0.04, 600 * b, 500 * b, 2600 * b, 1800 * b, 0.002, 0.038, 0.5, seed + 2)), landAt);
            var tick = Delay(Band(0.022, 3000 * b, 3000 * b, 7000, 6000, 0.001, 0.021, 0.10, seed + 3), landAt + 0.012);
            return Normalize(Mix(lift, air, land, tick), TurnPeak[v]);
        }

        /// <summary>A turn while flipping through: only the swing, short; no landing.</summary>
        private static float[] PageTurnFast(int v)
        {
            double b = TurnBand[v];
            int seed = TurnSeed[v] + 100;
            var lift = Noise(0.025, 5000 * b, 3500 * b, 0.002, 0.023, 0.07, true, seed + 1);
            var air = Delay(Band(0.10, 400 * b, 800 * b, 1500 * b, 3400 * b, 0.035, 0.065, 0.5, seed), 0.006);
            var tick = Delay(Band(0.018, 3000 * b, 3000 * b, 7000, 6000, 0.001, 0.017, 0.06, seed + 3), 0.085);
            return Normalize(Mix(lift, air, tick), FastPeak[v]);
        }

        /// <summary>A rubber stamp: the rubber pats the paper, the wooden block knocks, the book takes the weight, the ink lets go.</summary>
        private static float[] Stamp()
        {
            var pat = Band(0.035, 300, 250, 3000, 2000, 0.003, 0.032, 0.7, 41);
            var body = Thud(0.16, 95, 0.7);
            var block = Mix(Tone(440, 400, 0.066, Wave.Triangle, 0.001, 0.065, 0.75, 2000), Tone(1150, 1100, 0.039, Wave.Sine, 0.001, 0.038, 0.30));
            var release = Delay(Band(0.05, 1500, 1800, 5000, 6000, 0.01, 0.04, 0.07, 43), 0.07);
            return Normalize(Delay(Mix(pat, body, block, release), 0.006), 0.80);
        }
    }
}
