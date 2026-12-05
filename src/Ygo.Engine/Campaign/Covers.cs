using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>A cover's tier: the default (always owned), earned by a stamp or a spread, or premium (bought post-game).</summary>
    public enum CoverTier { Default, Earned, Premium }

    /// <summary>
    /// One Album cover (campaign/covers.txt; JAK-41, ALBUM-NEXT-DESIGN 2.3, ALBUM-NEXT-ART 1.4-1.5): its id, the name in the
    /// drawer, the art's <see cref="Look"/> row (drawn in code by the Unity side's CoverView: no pictures), what earns it
    /// (<see cref="Unlock"/>: a stamp id, or "spread:&lt;id&gt;" for a themed spread, JAK-44; "" for the default and premium),
    /// the drawer's line, and a premium cover's price.
    /// </summary>
    public sealed class Cover
    {
        public string Id = "", Name = "", Look = "", Unlock = "", Drawer = "";
        public CoverTier Tier;
        /// <summary>DP, premium only (0 otherwise).</summary>
        public int Price;
        /// <summary>
        /// Premium only: the capsule level that must be open before it is listed or sold (covers.txt's optional
        /// "needs: capsule-level &lt;n&gt;"; Gus's Time Capsule, CAPSULE-BUILD-SPEC 3.4 "The cover"); 0: no such need.
        /// </summary>
        public int NeedsCapsuleLevel;
    }

    /// <summary>
    /// The covers (campaign/covers.txt, in blocks like story.txt: "cover: &lt;id&gt;" starts one, then "name:", "tier:", "look:",
    /// "unlock:", "price:", "drawer:"; unknown keys are ignored, "#" starts a comment). <see cref="Problems"/> says what's wrong
    /// with the file (`--album-test` fails on any): an unknown <c>look:</c> word, a duplicate id (the first one is kept), a tier
    /// that isn't default/earned/premium, a premium cover without a price, an earned one without an unlock, not exactly one
    /// default. A missing file gives the built-in default only, so <see cref="Default"/> is never null.
    /// </summary>
    public sealed class CoverCatalog
    {
        public const string FileName = "covers.txt";
        public const string DefaultId = "gus-old";
        /// <summary>The one word a <c>needs:</c> line takes, before its level: "needs: capsule-level 4".</summary>
        public const string NeedsCapsuleLevelWord = "capsule-level";

        private readonly List<Cover> _all;
        private readonly Dictionary<string, Cover> _byId;

        /// <summary>Every cover, in file order.</summary>
        public IReadOnlyList<Cover> All => _all;
        /// <summary>The default cover (tier default; "gus-old"): always owned, worn when nothing else is.</summary>
        public Cover Default { get; }
        /// <summary>What's wrong with the file (empty: nothing).</summary>
        public IReadOnlyList<string> Problems { get; }

        private CoverCatalog(List<Cover> all, List<string> problems)
        {
            _all = all;
            _byId = new Dictionary<string, Cover>(StringComparer.Ordinal);
            foreach (var c in all) if (!_byId.ContainsKey(c.Id)) _byId[c.Id] = c;
            var def = all.FirstOrDefault(c => c.Tier == CoverTier.Default);
            if (def == null)
            {
                def = BuiltInDefault();
                _all.Insert(0, def);
                _byId[def.Id] = def;
            }
            Default = def;
            Problems = problems;
        }

        /// <summary>Gus's Old Album as the art doc draws it, for a missing or broken file.</summary>
        private static Cover BuiltInDefault() => new Cover
        {
            Id = DefaultId, Name = "Gus's Old Album", Tier = CoverTier.Default, Drawer = "Worn brown leather. It was Gus's before the shop.",
            Look = "leather #3B2A1F | binding full | spine leather #2B2118 | thread #B8862B@0.35 | metal none | corners none | ornament rule | title blind | extras worn",
        };

        public static CoverCatalog Empty => new CoverCatalog(new List<Cover>(), new List<string>());

        public static CoverCatalog Load(string path) => File.Exists(path) ? Parse(File.ReadAllText(path)) : Empty;

        public Cover? Get(string id) => id != null && _byId.TryGetValue(id, out var c) ? c : null;

        /// <summary>Reads covers.txt's blocks (see the class summary).</summary>
        public static CoverCatalog Parse(string text)
        {
            var all = new List<Cover>();
            var problems = new List<string>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            Cover? current = null;
            bool keep = false;
            void Finish()
            {
                if (current == null || !keep) return;
                var c = current;
                if (c.Name.Length == 0) problems.Add($"{c.Id}: no name");
                if (c.Look.Length == 0) problems.Add($"{c.Id}: no look");
                problems.AddRange(CoverLooks.Problems(c.Look).Select(p => $"{c.Id}: {p}"));
                if (c.Tier == CoverTier.Premium && c.Price <= 0) problems.Add($"{c.Id}: a premium cover needs a price");
                if (c.Tier != CoverTier.Premium && c.Price != 0) problems.Add($"{c.Id}: only premium covers have a price");
                if (c.Tier == CoverTier.Earned && c.Unlock.Length == 0) problems.Add($"{c.Id}: an earned cover needs an unlock");
                if (c.Tier != CoverTier.Earned && c.Unlock.Length > 0) problems.Add($"{c.Id}: only earned covers have an unlock");
                if (c.Tier != CoverTier.Premium && c.NeedsCapsuleLevel > 0) problems.Add($"{c.Id}: only premium covers have a needs: line");
                all.Add(c);
            }
            int lineNo = 0;
            foreach (var raw in text.Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var colon = line.IndexOf(':');
                if (colon <= 0) { problems.Add($"line {lineNo}: not \"key: value\""); continue; }
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                if (key == "cover")
                {
                    Finish();
                    current = new Cover { Id = value, Tier = CoverTier.Earned };
                    keep = value.Length > 0 && value.All(ch => !char.IsWhiteSpace(ch)) && ids.Add(value);
                    if (value.Length == 0 || value.Any(char.IsWhiteSpace)) problems.Add($"line {lineNo}: a cover id is one word (\"{value}\")");
                    else if (!keep) problems.Add($"{value}: a duplicate id (the first one is kept)");
                    continue;
                }
                if (current == null) { problems.Add($"line {lineNo}: \"{key}:\" before any \"cover:\""); continue; }
                switch (key)
                {
                    case "name": current.Name = value; break;
                    case "look": current.Look = value; break;
                    case "drawer": current.Drawer = value; break;
                    case "unlock": current.Unlock = value == "-" ? "" : value; break;
                    case "tier":
                        if (value.Equals("default", StringComparison.OrdinalIgnoreCase)) current.Tier = CoverTier.Default;
                        else if (value.Equals("earned", StringComparison.OrdinalIgnoreCase)) current.Tier = CoverTier.Earned;
                        else if (value.Equals("premium", StringComparison.OrdinalIgnoreCase)) current.Tier = CoverTier.Premium;
                        else problems.Add($"{current.Id}: unknown tier \"{value}\"");
                        break;
                    case "price":
                        if (value == "-" || value.Length == 0) current.Price = 0;
                        else if (int.TryParse(value.Replace(",", ""), NumberStyles.None, CultureInfo.InvariantCulture, out var price)) current.Price = price;
                        else problems.Add($"{current.Id}: price \"{value}\" isn't a number");
                        break;
                    case "needs":
                    {
                        // "capsule-level <n>" (1-9): listed and sold only once that capsule level is open.
                        var w = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (w.Length == 2 && w[0].Equals(NeedsCapsuleLevelWord, StringComparison.OrdinalIgnoreCase)
                            && int.TryParse(w[1], NumberStyles.None, CultureInfo.InvariantCulture, out var level) && level >= 1 && level <= 9)
                            current.NeedsCapsuleLevel = level;
                        else problems.Add($"{current.Id}: needs \"{value}\" isn't \"{NeedsCapsuleLevelWord} <1-9>\"");
                        break;
                    }
                    // Unknown keys are the designers' own (ignored).
                }
            }
            Finish();
            int defaults = all.Count(c => c.Tier == CoverTier.Default);
            if (defaults != 1) problems.Add($"{defaults} default covers (exactly one is needed)");
            return new CoverCatalog(all, problems);
        }
    }

    /// <summary>
    /// The words a cover's <c>look:</c> row may use (ALBUM-NEXT-ART 1.4): "|"-separated parts, the first the board
    /// ("&lt;kind&gt; #hex"), then any of: binding full|quarter|half; spine [kind] #hex; thread #hex[@alpha]|none;
    /// metal none|brass|silver|gold|copper|gunmetal|holo [#hex]; corners none|cloth|cap|filigree|riveted [#hex]; ornament
    /// (one or two words); title blind|foil|plate|label [#hex]; bands n; edges paper|gilt|holo; endpaper plain #hex |
    /// marbled #a #b #c; extras (worn, ribbon #hex, zip, strap, bookplate). A colour can be "mat:&lt;id&gt;" (an era mat's).
    /// A new word here needs a painter on the Unity side (CoverLook.Parse, CoverView.Build).
    /// </summary>
    public static class CoverLooks
    {
        /// <summary>Board and spine materials. "acrylic" is Frosted Acrylic's (spec change 18).</summary>
        public static readonly IReadOnlyCollection<string> Kinds = new HashSet<string>
            { "cloth", "linen", "canvas", "leather", "pebble", "morocco", "board", "lacquer", "padded", "leaf", "acrylic", "marbled" };
        public static readonly IReadOnlyCollection<string> Bindings = new HashSet<string> { "full", "quarter", "half" };
        public static readonly IReadOnlyCollection<string> Metals = new HashSet<string> { "none", "brass", "silver", "gold", "copper", "gunmetal", "holo" };
        public static readonly IReadOnlyCollection<string> Corners = new HashSet<string> { "none", "cloth", "cap", "filigree", "riveted" };
        public static readonly IReadOnlyCollection<string> Ornaments = new HashSet<string>
            { "rule", "rule2", "frame", "lattice", "hexgauge", "ring", "rays", "stars", "cartouche", "quilt", "patch" };
        public static readonly IReadOnlyCollection<string> Titles = new HashSet<string> { "blind", "foil", "plate", "label" };
        public static readonly IReadOnlyCollection<string> Edges = new HashSet<string> { "paper", "gilt", "holo" };
        public static readonly IReadOnlyCollection<string> Extras = new HashSet<string> { "worn", "ribbon", "zip", "strap", "bookplate" };
        /// <summary>The part words after the board.</summary>
        public static readonly IReadOnlyCollection<string> Parts = new HashSet<string>
            { "binding", "spine", "thread", "metal", "corners", "ornament", "title", "bands", "edges", "endpaper", "extras" };

        /// <summary>"#RRGGBB" or "mat:&lt;id&gt;" (an era mat's colour).</summary>
        public static bool IsColour(string word) =>
            word.StartsWith("mat:", StringComparison.Ordinal) && word.Length > 4
            || word.Length == 7 && word[0] == '#' && word.Skip(1).All(Uri.IsHexDigit);

        private static bool IsThread(string word)
        {
            if (word == "none") return true;
            var at = word.IndexOf('@');
            if (at < 0) return IsColour(word);
            return IsColour(word.Substring(0, at)) && double.TryParse(word.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) && a >= 0 && a <= 1;
        }

        /// <summary>What's wrong with a look row (empty: nothing).</summary>
        public static List<string> Problems(string look)
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(look)) return problems;
            var parts = look.Split('|').Select(p => p.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)).ToList();
            var seen = new HashSet<string>();
            for (int i = 0; i < parts.Count; i++)
            {
                var w = parts[i];
                if (w.Length == 0) { problems.Add("an empty look part"); continue; }
                if (i == 0)
                {
                    if (!Kinds.Contains(w[0])) problems.Add($"unknown look word \"{w[0]}\" (the board's material)");
                    if (w.Length != 2 || !IsColour(w[1])) problems.Add($"the board is \"<kind> #hex\" (\"{string.Join(" ", w)}\")");
                    continue;
                }
                var part = w[0];
                var args = w.Skip(1).ToList();
                if (!Parts.Contains(part)) { problems.Add($"unknown look word \"{part}\""); continue; }
                if (!seen.Add(part)) problems.Add($"\"{part}\" twice");
                void Bad(string why) => problems.Add($"{part}: {why} (\"{string.Join(" ", w)}\")");
                void OneOf(IReadOnlyCollection<string> words, bool hexAfter)
                {
                    if (args.Count == 0 || !words.Contains(args[0])) { Bad($"unknown look word \"{(args.Count > 0 ? args[0] : "")}\""); return; }
                    if (args.Count > (hexAfter ? 2 : 1) || args.Count == 2 && !IsColour(args[1])) Bad("too many words");
                }
                switch (part)
                {
                    case "binding": OneOf(Bindings, false); break;
                    case "metal": OneOf(Metals, true); break;
                    case "corners": OneOf(Corners, true); break;
                    case "title": OneOf(Titles, true); break;
                    case "edges": OneOf(Edges, false); break;
                    case "spine":
                        if (args.Count == 1 ? !IsColour(args[0]) : args.Count != 2 || !Kinds.Contains(args[0]) || !IsColour(args[1])) Bad("\"spine [kind] #hex\"");
                        break;
                    case "thread":
                        if (args.Count != 1 || !IsThread(args[0])) Bad("\"thread #hex[@alpha]\" or \"thread none\"");
                        break;
                    case "ornament":
                        if (args.Count < 1 || args.Count > 2) Bad("one or two words");
                        foreach (var a in args) if (!Ornaments.Contains(a)) Bad($"unknown look word \"{a}\"");
                        break;
                    case "bands":
                        if (args.Count != 1 || !int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 0 || n > 8) Bad("\"bands n\" (0-8)");
                        break;
                    case "endpaper":
                        if (!(args.Count == 2 && args[0] == "plain" && IsColour(args[1]) || args.Count == 4 && args[0] == "marbled" && args.Skip(1).All(IsColour)))
                            Bad("\"endpaper plain #hex\" or \"endpaper marbled #a #b #c\"");
                        break;
                    case "extras":
                        if (args.Count == 0) Bad("no extras");
                        for (int k = 0; k < args.Count; k++)
                        {
                            if (!Extras.Contains(args[k])) { Bad($"unknown look word \"{args[k]}\""); continue; }
                            if (args[k] == "ribbon")
                            {
                                if (k + 1 < args.Count && IsColour(args[k + 1])) k++;
                                else Bad("\"ribbon #hex\"");
                            }
                        }
                        break;
                }
            }
            return problems;
        }
    }

    /// <summary>
    /// The cover drawer's rules (JAK-41; copy of <see cref="Cosmetics.BuyMat"/>'s shape): the default is always owned, an
    /// earned cover once its stamp is recorded (<see cref="AlbumStamps"/>; a spread's cover with JAK-44), a premium cover once
    /// bought. Premium covers are listed and sold only once <see cref="Profile.LibraryOpen"/> (and a cover with a capsule-level need
    /// only once that level is open: <see cref="NeedsMet"/>), paid through
    /// <see cref="Profile.Spend"/> at <see cref="Ledger.AlbumCover"/>, never sold back or refunded. Wearing is free.
    /// Saved as optional "albumcover &lt;id&gt;" (bought) and "albumwear &lt;id&gt;" (worn; absent = the default) lines.
    /// </summary>
    public static class AlbumCovers
    {
        public const string Sink = Ledger.AlbumCover;
        public const string RefuseOwned = "You own it.";
        public const string RefuseNotListed = "That cover isn't in the drawer yet.";
        public const string RefuseNoCover = "There's no such cover.";
        public const string RefuseNotForSale = "That cover is earned, not sold.";
        public const string RefuseNotOwned = "You don't have that cover yet.";
        /// <summary>The silhouette's words if premium covers are ever shown before the Library opens (LINES 3.1; not used: they're hidden).</summary>
        public const string ForChampions = "Gus keeps a few covers for champions.";

        /// <summary>Whether you own a cover: the default always; an earned one once its unlock is met; a premium one once bought.</summary>
        public static bool Owns(Profile p, CoverCatalog cat, string id)
        {
            var c = cat.Get(id);
            if (c == null) return false;
            switch (c.Tier)
            {
                case CoverTier.Default: return true;
                case CoverTier.Premium: return p.CoversBought.Contains(c.Id);
                default: return Earned(p, c);
            }
        }

        /// <summary>
        /// An earned cover's unlock: its stamp recorded, a bookplate stamp or a themed spread's ("spread:&lt;id&gt;", recorded by
        /// <see cref="AlbumSpreads.Check"/> when that spread is finished; JAK-44).
        /// </summary>
        private static bool Earned(Profile p, Cover c) => c.Unlock.Length > 0 && p.Stamps.ContainsKey(c.Unlock);

        /// <summary>
        /// The drawer's covers, in file order: every one but the premium covers before the Library opens, and a premium cover with a
        /// <c>needs: capsule-level n</c> line before that capsule level is open (<see cref="CapsuleState.LevelOpen"/>), unless you own it
        /// (an owned cover always stays in the drawer, wearable).
        /// </summary>
        public static IReadOnlyList<Cover> Listed(Profile p, CoverCatalog cat) =>
            cat.All.Where(c => c.Tier != CoverTier.Premium || p.LibraryOpen && (NeedsMet(p, c) || p.CoversBought.Contains(c.Id))).ToList();

        /// <summary>A cover's <see cref="Cover.NeedsCapsuleLevel"/> is met (or it has none).</summary>
        public static bool NeedsMet(Profile p, Cover c) => c.NeedsCapsuleLevel <= 0 || p.Capsule.LevelOpen >= c.NeedsCapsuleLevel;

        /// <summary>Why a cover can't be bought now (null: it can): you own it, it isn't listed yet, it isn't sold, or "It costs N DP; you have M."</summary>
        public static string? CoverBlocked(Profile p, CoverCatalog cat, string id)
        {
            var c = cat.Get(id);
            if (c == null) return RefuseNoCover;
            if (Owns(p, cat, id)) return RefuseOwned;
            if (c.Tier != CoverTier.Premium) return RefuseNotForSale;
            if (!p.LibraryOpen || !NeedsMet(p, c)) return RefuseNotListed;
            if (p.Dp < c.Price) return $"It costs {c.Price.ToString("N0", CultureInfo.InvariantCulture)} DP; you have {p.Dp.ToString("N0", CultureInfo.InvariantCulture)}.";
            return null;
        }

        /// <summary>Buys a premium cover (<see cref="Profile.Spend"/> at <see cref="Ledger.AlbumCover"/>), owns it and wears it at once. False if it can't be bought (nothing moves).</summary>
        public static bool BuyCover(Profile p, CoverCatalog cat, string id)
        {
            var c = cat.Get(id);
            if (c == null || CoverBlocked(p, cat, id) != null || !p.Spend(Sink, c.Price)) return false;
            p.CoversBought.Add(c.Id);
            p.CoverWorn = c.Id;
            return true;
        }

        /// <summary>Wears a cover you own (free; the default writes no line). Null on success, else why not.</summary>
        public static string? WearCover(Profile p, CoverCatalog cat, string id)
        {
            var c = cat.Get(id);
            if (c == null) return RefuseNoCover;
            if (!Owns(p, cat, id)) return RefuseNotOwned;
            p.CoverWorn = c.Tier == CoverTier.Default ? "" : c.Id;
            return null;
        }

        /// <summary>The cover you wear: <see cref="Profile.CoverWorn"/> when you own it and the file has it, else the default.</summary>
        public static Cover Worn(Profile p, CoverCatalog cat) =>
            p.CoverWorn.Length > 0 && cat.Get(p.CoverWorn) is Cover c && Owns(p, cat, c.Id) ? c : cat.Default;
    }
}
