using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Ygo.Engine.Data;
using Ygo.Engine.Interactive;

namespace Ygo.Engine.Campaign
{
    /// <summary>A spread slot's rule word (campaign/spreads.txt; ALBUM-NEXT-DESIGN 2.5).</summary>
    public enum SpreadRuleKind { Card, Sig, Set, Rarity, Slab, Printed, Race, Type, Attr, Starter, Road }

    /// <summary>
    /// One rule of a slot: its word, its argument as written (card codes "89631139,46986414"; a character id; a set prefix;
    /// rarity terms "starfoil,mosaic"; a grade "10"; years "2002-2004"; a race, type or attribute word; a Road rank) and
    /// <see cref="Plus"/> for "rarity:ultra+" (that rarity's price rank or rarer) and "slab:9+" (or better).
    /// </summary>
    public sealed class SpreadRule
    {
        public SpreadRuleKind Kind;
        public string Arg = "";
        public bool Plus;
    }

    /// <summary>A pocket's rules (all must hold) and the rule in words, written with no name in it ("Any Ultra Rare Dragon, or rarer").</summary>
    public sealed class SpreadSlot
    {
        public List<SpreadRule> Rules = new();
        public string Text = "";
        /// <summary>
        /// A rule on its line didn't parse (an unknown word, a bad argument, an empty line): the slot never fills, so a bad file can't
        /// turn it into an any-card pocket. The catalog lists the problem.
        /// </summary>
        public bool Unreadable;
    }

    /// <summary>
    /// A themed spread (JAK-44; ALBUM-NEXT-DESIGN 2.4): its id, title, curator (a character id), the curator's note and done
    /// lines, the cover it pays ("" for none), whether it counts for the <c>spread-1</c> and <c>spreads-6</c> stamps, its
    /// <c>opens:</c> conditions as written, and its 8 to 12 slots in page order.
    /// </summary>
    public sealed class Spread
    {
        public string Id = "", Title = "", Curator = "", Note = "", Done = "", PaysCover = "";
        public bool Counts = true;
        /// <summary>"hidden: yes": absent from the shelf and its "more later" count until it opens.</summary>
        public bool Hidden;
        public List<string> Opens = new();
        public List<SpreadSlot> Slots = new();
    }

    /// <summary>
    /// campaign/spreads.txt (the format is the file's header; ALBUM-NEXT-DESIGN 2.5). A missing file is an empty catalog (the
    /// Spreads shelf hides). Every problem found is listed in <see cref="Problems"/>; a spread with a problem still loads as
    /// far as it reads (`--album-test` and `--campaign-test` fail on any problem).
    /// </summary>
    public sealed class SpreadCatalog
    {
        public const string FileName = "spreads.txt";
        public const int MinSlots = 8, MaxSlots = 12;

        private readonly List<Spread> _all;
        private readonly List<string> _problems;

        private SpreadCatalog(List<Spread> all, List<string> problems)
        {
            _all = all;
            _problems = problems;
        }

        public static SpreadCatalog Empty => new SpreadCatalog(new List<Spread>(), new List<string>());

        /// <summary>The spreads, in file order (the shelf's order).</summary>
        public IReadOnlyList<Spread> All => _all;

        /// <summary>What's wrong with the file: unknown words, slot counts outside 8-12, unknown covers, duplicate ids...</summary>
        public IReadOnlyList<string> Problems => _problems;

        /// <summary>
        /// Whether the file can be used: no problems. A catalog with problems is treated as empty by <see cref="AlbumSpreads.Check"/>,
        /// <see cref="AlbumSpreads.MarkOpen"/>, <see cref="AlbumSpreads.FinishedCount"/>, <see cref="AlbumSpreads.Waiting(Profile, SpreadCatalog)"/> and
        /// the stamp checks (the Spreads shelf hides, so nothing may finish, open or stamp out of sight).
        /// </summary>
        public bool Usable => _problems.Count == 0;

        public Spread? Get(string id) => _all.FirstOrDefault(s => s.Id == id);

        /// <summary>
        /// Reads the file; a missing file is <see cref="Empty"/>. A <c>pays: cover:&lt;id&gt;</c> is checked against covers.txt in
        /// the same folder when there is one.
        /// </summary>
        public static SpreadCatalog Load(string path)
        {
            if (!File.Exists(path)) return Empty;
            var coversPath = Path.Combine(Path.GetDirectoryName(path) ?? "", CoverCatalog.FileName);
            var covers = File.Exists(coversPath) ? CoverCatalog.Load(coversPath) : null;
            return Parse(File.ReadAllText(path), covers);
        }

        /// <summary>Parses spreads.txt's text; <paramref name="covers"/> (optional) checks each <c>pays:</c> cover exists, is earned and is unlocked by that spread.</summary>
        public static SpreadCatalog Parse(string text, CoverCatalog? covers = null)
        {
            var all = new List<Spread>();
            var problems = new List<string>();
            Spread? current = null;
            int lineNo = 0;
            foreach (var raw in text.Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) { problems.Add($"line {lineNo}: not a \"key: value\" line: {line}"); continue; }
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                if (key == "spread")
                {
                    var parts = value.Split('|').Select(x => x.Trim()).ToArray();
                    current = new Spread { Id = parts[0], Title = parts.Length > 1 ? parts[1] : "", Curator = parts.Length > 2 ? parts[2] : "" };
                    if (parts.Length != 3 || current.Id.Length == 0 || current.Title.Length == 0 || current.Curator.Length == 0)
                        problems.Add($"line {lineNo}: \"spread: <id> | <title> | <curator>\" needs all three: {line}");
                    else if (!IsWord(current.Id)) problems.Add($"line {lineNo}: spread id \"{current.Id}\" must be one word (letters, digits, '-')");
                    if (all.Any(s => s.Id == current.Id)) problems.Add($"line {lineNo}: spread id \"{current.Id}\" is used twice");
                    all.Add(current);
                    continue;
                }
                if (current == null) { problems.Add($"line {lineNo}: \"{key}:\" before any \"spread:\" line"); continue; }
                var where = $"{current.Id} (line {lineNo})";
                switch (key)
                {
                    case "opens":
                        if (OpensProblem(value) is string op) problems.Add($"{where}: {op}");
                        current.Opens.Add(value);
                        break;
                    case "note":
                        if (current.Note.Length > 0) problems.Add($"{where}: a second note: line");
                        current.Note = value;
                        break;
                    case "done":
                        if (current.Done.Length > 0) problems.Add($"{where}: a second done: line");
                        current.Done = value;
                        break;
                    case "pays":
                        if (!value.StartsWith("cover:", StringComparison.Ordinal) || value.Length <= 6) problems.Add($"{where}: pays: takes only cover:<id> (spreads never pay DP, tokens or cards): {value}");
                        else
                        {
                            current.PaysCover = value.Substring(6).Trim();
                            if (covers != null)
                            {
                                var c = covers.Get(current.PaysCover);
                                if (c == null) problems.Add($"{where}: unknown cover \"{current.PaysCover}\"");
                                else if (c.Tier != CoverTier.Earned || c.Unlock != AlbumSpreads.StampId(current.Id))
                                    problems.Add($"{where}: cover \"{current.PaysCover}\" isn't an earned cover unlocked by {AlbumSpreads.StampId(current.Id)} (its unlock is \"{c.Unlock}\")");
                            }
                        }
                        break;
                    case "count":
                        if (value == "no") current.Counts = false;
                        else problems.Add($"{where}: count: takes only \"no\": {value}");
                        break;
                    case "hidden":
                        if (value == "yes") current.Hidden = true;
                        else problems.Add($"{where}: hidden: takes only \"yes\": {value}");
                        break;
                    case "slot":
                        current.Slots.Add(ParseSlot(value, where, problems));
                        break;
                    default:
                        problems.Add($"{where}: unknown key \"{key}:\"");
                        break;
                }
            }
            foreach (var s in all)
            {
                if (s.Slots.Count < MinSlots || s.Slots.Count > MaxSlots) problems.Add($"{s.Id}: {s.Slots.Count} slots (a spread has {MinSlots} to {MaxSlots})");
                if (s.Note.Length == 0) problems.Add($"{s.Id}: no note: line");
                if (s.Done.Length == 0) problems.Add($"{s.Id}: no done: line");
            }
            return new SpreadCatalog(all, problems);
        }

