using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Cards the card data renumbered (campaign/card-renumbers.txt): a card first released under a temporary pre-release
    /// number gets its official number later, and EDOPro drops the old one. Everything of the player's that holds a card id
    /// reads an old id as its new one as it loads ("Old saves must load. Migrate, don't break."):
    /// <list type="bullet">
    /// <item>the save (<see cref="SaveLines"/>, called by <see cref="Profile.Load"/>): the fields that hold card ids, by an
    /// allowlist (<see cref="KeysWithIds"/>; nothing else on any line changes): the collection's copies (rarity, grade, printing,
    /// keepsake kept), the wishlist, set completion, the Album's front and shelf, stakes, Moth's rail and van shelf, alley and
    /// bracket opponents' cards, the story queue's grants, the Scorebook's cards and hands, Time Capsule decks and packs, and
    /// Last call's offer; a card listed under both ids on a wishlist (the larger count) or the Scorebook's card table (added
    /// up) is merged;</item>
    /// <item>deck files (<see cref="Migrate(Deck)"/>, called by <see cref="Deck.ParseYdk"/>): mods/decks, the save's
    /// recipes, the editor's recovery copy, YDKE links; the Main, Extra and Side lists, starters, Ban Passes, the "#current"
    /// note and the copy pins;</item>
    /// <item>replays (<see cref="Map"/> on each deck id as <c>Replay</c> reads it, and on a declared card's id as
    /// <c>ReplayDuelist</c> plays the answer back), the "seen" log, imported .ydk files, and in the app the editor's
    /// favorites, the art-style choices and pictures still named by an old id (<see cref="OldIdsOf"/>).</item>
    /// </list>
    /// Mapping is idempotent (chains are followed to the newest id, so a mapped id never maps again), never adds or drops
    /// a card, and never touches DP. With no table (<see cref="Empty"/>, the default) nothing changes.
    /// </summary>
    public sealed class CardRenumbers
    {
        public const string FileName = "card-renumbers.txt";

        public static readonly CardRenumbers Empty = new CardRenumbers(new Dictionary<uint, uint>());

        private static volatile CardRenumbers _current = Empty;

        /// <summary>The table loads use (the app and the harness set it once at start, <see cref="Use"/>); <see cref="Empty"/> until then.</summary>
        public static CardRenumbers Current => _current;

        /// <summary>Makes <paramref name="table"/> the one loads use (null: <see cref="Empty"/>).</summary>
        public static void Use(CardRenumbers? table) => _current = table ?? Empty;

        private readonly Dictionary<uint, uint> _map;

        private readonly Dictionary<uint, uint[]> _olds;

        private CardRenumbers(Dictionary<uint, uint> map)
        {
            _map = map;
            _olds = map.GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.Select(p => p.Key).OrderBy(c => c).ToArray());
        }

        /// <summary>Old id to new id, chains followed (every value is an id no pair renumbers).</summary>
        public IReadOnlyDictionary<uint, uint> Pairs => _map;

        public int Count => _map.Count;
        public bool IsEmpty => _map.Count == 0;

        /// <summary>The id a card goes by now: its new id if it was renumbered, else itself.</summary>
        public uint Map(uint code) => _map.TryGetValue(code, out var to) ? to : code;

        public bool IsOld(uint code) => _map.ContainsKey(code);

        /// <summary>The old ids a card went by before (none for most cards): for files still named by an old id, such as a picture.</summary>
        public IReadOnlyList<uint> OldIdsOf(uint code) => _olds.TryGetValue(code, out var olds) ? olds : Array.Empty<uint>();

        // ---- The table ---------------------------------------------------------------------------------------------

        /// <summary>The table at <paramref name="path"/>; <see cref="Empty"/> when the file is missing or can't be read.</summary>
        public static CardRenumbers Load(string path)
        {
            try { return File.Exists(path) ? Parse(File.ReadAllText(path)) : Empty; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { return Empty; }
        }

        /// <summary>
        /// Reads the table's text: "&lt;old&gt; &lt;new&gt;" per line, "#" starts a comment. A malformed line, a 0, an id mapped to itself,
        /// and a second pair for an old id already listed (the first one stands) are skipped. Chains are followed to their end;
        /// a loop is dropped whole.
        /// </summary>
        public static CardRenumbers Parse(string text)
        {
            var raw = new Dictionary<uint, uint>();
            foreach (var line0 in (text ?? "").Split('\n'))
            {
                var line = line0;
                var hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                var f = line.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length != 2 || !uint.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out var from)
                    || !uint.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out var to) || from == 0 || to == 0 || from == to) continue;
                if (!raw.ContainsKey(from)) raw[from] = to;
            }
            var map = new Dictionary<uint, uint>();
            foreach (var from in raw.Keys)
            {
                var seen = new HashSet<uint> { from };
                var to = raw[from];
                bool loop = false;
                while (raw.TryGetValue(to, out var next))
                {
                    if (!seen.Add(to)) { loop = true; break; }
                    to = next;
                }
                if (!loop && to != from) map[from] = to;
            }
            return map.Count == 0 ? Empty : new CardRenumbers(map);
        }

        // ---- Text: card ids inside a word ------------------------------------------------------------------------------

        /// <summary>
        /// <paramref name="text"/> with every old id in it replaced: an id is a whole run of digits, not next to another digit or a
        /// ".", standing alone or in a field like "100458001x2", "100458001@Rare", "1,2,3" or "100458001:0:5". For text known to
        /// hold card ids (a deck note, one field of a save line): never run it over text that may hold other numbers.
        /// </summary>
        public string MapText(string text)
        {
            if (IsEmpty || string.IsNullOrEmpty(text)) return text;
            StringBuilder? sb = null;
            int i = 0, copied = 0;
            while (i < text.Length)
            {
                if (text[i] < '0' || text[i] > '9') { i++; continue; }
                int start = i;
                while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
                bool dot = (start > 0 && text[start - 1] == '.') || (i < text.Length && text[i] == '.');
                if (dot || i - start > 10 || !uint.TryParse(text.Substring(start, i - start), NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                    || !_map.TryGetValue(code, out var to)) continue;
                sb ??= new StringBuilder(text.Length + 8);
                sb.Append(text, copied, start - copied).Append(to.ToString(CultureInfo.InvariantCulture));
                copied = i;
            }
            if (sb == null) return text;
            sb.Append(text, copied, text.Length - copied);
            return sb.ToString();
        }

        /// <summary>The word if it is exactly an old id, mapped; else the word itself.</summary>
        private string MapWord(string word) =>
            word.Length <= 10 && word.All(c => c >= '0' && c <= '9') && uint.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            && _map.TryGetValue(code, out var to) ? to.ToString(CultureInfo.InvariantCulture) : word;

        /// <summary>Moth's van shelf keys, "code.rarity.grade,...": the code before each item's first "." mapped.</summary>
        private string MapShelfKeys(string word)
        {
            var items = word.Split(',');
            bool changed = false;
            for (int n = 0; n < items.Length; n++)
            {
                var dot = items[n].IndexOf('.');
                var code = dot < 0 ? items[n] : items[n].Substring(0, dot);
                var mapped = MapWord(code);
                if (ReferenceEquals(mapped, code)) continue;
                items[n] = mapped + (dot < 0 ? "" : items[n].Substring(dot));
                changed = true;
            }
            return changed ? string.Join(",", items) : word;
        }

        // ---- The save: an allowlist of the fields that hold card ids -------------------------------------------------

        /// <summary>How a save field holds card ids.</summary>
        private enum Field
        {
            /// <summary>The word is one card id.</summary>
            Id,
            /// <summary>The word holds ids in a list or a compound ("a,b,c", "idxN", "id@Rarity", "id:rarity"): <see cref="MapText"/>.</summary>
            Ids,
            /// <summary>This word and every later one hold ids as <see cref="Ids"/> does (a deck as text, a payload).</summary>
            IdsFrom,
            /// <summary>Moth's van shelf keys, "code.rarity.grade,...".</summary>
            ShelfKeys,
        }

        /// <summary>
        /// The save lines that hold card ids, by key: each field's word (counted from the key, 0) and how it holds them. Only these
        /// words are ever rewritten; every other word (DP, the ledger, counts, prices, seeds, names) is left exactly as it is, even
        /// when its value equals an old id. A key here or in <see cref="KeysWithoutIds"/> is every key <see cref="Profile.Save"/>
        /// writes (<c>--renumber-test</c> checks it): a new save line goes in one of the two.
        /// </summary>
        private static readonly Dictionary<string, (int word, Field how)[]> IdFields = new Dictionary<string, (int, Field)[]>(StringComparer.Ordinal)
        {
            // copy <code> <rarity> <grade> <seed> <id> <source> <paid> <slab> <floor> <subs> <ready> [<text id> <set> <printed> [<keepsake>]]
            ["copy"] = new[] { (1, Field.Id), (12, Field.Id) },
            ["anteyours"] = new[] { (1, Field.Id), (12, Field.Id) },           // the copy fields
            ["rail"] = new[] { (3, Field.Id), (14, Field.Id) },                // rail <price> <expires> <copy fields>
            ["card"] = new[] { (1, Field.Id) },                                // card <code> <rarity> <copies> (a save from before copies)
            ["stake"] = new[] { (3, Field.Id) },                               // stake <owner> <i> <code> <rarity> <grade> <slab> <seed> <flag> [...]
            ["antetheirs"] = new[] { (1, Field.Id) },                          // the stake fields
            ["wish"] = new[] { (1, Field.Id) },                                // wish <code> <copies wanted>
            ["notebook"] = new[] { (1, Field.Id) },                            // notebook <code> <rarity> <nine misses> <gem misses> (JAK-160)
            ["setdone"] = new[] { (2, Field.Id) },                             // setdone <set> <code>
            ["front"] = new[] { (3, Field.Id) },                               // front <slot> <copy id> <code>
            ["shelf"] = new[] { (3, Field.Id) },
            ["storyqgrant"] = new[] { (2, Field.Id) },                         // storyqgrant <kind> <code> <rarity> ... (texts kept)
            ["alleyopp"] = new[] { (8, Field.Ids), (9, Field.Ids) },           // alleyopp <table> <seat> <night> <kind> <character> <base> <tint> <added> <cut> <handle>
            ["unlisted"] = new[] { (5, Field.Ids), (6, Field.Ids) },           // unlisted <key> <table> <kind> <base> <added> <cut> <handle>
            ["bracketsplash"] = new[] { (5, Field.Ids), (6, Field.Ids) },      // bracketsplash <i> <from> <base> <tint> <added> <cut> <handle>
            ["vanshelf"] = new[] { (3, Field.ShelfKeys) },                     // vanshelf <epoch> <slots> <code.rarity.grade,...>
            ["careercard"] = new[] { (1, Field.Id) },                          // careercard <code> <plays> <finishes>
            ["careerhand"] = new[] { (2, Field.Ids) },                         // careerhand <date> <main ids> <name>
            ["capsulepin"] = new[] { (5, Field.IdsFrom) },                     // capsulepin <box> <level> <counter> | <idxN ...> | <idxN ...>
            ["capsulerunpack"] = new[] { (3, Field.IdsFrom) },                 // capsulerunpack <k> <set> <code@Rarity> ...
            ["capsulerundeck"] = new[] { (1, Field.IdsFrom) },                 // capsulerundeck <idxN ...> | <idxN ...>
            ["calendarlast"] = new[] { (5, Field.IdsFrom) },                   // calendarlast <day> <kind> <price> <bought> <payload: a code, codes or "year code:rarity,...">
        };

        /// <summary>The save lines with no card id in them (left exactly as they are). See <see cref="IdFields"/>.</summary>
        public static IReadOnlyCollection<string> KeysWithoutIds { get; } = new HashSet<string>(StringComparer.Ordinal)
        {
            // Profile.Save
            "version", "started", "dp", "deck", "packs", "exp", "tokens", "bought", "partner", "partnerdeck", "eralimited", "poster", "cycle",
            "unlocks", "unlock", "bountyowed", "library", "libwin", "libbuilt", "libdeck", "matown", "mat", "engrave", "spent", "earned",
            "seen", "win", "loss", "match", "streak", "recipeseq", "recipeat", "deckused", "circuits", "tagcups", "wishfor", "album",
            "plate", "albumstamp", "albumcover", "albumwear", AlbumView.Key, "bandlevel", "shopvisits", "shopseen", "arrival", "voice",
            "copies", "duels", "market",
            // The story queue (its grants' texts are kept as written)
            "storyq", "storyqevent", "storyqfill",
            // Brackets and live duels
            "brackets", "nlowed", "locals", "bracket", "bracketforfeit", "bracketsize", "bracketgames", "bracketslot", "bracketresult", "liveduel",
            // The Back Alley
            "alley", "alleyduels", "ante", "alleytable", "alleybracket", "headliner", "binder", "antelive", "vanused",
            // The Champion's Ladder
            LadderState.WinLine, LadderState.SittingLine,
            // The Borrowed Road (deck names and ids, seeds, souvenirs)
            "road", "roadcleared", "roadlog", "roadsouv", "roadequip", "roadbeat", "roadheld", "roadreroll", "roadlive", "roadrun", "roadlist", "roadroute",
            // Gus's Time Capsule
            "capsule", "capsulebox", "capsulemet", "capsulelog", "capsuleframe", "capsulerun", "capsulerunmet", "capsulerunseats", "capsulelive",
            "capsulerundeposit",
            // The Scorebook
            "careersince", "careerbf", "career", "careerbest", "careerdeck", "careerpartner", "acc", "title", "accday", "accweek",
            "careerday", "careerweek", "careerweekset", "careerlast",
            // The week at Gus's
            "calendar", "calendarseen", "calendarevent", "calendarpick", "calendarbought", "calendardaily", "calendarpaid", "calendarfl",
            "calendarot", "calendarlastwas",
            // The Weekend Cup
            "weekend", "weekendprize", "weekendseat", "weekendtable", "weekendcut", "weekendpaid", "weekendlive", "weekendowed", "weekendboard",
        };

        /// <summary>The save lines that hold card ids (see <see cref="IdFields"/>).</summary>
        public static IReadOnlyCollection<string> KeysWithIds => IdFields.Keys;

        /// <summary>
        /// Save lines keyed by a card whose counts merge when a card is there under both ids: key to the count words and whether they
        /// add up (the Scorebook's plays and finishes) or the larger stands (a wishlist's copies wanted: a target, not a tally).
        /// </summary>
        private static readonly Dictionary<string, (int[] words, bool sum)> Merged = new Dictionary<string, (int[], bool)>(StringComparer.Ordinal)
        {
            ["wish"] = (new[] { 2 }, false),            // wish <code> <copies wanted>
            ["careercard"] = (new[] { 2, 3 }, true),    // careercard <code> <plays> <finishes>
        };

        /// <summary>One save line with the card ids in its <see cref="IdFields"/> mapped (spaces kept as they are).</summary>
        private string MapSaveLine(string line, (int word, Field how)[] fields)
        {
            var sb = new StringBuilder(line.Length + 8);
            bool changed = false;
            int word = -1, i = 0;
            while (i < line.Length)
            {
                if (line[i] == ' ') { sb.Append(' '); i++; continue; }
                int start = i;
                while (i < line.Length && line[i] != ' ') i++;
                var w = line.Substring(start, i - start);
                word++;
                var mapped = w;
                foreach (var (at, how) in fields)
                {
                    if (how == Field.IdsFrom ? word < at : word != at) continue;
                    mapped = how switch { Field.Id => MapWord(w), Field.ShelfKeys => MapShelfKeys(w), _ => MapText(w) };
                    break;
                }
                changed |= !ReferenceEquals(mapped, w);
                sb.Append(mapped);
            }
            return changed ? sb.ToString() : line;
        }

        /// <summary>
        /// A save's lines (profile.txt, as <see cref="Profile.Load"/> reads it) with every old card id replaced by its new one, in
        /// the fields that hold card ids only (<see cref="IdFields"/>); every other line and word is kept as it is. Where a wishlist
        /// line or the Scorebook's card line then names a card twice (it was saved under both ids), the two become one line
        /// (<see cref="Merged"/>). A save without an old id reads exactly as before.
        /// </summary>
        public List<string> SaveLines(IEnumerable<string> lines)
        {
            var result = new List<string>();
            if (IsEmpty) { result.AddRange(lines); return result; }
            var changed = new HashSet<int>();
            foreach (var raw in lines)
            {
                var trimmed = raw.TrimStart();
                var space = trimmed.IndexOf(' ');
                var key = space < 0 ? trimmed : trimmed.Substring(0, space);
                if (trimmed.Length == 0 || trimmed[0] == '#' || !IdFields.TryGetValue(key, out var fields)) { result.Add(raw); continue; }
                var mapped = MapSaveLine(raw, fields);
                if (!ReferenceEquals(mapped, raw)) changed.Add(result.Count);
                result.Add(mapped);
            }
            if (changed.Count == 0) return result;
            // Merge: a card under both ids on a merged line (only groups a mapped line joined; a hand-edited duplicate stays as it was).
            var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int n = 0; n < result.Count; n++)
            {
                var w = result[n].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2 || !Merged.TryGetValue(w[0], out var rule) || w.Length != rule.words.Max() + 1) continue;
                var id = w[0] + " " + w[1];
                if (!groups.TryGetValue(id, out var list)) groups[id] = list = new List<int>();
                list.Add(n);
            }
            var drop = new HashSet<int>();
            foreach (var list in groups.Values)
            {
                if (list.Count < 2 || !list.Any(changed.Contains)) continue;
                var first = result[list[0]].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var (words, sum) = Merged[first[0]];
                var total = new long[words.Length];
                bool ok = true;
                for (int g = 0; g < list.Count; g++)
                {
                    var w = result[list[g]].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int s = 0; s < words.Length; s++)
                        if (!long.TryParse(w[words[s]], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v)) ok = false;
                        else total[s] = sum ? total[s] + v : g == 0 ? v : Math.Max(total[s], v);
                }
                if (!ok) continue;
                for (int s = 0; s < words.Length; s++) first[words[s]] = Math.Min(total[s], int.MaxValue).ToString(CultureInfo.InvariantCulture);
                result[list[0]] = string.Join(" ", first);
                foreach (var n in list.Skip(1)) drop.Add(n);
            }
            if (drop.Count == 0) return result;
            return result.Where((_, n) => !drop.Contains(n)).ToList();
        }

        // ---- Decks ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Maps a deck's ids in place: Main, Extra and Side (order and count kept), starters (a card marked under both ids
        /// once), the "#passes" and "#current" notes, and the "#pins" note (a card pinned under both ids keeps every pick: the
        /// new id's picks first, the old id's after them). True when anything changed.
        /// </summary>
        public bool Migrate(Deck deck)
        {
            if (IsEmpty || deck == null) return false;
            bool changed = MapList(deck.Main) | MapList(deck.Extra) | MapList(deck.Side);
            if (MapList(deck.Starters))
            {
                changed = true;
                var once = deck.Starters.Distinct().ToList();
                deck.Starters.Clear();
                deck.Starters.AddRange(once);
            }
            foreach (var key in new[] { "passes", "current" })
                if (deck.Notes.TryGetValue(key, out var note) && MapText(note) is var mappedNote && !ReferenceEquals(mappedNote, note))
                {
                    deck.Notes[key] = mappedNote;
                    changed = true;
                }
            if (deck.Notes.TryGetValue(CopyPins.NoteKey, out var pins) && MapPins(pins) is string mappedPins)
            {
                deck.Notes[CopyPins.NoteKey] = mappedPins;
                changed = true;
            }
            return changed;
        }

        /// <summary>Maps a list of ids in place (order and count kept); true when one changed.</summary>
        public bool MapList(List<uint> codes)
        {
            if (IsEmpty || codes == null) return false;
            bool changed = false;
            for (int i = 0; i < codes.Count; i++)
                if (_map.TryGetValue(codes[i], out var to)) { codes[i] = to; changed = true; }
            return changed;
        }

        /// <summary>The "#pins" note with its ids mapped (see <see cref="CopyPins"/>), or null when no pin names an old id.</summary>
        private string? MapPins(string note)
        {
            var tokens = note.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var pins = new List<(uint code, int k, int id, bool old)>();
            var other = new List<string>();
            bool any = false;
            foreach (var token in tokens)
            {
                var f = token.Split(':');
                if (f.Length != 3 || !uint.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                    || !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out var k)
                    || !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out var id)) { other.Add(token); continue; }
                bool old = _map.TryGetValue(code, out var to);
                any |= old;
                pins.Add((old ? to : code, k, id, old));
            }
            if (!any) return null;
            var output = new List<(uint code, int k, int id)>();
            foreach (var g in pins.GroupBy(p => p.code))
            {
                var mine = g.Where(p => !p.old).OrderBy(p => p.k).ToList();
                var moved = g.Where(p => p.old).OrderBy(p => p.k).ToList();
                if (mine.Count == 0) { output.AddRange(moved.Select(p => (p.code, p.k, p.id))); continue; }
                output.AddRange(mine.Select(p => (p.code, p.k, p.id)));
                int next = mine.Max(p => p.k) + 1;
                foreach (var p in moved) output.Add((p.code, next++, p.id));
            }
            var sb = new StringBuilder();
            foreach (var p in output.OrderBy(p => p.code).ThenBy(p => p.k))
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(p.code.ToString(CultureInfo.InvariantCulture)).Append(':').Append(p.k.ToString(CultureInfo.InvariantCulture))
                  .Append(':').Append(p.id.ToString(CultureInfo.InvariantCulture));
            }
            foreach (var t in other) sb.Append(sb.Length > 0 ? " " : "").Append(t);
            return sb.ToString();
        }
    }
}
