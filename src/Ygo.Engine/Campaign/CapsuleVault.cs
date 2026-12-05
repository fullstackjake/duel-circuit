using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>One card of an opened pack, as the vault stores it (a base passcode and its rarity).</summary>
    public sealed class VaultPull { public uint Code; public Rarity Rarity; }

    /// <summary>One opened pack: its set code and its 9 pulls in opening order.</summary>
    public sealed class VaultPack { public string Set = ""; public List<VaultPull> Pulls = new List<VaultPull>(); }

    /// <summary>
    /// One pool of a capsule box's vault (CAPSULE-BUILD-SPEC 3.2): the packs as opened, their sealed build (a player's par
    /// and a CPU seat) and, once rated, what the fit measured.
    /// </summary>
    public sealed class VaultPool
    {
        public int Index;
        public List<VaultPack> Packs = new List<VaultPack>();
        public Deck Deck = new Deck();            // its sealed build, Name "capsule:<box>:<index>"
        public bool Rated;                        // an elo line was read
        public double Elo, Se, HalfA, HalfB, FirstPct, SecondPct, Turns;
        public int Games;
        public bool Disabled;                     // failed a loader check; never offered, never seated

        /// <summary>The pool's lines as read, kept for a disabled pool so a rewrite loses none of them (null: written from the fields).</summary>
        internal List<string>? Raw;

        /// <summary>Every pull's code, in opening order (108 for 12 packs).</summary>
        public IEnumerable<uint> Cards => Packs.SelectMany(p => p.Pulls).Select(p => p.Code);

        /// <summary>For TossCall: Slug = Deck.Name, Elo, Turns, FirstPct, SecondPct.</summary>
        public RatedDeck AsRated => new RatedDeck { Slug = Deck.Name, Elo = Elo, Turns = Turns, FirstPct = FirstPct, SecondPct = SecondPct };
    }

    /// <summary>
    /// A capsule box's vault file, campaign/capsule-vault/&lt;box&gt;.txt (CAPSULE-BUILD-SPEC 3.2, CAPSULE-LEVEL section 3): the
    /// box line, the made and rated stamps, and per pool its packs, its deck and its elo line. Loaded like the Ladder's file:
    /// a bad line or pool is named in <see cref="Problems"/> and the pool is disabled, never repaired; the loader never throws.
    /// </summary>
    public sealed class CapsuleVault
    {
        /// <summary>The comment <see cref="Write"/> starts every vault with.</summary>
        public const string Header =
            "# Gus's Time Capsule vault, one box (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.2). Written by the harness:\n"
            + "# `--capsule-vault <box> --write` makes the packs and decks, `--capsule-rate <box> --write` adds the elo lines.\n"
            + "# Never edit a pack or deck line by hand: the loader disables a pool whose deck isn't drawn from its packs, and an\n"
            + "# elo line belongs to the exact deck line it was measured with. Ids are base passcodes; rarities are Rarity names.\n"
            + "#   box: <id> | <years> | <SET>:<packs>,...\n"
            + "#   made: <yyyy-mm-dd> seed <n> builder <sealed version> pools <n> rejected <n>\n"
            + "#   rated: <yyyy-mm-dd> <duels> duels skilled seed <n> fit <fit> core <version> scripts <CardScripts commit>\n"
            + "#   pack <pool>.<n>: <SET> <id>@<rarity> ...                 one opened pack, 9 pulls in opening order\n"
            + "#   deck <pool>: <id>x<copies> ... | <id>x<copies> ...       its sealed build: Main | Extra\n"
            + "#   elo <pool>: <elo> se <se> halves <a>/<b> first <w%> second <w%> turns <avg> games <n>\n";

        public string Box = "", Years = "", Made = "", RatedStamp = "";   // RatedStamp: the text after "rated: ", "" unrated
        public List<(string set, int packs)> Mix = new List<(string, int)>();
        private readonly List<VaultPool> _pools = new List<VaultPool>();
        public IReadOnlyList<VaultPool> Pools => _pools;
        public List<string> Problems { get; } = new List<string>();
        public const int MinPools = 40;                                   // fewer enabled, rated pools: the box is shut (guess)

        /// <summary>The pools a capsule may use: enabled and rated.</summary>
        private IEnumerable<VaultPool> Usable => _pools.Where(p => !p.Disabled && p.Rated);

        /// <summary>A box line, the rated stamp and at least <see cref="MinPools"/> usable pools.</summary>
        public bool Playable => Box.Length > 0 && RatedStamp.Length > 0 && Usable.Count() >= MinPools;
        /// <summary><see cref="RatedDecks.SecondEdge"/> over the usable pools.</summary>
        public double SecondEdge => RatedDecks.SecondEdge(Usable.Select(p => p.AsRated));
        public double MinElo => Usable.Select(p => p.Elo).DefaultIfEmpty(0).Min();
        public double MaxElo => Usable.Select(p => p.Elo).DefaultIfEmpty(0).Max();

        /// <summary>Adds a pool (the generator and the fixture build a vault this way); <see cref="Write"/> orders pools by index.</summary>
        public void Add(VaultPool pool) => _pools.Add(pool);

        // Digits are [0-9] only (\d would take other scripts' digits); numbers are read with TryParse, invariant culture.
        private const string Num = "(-?[0-9]+(?:\\.[0-9]+)?)";
        private static readonly Regex PackLine = new Regex(@"^pack ([0-9]+)\.([0-9]+):\s*(.*)$");
        private static readonly Regex DeckLine = new Regex(@"^deck ([0-9]+):\s*(.*)$");
        private static readonly Regex EloLine = new Regex(
            $"^elo ([0-9]+): {Num} se {Num} halves {Num}/{Num} first {Num} second {Num} turns {Num} games (-?[0-9]+)$");
        private static readonly Regex PoolOf = new Regex(@"^(?:pack|deck|elo) ([0-9]+)(?![0-9])");
        /// <summary>The most packs one set of a box's mix may give (more is an unreadable box line).</summary>
        private const int MaxPacksPerSet = 60;

        private static bool Int(string s, out int n) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
        private static bool Dbl(string s, out double d) =>
            double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>
        /// Every box line of campaign/capsules.txt in file order: its id, years and pack mix (the first three "|" fields; the rest is
        /// T4's). A line it can't read is skipped.
        /// </summary>
        public static List<(string id, string years, List<(string set, int packs)> mix)> Boxes(string capsulesText)
        {
            var list = new List<(string, string, List<(string, int)>)>();
            try
            {
                foreach (var raw in (capsulesText ?? "").Split('\n'))
                {
                    var line = raw.Trim();
                    if (!line.StartsWith("box:", StringComparison.Ordinal)) continue;
                    if (ParseBox(line.Substring(4)) is var box && box.HasValue) list.Add(box.Value);
                }
            }
            catch (Exception)
            {
                // Never throws: what was read so far stands.
            }
            return list;
        }

        /// <summary>A box line's value ("c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ..."): null when the first three fields don't read.</summary>
        private static (string id, string years, List<(string set, int packs)> mix)? ParseBox(string value)
        {
            var fields = value.Split('|').Select(f => f.Trim()).ToArray();
            if (fields.Length < 3) return null;
            var id = fields[0];
            var years = fields[1];
            if (id.Length == 0 || id.Any(char.IsWhiteSpace) || years.Length == 0 || fields[2].Length == 0) return null;
            var mix = new List<(string, int)>();
            foreach (var part in fields[2].Split(','))
            {
                var kv = part.Trim().Split(':');
                if (kv.Length != 2 || kv[0].Trim().Length == 0 || kv[0].Trim().Any(char.IsWhiteSpace)
                    || !int.TryParse(kv[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n <= 0 || n > MaxPacksPerSet) return null;
                mix.Add((kv[0].Trim(), n));
            }
            return (id, years, mix);
        }

        /// <summary>Reads a vault file; a missing file gives an empty vault with one Problem.</summary>
        public static CapsuleVault Load(string path, Func<uint, bool>? cardExists = null)
        {
            string text;
            try
            {
                if (!File.Exists(path)) return Missing(path);
                text = File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                var v = new CapsuleVault();
                v.Problems.Add($"{path}: can't read it ({e.Message})");
                return v;
            }
            return Parse(text, cardExists);
        }

        private static CapsuleVault Missing(string path)
        {
            var v = new CapsuleVault();
            v.Problems.Add($"no vault file at {path}");
            return v;
        }

        /// <summary>Reads a vault's text (see <see cref="Header"/> for the lines). Never throws; every check is in the class summary and spec 3.2.</summary>
        public static CapsuleVault Parse(string text, Func<uint, bool>? cardExists = null)
        {
            var v = new CapsuleVault();
            try
            {
                var pools = new SortedDictionary<int, VaultPool>();
                var packIndex = new Dictionary<int, SortedDictionary<int, VaultPack>>();
                var hasDeck = new HashSet<int>();
                var bad = new Dictionary<int, List<string>>();
                bool sawBox = false, sawElo = false;
                VaultPool Pool(int i)
                {
                    if (!pools.TryGetValue(i, out var p)) pools[i] = p = new VaultPool { Index = i, Raw = new List<string>() };
                    return p;
                }
                void Bad(int pool, string why)
                {
                    if (!bad.TryGetValue(pool, out var l)) bad[pool] = l = new List<string>();
                    l.Add(why);
                }

                var lines = (text ?? "").Split('\n');
                for (int n = 0; n < lines.Length; n++)
                {
                    var line = lines[n].TrimEnd('\r').Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int lineNo = n + 1;
                    // A pool's line (pack/deck/elo N) is kept as read from the start, so a line that fails or throws below still
                    // disables its pool and survives a rewrite.
                    int? linePool = null;
                    var po = PoolOf.Match(line);
                    if (po.Success && int.TryParse(po.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var lp))
                    {
                        linePool = lp;
                        Pool(lp).Raw!.Add(line);
                    }
                    try
                    {
                        if (line.StartsWith("box:", StringComparison.Ordinal))
                        {
                            var box = ParseBox(line.Substring(4));
                            if (box == null) { v.Problems.Add($"line {lineNo}: can't read the box line \"{line}\""); continue; }
                            if (sawBox) { v.Problems.Add($"line {lineNo}: a second box line (ignored)"); continue; }
                            sawBox = true;
                            (v.Box, v.Years, v.Mix) = box.Value;
                            continue;
                        }
                        if (line.StartsWith("made:", StringComparison.Ordinal)) { v.Made = line.Substring(5).Trim(); continue; }
                        if (line.StartsWith("rated:", StringComparison.Ordinal)) { v.RatedStamp = line.Substring(6).Trim(); continue; }

                        var pm = PackLine.Match(line);
                        if (linePool is int pi && pm.Success && Int(pm.Groups[2].Value, out var ki))
                        {
                            var tokens = pm.Groups[3].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            var pack = new VaultPack { Set = tokens.Length > 0 ? tokens[0] : "" };
                            bool readable = tokens.Length > 0 && !tokens[0].Contains("@");
                            for (int t = 1; t < tokens.Length && readable; t++)
                            {
                                var at = tokens[t].Split('@');
                                if (at.Length == 2 && uint.TryParse(at[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code) && RarityOf(at[1]) is Rarity r)
                                    pack.Pulls.Add(new VaultPull { Code = code, Rarity = r });
                                else readable = false;
                            }
                            if (!readable) { Bad(pi, $"line {lineNo}: can't read pack {pi}.{ki}"); continue; }
                            if (!packIndex.TryGetValue(pi, out var packs)) packIndex[pi] = packs = new SortedDictionary<int, VaultPack>();
                            if (packs.ContainsKey(ki)) { Bad(pi, $"line {lineNo}: pack {pi}.{ki} given twice (the later line dropped)"); continue; }
                            packs[ki] = pack;
                            continue;
                        }

                        var dm = DeckLine.Match(line);
                        if (linePool is int di && dm.Success)
                        {
                            var pool = Pool(di);
                            if (hasDeck.Contains(di)) { Bad(di, $"line {lineNo}: a second deck line for pool {di} (dropped)"); continue; }
                            var halves = dm.Groups[2].Value.Split('|');
                            var deck = new Deck { Campaign = true };
                            bool readable = halves.Length == 2 && ReadCards(halves[0], deck.Main) && ReadCards(halves[1], deck.Extra);
                            if (!readable) { Bad(di, $"line {lineNo}: can't read the deck line of pool {di}"); continue; }
                            hasDeck.Add(di);
                            pool.Deck = deck;
                            continue;
                        }

                        var em = EloLine.Match(line);
                        if (linePool is int ei && em.Success)
                        {
                            sawElo = true;
                            var pool = Pool(ei);
                            if (pool.Rated) { Bad(ei, $"line {lineNo}: a second elo line for pool {ei} (dropped)"); continue; }
                            // Read into locals; the pool takes them only when every number reads (no half-read pool).
                            var d = new double[9];
                            bool ok = true;
                            for (int g = 2; g <= 8; g++) ok &= Dbl(em.Groups[g].Value, out d[g]);
                            ok &= Int(em.Groups[9].Value, out var games);
                            if (!ok) { Bad(ei, $"line {lineNo}: can't read the elo line of pool {ei}"); continue; }
                            pool.Rated = true;
                            pool.Elo = d[2]; pool.Se = d[3]; pool.HalfA = d[4]; pool.HalfB = d[5];
                            pool.FirstPct = d[6]; pool.SecondPct = d[7]; pool.Turns = d[8];
                            pool.Games = games;
                            continue;
                        }

                        // A pool's line that doesn't read disables that pool; any other line is only named.
                        if (linePool is int bi) Bad(bi, $"line {lineNo}: can't read \"{Short(line)}\"");
                        else v.Problems.Add($"line {lineNo}: can't read \"{Short(line)}\"");
                    }
                    catch (Exception e)
                    {
                        // Never throws: a line that breaks the reader is named, and disables its pool when it names one.
                        if (linePool is int xi) Bad(xi, $"line {lineNo}: can't read \"{Short(line)}\" ({e.GetType().Name})");
                        else v.Problems.Add($"line {lineNo}: can't read \"{Short(line)}\" ({e.GetType().Name})");
                    }
                }

                if (!sawBox) v.Problems.Add("no box line: the vault has no box and no pack mix");
                if (sawElo && v.RatedStamp.Length == 0) v.Problems.Add("elo lines but no rated: line: the vault is not playable");
                foreach (var pool in pools.Values)
                {
                    int i = pool.Index;
                    try
                    {
                        Check(pool);
                    }
                    catch (Exception e)
                    {
                        Bad(i, $"can't be checked ({e.GetType().Name})");
                    }
                    if (bad.TryGetValue(i, out var why))
                    {
                        pool.Disabled = true;
                        foreach (var w in why) v.Problems.Add($"pool {i}: {w} (pool disabled)");
                    }
                    else pool.Raw = null;
                    v._pools.Add(pool);
                }
                return v;

                // The pool-level loader rules (spec 3.2), each a Bad line.
                void Check(VaultPool pool)
                {
                    int i = pool.Index;
                    pool.Packs = packIndex.TryGetValue(i, out var packs) ? packs.Values.ToList() : new List<VaultPack>();
                    pool.Deck.Name = $"capsule:{v.Box}:{i}";
                    if (!hasDeck.Contains(i))
                    {
                        if (pool.Rated) Bad(i, "an elo line with no deck line");
                        if (pool.Packs.Count > 0) Bad(i, "pack lines with no deck line");
                    }
                    else
                    {
                        // Copies are counted per card id as given: packs never hold alternate art (Packs.cs, PackCatalog) and vault ids are base passcodes.
                        var pulled = pool.Cards.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
                        foreach (var g in pool.Deck.Main.Concat(pool.Deck.Extra).GroupBy(c => c))
                        {
                            int got = pulled.TryGetValue(g.Key, out var p) ? p : 0;
                            if (g.Count() > got) Bad(i, $"the deck plays {g.Count()} of {g.Key}, the packs hold {got} (not drawn from its packs)");
                            else if (g.Count() > Collection.DeckCopies) Bad(i, $"the deck plays {g.Count()} of {g.Key} (over {Collection.DeckCopies})");
                        }
                        if (pool.Deck.Main.Count < DeckRules.MainMin || pool.Deck.Main.Count > DeckRules.MainMax)
                            Bad(i, $"Main Deck {pool.Deck.Main.Count} (needs {DeckRules.MainMin}-{DeckRules.MainMax})");
                        if (pool.Deck.Extra.Count > DeckRules.ExtraMax) Bad(i, $"Extra Deck {pool.Deck.Extra.Count} (over {DeckRules.ExtraMax})");
                    }
                    for (int k = 0; k < pool.Packs.Count; k++)
                        if (pool.Packs[k].Pulls.Count != PackCatalog.PackSize) Bad(i, $"pack {i}.{k} has {pool.Packs[k].Pulls.Count} pulls (needs {PackCatalog.PackSize})");
                    if (sawBox)
                    {
                        var indexes = packs?.Keys.ToList() ?? new List<int>();
                        var sets = pool.Packs.Select(p => p.Set).ToList();
                        if (!MatchesMix(sets, v.Mix) || !indexes.SequenceEqual(Enumerable.Range(0, indexes.Count)))
                            Bad(i, $"packs {string.Join(",", sets)} don't match the box's mix {string.Join(",", v.Mix.Select(m => $"{m.set}:{m.packs}"))}");
                    }
                    if (cardExists != null)
                    {
                        var unknown = pool.Cards.Concat(pool.Deck.Main).Concat(pool.Deck.Extra).Distinct().Where(c => !cardExists(c)).OrderBy(c => c).ToList();
                        if (unknown.Count > 0) Bad(i, $"unknown card id {string.Join(", ", unknown)}");
                    }
                    if (v.RatedStamp.Length > 0 && !pool.Rated && hasDeck.Contains(i)) Bad(i, "no elo line in a rated vault");
                }
            }
            catch (Exception e)
            {
                // Never throws: anything left escaping is one Problem, and the vault is what was read so far.
                v.Problems.Add($"the vault can't be read past this point ({e.GetType().Name})");
                return v;
            }
        }

        /// <summary>Whether a pool's pack sets are the mix's, in order (counted, never expanded).</summary>
        private static bool MatchesMix(List<string> sets, List<(string set, int packs)> mix)
        {
            int at = 0;
            foreach (var (set, packs) in mix)
                for (int k = 0; k < packs; k++, at++)
                    if (at >= sets.Count || sets[at] != set) return false;
            return at == sets.Count;
        }

        /// <summary>The vault's text: LF only; Parse(Write()) gives the same vault, and the same vault the same bytes.</summary>
        public string Write()
        {
            var sb = new StringBuilder();
            sb.Append(Header);
            sb.Append("box: ").Append(Box).Append(" | ").Append(Years).Append(" | ")
              .Append(string.Join(",", Mix.Select(m => m.set + ":" + m.packs.ToString(CultureInfo.InvariantCulture)))).Append('\n');
            if (Made.Length > 0) sb.Append("made: ").Append(Made).Append('\n');
            if (RatedStamp.Length > 0) sb.Append("rated: ").Append(RatedStamp).Append('\n');
            foreach (var pool in _pools.OrderBy(p => p.Index))
            {
                if (pool.Disabled && pool.Raw != null && pool.Raw.Count > 0)
                {
                    foreach (var line in pool.Raw) sb.Append(line).Append('\n');
                    continue;
                }
                int i = pool.Index;
                for (int k = 0; k < pool.Packs.Count; k++)
                {
                    sb.Append("pack ").Append(I(i)).Append('.').Append(I(k)).Append(": ").Append(pool.Packs[k].Set);
                    foreach (var pull in pool.Packs[k].Pulls) sb.Append(' ').Append(pull.Code.ToString(CultureInfo.InvariantCulture)).Append('@').Append(pull.Rarity.ToString());
                    sb.Append('\n');
                }
                sb.Append("deck ").Append(I(i)).Append(": ").Append(Cards(pool.Deck.Main));
                var extra = Cards(pool.Deck.Extra);
                sb.Append(extra.Length > 0 ? " | " + extra : " |").Append('\n');
                if (pool.Rated)
                    sb.Append("elo ").Append(I(i)).Append(": ").Append(W(pool.Elo)).Append(" se ").Append(W(pool.Se))
                      .Append(" halves ").Append(W(pool.HalfA)).Append('/').Append(W(pool.HalfB))
                      .Append(" first ").Append(W(pool.FirstPct)).Append(" second ").Append(W(pool.SecondPct))
                      .Append(" turns ").Append(Finite(pool.Turns).ToString("0.0", CultureInfo.InvariantCulture))
                      .Append(" games ").Append(I(pool.Games)).Append('\n');
            }
            return sb.ToString();
        }

        private static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
        /// <summary>A whole number, NaN and Infinity written as 0 (the reader takes neither).</summary>
        private static string W(double d) => Math.Round(Finite(d), MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
        private static double Finite(double d) => double.IsNaN(d) || double.IsInfinity(d) ? 0 : d;

        /// <summary>A deck section as "<id>x<copies>" in id order.</summary>
        private static string Cards(List<uint> section) =>
            string.Join(" ", section.GroupBy(c => c).OrderBy(g => g.Key).Select(g => g.Key.ToString(CultureInfo.InvariantCulture) + "x" + g.Count().ToString(CultureInfo.InvariantCulture)));

        /// <summary>Reads "<id>x<copies> ..." into a section; false on a token it can't read.</summary>
        private static bool ReadCards(string text, List<uint> into)
        {
            foreach (var token in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split('x');
                if (parts.Length != 2 || !uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                    || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n <= 0 || n > 60) return false;
                for (int k = 0; k < n; k++) into.Add(code);
            }
            return true;
        }

        /// <summary>A rarity by its name ("SuperRare"); null for anything else (numbers included).</summary>
        private static Rarity? RarityOf(string name) =>
            name.Length > 0 && char.IsLetter(name[0]) && Enum.TryParse<Rarity>(name, ignoreCase: false, out var r) && Enum.IsDefined(typeof(Rarity), r) ? r : (Rarity?)null;

        private static string Short(string line) => line.Length <= 60 ? line : line.Substring(0, 57) + "...";
    }
}