        private static bool IsWord(string s) => s.Length > 0 && s.All(ch => char.IsLetterOrDigit(ch) || ch == '-');

        private static string? OpensProblem(string value)
        {
            if (value == "always" || value == "library" || value == "road") return null;
            int colon = value.IndexOf(':');
            if (colon <= 0) return $"unknown opens: condition \"{value}\"";
            var word = value.Substring(0, colon);
            var arg = value.Substring(colon + 1);
            switch (word)
            {
                case "level": return int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 ? null : $"opens: level:<n> needs a level: {value}";
                case "era": return arg.Length == 4 && int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? null : $"opens: era:<yyyy> needs a year: {value}";
                case "after": return arg.Length > 0 && !arg.Contains(' ') ? null : $"opens: after:<scene id> needs a scene id: {value}";
                default: return $"unknown opens: condition \"{value}\"";
            }
        }

        private static SpreadSlot ParseSlot(string value, string where, List<string> problems)
        {
            var slot = new SpreadSlot();
            var tokens = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) { problems.Add($"{where}: an empty slot: line"); slot.Unreadable = true; }
            foreach (var token in tokens)
            {
                if (ParseRule(token, out var why) is SpreadRule rule)
                {
                    if (slot.Rules.Any(r => r.Kind == rule.Kind)) problems.Add($"{where}: two {rule.Kind.ToString().ToLowerInvariant()} rules on one slot: {value}");
                    slot.Rules.Add(rule);
                }
                else
                {
                    problems.Add($"{where}: {why}");
                    slot.Unreadable = true;
                }
            }
            slot.Text = slot.Unreadable ? AlbumSpreads.UnreadableWords : AlbumSpreads.RuleWords(slot);
            return slot;
        }

        /// <summary>One rule token ("card:123", "rarity:ultra+", "starter"...), or null with the reason.</summary>
        public static SpreadRule? ParseRule(string token, out string why)
        {
            why = "";
            if (token == "starter") return new SpreadRule { Kind = SpreadRuleKind.Starter };
            int colon = token.IndexOf(':');
            if (colon <= 0 || colon == token.Length - 1) { why = $"unknown rule word \"{token}\""; return null; }
            var word = token.Substring(0, colon);
            var arg = token.Substring(colon + 1);
            bool plus = arg.EndsWith("+", StringComparison.Ordinal);
            var bare = plus ? arg.Substring(0, arg.Length - 1) : arg;
            switch (word)
            {
                case "card":
                    if (plus || bare.Split(',').Any(c => !uint.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var code) || code == 0))
                    { why = $"card:<code>[,<code>] needs card codes: {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Card, Arg = bare };
                case "sig":
                    if (plus || !IsWord(bare)) { why = $"sig:<character id> needs a character id: {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Sig, Arg = bare };
                case "set":
                    if (plus || !bare.All(char.IsLetterOrDigit)) { why = $"set:<prefix> needs a set prefix: {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Set, Arg = bare.ToUpperInvariant() };
                case "rarity":
                    if (AlbumSpreads.RaritiesOf(bare, plus) == null) { why = $"rarity:<word>[+]: no rarity is called \"{bare}\": {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Rarity, Arg = bare.ToLowerInvariant(), Plus = plus };
                case "slab":
                    if (!int.TryParse(bare, NumberStyles.None, CultureInfo.InvariantCulture, out var grade) || grade < 1 || grade > 10)
                    { why = $"slab:<grade>[+] needs a grade 1-10: {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Slab, Arg = bare, Plus = plus };
                case "printed":
                    if (plus || AlbumSpreads.Years(bare) == null) { why = $"printed:<yyyy>-<yyyy> needs two years, the first not after the second: {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Printed, Arg = bare };
                case "race":
                    if (plus || AlbumSpreads.RaceBit(bare) == 0) { why = $"race:<word>: unknown race \"{bare}\": {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Race, Arg = bare.ToLowerInvariant() };
                case "type":
                    if (plus || !AlbumSpreads.TypeWords.Contains(bare.ToLowerInvariant())) { why = $"type:<word>: unknown type \"{bare}\" ({string.Join(", ", AlbumSpreads.TypeWords)}): {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Type, Arg = bare.ToLowerInvariant() };
                case "attr":
                    if (plus || AlbumSpreads.AttrBit(bare) == 0) { why = $"attr:<word>: unknown attribute \"{bare}\": {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Attr, Arg = bare.ToLowerInvariant() };
                case "road":
                    if (plus || !Keepsakes.ValidId(Keepsakes.RoadPrefix + bare)) { why = $"road:<rank> needs a rank 0-{Keepsakes.RoadRanks - 1}: {token}"; return null; }
                    return new SpreadRule { Kind = SpreadRuleKind.Road, Arg = bare };
                default:
                    why = $"unknown rule word \"{word}:\" in {token}";
                    return null;
            }
        }
    }

    /// <summary>
    /// Everything the spread rules need that isn't in the profile or the Album's index (CampaignState fills it). Two optional
    /// fields beyond the spec: <see cref="Cards"/> (card data for race:, type: and attr: rules; null: the index's own) and
    /// <see cref="NameOf"/> (a character's display name for a sig: pocket's words; null: "A rival's signature card").
    /// </summary>
    public sealed class SpreadContext
    {
        public int Level, ShopYear;
        public bool LibraryOpen, RoadOpen;
        /// <summary>The starter deck's cards (base codes). Empty: the codes of copies that came with the starter (<see cref="CopySource.Starter"/>).</summary>
        public ISet<uint> StarterCodes = new HashSet<uint>();
        /// <summary>Character id to their signature card's base code (0: none; <see cref="CardUnlocks.SignatureOf"/>).</summary>
        public Func<string, uint> SignatureOf = _ => 0;
        public Func<string, bool> RivalMet = _ => false, RivalBeaten = _ => false;
        /// <summary>Whether a pack on sale has the card (base code). The index's <see cref="AlbumIndex.OnSale"/> also counts.</summary>
        public Func<uint, bool> OnSale = _ => false;
        /// <summary>Scenes seen (after:&lt;scene&gt;); <see cref="Profile.Seen"/> also counts.</summary>
        public ISet<string> ScenesSeen = new HashSet<string>();
        /// <summary>Optional: card data for race:, type: and attr: rules (null: the Album index's own card data).</summary>
        public ICardDataProvider? Cards;
        /// <summary>Optional: a character's name for "{rival}'s signature card" (null: the pocket reads "A rival's signature card").</summary>
        public Func<string, string>? NameOf;
    }

    /// <summary>
    /// One pocket of a spread page: its slot, the copy shown (null when empty), whether it is sealed (nothing about it may
    /// show: no name, set or rival), its words (the rule in words, "Not in the shop yet", "A rival you haven't met",
    /// "Vera's signature card", a single card's name) and the card it names for the where-to-get line (0: none or hidden).
    /// </summary>
    public sealed class SpreadPocket
    {
        public int Slot;
        public CardCopy? Copy;
        public bool Sealed;
        public string Text = "";
        public uint NamedCode;
        /// <summary>The slot's Road rank (a <c>road:&lt;rank&gt;</c> slot), else -1 (JAK-45, <see cref="AlbumRoad"/>).</summary>
        public int RoadRank = -1;
        /// <summary>A road slot whose keepsake was given and whose copy is no longer in the collection (a mod or an edited save).</summary>
        public bool Gone;
    }

    /// <summary>A spread matched against a collection: its pockets in slot order, how many are filled, and its finished date ("" until its stamp is recorded).</summary>
    public sealed class SpreadPage
    {
        public Spread Spread = null!;
        public List<SpreadPocket> Pockets = new();
        public int Filled;
        public bool Complete;
        public string FinishedDate = "";
    }

    /// <summary>
    /// The Album's themed spreads (JAK-44; docs/dev/ALBUM-NEXT-SPEC-2026-11-29.md "JAK-44 build interfaces", ALBUM-NEXT-DESIGN
    /// 2.4): each fills by itself from the collection (<see cref="Match"/>: every slot a different card, the largest set of
    /// filled slots, earlier slots first, then better copies; a copy may count in several spreads), opens once its
    /// <c>opens:</c> conditions hold and then stays open (<see cref="SeenKey"/>, kept through New Game+), and when every slot
    /// is filled at one <see cref="Check"/> records its stamp <see cref="StampId"/> ("spread:&lt;id&gt;", dated, not landed) in
    /// <see cref="Profile.Stamps"/>, never tested again: selling a slot's card later empties the pocket and keeps the stamp.
    /// The first counted spread finished also gets <see cref="FirstSeenPrefix"/> + id in Seen, once per save, which
    /// <see cref="Story.AlbumOpenEvents"/> turns into its <c>firstspread:&lt;id&gt;</c> scene. Nothing here moves DP, writes a ledger
    /// line or gives a card; Hollis's Lecture pays the Library Buckram cover through its stamp (<see cref="AlbumCovers.Owns"/>).
    /// </summary>
    public static class AlbumSpreads
    {
        public const string StampPrefix = "spread:";
        /// <summary>The Seen key that keeps a spread open ("album-spread:lecture").</summary>
        public const string SeenPrefix = "album-spread:";
        /// <summary>The Seen key naming the first counted spread finished ("album-firstspread:lecture"): one per save, ever.</summary>
        public const string FirstSeenPrefix = "album-firstspread:";

        // ---- Pocket words (ALBUM-NEXT-LINES 4.4; ASCII only) ----
        public const string SealedWords = "Not in the shop yet";
        public const string UnmetWords = "A rival you haven't met";
        public const string AnyRivalWords = "A rival's signature card";
        public const string UnreadableWords = "A pocket this build can't read";

        public static string StampId(string spreadId) => StampPrefix + spreadId;
        public static string SeenKey(string spreadId) => SeenPrefix + spreadId;

        // ---- Opening -----------------------------------------------------------------------------------------------

        /// <summary>Whether a spread is open: it opened before (its Seen key), or every <c>opens:</c> condition holds now (none: always).</summary>
        public static bool IsOpen(Profile p, Spread s, SpreadContext ctx)
        {
            if (p.Seen.Contains(SeenKey(s.Id))) return true;
            foreach (var cond in s.Opens)
                if (!Holds(p, cond, ctx)) return false;
            return true;
        }

        private static bool Holds(Profile p, string cond, SpreadContext ctx)
        {
            if (cond == "always") return true;
            if (cond == "library") return ctx.LibraryOpen || p.LibraryOpen;
            if (cond == "road") return ctx.RoadOpen || AlbumRoad.IsOpen(p);
            int colon = cond.IndexOf(':');
            if (colon <= 0) return false;
            var arg = cond.Substring(colon + 1);
            switch (cond.Substring(0, colon))
            {
                case "level": return int.TryParse(arg, out var n) && ctx.Level >= n;
                case "era": return int.TryParse(arg, out var y) && ctx.ShopYear >= y;
                case "after": return ctx.ScenesSeen.Contains(arg) || p.Seen.Contains(arg);
                default: return false;
            }
        }

        // ---- Rule helpers ----------------------------------------------------------------------------------------

        /// <summary>The type: words (as the Album's card-type filter reads them).</summary>
        public static readonly IReadOnlyList<string> TypeWords = new[] { "monster", "normal", "effect", "ritual", "extra", "fusion", "synchro", "xyz", "link", "pendulum", "tuner", "spell", "trap" };

        private static string Squash(string s) => new string(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

        /// <summary>A race word's bit ("dragon", "winged-beast"; 0: unknown).</summary>
        public static ulong RaceBit(string word)
        {
            var w = Squash(word);
            foreach (var (bit, name) in DuelText.Races) if (Squash(name) == w) return bit;
            return 0;
        }

        private static string RaceName(string word)
        {
            var w = Squash(word);
            foreach (var (_, name) in DuelText.Races) if (Squash(name) == w) return name;
            return word;
        }

        /// <summary>An attribute word's bit ("dark"; 0: unknown).</summary>
        public static uint AttrBit(string word)
        {
            var w = Squash(word);
            foreach (var (bit, name) in DuelText.Attributes) if (Squash(name) == w) return bit;
            return 0;
        }

        /// <summary>"2002-2004" -> (2002, 2004); null when it isn't two years in order.</summary>
        public static (int from, int to)? Years(string arg)
        {
            var parts = arg.Split('-');
            if (parts.Length != 2 || parts[0].Length != 4 || parts[1].Length != 4) return null;
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var a) || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var b) || a > b) return null;
            return (a, b);
        }

        private static readonly Rarity[] AllRarities = (Rarity[])Enum.GetValues(typeof(Rarity));

        /// <summary>
        /// The rarities a rarity: argument names (null when a term names none). The argument is terms joined by ',' (any of
        /// them), '-' for a space ("ultra-parallel"). A term is first read as one rarity's whole name, with or without its
        /// last word "Rare" ("rare" is Rare, "ultra" Ultra Rare, "secret" Secret Rare, "ghost" Ghost Rare, "gold" Gold Rare);
        /// a term that is no rarity's name matches every rarity whose name has it as a word ("parallel": the four Parallel
        /// Rares). <paramref name="plus"/>: every rarity whose price rank (<see cref="Pricing.Unit"/>) is at least the lowest
        /// of those ("ultra+": Ultra Rare or rarer).
        /// </summary>
        public static HashSet<Rarity>? RaritiesOf(string arg, bool plus)
        {
            var result = new HashSet<Rarity>();
            foreach (var rawTerm in arg.Split(','))
            {
                var term = rawTerm.Trim().Replace('-', ' ').ToLowerInvariant();
                if (term.Length == 0) return null;
                var exact = AllRarities.Where(r => Name(r) == term || Name(r) == term + " rare").ToList();
                var found = exact.Count > 0 ? exact : AllRarities.Where(r => Name(r).Split(' ', '/').Contains(term)).ToList();
                if (found.Count == 0) return null;
                result.UnionWith(found);
            }
            if (plus)
            {
                int floor = result.Min(Pricing.Unit);
                result.UnionWith(AllRarities.Where(r => Pricing.Unit(r) >= floor));
            }
            return result;
        }

        private static string Name(Rarity r) => Rarities.Name(r).ToLowerInvariant();

        private static readonly Dictionary<(string, bool), HashSet<Rarity>> RarityCache = new();

        private static HashSet<Rarity> RaritySet(SpreadRule rule)
        {
            lock (RarityCache)
            {
                if (!RarityCache.TryGetValue((rule.Arg, rule.Plus), out var set)) RarityCache[(rule.Arg, rule.Plus)] = set = RaritiesOf(rule.Arg, rule.Plus) ?? new HashSet<Rarity>();
                return set;
            }
        }

        private static bool IsType(CardInfo info, string type)
        {
            uint t = info.Type;
            bool monster = (t & CardType.Monster) != 0, extra = (t & CardType.ExtraDeckTypes) != 0;
            switch (type)
            {
                case "monster": return monster;
                case "normal": return monster && (t & CardType.Normal) != 0 && !extra;
                case "effect": return monster && (t & CardType.Effect) != 0 && !extra && (t & CardType.Ritual) == 0;
                case "ritual": return monster && (t & CardType.Ritual) != 0;
                case "extra": return monster && extra;
                case "fusion": return monster && (t & CardType.Fusion) != 0;
                case "synchro": return monster && (t & CardType.Synchro) != 0;
                case "xyz": return monster && (t & CardType.Xyz) != 0;
                case "link": return monster && (t & CardType.Link) != 0;
                case "pendulum": return monster && (t & CardType.Pendulum) != 0;
                case "tuner": return monster && (t & 0x1000) != 0;
                case "spell": return (t & CardType.Spell) != 0;
                case "trap": return (t & CardType.Trap) != 0;
                default: return false;
            }
        }

        // ---- Words ----------------------------------------------------------------------------------------------

        /// <summary>
        /// A slot's rule in words, naming nothing a spoiler could ("Any Ultra Rare Dragon, or rarer", "Any Common printed in
        /// LOB", "Any card first printed 2002-2004", "Any Gem Mint slab", "A card from your starter deck"). A card: slot reads
        /// "A named card" here (the pocket names it when it may: <see cref="Match"/>); a sig: slot "A rival's signature card".
        /// </summary>
        public static string RuleWords(SpreadSlot slot) => Words(slot, null);

        private static string Words(SpreadSlot slot, Func<string, string>? setName)
        {
            if (slot.Rules.Count == 0) return "Any card";
            if (slot.Rules.Any(r => r.Kind == SpreadRuleKind.Sig)) return AnyRivalWords;
            if (slot.Rules.Any(r => r.Kind == SpreadRuleKind.Road)) return "The road's card for that rank";
            if (slot.Rules.Any(r => r.Kind == SpreadRuleKind.Card)) return "A named card";
            var rarity = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Rarity);
            var race = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Race);
            var type = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Type);
            var attr = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Attr);
            var set = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Set);
            var slab = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Slab);
            bool starter = slot.Rules.Any(r => r.Kind == SpreadRuleKind.Starter);
            // The noun: a race or type ("Dragon", "Trap card", "Effect monster"), else "card"; a slab alone is "slab"; a rarity
            // with a set and nothing else is the rarity itself ("A Common from Metal Raiders": one printing, both rules).
            string noun = race != null ? RaceName(race.Arg)
                : type != null ? char.ToUpperInvariant(type.Arg[0]) + type.Arg.Substring(1) + (type.Arg is "spell" or "trap" ? " card" : type.Arg == "monster" ? "" : " monster")
                : "card";
            var head = new List<string>();
            if (rarity != null) head.Add(RarityWords(rarity.Arg));
            if (attr != null) head.Add(DuelText.Attributes.First(a => a.bit == AttrBit(attr.Arg)).name);
            string text;
            if (rarity != null && set != null && race == null && type == null && attr == null)
            {
                var r = RarityWords(rarity.Arg);
                text = ("AEIOU".IndexOf(r[0]) >= 0 ? "An " : "A ") + r;
            }
            else if (slab != null && rarity == null && attr == null && race == null && type == null && set == null && !starter)
                text = "Any" + (slab.Plus || int.Parse(slab.Arg, CultureInfo.InvariantCulture) < 10 ? " slab" : "");
            else if (starter && slot.Rules.Count == 1) return "A card from your starter deck";
            else text = string.Join(" ", new[] { "Any" }.Concat(head).Append(noun).Where(w => w.Length > 0));
            foreach (var q in Qualifiers(slot, setName, rarityInHead: true)) text += q.StartsWith(",") ? q : " " + q;
            return text;
        }

        /// <summary>
        /// The words after a slot's noun, in order: the slab ("in a Gem Mint slab", "graded 9 or better" after "Any slab"), the set
        /// ("from Metal Raiders"), the years ("first printed 2002-2004"), the starter deck, ", or rarer". With
        /// <paramref name="rarityInHead"/> false (a card: slot's brackets) the rarity and the race/type/attribute lead.
        /// </summary>
        private static List<string> Qualifiers(SpreadSlot slot, Func<string, string>? setName, bool rarityInHead)
        {
            var parts = new List<string>();
            var rarity = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Rarity);
            var slab = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Slab);
            var set = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Set);
            var printed = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Printed);
            if (!rarityInHead)
            {
                if (rarity != null) parts.Add(RarityWords(rarity.Arg) + (rarity.Plus ? " or rarer" : ""));
                foreach (var r in slot.Rules)
                {
                    if (r.Kind == SpreadRuleKind.Attr) parts.Add(DuelText.Attributes.First(a => a.bit == AttrBit(r.Arg)).name);
                    if (r.Kind == SpreadRuleKind.Race) parts.Add(RaceName(r.Arg));
                    if (r.Kind == SpreadRuleKind.Type) parts.Add(char.ToUpperInvariant(r.Arg[0]) + r.Arg.Substring(1));
                }
            }
            bool slabAlone = rarityInHead && slab != null && slot.Rules.Count == 1;
            if (slab != null)
            {
                int g = int.Parse(slab.Arg, CultureInfo.InvariantCulture);
                if (slabAlone) parts.Add(slab.Plus ? $"graded {g} or better" : g >= 10 ? "Gem Mint slab" : $"graded {g}");
                else parts.Add(slab.Plus ? $"in a slab graded {g} or better" : g >= 10 ? "in a Gem Mint slab" : $"in a slab graded {g}");
            }
            if (set != null) parts.Add("from " + (setName?.Invoke(set.Arg) ?? set.Arg));
            if (printed != null) parts.Add("first printed " + printed.Arg);
            if (slot.Rules.Any(r => r.Kind == SpreadRuleKind.Starter)) parts.Add("from your starter deck");
            if (rarityInHead && rarity != null && rarity.Plus) parts.Add(", or rarer");
            return parts;
        }

        /// <summary>"ultra" -> "Ultra Rare"; "starfoil,mosaic" -> "Starfoil Rare or Mosaic Rare"; "parallel" -> "Parallel Rare".</summary>
        private static string RarityWords(string arg)
        {
            var names = new List<string>();
            foreach (var rawTerm in arg.Split(','))
            {
                var term = rawTerm.Trim().Replace('-', ' ').ToLowerInvariant();
                var exact = AllRarities.FirstOrDefault(r => Name(r) == term || Name(r) == term + " rare");
                if (AllRarities.Any(r => Name(r) == term || Name(r) == term + " rare")) names.Add(Rarities.Name(exact));
                else names.Add(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(term) + " Rare");
            }
            return names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " or " + names[names.Count - 1];
        }

        // ---- Matching ------------------------------------------------------------------------------------------

        private static readonly FieldInfo? IndexCards = typeof(AlbumIndex).GetField("_cards", BindingFlags.NonPublic | BindingFlags.Instance);

        private static ICardDataProvider? CardsOf(AlbumIndex index, SpreadContext ctx) => ctx.Cards ?? IndexCards?.GetValue(index) as ICardDataProvider;

        /// <summary>
        /// Matches a spread against the collection (deterministic: the same collection always shows the same pockets). Every
        /// slot takes a different card (base code): the largest set of filled slots (bipartite matching, slots in page order
        /// keep what they found, so earlier slots win), each slot trying its cards best first (highest <see cref="CardCopy.Shown"/>,
        /// then rarity price, then lowest code); the pocket shows that card's best fitting copy (Shown, then value, then
        /// oldest). Empty pockets carry the rule in words; a card: slot whose card has no printing on sale and isn't owned, a
        /// set: slot whose set isn't on sale yet and a printed: slot whose years haven't reached the shop are sealed ("Not in the
        /// shop yet", nothing named); a sig: slot for a rival not met reads "A rival you haven't met", met: "{rival}'s
        /// signature card", the card named only once you own it, it's on sale, or you've beaten them. Copies at the Grading
        /// Desk count. Read only.
        /// </summary>
        public static SpreadPage Match(Profile p, Spread s, AlbumIndex index, SpreadContext ctx) => Match(p, s, index, ctx, PoolOf(index, p.Collection));

        private static SpreadPage Match(Profile p, Spread s, AlbumIndex index, SpreadContext ctx, Pool pool)
        {
            var col = p.Collection;
            // The same index, collection and context object: the page worked out before (the Album draws a spread, then its
            // stamp check matches it again).
            lock (pool)
                if (pool.Pages.TryGetValue(s, out var known) && ReferenceEquals(known.ctx, ctx) && known.road == RoadGiven(p, s))
                {
                    known.page.FinishedDate = p.Stamps.TryGetValue(StampId(s.Id), out var r0) ? r0.Date : "";
                    return known.page;
                }
            int n = s.Slots.Count;
            var rules = new Compiled[n];
            for (int i = 0; i < n; i++) rules[i] = new Compiled(s.Slots[i], ctx, index);
            var cards = rules.Any(r => r.NeedsInfo) ? CardsOf(index, ctx) : null;
            // No starter codes given: a card counts as the starter's when a copy of it came with the starter.
            ISet<uint>? starter = ctx.StarterCodes.Count > 0 ? ctx.StarterCodes : null;
            // Each slot's fitting cards, best first, as one sort key: the best fitting copy's Shown, then its rarity price, then
            // the lowest code (the low 32 bits hold the code, so the order never depends on the collection's own order).
            var keys = new List<long>[n];
            for (int i = 0; i < n; i++) keys[i] = new List<long>();
            // Slots with the same rules (Gem Mint Row's nine slab:10) share one list: worked out once.
            var sameAs = new int[n];
            var unique = new List<int>();
            for (int i = 0; i < n; i++)
            {
                // A road: slot is filled by its keepsake id, outside the matching (below): it takes no card from the others.
                if (rules[i].Road != null) { sameAs[i] = i; continue; }
                var sig = Signature(s.Slots[i]);
                int j = -1;
                foreach (int k in unique)
                    if (Signature(s.Slots[k]) == sig) { j = k; break; }
                sameAs[i] = j < 0 ? i : j;
                if (j < 0) unique.Add(i);
            }
            var scan = unique.ToArray();
            // Each distinct slot reads only the cards its most selective rule can reach (the pool's lists: by rarity, by first
            // printing year, by race, slabs, the starter, a set's checklist, named cards), then every rule on those.
            var card = new CardFacts(index);
            foreach (int i in scan)
            {
                var rule = rules[i];
                foreach (var code in Source(rule, pool, col, starter, cards))
                {
                    var copies = col.CopiesOf(code);
                    int count = copies.Count;
                    if (count == 0) continue;
                    if (rule.Named != null && !rule.Named.Contains(code)) continue;
                    card.Reset(code, copies, cards);
                    // The copy rules first (cheap), then the card's.
                    CardCopy? best = null;
                    if (!rule.CopyRules) best = card.BestAny;
                    else
                        for (int k = 0; k < count; k++)
                        {
                            var c = copies[k];
                            if (rule.CopyFits(c) && (best == null || BetterForSlot(c, best))) best = c;
                        }
                    if (best == null || !rule.CardFits(card, starter)) continue;
                    keys[i].Add(((long)best.Shown * 100000 + UnitOf[(int)best.Rarity]) * 0x100000000L + (uint.MaxValue - code));
                }
            }
            var candidates = new uint[n][];
            for (int i = 0; i < n; i++) candidates[i] = Array.Empty<uint>();
            foreach (int i in scan)
            {
                var arr = keys[i].ToArray();
                Array.Sort(arr);
                var list = new uint[arr.Length];
                for (int k = 0; k < arr.Length; k++) list[k] = uint.MaxValue - (uint)(arr[arr.Length - 1 - k] & 0xFFFFFFFFL);
                candidates[i] = list;
            }
            for (int i = 0; i < n; i++) candidates[i] = candidates[sameAs[i]];

            // Kuhn's matching, slots in page order: a matched slot stays matched, so earlier slots keep their pockets; a slot takes
            // a free card before moving another slot's (so earlier slots keep their better cards where they can).
            var slotCard = new uint[n];
            var cardSlot = new Dictionary<uint, int>();
            for (int i = 0; i < n; i++)
            {
                var visited = new HashSet<uint>();
                Augment(i, candidates, slotCard, cardSlot, visited);
            }

            var page = new SpreadPage { Spread = s };
            if (p.Stamps.TryGetValue(StampId(s.Id), out var rec)) page.FinishedDate = rec.Date;
            var names = cards ?? (s.Slots.Any(sl => sl.Rules.Any(r => r.Kind == SpreadRuleKind.Card)) ? CardsOf(index, ctx) : null);
            string SetName(string prefix) => index.Sets.FirstOrDefault(x => string.Equals(x.Set.Info.Code, prefix, StringComparison.OrdinalIgnoreCase))?.Set.Info.Name ?? prefix;
            for (int i = 0; i < n; i++)
            {
                var slot = s.Slots[i];
                var pocket = new SpreadPocket { Slot = i };
                if (rules[i].Road != null)
                {
                    // JAK-45: the copy carrying the slot's keepsake id fills it, whatever the other slots hold (two ranks paying
                    // the same card fill two pockets).
                    var copy = slot.Unreadable ? null : RoadCopy(col, pool, rules[i].Road!);
                    if (copy != null && rules[i].CopyFits(copy))
                    {
                        pocket.Copy = copy;
                        page.Filled++;
                    }
                }
                else if (slotCard[i] != 0)
                {
                    uint code = slotCard[i];
                    pocket.Copy = Face(col, col.CopiesOf(code).Where(rules[i].CopyFits));
                    page.Filled++;
                }
                Describe(pocket, slot, p, index, ctx, names, SetName);
                page.Pockets.Add(pocket);
            }
            page.Complete = n > 0 && page.Filled == n;
            lock (pool) pool.Pages[s] = (ctx, RoadGiven(p, s), page);
            return page;
        }

        // ---- The collection's lists, per Album index ---------------------------------------------------------------

        /// <summary>
        /// The collection's codes sorted into lists the rules can start from, built once per Album index and collection state
        /// (a fingerprint of every copy: a buy, a sale or a grade changes it), and the pages matched against it.
        /// </summary>
        private sealed class Pool
        {
            public long Fingerprint = long.MinValue;
            public uint[] All = Array.Empty<uint>();
            public readonly Dictionary<int, List<uint>> ByRarity = new();
            public readonly List<uint> Slabs = new(), StarterCopies = new(), Road = new();
            public Dictionary<int, List<uint>>? ByYear;
            public Dictionary<ulong, List<uint>>? ByRace;
            public readonly Dictionary<Spread, (SpreadContext ctx, int road, SpreadPage page)> Pages = new();
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AlbumIndex, Pool> Pools = new();

        private static Pool PoolOf(AlbumIndex index, Collection col)
        {
            Pool pool;
            lock (Pools) pool = Pools.GetValue(index, _ => new Pool());
            long fp = 17;
            int codes = 0;
            foreach (var code in col.Codes)
            {
                var copies = col.CopiesOf(code);
                fp = fp * 31 + code;
                for (int k = 0; k < copies.Count; k++)
                {
                    var c = copies[k];
                    fp = fp * 31 + c.Id;
                    fp = fp * 31 + c.Grade;
                    fp = fp * 31 + ((int)c.Rarity | (c.Slab << 8) | ((int)c.Source << 12) | (c.Keepsake.Length << 20) | (c.Set.Length << 26));
                }
                codes++;
            }
            fp = fp * 31 + codes;
            lock (pool)
            {
                if (pool.Fingerprint == fp) return pool;
                pool.Fingerprint = fp;
                pool.Pages.Clear();
                pool.ByRarity.Clear();
                pool.Slabs.Clear();
                pool.StarterCopies.Clear();
                pool.Road.Clear();
                pool.ByYear = null;
                pool.ByRace = null;
                var all = new List<uint>(codes);
                var seen = new HashSet<int>();
                foreach (var code in col.Codes)
                {
                    var copies = col.CopiesOf(code);
                    if (copies.Count == 0) continue;
                    all.Add(code);
                    seen.Clear();
                    bool slab = false, starter = false, road = false;
                    for (int k = 0; k < copies.Count; k++)
                    {
                        var c = copies[k];
                        if (seen.Add((int)c.Rarity))
                        {
                            if (!pool.ByRarity.TryGetValue((int)c.Rarity, out var list)) pool.ByRarity[(int)c.Rarity] = list = new List<uint>();
                            list.Add(code);
                        }
                        slab |= c.IsSlab;
                        starter |= c.Source == CopySource.Starter;
                        road |= c.Keepsake.StartsWith(Keepsakes.RoadPrefix, StringComparison.Ordinal);
                    }
                    if (slab) pool.Slabs.Add(code);
                    if (starter) pool.StarterCopies.Add(code);
                    if (road) pool.Road.Add(code);
                }
                pool.All = all.ToArray();
                return pool;
            }
        }

        /// <summary>
        /// A spread's road: slots whose keepsake was given by its Seen key, as bits by slot (0 for a spread with none): the one
        /// thing a road pocket reads that the collection's fingerprint doesn't hold (a given keepsake with no copy is Gone).
        /// </summary>
        private static int RoadGiven(Profile p, Spread s)
        {
            int bits = 0;
            for (int i = 0; i < s.Slots.Count && i < 31; i++)
                foreach (var r in s.Slots[i].Rules)
                    if (r.Kind == SpreadRuleKind.Road && p.Seen.Contains(Keepsakes.SeenKey(Keepsakes.RoadPrefix + r.Arg))) bits |= 1 << i;
            return bits;
        }

        /// <summary>The copy carrying a road keepsake id, read from the pool's road cards only (not the whole collection).</summary>
        private static CardCopy? RoadCopy(Collection col, Pool pool, string id)
        {
            foreach (var code in pool.Road)
            {
                var copies = col.CopiesOf(code);
                for (int k = 0; k < copies.Count; k++)
                    if (copies[k].Keepsake == id) return copies[k];
            }
            return null;
        }

        /// <summary>The cards a slot is tried on: the smallest list one of its rules allows (every rule is still checked on each).</summary>
        private static IEnumerable<uint> Source(Compiled rule, Pool pool, Collection col, ISet<uint>? starter, ICardDataProvider? cards)
        {
            if (rule.Named != null) return rule.Named.Where(col.Owns).ToList();
            IEnumerable<uint> best = pool.All;
            int size = pool.All.Length;
            void Offer(int n, Func<IEnumerable<uint>> list)
            {
                if (n < size) { size = n; best = list(); }
            }
            if (rule.SetCards != null) Offer(rule.SetCards.Count, () => rule.SetCards.Where(col.Owns).ToList());
            if (rule.Slab > 0) Offer(pool.Slabs.Count, () => pool.Slabs);
            if (rule.Road != null) Offer(pool.Road.Count, () => pool.Road);
            if (rule.Starter) Offer(starter?.Count ?? pool.StarterCopies.Count, () => starter != null ? starter.Where(col.Owns).ToList() : (IEnumerable<uint>)pool.StarterCopies);
            if (rule.Rarities != null)
            {
                var lists = new List<List<uint>>();
                for (int r = 0; r < rule.Rarities.Length; r++)
                    if (rule.Rarities[r] && pool.ByRarity.TryGetValue(r, out var l)) lists.Add(l);
                Offer(lists.Sum(l => l.Count), () => lists.Count == 1 ? lists[0] : (IEnumerable<uint>)new HashSet<uint>(lists.SelectMany(l => l)));
            }
            if (rule.YearFrom > 0)
            {
                lock (pool) pool.ByYear ??= YearsOf(pool, rule.Index);
                var lists = Enumerable.Range(rule.YearFrom, rule.YearTo - rule.YearFrom + 1).Select(y => pool.ByYear.TryGetValue(y, out var l) ? l : null).Where(l => l != null).ToList();
                Offer(lists.Sum(l => l!.Count), () => lists.SelectMany(l => l!).ToList());
            }
            if (rule.Race != 0 && cards != null)
            {
                lock (pool) pool.ByRace ??= RacesOf(pool, cards);
                var list = pool.ByRace.TryGetValue(rule.Race, out var l) ? l : new List<uint>();
                Offer(list.Count, () => list);
            }
            return best;
        }

        private static Dictionary<int, List<uint>> YearsOf(Pool pool, AlbumIndex index)
        {
            var byYear = new Dictionary<int, List<uint>>();
            var facts = new CardFacts(index);
            foreach (var code in pool.All)
            {
                facts.Reset(code, Array.Empty<CardCopy>(), null);
                int y = facts.FirstYear;
                if (!byYear.TryGetValue(y, out var list)) byYear[y] = list = new List<uint>();
                list.Add(code);
            }
            return byYear;
        }

        private static Dictionary<ulong, List<uint>> RacesOf(Pool pool, ICardDataProvider cards)
        {
            var byRace = new Dictionary<ulong, List<uint>>();
            foreach (var code in pool.All)
            {
                var info = cards.Get(code);
                if (info == null || (info.Type & CardType.Monster) == 0) continue;
                for (ulong bit = 1; bit != 0 && bit <= info.Race; bit <<= 1)
                    if ((info.Race & bit) != 0)
                    {
                        if (!byRace.TryGetValue(bit, out var list)) byRace[bit] = list = new List<uint>();
                        list.Add(code);
                    }
            }
            return byRace;
        }

        /// <summary>A slot's rules as one string, for spotting slots with the same rules.</summary>
        private static string Signature(SpreadSlot slot) => string.Join(" ", slot.Rules.Select(r => $"{(int)r.Kind}:{r.Arg}{(r.Plus ? "+" : "")}"));

        private static bool Augment(int slot, uint[][] candidates, uint[] slotCard, Dictionary<uint, int> cardSlot, HashSet<uint> visited)
        {
            foreach (var code in candidates[slot])
                if (!cardSlot.ContainsKey(code))
                {
                    slotCard[slot] = code;
                    cardSlot[code] = slot;
                    return true;
                }
            foreach (var code in candidates[slot])
            {
                if (!visited.Add(code)) continue;
                if (Augment(cardSlot[code], candidates, slotCard, cardSlot, visited))
                {
                    slotCard[slot] = code;
                    cardSlot[code] = slot;
                    return true;
                }
            }
            return false;
        }

        /// <summary><see cref="Pricing.Unit"/> by rarity, read once.</summary>
        private static readonly int[] UnitOf = Enumerable.Range(0, AllRarities.Max(r => (int)r) + 1).Select(i => Pricing.Unit((Rarity)i)).ToArray();

        private static bool BetterForSlot(CardCopy a, CardCopy b)
        {
            if (a.Shown != b.Shown) return a.Shown > b.Shown;
            int ua = UnitOf[(int)a.Rarity], ub = UnitOf[(int)b.Rarity];
            if (ua != ub) return ua > ub;
            return a.Id < b.Id;
        }

        /// <summary>The copy a pocket shows: highest Shown, then value, then the oldest copy.</summary>
        private static CardCopy? Face(Collection col, IEnumerable<CardCopy> fitting)
        {
            CardCopy? best = null;
            int bestValue = 0;
            foreach (var c in fitting)
            {
                int v = col.Value(c);
                if (best == null || c.Shown > best.Shown || (c.Shown == best.Shown && (v > bestValue || (v == bestValue && c.Id < best.Id))))
                {
                    best = c;
                    bestValue = v;
                }
            }
            return best;
        }

        /// <summary>A slot's rules read once per <see cref="Match"/>: the card-level ones and the copy-level ones (rarity:, slab:, road:).</summary>
        private sealed class Compiled
        {
            public readonly HashSet<uint>? Named;           // card: or sig: (sig: of nobody: empty)
            public readonly bool[]? Rarities;              // by Rarity
            public readonly int Slab;                      // 0: no slab rule
            public readonly bool SlabPlus, Starter, NeedsInfo;
            /// <summary>Whether it has a copy rule (rarity:, slab:, road:); without one every copy fits.</summary>
            public bool CopyRules => Rarities != null || Slab > 0 || Road != null;
            /// <summary>
            /// set: and rarity: on one slot: one printing must meet both (the copy's own: printed in that set at a fitting rarity).
            /// A copy with no recorded printing (an old save's) fits when the card has a printing in the set at the copy's rarity.
            /// </summary>
            private readonly bool _setAndRarity;
            /// <summary>The set's cards and the rarities it prints each at (its checklist), for copies with no recorded printing.</summary>
            private readonly Dictionary<uint, List<Rarity>>? _setRarities;
            public readonly string? Set, Type, Road;
            public readonly int YearFrom, YearTo;          // 0: no printed rule
            public readonly ulong Race;
            public readonly uint Attr;
            /// <summary>A set: rule's shop set's cards (its checklist: every card it prints), or null for a prefix the shop doesn't sell (then each card's printings are read).</summary>
            private readonly HashSet<uint>? _setCards;
            public HashSet<uint>? SetCards => _setCards;
            public readonly AlbumIndex Index;

            public Compiled(SpreadSlot slot, SpreadContext ctx, AlbumIndex index)
            {
                Index = index;
                foreach (var rule in slot.Rules)
                    switch (rule.Kind)
                    {
                        case SpreadRuleKind.Card:
                            Named = new HashSet<uint>(rule.Arg.Split(',').Select(x => uint.Parse(x, CultureInfo.InvariantCulture)));
                            break;
                        case SpreadRuleKind.Sig:
                            uint sig = ctx.SignatureOf(rule.Arg);
                            Named = sig == 0 ? new HashSet<uint>() : new HashSet<uint> { sig };
                            break;
                        case SpreadRuleKind.Rarity:
                            Rarities = new bool[AllRarities.Max(r => (int)r) + 1];
                            foreach (var r in RaritySet(rule)) Rarities[(int)r] = true;
                            break;
                        case SpreadRuleKind.Slab:
                            Slab = int.Parse(rule.Arg, CultureInfo.InvariantCulture);
                            SlabPlus = rule.Plus;
                            break;
                        case SpreadRuleKind.Road: Road = Keepsakes.RoadPrefix + rule.Arg; break;
                        case SpreadRuleKind.Set:
                            Set = rule.Arg;
                            var list = index.Sets.FirstOrDefault(x => string.Equals(x.Set.Info.Code, rule.Arg, StringComparison.OrdinalIgnoreCase));
                            // A sealed set's checklist hides the codes of cards you don't own, which is all this needs (only owned cards are tried).
                            if (list != null)
                            {
                                _setCards = new HashSet<uint>(list.Slots.Where(x => x.Code != 0).Select(x => x.Code));
                                _setRarities = new Dictionary<uint, List<Rarity>>();
                                foreach (var x in list.Slots) if (x.Code != 0) _setRarities[x.Code] = x.Rarities;
                            }
                            break;
                        case SpreadRuleKind.Printed:
                            var years = Years(rule.Arg);
                            if (years != null) { YearFrom = years.Value.from; YearTo = years.Value.to; }
                            else YearFrom = YearTo = -1;
                            break;
                        case SpreadRuleKind.Race: Race = RaceBit(rule.Arg); NeedsInfo = true; break;
                        case SpreadRuleKind.Type: Type = rule.Arg; NeedsInfo = true; break;
                        case SpreadRuleKind.Attr: Attr = AttrBit(rule.Arg); NeedsInfo = true; break;
                        case SpreadRuleKind.Starter: Starter = true; break;
                    }
                _setAndRarity = Set != null && Rarities != null;
                // A slot that didn't parse never fills (a bad file can't make an any-card pocket).
                if (slot.Unreadable) Named = new HashSet<uint>();
            }

            /// <summary>The copy-level rules: rarity:, slab: and road:.</summary>
            public bool CopyFits(CardCopy c)
            {
                if (Rarities != null && ((int)c.Rarity >= Rarities.Length || !Rarities[(int)c.Rarity])) return false;
                if (Slab > 0 && (!c.IsSlab || (SlabPlus ? c.Slab < Slab : c.Slab != Slab))) return false;
                if (Road != null && c.Keepsake != Road) return false;
                if (_setAndRarity)
                {
                    if (c.Set.Length > 0) return string.Equals(PrintingIndex.SetPrefix(c.Set), Set, StringComparison.OrdinalIgnoreCase);
                    // No recorded printing: the card's printing in the set at this rarity (a prefix the shop doesn't sell: any printing, CardFits).
                    if (_setRarities != null) return _setRarities.TryGetValue(c.Code, out var rs) && rs.Contains(c.Rarity);
                }
                return true;
            }

            /// <summary>The card-level rules (named cards are checked by the caller).</summary>
            public bool CardFits(CardFacts card, ISet<uint>? starter)
            {
                uint code = card.Code;
                if (Starter && !(starter?.Contains(code) ?? card.CameWithStarter)) return false;
                if (NeedsInfo)
                {
                    var info = card.Info;
                    if (info == null) return false;
                    bool monster = (info.Type & CardType.Monster) != 0;
                    if (Race != 0 && (!monster || (info.Race & Race) == 0)) return false;
                    if (Attr != 0 && (!monster || (info.Attribute & Attr) == 0)) return false;
                    if (Type != null && !IsType(info, Type)) return false;
                }
                if (YearFrom != 0)
                {
                    int y = card.FirstYear;
                    if (y == 0 || y < YearFrom || y > YearTo) return false;
                }
                if (Set != null && !(_setCards?.Contains(code) ?? card.Index.NumberIn(Set, code).Length > 0))
                {
                    bool stamped = false;
                    var copies = card.Copies;
                    for (int k = 0; k < copies.Count; k++)
                    {
                        var c = copies[k];
                        if (c.Set.Length > 0 && string.Equals(PrintingIndex.SetPrefix(c.Set), Set, StringComparison.OrdinalIgnoreCase)) { stamped = true; break; }
                    }
                    if (!stamped) return false;
                }
                return true;
            }
        }

        /// <summary>First-printing years per Album index (read by printed: rules).</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AlbumIndex, Dictionary<uint, int>> YearCache = new();

        /// <summary>One card's facts during a <see cref="Match"/>, each worked out at most once whatever the number of slots.</summary>
        private sealed class CardFacts
        {
            public readonly AlbumIndex Index;
            public uint Code;
            public IReadOnlyList<CardCopy> Copies = Array.Empty<CardCopy>();
            private ICardDataProvider? _cards;
            private CardInfo? _info;
            private bool _infoRead;
            private int _firstYear = -1;
            private CardCopy? _bestAny;
            private readonly Dictionary<uint, int> _years;

            public CardFacts(AlbumIndex index)
            {
                Index = index;
                lock (YearCache) _years = YearCache.GetValue(index, _ => new Dictionary<uint, int>());
            }

            public void Reset(uint code, IReadOnlyList<CardCopy> copies, ICardDataProvider? cards)
            {
                Code = code;
                Copies = copies;
                _cards = cards;
                _info = null;
                _infoRead = false;
                _firstYear = -1;
                _bestAny = null;
            }

            /// <summary>Its best copy by the slot order (Shown, then rarity price, then the oldest).</summary>
            public CardCopy BestAny
            {
                get
                {
                    if (_bestAny == null)
                    {
                        var best = Copies[0];
                        for (int k = 1; k < Copies.Count; k++) if (BetterForSlot(Copies[k], best)) best = Copies[k];
                        _bestAny = best;
                    }
                    return _bestAny;
                }
            }

            public CardInfo? Info
            {
                get
                {
                    if (!_infoRead) { _info = _cards?.Get(Code); _infoRead = true; }
                    return _info;
                }
            }

            /// <summary>Whether a copy of it came with the starter deck (<see cref="CopySource.Starter"/>).</summary>
            public bool CameWithStarter
            {
                get
                {
                    for (int k = 0; k < Copies.Count; k++) if (Copies[k].Source == CopySource.Starter) return true;
                    return false;
                }
            }

            /// <summary>The year of the card's first printing as the Album dates it (<see cref="AlbumIndex.FirstPrinting"/>); 0 for none.</summary>
            public int FirstYear
            {
                get
                {
                    if (_firstYear < 0)
                    {
                        // Kept per index (the printings don't change while it lives), so later spreads reuse it.
                        lock (_years)
                            if (!_years.TryGetValue(Code, out _firstYear))
                                _years[Code] = _firstYear = Index.FirstPrinting(Code) is var f && f != null && int.TryParse(f.Value.year, NumberStyles.None, CultureInfo.InvariantCulture, out var y) ? y : 0;
                    }
                    return _firstYear;
                }
            }
        }

        /// <summary>A pocket's words, sealing and named card (the spoiler rules).</summary>
        private static void Describe(SpreadPocket pocket, SpreadSlot slot, Profile p, AlbumIndex index, SpreadContext ctx, ICardDataProvider? cards, Func<string, string> setName)
        {
            var road = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Road);
            if (road != null) pocket.RoadRank = int.Parse(road.Arg, CultureInfo.InvariantCulture);
            if (slot.Unreadable)
            {
                pocket.Text = UnreadableWords;
                return;
            }
            bool filled = pocket.Copy != null;
            if (road != null)
            {
                // JAK-45 (ROAD-PAGE-SPEC rule 4): the copy, else sealed with no card data at all, else (given, copy gone) Gone.
                int rank = pocket.RoadRank;
                pocket.NamedCode = 0;
                if (filled)
                {
                    pocket.Sealed = false;
                    pocket.Text = AlbumRoad.LipWords(rank);
                    pocket.NamedCode = pocket.Copy!.Code;
                }
                else if (p.Seen.Contains(Keepsakes.SeenKey(AlbumRoad.KeepsakeId(rank))))
                {
                    pocket.Gone = true;
                    pocket.Sealed = false;
                    pocket.Text = AlbumRoad.GoneWords(rank, null);
                }
                else
                {
                    pocket.Sealed = true;
                    pocket.Text = AlbumRoad.SealedWords(rank);
                }
                return;
            }
            bool OnSale(uint code) => ctx.OnSale(code) || index.OnSale(code);
            var card = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Card);
            var sig = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Sig);
            if (sig != null)
            {
                uint code = ctx.SignatureOf(sig.Arg);
                // A rival you haven't met is never named, even when you already own their card (a pull, a trade): the copy shows,
                // the words stay "A rival you haven't met".
                if (!ctx.RivalMet(sig.Arg) && !ctx.RivalBeaten(sig.Arg))
                {
                    pocket.Sealed = !filled;
                    pocket.Text = UnmetWords;
                    return;
                }
                var name = ctx.NameOf?.Invoke(sig.Arg);
                pocket.Text = string.IsNullOrEmpty(name) ? AnyRivalWords : name + "'s signature card";
                if (code != 0 && (filled || p.Collection.Owns(code) || OnSale(code) || ctx.RivalBeaten(sig.Arg))) pocket.NamedCode = code;
                return;
            }
            if (card != null)
            {
                var listed = card.Arg.Split(',').Select(x => uint.Parse(x, CultureInfo.InvariantCulture)).ToList();
                if (!filled && !listed.Any(c => p.Collection.Owns(c) || OnSale(c)))
                {
                    pocket.Sealed = true;
                    pocket.Text = SealedWords;
                    return;
                }
                var shown = listed.FirstOrDefault(c => p.Collection.Owns(c)) is uint owned && owned != 0 ? owned : listed.FirstOrDefault(OnSale);
                if (filled) shown = pocket.Copy!.Code;
                if (listed.Count == 1 || shown != 0) pocket.NamedCode = shown != 0 ? shown : listed[0];
                var rest = new SpreadSlot { Rules = slot.Rules.Where(r => r.Kind != SpreadRuleKind.Card).ToList() };
                var cardName = cards?.Get(pocket.NamedCode)?.Name ?? "A named card";
                // card: with more rules on the line: "Dark Magician (Ultra Rare, in a Gem Mint slab)".
                pocket.Text = rest.Rules.Count == 0 ? cardName : $"{cardName} ({string.Join(", ", Qualifiers(rest, setName, rarityInHead: false))})";
                return;
            }
            if (!filled)
            {
                var set = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Set);
                if (set != null)
                {
                    var list = index.Sets.FirstOrDefault(x => string.Equals(x.Set.Info.Code, set.Arg, StringComparison.OrdinalIgnoreCase));
                    if (list == null || list.Sealed) { pocket.Sealed = true; pocket.Text = SealedWords; return; }
                }
                var printed = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Printed);
                if (printed != null && Years(printed.Arg) is var yr && yr != null && yr.Value.from > ctx.ShopYear)
                {
                    pocket.Sealed = true;
                    pocket.Text = SealedWords;
                    return;
                }
            }
            pocket.Text = Words(slot, setName);
        }

        // ---- Checking and stamps ---------------------------------------------------------------------------------

        /// <summary>
        /// Marks every newly open spread open for good (<see cref="SeenKey"/>), then records the stamp of each open spread whose
        /// slots are all filled now and that has none yet ("spread:&lt;id&gt;", dated <paramref name="today"/>, not landed; never
        /// re-tested), and the first counted one's <see cref="FirstSeenPrefix"/> key (once per save). Returns the spread ids
        /// finished by this call, in file order. Writes no ledger line and moves no DP.
        /// </summary>
        public static IReadOnlyList<string> Check(Profile p, SpreadCatalog cat, AlbumIndex index, SpreadContext ctx, DateTime today)
        {
            var finished = new List<string>();
            string date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (!cat.Usable) return finished;
            MarkOpen(p, cat, ctx);
            var pool = PoolOf(index, p.Collection);
            foreach (var s in cat.All)
            {
                if (!p.Seen.Contains(SeenKey(s.Id))) continue;
                var key = StampId(s.Id);
                if (p.Stamps.ContainsKey(key)) continue;
                if (!Match(p, s, index, ctx, pool).Complete) continue;
                p.Stamps[key] = new StampRecord { Id = key, Date = date };
                finished.Add(s.Id);
                if (s.Counts && FirstFinished(p) == null) p.Seen.Add(FirstSeenPrefix + s.Id);
            }
            return finished;
        }

        /// <summary>
        /// Marks every spread whose <c>opens:</c> now hold open for good (<see cref="SeenKey"/>) without matching anything: the
        /// cheap path (shop, trader, van, desk, duel results) calls it through <see cref="AlbumStamps.Check(Profile, AlbumIndex?,
        /// PackCatalog, DateTime, CardUnlocks?, SpreadCatalog?, SpreadContext?)"/>, so a spread that opened stays open through New
        /// Game+ even if the Album wasn't opened meanwhile. Returns the ids opened by this call.
        /// </summary>
        public static IReadOnlyList<string> MarkOpen(Profile p, SpreadCatalog cat, SpreadContext ctx)
        {
            var opened = new List<string>();
            if (!cat.Usable) return opened;
            foreach (var s in cat.All)
                if (!p.Seen.Contains(SeenKey(s.Id)) && IsOpen(p, s, ctx))
                {
                    p.Seen.Add(SeenKey(s.Id));
                    opened.Add(s.Id);
                }
            return opened;
        }

        /// <summary>The first counted spread finished on this save (its id), or null.</summary>
        public static string? FirstFinished(Profile p)
        {
            foreach (var key in p.Seen)
                if (key.StartsWith(FirstSeenPrefix, StringComparison.Ordinal)) return key.Substring(FirstSeenPrefix.Length);
            return null;
        }

        /// <summary>Spreads of the catalog whose stamp is recorded and that count (<c>spread-1</c>, <c>spreads-6</c>): First Pages and the Road don't.</summary>
        public static int FinishedCount(Profile p, SpreadCatalog cat) => !cat.Usable ? 0 : cat.All.Count(s => s.Counts && p.Stamps.ContainsKey(StampId(s.Id)));

        /// <summary>Spread stamps recorded and not landed yet, oldest first (by date, then id).</summary>
        /// <summary>
        /// <see cref="Waiting(Profile)"/> for the spreads this catalog has; nothing when the catalog has problems (its shelf is hidden).
        /// </summary>
        public static IReadOnlyList<StampRecord> Waiting(Profile p, SpreadCatalog cat) =>
            !cat.Usable ? Array.Empty<StampRecord>() : Waiting(p).Where(r => cat.Get(r.Id.Substring(StampPrefix.Length)) != null).ToList();

        public static IReadOnlyList<StampRecord> Waiting(Profile p) =>
            p.Stamps.Values.Where(s => !s.Landed && s.Id.StartsWith(StampPrefix, StringComparison.Ordinal))
                .OrderBy(s => s.Date, StringComparer.Ordinal).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();
    }
}
