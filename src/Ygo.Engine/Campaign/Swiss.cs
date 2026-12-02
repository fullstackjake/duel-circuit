using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>One paired table of a <see cref="Swiss"/> round: two seats, the winner's seat (-1 undecided), and whether it ended in a counted duel of yours.</summary>
    public sealed class SwissTable
    {
        public int Round, Table, A, B, Winner = -1;
        /// <summary>Your table ended in a counted duel (a concession, a duel left mid-way, a forfeit at the turn, and every CPU table: false).</summary>
        public bool Played;
        public bool Decided => Winner >= 0;
        public bool Has(int seat) => A == seat || B == seat;
        public int Other(int seat) => A == seat ? B : B == seat ? A : -1;
    }

    /// <summary>A seat's line in <see cref="Swiss.Standings"/>: its record, its tiebreaks and its rank (1 the best).</summary>
    public sealed class SwissStanding
    {
        public int Seat, Wins, Losses, Rank;
        /// <summary>Opponents' match-win share (each at least <see cref="Swiss.OmwFloor"/>), and their opponents' (OOMW).</summary>
        public double Omw, Oomw;
    }

    /// <summary>
    /// Rounds by record (docs/dev/DAYTIME-SPEC-2026-12-02.md 6.4), shared by the Weekend Cup and, later, the Regional Season
    /// (docs/dev/SEASON-SPEC-2026-11-30.md section 2): <see cref="Seats"/> seats, <see cref="Rounds"/> rounds, best of one, no
    /// rematches. Round 0 pairs a seeded shuffle; a later round pairs by wins, high first, in a seeded order inside each group, the
    /// lowest floating down, backtracking depth-first until no one meets a seat twice (no valid pairing: it throws). Everything is
    /// fixed by <see cref="Seed"/> and the results. Standings: wins, then OMW% (floor 1/3), then OOMW%, then head-to-head between
    /// exactly two tied who met, then a seeded coin. A draw is never decided: the table plays again. The class is never shown by
    /// name to the player.
    /// </summary>
    public sealed class Swiss
    {
        public const double OmwFloor = 1.0 / 3;
        /// <summary>The salts of 6.4 and section 10: pairing order (+ round), CPU coins, the last tiebreak.</summary>
        public const uint PairSalt = 0x5A15u, CoinSalt = 0xC014u, TieSalt = 0x7B1Eu;

        private readonly List<SwissTable> _tables = new List<SwissTable>();

        /// <param name="seats">Even, at least 2.</param>
        /// <param name="rounds">At least 1, and 2^rounds &lt;= seats.</param>
        public Swiss(int seats, int rounds, uint seed)
        {
            if (seats < 2 || seats % 2 != 0) throw new ArgumentException($"seats must be even and at least 2, not {seats}", nameof(seats));
            if (rounds < 1 || rounds > 30 || (1 << rounds) > seats) throw new ArgumentException($"{rounds} rounds don't fit {seats} seats", nameof(rounds));
            Seats = seats;
            Rounds = rounds;
            Seed = seed;
        }

        public int Seats { get; }
        public int Rounds { get; internal set; }
        public uint Seed { get; }

        /// <summary>The seat whose tables <see cref="CoinRound"/> never coins (yours: 0 at the Weekend Cup); -1 coins every table.</summary>
        public int YouSeat { get; set; } = -1;

        /// <summary>Every paired table, by round then table.</summary>
        public IReadOnlyList<SwissTable> Tables => _tables;

        public IEnumerable<SwissTable> TablesIn(int round) => _tables.Where(t => t.Round == round);

        /// <summary>The round paired up to (the number of rounds with tables).</summary>
        public int PairedRounds => _tables.Count == 0 ? 0 : _tables.Max(t => t.Round) + 1;

        /// <summary>The first round with an undecided table or no tables yet, or <see cref="Rounds"/> when every round is decided.</summary>
        public int CurrentRound
        {
            get
            {
                for (int r = 0; r < Rounds; r++)
                {
                    var tables = TablesIn(r).ToList();
                    if (tables.Count == 0 || tables.Any(t => !t.Decided)) return r;
                }
                return Rounds;
            }
        }

        /// <summary>Every round paired and decided.</summary>
        public bool Done => CurrentRound >= Rounds;

        /// <summary>The seat's table in a round, or null.</summary>
        public SwissTable? TableOf(int round, int seat) => _tables.FirstOrDefault(t => t.Round == round && t.Has(seat));

        public bool Met(int a, int b) => a != b && _tables.Any(t => t.Has(a) && t.Has(b));

        public int WinsOf(int seat) => _tables.Count(t => t.Decided && t.Winner == seat);

        public int LossesOf(int seat) => _tables.Count(t => t.Decided && t.Has(seat) && t.Winner != seat);

        /// <summary>
        /// The round's tables (6.4): paired now when it has none and every earlier round is decided; the saved tables when it is
        /// paired already. Empty when an earlier round is still undecided or <paramref name="round"/> is out of range. Throws
        /// <see cref="InvalidOperationException"/> when no pairing without a rematch exists.
        /// </summary>
        public IReadOnlyList<SwissTable> Pair(int round)
        {
            if (round < 0 || round >= Rounds) return Array.Empty<SwissTable>();
            var existing = TablesIn(round).ToList();
            if (existing.Count > 0) return existing;
            for (int r = 0; r < round; r++)
            {
                var earlier = TablesIn(r).ToList();
                if (earlier.Count == 0 || earlier.Any(t => !t.Decided)) return Array.Empty<SwissTable>();
            }
            var wins = Enumerable.Range(0, Seats).Select(WinsOf).ToArray();
            List<int> order;
            if (round == 0)
                order = Enumerable.Range(0, Seats).OrderBy(s => Hash.Mix(Seed, PairSalt, (uint)s)).ThenBy(s => s).ToList();
            else
            {
                order = Enumerable.Range(0, Seats).OrderByDescending(s => wins[s]).ThenBy(s => Hash.Mix(Seed, PairSalt + (uint)round, (uint)s)).ThenBy(s => s).ToList();
            }
            var pairs = new List<(int a, int b)>();
            var used = new bool[Seats];
            // The fewest floats first: a pairing inside the record groups (budget 0), else one whose pairs differ by budget wins
            // in all, rising until one exists (8/3 always pairs at 0; a float only when a group can't pair without a rematch).
            bool found = false;
            for (int budget = 0; budget <= Seats * Rounds && !found; budget++)
                found = Walk(order, used, pairs, wins, budget);
            if (!found)
                throw new InvalidOperationException($"Swiss: no pairing without a rematch for round {round + 1} ({Seats} seats, seed {Seed})");
            for (int i = 0; i < pairs.Count; i++)
                _tables.Add(new SwissTable { Round = round, Table = i, A = pairs[i].a, B = pairs[i].b });
            return TablesIn(round).ToList();
        }

        /// <summary>
        /// Depth-first: the first unpaired seat takes the first later unpaired seat it hasn't met whose record difference still fits
        /// the float budget (wins apart, summed over the pairs); none: back up.
        /// </summary>
        private bool Walk(List<int> order, bool[] used, List<(int a, int b)> pairs, int[] wins, int budget)
        {
            int i = order.FindIndex(s => !used[s]);
            if (i < 0) return true;
            int a = order[i];
            used[a] = true;
            for (int j = i + 1; j < order.Count; j++)
            {
                int b = order[j];
                int cost = Math.Abs(wins[a] - wins[b]);
                if (used[b] || cost > budget || Met(a, b)) continue;
                used[b] = true;
                pairs.Add((a, b));
                if (Walk(order, used, pairs, wins, budget - cost)) return true;
                pairs.RemoveAt(pairs.Count - 1);
                used[b] = false;
            }
            used[a] = false;
            return false;
        }

        /// <summary>Decides a table for <paramref name="winnerSeat"/> (one of its two seats); a decided table or a seat not at it changes nothing.</summary>
        public void Decide(SwissTable table, int winnerSeat, bool played)
        {
            if (table == null || table.Decided || !table.Has(winnerSeat) || !_tables.Contains(table)) return;
            table.Winner = winnerSeat;
            table.Played = played;
        }

        /// <summary>A CPU table's coin in [0, 1): Coin(Hash.Mix(seed, 0xC014, round), table), as <see cref="Brackets.Coin"/>.</summary>
        public double Coin(int round, int table) => Brackets.Coin(Hash.Mix(Seed, CoinSalt, (uint)round), table);

        /// <summary>
        /// Decides the round's undecided tables without <see cref="YouSeat"/>: A wins when its coin is under
        /// <paramref name="oddsAWins"/>(A, B). Returns the tables decided (their numbers), in order.
        /// </summary>
        public IReadOnlyList<int> CoinRound(int round, Func<int, int, double> oddsAWins)
        {
            var decided = new List<int>();
            foreach (var t in TablesIn(round).ToList())
            {
                if (t.Decided || (YouSeat >= 0 && t.Has(YouSeat))) continue;
                double p = oddsAWins?.Invoke(t.A, t.B) ?? 0.5;
                Decide(t, Coin(round, t.Table) < p ? t.A : t.B, played: false);
                decided.Add(t.Table);
            }
            return decided;
        }

        /// <summary>A seat's match-win share over its decided tables (0 with none).</summary>
        private double Share(int seat)
        {
            int w = WinsOf(seat), l = LossesOf(seat);
            return w + l == 0 ? 0 : (double)w / (w + l);
        }

        private List<int> Opponents(int seat) => _tables.Where(t => t.Decided && t.Has(seat)).Select(t => t.Other(seat)).ToList();

        private double OmwOf(int seat)
        {
            var opp = Opponents(seat);
            return opp.Count == 0 ? 0 : opp.Average(o => Math.Max(OmwFloor, Share(o)));
        }

        /// <summary>
        /// Every seat ranked (decided tables only): wins; OMW%; OOMW%; between exactly two seats still tied who met, the winner of
        /// their table; then Hash.Mix(seed, 0x7B1E, seat), lower first. Ties within 1e-9 count as equal.
        /// </summary>
        public IReadOnlyList<SwissStanding> Standings()
        {
            var lines = Enumerable.Range(0, Seats).Select(s => new SwissStanding { Seat = s, Wins = WinsOf(s), Losses = LossesOf(s), Omw = OmwOf(s) }).ToList();
            foreach (var line in lines)
            {
                var opp = Opponents(line.Seat);
                line.Oomw = opp.Count == 0 ? 0 : opp.Average(o => lines[o].Omw);
            }
            static long Q(double x) => (long)Math.Round(x * 1e9);
            var groups = lines.GroupBy(l => (l.Wins, Q(l.Omw), Q(l.Oomw)))
                .OrderByDescending(g => g.Key.Wins).ThenByDescending(g => g.Key.Item2).ThenByDescending(g => g.Key.Item3);
            var ranked = new List<SwissStanding>();
            foreach (var g in groups)
            {
                var tied = g.OrderBy(l => Hash.Mix(Seed, TieSalt, (uint)l.Seat)).ThenBy(l => l.Seat).ToList();
                if (tied.Count == 2)
                {
                    var met = _tables.FirstOrDefault(t => t.Decided && t.Has(tied[0].Seat) && t.Has(tied[1].Seat));
                    if (met != null && met.Winner == tied[1].Seat) tied.Reverse();
                }
                ranked.AddRange(tied);
            }
            for (int i = 0; i < ranked.Count; i++) ranked[i].Rank = i + 1;
            return ranked;
        }

        /// <summary>The first <paramref name="size"/> seats of <see cref="Standings"/> (the cut, seeded in that order).</summary>
        public IReadOnlyList<int> Cut(int size) => Standings().Take(Math.Max(0, Math.Min(size, Seats))).Select(s => s.Seat).ToList();

        /// <summary>"&lt;key&gt; &lt;round&gt; &lt;table&gt; &lt;a&gt; &lt;b&gt; &lt;winner&gt; &lt;played&gt;", one line a table, by round then table.</summary>
        public void Write(StringBuilder sb, string key)
        {
            static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
            foreach (var t in _tables.OrderBy(t => t.Round).ThenBy(t => t.Table))
                sb.AppendLine($"{key} {I(t.Round)} {I(t.Table)} {I(t.A)} {I(t.B)} {I(t.Winner)} {(t.Played ? 1 : 0)}");
        }

        /// <summary>
        /// Reads one table line's fields after its key (round table a b winner played). False (skipped) when malformed: out of
        /// range, a seat twice in a round, a winner not at the table. A table read again replaces the earlier line.
        /// </summary>
        public bool ReadLine(string[] parts)
        {
            if (parts == null || parts.Length < 6) return false;
            static bool Int(string s, out int n) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
            if (!Int(parts[0], out var round) || !Int(parts[1], out var table) || !Int(parts[2], out var a) || !Int(parts[3], out var b)
                || !Int(parts[4], out var winner)) return false;
            if (round < 0 || round >= Rounds || table < 0 || table >= Seats / 2 || a < 0 || a >= Seats || b < 0 || b >= Seats || a == b) return false;
            if (winner != -1 && winner != a && winner != b) return false;
            _tables.RemoveAll(t => t.Round == round && t.Table == table);
            if (_tables.Any(t => t.Round == round && (t.Has(a) || t.Has(b)))) return false;
            _tables.Add(new SwissTable { Round = round, Table = table, A = a, B = b, Winner = winner, Played = winner >= 0 && parts[5] == "1" });
            _tables.Sort((x, y) => x.Round != y.Round ? x.Round.CompareTo(y.Round) : x.Table.CompareTo(y.Table));
            return true;
        }

        /// <summary>
        /// After a load: a round that isn't whole (not every seat at a table), or one past an undecided round, is dropped with every
        /// later round (it is paired again from the same seed, so nothing re-rolls). A rematch read from a hand-edited save is kept.
        /// </summary>
        internal void Repair()
        {
            for (int r = 0; r < Rounds; r++)
            {
                var tables = TablesIn(r).ToList();
                if (tables.Count == 0)
                {
                    _tables.RemoveAll(t => t.Round > r);
                    return;
                }
                bool whole = tables.Count == Seats / 2 && tables.SelectMany(t => new[] { t.A, t.B }).Distinct().Count() == Seats;
                bool earlierOpen = Enumerable.Range(0, r).Any(e => TablesIn(e).Any(t => !t.Decided));
                if (tables.Count > 0 && (!whole || earlierOpen))
                {
                    _tables.RemoveAll(t => t.Round >= r);
                    return;
                }
            }
        }
    }
}
