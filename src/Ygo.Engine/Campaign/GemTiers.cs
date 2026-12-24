using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>A printing's gem tier (JAK-160, docs/dev/RARITY-HUNT-SPEC-2026-12-24.md): how long its gem roll's odds are.</summary>
    public enum GemTier { A = 0, B = 1, C = 2 }

    /// <summary>
    /// The gem roll's tiers (RARITY-PRICING-2026-12-24 section 3, Shape A): a printing (a card at a rarity) is tier A, B or C by
    /// its DP per pull, the pack price over the copies of it at that rarity a pack gives on average, in the booster that gives
    /// it cheapest (every booster with a date, whatever the shop's era, so a card never changes tier as the years go by).
    /// Under 250,000 DP is A (a gem roll of 1 in 20, sure by try 30), under 2,000,000 B (1 in 40, sure by 65), anything
    /// else C (1 in 65, sure by 100), and so is a printing in no booster. The table is exported by the harness
    /// (<c>--gem-tiers --write</c>) into campaign/gem-tiers.txt and read at start (<see cref="Use"/>), like the renumbers; a
    /// printing the file doesn't list is C.
    /// </summary>
    public sealed class GemTiers
    {
        public const string FileName = "gem-tiers.txt";

        /// <summary>DP per pull below which a printing is tier A, and below which it is B (C from there up, or in no booster).</summary>
        public const double AUnder = 250_000, BUnder = 2_000_000;

        public static readonly GemTiers Empty = new GemTiers(new Dictionary<(uint, Rarity), GemTier>());

        private static volatile GemTiers _current = Empty;

        /// <summary>The table the desk uses (the app and the harness set it once at start); <see cref="Empty"/> (every printing C) until then.</summary>
        public static GemTiers Current => _current;

        /// <summary>Makes <paramref name="table"/> the one the desk uses (null: <see cref="Empty"/>).</summary>
        public static void Use(GemTiers? table) => _current = table ?? Empty;

        private readonly Dictionary<(uint code, Rarity rarity), GemTier> _tiers;

        private GemTiers(Dictionary<(uint, Rarity), GemTier> tiers) => _tiers = tiers;

        /// <summary>Printings the table lists (A and B; everything else is C).</summary>
        public int Count => _tiers.Count;

        /// <summary>A printing's tier: the table's, else C.</summary>
        public GemTier Of(uint code, Rarity rarity) => _tiers.TryGetValue((code, rarity), out var t) ? t : GemTier.C;

        /// <summary>The listed printings (A and B), for checks.</summary>
        public IReadOnlyDictionary<(uint code, Rarity rarity), GemTier> Listed => _tiers;

        /// <summary>A tier from a DP per pull (<see cref="double.PositiveInfinity"/>: in no booster, C).</summary>
        public static GemTier ForDpPerPull(double dpPerPull) => dpPerPull < AUnder ? GemTier.A : dpPerPull < BUnder ? GemTier.B : GemTier.C;

        /// <summary>The gem roll's odds (a 10 one try in <c>oneIn</c>) and the notebook's sure try for a tier.</summary>
        public static (int oneIn, int sureBy) Odds(GemTier tier) => tier switch
        {
            GemTier.A => (20, 30),
            GemTier.B => (40, 65),
            _ => (65, 100),
        };

        /// <summary>
        /// Every printing's DP per pull in <paramref name="catalog"/>: for each card (its pool code) at each rarity, the least of
        /// pack price / copies a pack gives (<see cref="PackOdds.ForCard"/>) over every booster with a date. A printing no booster
        /// gives isn't in the result (it is C).
        /// </summary>
        public static Dictionary<(uint code, Rarity rarity), double> DpPerPull(PackCatalog catalog)
        {
            var best = new Dictionary<(uint, Rarity), double>();
            foreach (var set in catalog.Sets)
            {
                if (set.Info.Date.Length < 4 || set.Price <= 0) continue;
                foreach (var code in set.Pool.Values.SelectMany(p => p).Distinct())
                    foreach (var o in PackOdds.ForCard(set, code))
                    {
                        if (o.PerPack <= 0) continue;
                        double dp = set.Price / o.PerPack;
                        var key = (code, o.Rarity);
                        if (!best.TryGetValue(key, out var was) || dp < was) best[key] = dp;
                    }
            }
            return best;
        }

        /// <summary>The table's file text from <see cref="DpPerPull"/>: a header, then "code rarity tier dp-per-pull" for every A and B printing.</summary>
        public static string Format(IReadOnlyDictionary<(uint code, Rarity rarity), double> dpPerPull)
        {
            var sb = new StringBuilder();
            sb.Append("# Gem tiers (JAK-160, docs/dev/RARITY-HUNT-SPEC-2026-12-24.md): the Grading Desk's gem roll for a copy that has\n");
            sb.Append("# slabbed a 9, by its printing's DP per pull (pack price over the copies a pack gives on average, in the booster\n");
            sb.Append("# that gives it cheapest, any era).\n");
            sb.Append($"#   A: under {AUnder:0} DP, a 10 one try in {Odds(GemTier.A).oneIn}, sure by try {Odds(GemTier.A).sureBy}\n");
            sb.Append($"#   B: under {BUnder:0} DP, one in {Odds(GemTier.B).oneIn}, sure by try {Odds(GemTier.B).sureBy}\n");
            sb.Append($"#   C: {BUnder:0} DP and up, or in no booster: one in {Odds(GemTier.C).oneIn}, sure by try {Odds(GemTier.C).sureBy}\n");
            sb.Append("# Written by the harness (`--gem-tiers --write`); `--gem-tiers` checks it against the card data. A printing not\n");
            sb.Append("# listed is C. Format: <card code> <rarity> <A|B> <DP per pull, whole DP>.\n");
            foreach (var p in dpPerPull.Where(p => ForDpPerPull(p.Value) != GemTier.C).OrderBy(p => p.Key.code).ThenBy(p => p.Key.rarity))
                sb.Append($"{p.Key.code} {p.Key.rarity} {ForDpPerPull(p.Value)} {Math.Round(p.Value).ToString("0", CultureInfo.InvariantCulture)}\n");
            return sb.ToString();
        }

        /// <summary>The table at <paramref name="path"/>; <see cref="Empty"/> when the file is missing or can't be read.</summary>
        public static GemTiers Load(string path)
        {
            try { return File.Exists(path) ? Parse(File.ReadAllText(path)) : Empty; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { return Empty; }
        }

        /// <summary>
        /// Reads the table: "code rarity tier [dp]" per line, "#" starts a comment. A malformed line, an unknown rarity or tier,
        /// and a second line for a printing already listed (the first stands) are skipped. A "C" line is allowed (it changes nothing).
        /// </summary>
        public static GemTiers Parse(string text)
        {
            var tiers = new Dictionary<(uint, Rarity), GemTier>();
            foreach (var line0 in (text ?? "").Split('\n'))
            {
                var line = line0;
                var hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                var f = line.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 3 || !uint.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code) || code == 0
                    || !Enum.TryParse<Rarity>(f[1], false, out var rarity) || !Enum.IsDefined(typeof(Rarity), rarity)
                    || !(f[2] == "A" || f[2] == "B" || f[2] == "C")) continue;
                var key = (code, rarity);
                if (tiers.ContainsKey(key)) continue;
                tiers[key] = f[2] == "A" ? GemTier.A : f[2] == "B" ? GemTier.B : GemTier.C;
            }
            // A "C" line only claims its printing (a later line for it is skipped); C is the default anyway.
            return new GemTiers(tiers.Where(p => p.Value != GemTier.C).ToDictionary(p => p.Key, p => p.Value));
        }
    }
}
