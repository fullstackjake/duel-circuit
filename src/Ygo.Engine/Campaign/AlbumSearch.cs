using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// How you like to look at the Album, kept across sessions (JAK-43, docs/dev/ALBUM-NEXT-DESIGN-2026-11-29.md 4.1): the
    /// Cards tab's sort, direction, layout and Every copy, and the Sets tab's shelf and its two sorts. Never filters, chips,
    /// the search box, the page or the cursor. Defaults are v1's. Saved as one optional line, written only when not default:
    /// "albumview sort=Value desc=1 layout=grid every=0 shelf=themes setsort=closest themesort=name". Unknown keys are
    /// ignored (and dropped on the next save); a bad value leaves that key at its default.
    /// </summary>
    public sealed class AlbumView
    {
        public AlbumSort Sort = AlbumSort.SetNumber;
        public bool Descending, Grid, EveryCopy;
        /// <summary>Which shelf the Sets tab shows: one of <see cref="Shelves"/>.</summary>
        public string Shelf = "sets";
        /// <summary>The Sets shelf's sort: one of <see cref="SetSorts"/> (the screen's order: Release, Closest to complete, Most complete, Name).</summary>
        public string SetSort = "release";
        /// <summary>The Themes shelf's sort: one of <see cref="ThemeSorts"/> (the screen's order: Name, Closest to complete, Most complete, Size; v1 opens on Name).</summary>
        public string ThemeSort = "name";

        public static readonly string[] Shelves = { "sets", "themes", "spreads" };
        public static readonly string[] SetSorts = { "release", "closest", "complete", "name" };
        public static readonly string[] ThemeSorts = { "name", "closest", "complete", "size" };

        public const string Key = "albumview";

        /// <summary>Every value is v1's (an unknown word counts as its default): nothing is written.</summary>
        public bool IsDefault => Sort == AlbumSort.SetNumber && !Descending && !Grid && !EveryCopy
                                 && Word(Shelves, Shelf) == Shelves[0] && Word(SetSorts, SetSort) == SetSorts[0] && Word(ThemeSorts, ThemeSort) == ThemeSorts[0];

        /// <summary>A word's place in its list (case ignored; 0, the default, when it isn't there), e.g. the screen's set-sort index.</summary>
        public static int IndexOf(string[] words, string? value)
        {
            for (int i = 0; i < words.Length; i++)
                if (string.Equals(words[i], (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        private static string Word(string[] words, string? value) => words[IndexOf(words, value)];

        /// <summary>The save line (without a newline), or null when <see cref="IsDefault"/>. Every key, in a fixed order.</summary>
        public string? Line()
        {
            if (IsDefault) return null;
            var sort = Enum.IsDefined(typeof(AlbumSort), Sort) ? Sort : AlbumSort.SetNumber;
            return $"{Key} sort={sort} desc={(Descending ? 1 : 0)} layout={(Grid ? "grid" : "pages")} every={(EveryCopy ? 1 : 0)} "
                   + $"shelf={Word(Shelves, Shelf)} setsort={Word(SetSorts, SetSort)} themesort={Word(ThemeSorts, ThemeSort)}";
        }

        /// <summary>Reads the line's words after the key ("sort=Value desc=1 ..."): each known key with a good value is set, anything else is skipped.</summary>
        public static AlbumView Read(string rest)
        {
            var v = new AlbumView();
            foreach (var word in (rest ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = word.IndexOf('=');
                if (eq <= 0 || eq == word.Length - 1) continue;
                var key = word.Substring(0, eq).ToLowerInvariant();
                var value = word.Substring(eq + 1);
                var lower = value.ToLowerInvariant();
                switch (key)
                {
                    case "sort" when value.All(char.IsLetter) && Enum.TryParse<AlbumSort>(value, true, out var sort) && Enum.IsDefined(typeof(AlbumSort), sort):
                        v.Sort = sort; break;
                    case "desc" when lower == "0" || lower == "1": v.Descending = lower == "1"; break;
                    case "layout" when lower == "pages" || lower == "grid": v.Grid = lower == "grid"; break;
                    case "every" when lower == "0" || lower == "1": v.EveryCopy = lower == "1"; break;
                    case "shelf" when Shelves.Contains(lower): v.Shelf = lower; break;
                    case "setsort" when SetSorts.Contains(lower): v.SetSort = lower; break;
                    case "themesort" when ThemeSorts.Contains(lower): v.ThemeSort = lower; break;
                }
            }
            return v;
        }
    }

    /// <summary>What a search tag is: a copy's (all copy tags must hold on one copy), a card's, a rarity, a card type, #missing, or unknown (ignored).</summary>
    public enum AlbumTagKind { Copy, Card, Rarity, CardType, Missing, Unknown }

    /// <summary>
    /// One "#word" in the search box: its word (lower case, no '#', a trailing "'s" dropped), kind, whether "-" negates it,
    /// #missing's set code, and <see cref="Typed"/>, the box's own text for it (e.g. "-#Pharaoh's", "#missing mrd"), so a
    /// chip's × can take out exactly what was typed.
    /// </summary>
    public sealed class AlbumTag
    {
        public string Word = "";
        public AlbumTagKind Kind;
        public bool Not;
        public string Arg = "";
        /// <summary>The words as typed, "-" and "#" included; #missing with its code is both words joined by one space.</summary>
        public string Typed = "";
    }

    /// <summary>
    /// The Cards tab's search box, read (<see cref="AlbumSearch.Parse"/>): its tags in box order (unknown ones included, and
    /// ignored), the name words left over joined into one phrase as v1 searches, the name words "-" negates, #missing's set
    /// code, how the box was read and the hint line. The tags are worked out into flags once, on first use (Parse does it):
    /// change <see cref="Tags"/> after that and the search doesn't see it.
    /// </summary>
    public sealed class AlbumSearchParse
    {
        public List<AlbumTag> Tags = new();
        /// <summary>The name words left over, joined with one space (v1's search: a name part or the start of a set code).</summary>
        public string Name = "";
        /// <summary>"-dragon": cards the word would find are left out (lower case as typed).</summary>
        public List<string> NotWords = new();
        /// <summary>"#missing MRD" -> "MRD" (upper case): the screen opens that set's checklist on Missing only; every other word is ignored.</summary>
        public string MissingSet = "";
        /// <summary>"Reading: #slab · #secret · name 'dragon'" ("" when the box has no tag and no "-" word).</summary>
        public string Reading = "";
        /// <summary>Unknown tags (with the closest tag), #missing without a code, words #missing ignores ("" when none).</summary>
        public string Hint = "";

        /// <summary>The box is read as tags (a tag or a "-" word): <see cref="AlbumIndex.Pockets"/> applies them; otherwise it searches as v1.</summary>
        public bool HasTags => Tags.Count > 0 || NotWords.Count > 0;

        // The tags as flags, worked out once (AlbumSearch.Compile): copy tags as bit masks (bit = index in CopyTags), rarities
        // as a want / refuse table by rarity, card types as words, #wish as +1 / -1.
        internal bool Compiled;
        internal int CopyWant, CopyRefuse;
        internal bool[]? RarityOk, RarityRefused;
        internal string[] TypeWant = Array.Empty<string>(), TypeRefuse = Array.Empty<string>();
        internal int Wish;
        internal bool NeedsShown;
    }

    /// <summary>A copy's facts the index knows (the chips' own): a spare (<see cref="Collection.Spares"/>), picked in a saved deck, new since the last close, an original text, placed on the front page or a stand.</summary>
    public readonly struct AlbumCopyFacts
    {
        public readonly bool Spare, Picked, New, Original, Shown;

        public AlbumCopyFacts(bool spare, bool picked, bool isNew, bool original, bool shown)
        {
            Spare = spare;
            Picked = picked;
            New = isNew;
            Original = original;
            Shown = shown;
        }
    }

    /// <summary>
    /// The Cards tab's "#" search tags (JAK-43, docs/dev/ALBUM-NEXT-DESIGN-2026-11-29.md 4.2; owner: tags start with '#').
    /// A word starting with '#' and then a letter is a tag ("#2" is name text: Luster Dragon #2); every other word searches
    /// names and set codes as v1. Each tag uses exactly the predicate of its chip or filter (#slab the Slabs chip, #spare
    /// Spares, #picked Picked, #desk At desk, #original Original text, #new New, #wish Wishlist, a rarity word the Rarity
    /// filter, a card type the Card type filter). Tags AND each other, the name, the chips and the filters, except that rarity
    /// tags OR each other and card-type tags OR each other. "-" negates a tag or a name word (not inside a "-…-" span, as card
    /// names write them: "-Assault-", "-Invasive Alien Species-" are name text). Copy tags (rarities included) must all hold on the same copy; a negative one removes copies.
    /// </summary>
    public static class AlbumSearch
    {
        /// <summary>The copy tags, in the order the closest-tag hint prefers.</summary>
        public static readonly string[] CopyTags = { "slab", "raw", "gem", "mint", "foil", "spare", "picked", "desk", "original", "new", "gift", "front" };
        public static readonly string[] CardTags = { "wish" };
        /// <summary>The card-type tags: the Card type filter's words (<c>#normal</c> is the card type, not Normal Parallel Rare).</summary>
        public static readonly string[] TypeTags = { "monster", "spell", "trap", "normal", "effect", "ritual", "fusion", "synchro", "xyz", "link", "pendulum" };
        public const string MissingTag = "missing";
        public const string MissingAloneHint = "Add a set code: #missing MRD";

        private const int Slab = 0, Raw = 1, Gem = 2, Mint = 3, Foil = 4, Spare = 5, Picked = 6, Desk = 7, Original = 8, New = 9, Gift = 10, Front = 11;

        private static readonly Dictionary<string, HashSet<Rarity>> RarityWords = BuildRarityWords();
        private static readonly int RarityCount = Enum.GetValues(typeof(Rarity)).Cast<Rarity>().Max(r => (int)r) + 1;
        /// <summary>Whether each rarity's finish isn't plain (#foil), by rarity.</summary>
        private static readonly bool[] Foiled = Enumerable.Range(0, RarityCount).Select(i => !Rarities.FinishOf((Rarity)i).IsPlain).ToArray();

        /// <summary>Every word that is a rarity tag ("secret", "gold", "ghost", "ultra", "parallel"...).</summary>
        public static IReadOnlyCollection<string> RarityTags => RarityWords.Keys;

        private static Dictionary<string, HashSet<Rarity>> BuildRarityWords()
        {
            var words = new Dictionary<string, HashSet<Rarity>>(StringComparer.Ordinal);
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
                foreach (var w in NameWords(Rarities.Name(r)))
                {
                    if (CopyTags.Contains(w) || CardTags.Contains(w) || TypeTags.Contains(w) || w == MissingTag) continue;
                    if (!words.TryGetValue(w, out var set)) words[w] = set = new HashSet<Rarity>();
                    set.Add(r);
                }
            return words;
        }

        /// <summary>A rarity name's words: lower case, "'s" dropped, split at anything but a letter ("Ghost/Gold Rare": ghost, gold, rare).</summary>
        private static IEnumerable<string> NameWords(string name)
        {
            var t = name.ToLowerInvariant().Replace("'s", "").Replace("’s", "");
            var sb = new StringBuilder();
            foreach (var ch in t + " ")
            {
                if (char.IsLetter(ch)) { sb.Append(ch); continue; }
                if (sb.Length > 0) yield return sb.ToString();
                sb.Clear();
            }
        }

        /// <summary>The rarities a rarity tag means (every rarity whose name has that word); empty for any other word.</summary>
        public static IReadOnlyCollection<Rarity> RaritiesFor(string word) =>
            RarityWords.TryGetValue(Normal(word), out var set) ? set : (IReadOnlyCollection<Rarity>)Array.Empty<Rarity>();

        /// <summary>A tag word as matched: lower case, no '#', a trailing "'s" dropped ("#Pharaoh's" = "pharaoh").</summary>
        private static string Normal(string word)
        {
            var w = (word ?? "").Trim().TrimStart('#').ToLowerInvariant();
            if (w.EndsWith("'s", StringComparison.Ordinal) || w.EndsWith("’s", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 2);
            return w;
        }

        /// <summary>What a tag word is (Unknown: none of the tags).</summary>
        public static AlbumTagKind KindOf(string word)
        {
            var w = Normal(word);
            if (CopyTags.Contains(w)) return AlbumTagKind.Copy;
            if (CardTags.Contains(w)) return AlbumTagKind.Card;
            if (TypeTags.Contains(w)) return AlbumTagKind.CardType;
            if (w == MissingTag) return AlbumTagKind.Missing;
            if (RarityWords.ContainsKey(w)) return AlbumTagKind.Rarity;
            return AlbumTagKind.Unknown;
        }

        /// <summary>Every known tag word: copy, card, card-type, #missing, then the rarity words.</summary>
        public static IEnumerable<string> AllTags => CopyTags.Concat(CardTags).Concat(TypeTags).Append(MissingTag).Concat(RarityWords.Keys);

        /// <summary>The known tag closest to a word (edit distance; ties to the earlier in <see cref="AllTags"/>).</summary>
        public static string Closest(string word)
        {
            var w = Normal(word);
            string best = CopyTags[0];
            int bestD = int.MaxValue;
            foreach (var t in AllTags)
            {
                int d = Distance(w, t);
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        private static int Distance(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                (prev, cur) = (cur, prev);
            }
            return prev[b.Length];
        }

        /// <summary>
        /// A set code after #missing, as its set prefix (<see cref="PrintingIndex.SetPrefix"/>: "MRD-EN" and "LOB-E" are MRD and
        /// LOB): a prefix of 2 to 8 letters and digits, and after a dash only letters and digits; null when the word isn't one.
        /// </summary>
        private static string? SetCodeOf(string word)
        {
            var prefix = PrintingIndex.SetPrefix(word);
            if (prefix.Length < 2 || prefix.Length > 8 || !prefix.All(char.IsLetterOrDigit)) return null;
            if (prefix.Length < word.Length && !word.Substring(prefix.Length + 1).All(char.IsLetterOrDigit)) return null;
            return prefix.ToUpperInvariant();
        }

        /// <summary>A "-" word: "-" then more ("-dragon"; a lone "-" is name text).</summary>
        private static bool Dashed(string word) => word.Length > 1 && word[0] == '-';

        /// <summary>
        /// The words inside a "-…-" span, as card names write them ("-Assault-", "-Invasive Alien Species-"): from a "-" word
        /// (not "-#tag") to the nearest word (itself included) ending in "-", with no tag or other "-" word between ("-dragon
        /// -assault-": only "-assault-"). They are name text as a whole.
        /// </summary>
        private static bool[] Spans(string[] words)
        {
            var span = new bool[words.Length];
            for (int i = 0; i < words.Length; i++)
            {
                if (span[i] || !Dashed(words[i]) || IsTagWord(words[i].Substring(1))) continue;
                for (int j = i; j < words.Length; j++)
                {
                    var w = words[j];
                    if (j > i && (IsTagWord(w) || Dashed(w))) break; // a tag, or another "-" word (it opens its own span)
                    if (w.Length > 1 && w[w.Length - 1] == '-')
                    {
                        for (int k = i; k <= j; k++) span[k] = true;
                        break;
                    }
                }
            }
            return span;
        }

        /// <summary>A word (its "-" taken off) that is a tag: '#', then nothing or anything but a digit ("#2" is name text: Jinzo #7).</summary>
        private static bool IsTagWord(string word) => word.Length > 0 && word[0] == '#' && (word.Length == 1 || !char.IsDigit(word[1]));

        private static readonly char[] Spaces = { ' ', '\t', '\n', '\r' };

        /// <summary>
        /// Reads the search box: words split at spaces; "#word" a tag, "-#word" a negated tag, "-word" a negated name word;
        /// "#" and a digit ("#2"), a "-…-" span ("-Assault-", "-Invasive Alien Species-") and a lone "-" are name text; the
        /// other words join into the name phrase. "#missing CODE" (a region suffix allowed: "MRD-EN" is MRD) sets <see cref="AlbumSearchParse.MissingSet"/> (every other word is then ignored,
        /// with a hint); "#missing" with no code does nothing and hints "Add a set code: #missing MRD". An unknown tag is
        /// ignored, never name text, and the hint names the closest tag.
        /// </summary>
        public static AlbumSearchParse Parse(string box)
        {
            var p = new AlbumSearchParse();
            var words = (box ?? "").Split(Spaces, StringSplitOptions.RemoveEmptyEntries);
            var inSpan = Spans(words);
            var name = new List<string>();
            var hints = new List<string>();
            bool missingAlone = false;
            for (int i = 0; i < words.Length; i++)
            {
                var raw = words[i];
                if (inSpan[i]) { name.Add(raw); continue; }
                bool not = Dashed(raw);
                var word = not ? raw.Substring(1) : raw;
                if (!IsTagWord(word))
                {
                    if (not) p.NotWords.Add(word.ToLowerInvariant());
                    else name.Add(raw);
                    continue;
                }
                var tagWord = Normal(word);
                var kind = KindOf(tagWord);
                var tag = new AlbumTag { Word = tagWord, Kind = kind, Not = not, Typed = raw };
                if (kind == AlbumTagKind.Missing)
                {
                    tag.Not = false; // "-#missing" means #missing: there is nothing to leave out
                    if (i + 1 < words.Length && !inSpan[i + 1] && SetCodeOf(words[i + 1]) is string code)
                    {
                        tag.Typed = raw + " " + words[++i];
                        tag.Arg = code;
                        if (p.MissingSet.Length == 0) p.MissingSet = tag.Arg;
                    }
                    else missingAlone = true;
                }
                else if (kind == AlbumTagKind.Unknown)
                    hints.Add(tagWord.Length == 0 ? $"Add a word after #, like #{CopyTags[0]}" : $"No tag #{tagWord}: did you mean #{Closest(tagWord)}?");
                if (kind == AlbumTagKind.Missing || kind == AlbumTagKind.Unknown || !p.Tags.Any(t => t.Kind == kind && t.Word == tagWord && t.Not == tag.Not))
                    p.Tags.Add(tag);
            }
            p.Name = string.Join(" ", name);
            Compile(p);

            if (p.MissingSet.Length > 0)
            {
                p.Reading = $"Reading: #missing {p.MissingSet}";
                bool others = name.Count > 0 || p.NotWords.Count > 0
                              || p.Tags.Any(t => !(t.Kind == AlbumTagKind.Missing && t.Arg == p.MissingSet));
                p.Hint = others ? $"#missing {p.MissingSet} opens that set's checklist: the other words are ignored" : "";
                return p;
            }
            if (missingAlone) hints.Insert(0, MissingAloneHint);
            var parts = new List<string>();
            foreach (var t in p.Tags)
                if (t.Kind != AlbumTagKind.Unknown && t.Kind != AlbumTagKind.Missing) parts.Add($"{(t.Not ? "-" : "")}#{t.Word}");
            if (p.Name.Length > 0) parts.Add($"name '{p.Name}'");
            foreach (var w in p.NotWords) parts.Add($"not name '{w}'");
            p.Reading = p.HasTags && parts.Count > 0 ? "Reading: " + string.Join(" · ", parts) : "";
            p.Hint = string.Join(" · ", hints.Distinct());
            return p;
        }

        /// <summary>Works the tags out into flags once (Parse does it; a parse built by hand gets it on first use).</summary>
        private static void Compile(AlbumSearchParse p)
        {
            p.CopyWant = p.CopyRefuse = 0;
            p.Wish = 0;
            p.RarityOk = p.RarityRefused = null;
            var typeWant = new List<string>();
            var typeRefuse = new List<string>();
            foreach (var t in p.Tags)
            {
                var w = Normal(t.Word);
                switch (t.Kind)
                {
                    case AlbumTagKind.Copy:
                        int bit = Array.IndexOf(CopyTags, w);
                        if (bit < 0) break;
                        if (t.Not) p.CopyRefuse |= 1 << bit;
                        else p.CopyWant |= 1 << bit;
                        break;
                    case AlbumTagKind.Rarity:
                        if (!RarityWords.TryGetValue(w, out var set)) break;
                        var table = t.Not ? (p.RarityRefused ??= new bool[RarityCount]) : (p.RarityOk ??= new bool[RarityCount]);
                        foreach (var r in set) table[(int)r] = true;
                        break;
                    case AlbumTagKind.CardType:
                        (t.Not ? typeRefuse : typeWant).Add(w);
                        break;
                    case AlbumTagKind.Card:
                        if (w == "wish") p.Wish = t.Not ? (p.Wish == 1 ? 2 : -1) : (p.Wish == -1 ? 2 : 1); // 2: both, nothing passes
                        break;
                }
            }
            p.TypeWant = typeWant.ToArray();
            p.TypeRefuse = typeRefuse.ToArray();
            p.NeedsShown = ((p.CopyWant | p.CopyRefuse) & (1 << Front)) != 0;
            p.Compiled = true;
        }

        /// <summary>Whether the box needs <see cref="Parse"/> (it has a tag word or a "-" word); otherwise v1's plain search.</summary>
        public static bool MayHaveTags(string? box)
        {
            if (string.IsNullOrEmpty(box) || (box!.IndexOf('#') < 0 && box.IndexOf('-') < 0)) return false;
            var words = box.Split(Spaces, StringSplitOptions.RemoveEmptyEntries);
            var inSpan = Spans(words);
            for (int i = 0; i < words.Length; i++)
                if (!inSpan[i] && (Dashed(words[i]) || IsTagWord(words[i]))) return true;
            return false;
        }

        /// <summary>One copy tag on one copy (the chip's predicate where it has one).</summary>
        public static bool CopyTag(string word, CardCopy copy, in AlbumCopyFacts facts) => CopyBit(Array.IndexOf(CopyTags, Normal(word)), copy, facts);

        private static bool CopyBit(int bit, CardCopy copy, in AlbumCopyFacts facts)
        {
            switch (bit)
            {
                case Slab: return copy.IsSlab;                                        // the Slabs chip
                case Raw: return !copy.IsSlab;                                        // Slab == 0
                case Gem: return copy.Slab == 10;                                     // a raw copy never shows 10
                case Mint: return copy.Shown >= 9;
                case Foil: return (int)copy.Rarity < Foiled.Length && Foiled[(int)copy.Rarity]; // Rarities.FinishOf isn't plain, whatever the display setting
                case Spare: return facts.Spare;                                       // the Spares chip (Collection.Spares)
                case Picked: return facts.Picked;                                     // the Picked chip
                case Desk: return copy.AtDesk;                                        // the At desk chip
                case Original: return facts.Original;                                 // the Original text chip
                case New: return facts.New;                                           // the New chip
                case Gift: return copy.IsKeepsake || copy.Paid <= 0;                  // SellDesk refuses it as a gift (keepsakes included)
                case Front: return facts.Shown;                                       // AlbumFront.IsShown
                default: return false;
            }
        }

        /// <summary>
        /// Whether one copy passes every copy tag of the box (copy tags and rarity tags; card tags are <see cref="CardPasses"/>'):
        /// each positive copy tag holds, no negative one does, its rarity is one of the positive rarity tags' (any of them,
        /// when there are any) and none of the negative ones'.
        /// </summary>
        public static bool CopyPasses(AlbumSearchParse p, CardCopy copy, in AlbumCopyFacts facts)
        {
            if (!p.Compiled) Compile(p);
            int r = (int)copy.Rarity;
            if (p.RarityOk != null && (r >= p.RarityOk.Length || !p.RarityOk[r])) return false;
            if (p.RarityRefused != null && r < p.RarityRefused.Length && p.RarityRefused[r]) return false;
            int asked = p.CopyWant | p.CopyRefuse;
            for (int bit = 0; asked >> bit != 0; bit++)
            {
                if ((asked & (1 << bit)) == 0) continue;
                bool holds = CopyBit(bit, copy, facts);
                if ((p.CopyWant & (1 << bit)) != 0 && !holds) return false;
                if ((p.CopyRefuse & (1 << bit)) != 0 && holds) return false;
            }
            return true;
        }

        /// <summary>Whether a card passes the box's card tags: #wish (the Wishlist chip) and the card types (the Card type filter's words; positives OR each other).</summary>
        public static bool CardPasses(AlbumSearchParse p, CardInfo? info, bool wanted)
        {
            if (!p.Compiled) Compile(p);
            if (p.Wish == 2 || (p.Wish == 1 && !wanted) || (p.Wish == -1 && wanted)) return false;
            foreach (var t in p.TypeRefuse)
                if (AlbumIndex.IsType(info, t)) return false;
            if (p.TypeWant.Length == 0) return true;
            foreach (var t in p.TypeWant)
                if (AlbumIndex.IsType(info, t)) return true;
            return false;
        }

        /// <summary>The box has a copy tag that needs the front page (#front): the index works out the shown ids only then.</summary>
        internal static bool NeedsShown(AlbumSearchParse p)
        {
            if (!p.Compiled) Compile(p);
            return p.NeedsShown;
        }
    }
}
