using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// One deck's row in campaign/deck-ratings.txt, read in full (<see cref="DeckRatings.Parse"/> keeps the Elo only): its Elo,
    /// its average turns, and its win rate going first and going second (percent). Mode-neutral: the Road reads it, the
    /// Season and the Capsule may later.
    /// </summary>
    public sealed class RatedDeck { public string Slug = ""; public double Elo, Turns, FirstPct, SecondPct; }

    /// <summary>The full ratings reader (ROAD-BUILD-SPEC section 2).</summary>
    public static class RatedDecks
    {
        // "  1. tearlaments  Elo 1947  won 91% of 300  avg 5.3 turns  first 89% / second 93%": only the numbered rows.
        private static readonly Regex Row = new Regex(
            @"^\s*\d+\.\s+(\S+)\s+Elo\s+(\d+(?:\.\d+)?)\s+won\s+\d+% of \d+\s+avg\s+([\d.]+) turns\s+first\s+(\d+)% / second\s+(\d+)%");

        /// <summary>Deck slug -> its row (a deck listed twice keeps its last row); every other line is ignored.</summary>
        public static Dictionary<string, RatedDeck> Parse(string ratingsText)
        {
            var all = new Dictionary<string, RatedDeck>();
            foreach (var line in (ratingsText ?? "").Split('\n'))
            {
                var m = Row.Match(line);
                if (!m.Success) continue;
                all[m.Groups[1].Value] = new RatedDeck
                {
                    Slug = m.Groups[1].Value,
                    Elo = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                    Turns = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                    FirstPct = double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
                    SecondPct = double.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture),
                };
            }
            return all;
        }

        /// <summary>The engine-wide going-second edge: mean(second - first) / 100 over every rated deck (0 for none).</summary>
        public static double SecondEdge(IEnumerable<RatedDeck> all)
        {
            var list = all.ToList();
            return list.Count == 0 ? 0 : list.Average(d => d.SecondPct - d.FirstPct) / 100.0;
        }
    }

    /// <summary>Who decides who goes first: a coin, the CPU (the side worse for the player), or the player (the side better for them).</summary>
    public enum TossMode { Random, Cpu, Player }

    /// <summary>
    /// The toss model (tools/road-prototype/road.py p_duel): the Elo chance moved by both decks' first/second splits. A CPU that
    /// calls the toss judges on both splits and picks the side worse for the player (full-strength play, not a handicap).
    /// </summary>
    public static class TossCall
    {
        private static double Base(RatedDeck player, RatedDeck cpu) => 1.0 / (1.0 + Math.Pow(10, (cpu.Elo - player.Elo) / 400.0));
        private static double Clamp(double p) => Math.Min(0.99, Math.Max(0.01, p));
        private static double Shift(RatedDeck player, RatedDeck cpu) => (player.SecondPct - player.FirstPct) / 200.0 + (cpu.SecondPct - cpu.FirstPct) / 200.0;

        /// <summary>P(the player wins) going first.</summary>
        public static double PlayerFirst(RatedDeck player, RatedDeck cpu, double edge) => Clamp(Base(player, cpu) - Shift(player, cpu) + edge / 2);

        /// <summary>P(the player wins) going second.</summary>
        public static double PlayerSecond(RatedDeck player, RatedDeck cpu, double edge) => Clamp(Base(player, cpu) + Shift(player, cpu) - edge / 2);

        /// <summary>P(the player wins) under a toss mode: the mean for a coin, the lower side for a CPU call, the higher for the player's.</summary>
        public static double P(RatedDeck player, RatedDeck cpu, TossMode toss, double edge)
        {
            double f = PlayerFirst(player, cpu, edge), s = PlayerSecond(player, cpu, edge);
            switch (toss)
            {
                case TossMode.Cpu: return Math.Min(f, s);
                case TossMode.Player: return Math.Max(f, s);
                default: return (f + s) / 2;
            }
        }

        /// <summary>Whether a CPU calling the toss sends the player first (true) or second (false): the side worse for the player.</summary>
        public static bool CpuWantsPlayerFirst(RatedDeck player, RatedDeck cpu, double edge) =>
            PlayerFirst(player, cpu, edge) < PlayerSecond(player, cpu, edge);
    }

    /// <summary>Picks from a rated pool by an Elo window (the Road's seats and walls; the Season's later).</summary>
    public static class RatedPick
    {
        /// <summary>
        /// The pool's members with <paramref name="lo"/> &lt;= Elo &lt;= <paramref name="hi"/> that <paramref name="ok"/> accepts, in pool
        /// order. While fewer than <paramref name="atLeast"/> and fewer than <paramref name="maxWidens"/> widenings were made, the
        /// window widens by <paramref name="widenBy"/> on each side.
        /// </summary>
        public static List<T> Candidates<T>(IEnumerable<T> pool, Func<T, double> elo, double lo, double hi,
                                            Func<T, bool>? ok = null, int atLeast = 0, double widenBy = 20, int maxWidens = 0)
        {
            var all = pool as IList<T> ?? pool.ToList();
            for (int widen = 0; ; widen++)
            {
                var found = new List<T>();
                foreach (var t in all)
                {
                    var e = elo(t);
                    if (e >= lo && e <= hi && (ok == null || ok(t))) found.Add(t);
                }
                if (found.Count >= atLeast || widen >= maxWidens) return found;
                lo -= widenBy;
                hi += widenBy;
            }
        }

        /// <summary>The candidate met least recently (lowest <paramref name="lastMet"/>), ties broken by a seeded hash; null for none.</summary>
        public static T? LeastRecent<T>(IReadOnlyList<T> candidates, Func<T, int> lastMet, uint tieSeed) where T : class
        {
            T? best = null;
            int bestMet = 0;
            uint bestTie = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                int met = lastMet(c);
                uint tie = Hash.Mix(tieSeed, (uint)i, 0x7135u);
                if (best == null || met < bestMet || (met == bestMet && tie < bestTie)) { best = c; bestMet = met; bestTie = tie; }
            }
            return best;
        }
    }

    /// <summary>
    /// Our own seeded generator (splitmix64), identical on .NET 7 and Unity's Mono: route codes must give the same route on
    /// every machine, so nothing seeded uses System.Random.
    /// </summary>
    public sealed class SeedRng
    {
        private ulong _state;

        public SeedRng(uint seed) { _state = 0x9E3779B97F4A7C15UL ^ ((ulong)seed * 0xD1B54A32D192ED03UL); }

        private ulong Next64()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public uint NextUInt() => (uint)(Next64() >> 32);

        /// <summary>0 .. n-1, unbiased (0 for n &lt;= 1).</summary>
        public int Next(int n)
        {
            if (n <= 1) return 0;
            ulong limit = ulong.MaxValue - ulong.MaxValue % (ulong)n;
            ulong x;
            do x = Next64(); while (x >= limit);
            return (int)(x % (ulong)n);
        }

        /// <summary>[0, 1) with 53 bits.</summary>
        public double NextDouble() => (Next64() >> 11) * (1.0 / 9007199254740992.0);

        public T Choice<T>(IReadOnlyList<T> list) => list[Next(list.Count)];

        /// <summary>A pick weighted by <paramref name="weight"/> (weights &lt;= 0 never picked unless all are; then uniform).</summary>
        public T Weighted<T>(IReadOnlyList<T> list, Func<T, int> weight)
        {
            long total = 0;
            for (int i = 0; i < list.Count; i++) total += Math.Max(0, weight(list[i]));
            if (total <= 0) return Choice(list);
            long r = (long)(NextDouble() * total);
            for (int i = 0; i < list.Count; i++)
            {
                r -= Math.Max(0, weight(list[i]));
                if (r < 0) return list[i];
            }
            return list[list.Count - 1];
        }
    }
}
