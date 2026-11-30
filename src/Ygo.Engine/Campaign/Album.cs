using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>The Album's Cards-tab orders (docs/dev/ALBUM-SPEC-2026-11-29.md section 2; owner decision 17 for Theme).</summary>
    public enum AlbumSort { SetNumber, Name, Rarity, Condition, Value, Newest, Theme }

    /// <summary>
    /// What the Cards tab shows: a sort, its direction, the Every-copy switch, search and filters (all ANDed; null or
    /// false: off). <see cref="Descending"/> false is each sort's default direction (set number oldest first, name A to Z,
    /// rarity rarest first, condition best first, value highest first, newest first); true reverses it (the UI's Order
    /// button). The secondary order (set number, then name) never reverses.
    /// </summary>
    public sealed class AlbumQuery
    {
        public AlbumSort Sort = AlbumSort.SetNumber; public bool Descending;
        public bool EveryCopy; public string Search = "";
        public HashSet<Rarity>? Rarities; public string? SetPrefix; public string? CardType; public ushort? Archetype;
        public bool SlabsOnly, SparesOnly, PickedOnly, AtDeskOnly, OriginalOnly, NewOnly, WantedOnly;
    }

    /// <summary>One pocket: a card (or one copy in Every-copy mode).</summary>
    public sealed class AlbumEntry
    {
        public uint Code; public CardCopy Face = null!;   // the copy on show (best, or the copy itself)
        public int Copies, Versions; public int Value;    // value of Face
        public bool AnyDesk, AnyPicked, AnySlab, IsNew, Wanted;
        public string SetNumber = "";                     // e.g. "MRD-069" for sorting/labels ("" if none)
        /// <summary>Every copy of the card is at the Grading Desk (the pocket's AT DESK chip). In Every-copy mode: this copy is.</summary>
        public bool AllDesk;
    }

    /// <summary>The Appraisal tab's numbers (docs/dev/BINDER-DESIGN-2026-11-29.md 2.7).</summary>
    public sealed class AlbumStats
    {
        public int Copies, Cards, Versions, SetsComplete, SetsOpen, Worth, SellsFor;
        public CardCopy? Rarest, Newest;
    }

    /// <summary>
    /// One pocket of a checklist. It has no text field by design: a ghost (not owned) carries only its number, its card
    /// code (for the name and where to get it) and its rarities. A sealed ghost (<see cref="Sealed"/>: a sealed shop set's
    /// missing card, or a theme's missing card with no printing out by the shop year) carries no code and no rarities;
    /// in a theme, no number either.
    /// </summary>
    public sealed class ChecklistSlot
    {
        public string Number = ""; public uint Code; public List<Rarity> Rarities = new List<Rarity>();
        public bool Owned; public List<Rarity> OwnedRarities = new List<Rarity>();
        /// <summary>A sealed pocket: not owned, and nothing about the card may show (Code 0, no rarities).</summary>
        public bool Sealed;
    }

    /// <summary>
    /// A shop set's checklist (the Sets tab), or a theme's (<see cref="Archetype"/> non-zero: <see cref="Set"/> is then a
    /// stand-in named after the archetype, code "@" + its squashed name, with an empty pool). <see cref="Owned"/> and
    /// <see cref="Total"/> are <see cref="CardUnlocks.Progress"/>'s numbers for a shop set; <see cref="Complete"/> is
    /// Owned == Total (the COMPLETE stamp itself reads <see cref="Profile.SetsDone"/>). Every rarity counts a (card,
    /// rarity) pair of the set's pool only for a copy at that rarity printed in that set (owner decision 5); themes have
    /// no Every-rarity count (0 of 0).
    /// </summary>
    public sealed class SetChecklist
    {
        public PackSet Set = null!; public List<ChecklistSlot> Slots = new List<ChecklistSlot>();
        public int Owned, Total, EveryRarityOwned, EveryRarityTotal;
        public bool Complete, Sealed; public string SealedNote = "";   // "SEALED · 2008" / "ARRIVES AT LEVEL 14"
        /// <summary>A theme checklist's archetype set code (0 for a shop set).</summary>
        public ushort Archetype;
    }

    /// <summary>
    /// The Album's index (JAK-39, docs/dev/ALBUM-SPEC-2026-11-29.md Part E): built once per open from the collection, every
    /// copy's value and flags worked out once (<see cref="Collection.Value"/> is never called per sort or per frame), so
    /// sorting and filtering read precomputed keys only. Read-only: it never changes the profile (no DP, no copies).
    /// Rebuild it after anything that changes the collection (a Find in packs buy).
    /// </summary>
    public sealed class AlbumIndex
    {
        /// <summary>The Theme sort's heading for cards with no named archetype (always last).</summary>
        public const string NoArchetype = "No archetype";

        /// <summary>A sort key from a printing: set release date, set prefix, number with the region stripped.</summary>
        private readonly struct SetKey
        {
            public readonly string Date, Prefix, Number, Label;

            public SetKey(string date, string prefix, string number, string label)
            {
                Date = date ?? "";
                Prefix = prefix ?? "";
                Number = number ?? "";
                Label = label ?? "";
            }

            public bool None => Prefix.Length == 0;
        }

        private sealed class Rec
        {
            public CardCopy Copy = null!;
            public CardRec Card = null!;
            public int Value, Sell, RarityPrice;
            public bool Spare, Picked, New, Original;
            public SetKey Key;
            public string StampLabel = "";
        }

        private sealed class CardRec
        {
            public uint Code;
            public CardInfo? Info;
            public string Name = "";
            public string NameLower = "";
            /// <summary>Its printings' set codes and labels, and its copies' stamps (upper case), for the set search and filter.</summary>
            public string[] SetCodes = Array.Empty<string>();
            public HashSet<string> Prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public List<Rec> Recs = new List<Rec>();
            public int Versions;
            public SetKey Earliest;
            public bool Wanted, AnyDesk, AllDesk, AnyPicked, AnySlab, AnyNew;
            public List<ushort> Archetypes = new List<ushort>();
        }

        /// <summary>A pocket being sorted: its entry and the record its keys come from.</summary>
        private readonly struct Row
        {
            public readonly AlbumEntry Entry;
            public readonly CardRec Card;
            public readonly Rec Face;
            /// <summary>The primary key's copy (the face) or, in card mode, the card's top copy for the sort.</summary>
            public readonly SetKey Key;

            public Row(AlbumEntry entry, CardRec card, Rec face, SetKey key)
            {
                Entry = entry;
                Card = card;
                Face = face;
                Key = key;
            }
        }

        private readonly Profile _profile;
        private readonly ICardDataProvider _cards;
        private readonly PrintingIndex _printings;
        private readonly int _shopYear;
        private readonly Archetypes? _archetypes;
        private CardSearch? _search;
        private readonly List<CardRec> _cardRecs = new List<CardRec>();
        private readonly List<Rec> _recs = new List<Rec>();
        private readonly List<SetChecklist> _sets = new List<SetChecklist>();
        private List<SetChecklist>? _themeChecklists;
        private List<AlbumEntry>? _top;
        private Dictionary<int, List<ushort>>? _families;
        private readonly Dictionary<uint, SetKey> _earliest = new Dictionary<uint, SetKey>();
        /// <summary>The packs on sale: the open shop sets, and the shelves' other packs (house packs, imports).</summary>
        private readonly List<PackSet> _onSaleSets = new List<PackSet>();
        private Dictionary<uint, List<Rarity>>? _onSaleCards;
        private int _hiddenThemes;
        private readonly Dictionary<uint, IReadOnlyList<uint>> _related = new Dictionary<uint, IReadOnlyList<uint>>();

        public AlbumStats Stats { get; } = new AlbumStats();

        /// <summary>Shop sets (<see cref="PackCatalog.Sets"/>, the sets <see cref="CardUnlocks.Progress"/> counts): open ones first, then sealed, each by release date.</summary>
        public IReadOnlyList<SetChecklist> Sets => _sets;

        private AlbumIndex(Profile profile, ICardDataProvider cards, PrintingIndex printings, int shopYear, Archetypes? archetypes, CardSearch? search)
        {
            _profile = profile;
            _cards = cards;
            _printings = printings;
            _shopYear = shopYear;
            _archetypes = archetypes;
            _search = search;
        }

        /// <summary>
        /// Built once per open; values precomputed; pinned ids from saved decks; lastSeenId from the save.
        /// <paramref name="archetypes"/> (the editor's archetype names, archetype_setcode_constants.lua) powers the Theme sort
        /// and theme checklists (null: every card is under <see cref="NoArchetype"/> and there are no theme checklists; the
        /// archetype filter works without it). <paramref name="search"/>: the editor's <see cref="CardSearch"/> for
        /// <see cref="Related"/> (null: one is made on the first call).
        /// </summary>
        public static AlbumIndex Build(Profile profile, ICardDataProvider cards, PrintingIndex printings,
                                       PackCatalog catalog, ShopShelves? shelves, int shopYear,
                                       ISet<int> pinnedIds, Func<uint, int> neededByDecks,
                                       Archetypes? archetypes = null, CardSearch? search = null)
        {
            var index = new AlbumIndex(profile, cards, printings, shopYear, archetypes, search);
            index.BuildCards(pinnedIds, neededByDecks);
            index.BuildSets(catalog, shelves);
            index.BuildStats();
            return index;
        }

        // ---- Build ------------------------------------------------------------------------------------------------

        private void BuildCards(ISet<int> pinnedIds, Func<uint, int> neededByDecks)
        {
            var col = _profile.Collection;
            var spares = new HashSet<CardCopy>(col.Spares(neededByDecks, pinnedIds));
            int lastSeen = _profile.AlbumLastSeen;
            foreach (var code in col.Codes.OrderBy(c => c))
            {
                var copies = col.CopiesOf(code);
                if (copies.Count == 0) continue;
                var info = _cards.Get(code);
                var card = new CardRec
                {
                    Code = code, Info = info, Name = info?.Name ?? code.ToString(CultureInfo.InvariantCulture),
                    Wanted = _profile.Wishlist.ContainsKey(code), AllDesk = true,
                };
                card.NameLower = card.Name.ToLowerInvariant();
                card.Earliest = EarliestOf(code, info?.Alias ?? 0);
                var codes = new List<string>();
                foreach (var p in _printings.Of(code, info?.Alias ?? 0))
                {
                    var pp = PrintingIndex.SetPrefix(p.SetCode);
                    codes.Add(p.SetCode);
                    codes.Add(Label(p.SetCode));
                    codes.Add(LabelOf(pp, p.SetCode, NumberFor(pp, code)));
                    card.Prefixes.Add(pp);
                }
                var versions = new HashSet<Collection.VersionKey>();
                foreach (var c in copies)
                {
                    var key = col.KeyOf(c);
                    versions.Add(key);
                    var value = col.Value(c);
                    // Sell: Collection.SellPrice's formula on the value just worked out (SellPrice would price the copy again).
                    var rec = new Rec
                    {
                        Copy = c, Card = card, Value = value, Sell = c.IsKeepsake ? 0 : Math.Min(value / 4, c.Paid / 2), RarityPrice = Pricing.Unit(c.Rarity),
                        Spare = spares.Contains(c), Picked = pinnedIds.Contains(c.Id), New = c.Id > lastSeen, Original = key.Text != 0,
                    };
                    var set = c.Set ?? "";
                    if (set.Length > 0)
                    {
                        var prefix = PrintingIndex.SetPrefix(set);
                        // The card's number in the stamped set's numbering (LOB-E002 is Skull Servant's LOB-004), else the stamp's own.
                        var number = NumberFor(prefix, code);
                        if (number.Length == 0) number = PackCatalog.NumberOf(set);
                        // Dated by its printing's set name (PrintingIndex.DateOf), else the month it was stamped with, else the prefix's date.
                        string date = "";
                        foreach (var p in _printings.Of(code, info?.Alias ?? 0))
                            if (string.Equals(p.SetCode, set, StringComparison.OrdinalIgnoreCase)) { date = _printings.DateOf(p); break; }
                        if (date.Length == 0) date = !string.IsNullOrEmpty(c.Printed) ? c.Printed : _printings.Sets.TryGetValue(prefix, out var si) ? si.Date : "";
                        rec.Key = new SetKey(date, prefix, number, LabelOf(prefix, set, number));
                        rec.StampLabel = rec.Key.Label;
                        codes.Add(set);
                        codes.Add(rec.Key.Label);
                        card.Prefixes.Add(prefix);
                    }
                    else rec.Key = card.Earliest;
                    card.Recs.Add(rec);
                    _recs.Add(rec);
                    card.AnyDesk |= c.AtDesk;
                    card.AllDesk &= c.AtDesk;
                    card.AnyPicked |= rec.Picked;
                    card.AnySlab |= c.IsSlab;
                    card.AnyNew |= rec.New;
                }
                card.Versions = versions.Count;
                card.SetCodes = codes.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (_archetypes != null && info != null) card.Archetypes = ArchetypeCodes(info);
                _cardRecs.Add(card);
            }
        }

        /// <summary>"MRD-EN069" -> "MRD-069" (a code with no dash stays as it is): the region stripped, the number as printed (search terms).</summary>
        private static string Label(string setCode)
        {
            if (string.IsNullOrEmpty(setCode)) return "";
            int dash = setCode.IndexOf('-');
            return dash > 0 ? setCode.Substring(0, dash) + "-" + PackCatalog.NumberOf(setCode) : setCode;
        }

        /// <summary>"LOB" + "005" -> "LOB-005" (a code with no dash stays as it is).</summary>
        private static string LabelOf(string prefix, string setCode, string number) =>
            setCode.IndexOf('-') > 0 && number.Length > 0 ? prefix + "-" + number : setCode;

        // ---- Set numbering: one region per set ---------------------------------------------------------------------

        /// <summary>
        /// A printing's numbering region: 0 North American (no region letters, or EN), 1 European (E), 2 Oceanic (PT), 3 any
        /// other letters. Regions number a set differently (LOB-E002 is LOB-004's Skull Servant), so a set's numbers come from one.
        /// </summary>
        public static int RegionOf(string setCode)
        {
            if (string.IsNullOrEmpty(setCode)) return 0;
            int dash = setCode.IndexOf('-');
            var suffix = dash >= 0 ? setCode.Substring(dash + 1) : setCode;
            if (suffix.Length == 0 || char.IsDigit(suffix[0]) || suffix.StartsWith("EN", StringComparison.Ordinal)) return 0;
            if (suffix.Length > 1 && suffix[0] == 'E' && char.IsDigit(suffix[1])) return 1;
            if (suffix.Length > 2 && suffix.StartsWith("PT", StringComparison.Ordinal) && char.IsDigit(suffix[2])) return 2;
            return 3;
        }

        /// <summary>
        /// A set prefix's numbering: the name most of its printings carry (as the shop names it), the one region its numbers
        /// come from, and each card's number (worked out on first use: <see cref="Resolve"/>).
        /// </summary>
        private sealed class Numbering
        {
            public string Name = "";
            public int Region;
            public readonly List<(uint code, Printing printing)> Printings = new List<(uint, Printing)>();
            public Dictionary<uint, string>? Numbers;

            /// <summary>
            /// Each card's number: its candidates are its printings' numbers in the best tier it has (the set's region under the
            /// set's name, that region under any name, any region under the name, any printing), lowest first. Cards in the
            /// set's own numbering claim first; each takes its lowest candidate no card has taken yet, so a card the data lists
            /// under two numbers, or a card only another region prints, doesn't land on a number already used. Only when every
            /// candidate is taken (the data gives two cards one number and nothing else) do two cards share a number.
            /// </summary>
            public Dictionary<uint, string> Resolve()
            {
                if (Numbers != null) return Numbers;
                var best = new Dictionary<uint, (int tier, List<string> numbers)>();
                foreach (var (code, p) in Printings)
                {
                    bool region = RegionOf(p.SetCode) == Region, named = p.SetName == Name;
                    int tier = region && named ? 0 : region ? 1 : named ? 2 : 3;
                    var n = PackCatalog.NumberOf(p.SetCode);
                    if (!best.TryGetValue(code, out var b) || tier < b.tier) best[code] = (tier, new List<string> { n });
                    else if (tier == b.tier && !b.numbers.Contains(n)) b.numbers.Add(n);
                }
                foreach (var b in best.Values) b.numbers.Sort(NumberComparer.Instance);
                var numbers = new Dictionary<uint, string>();
                var used = new HashSet<string>(StringComparer.Ordinal);
                foreach (var pair in best.OrderBy(b => b.Value.tier).ThenBy(b => b.Value.numbers[0], NumberComparer.Instance).ThenBy(b => b.Key))
                {
                    var pick = pair.Value.numbers.FirstOrDefault(n => !used.Contains(n)) ?? pair.Value.numbers[0];
                    used.Add(pick);
                    numbers[pair.Key] = pick;
                }
                return Numbers = numbers;
            }
        }

        /// <summary>Each printings file's numberings by prefix, worked out once (one pass over every printing).</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PrintingIndex, Dictionary<string, Numbering>> Numberings =
            new System.Runtime.CompilerServices.ConditionalWeakTable<PrintingIndex, Dictionary<string, Numbering>>();

        /// <summary>
        /// Per set prefix: its name (the one most printings carry, ties by ordinal order, as <see cref="PackCatalog"/> names
        /// it) and its numbering region: the region with the most distinct cards under that name, ties to North American
        /// (no region or EN), then European, then Oceanic, then any other.
        /// </summary>
        private static Dictionary<string, Numbering> NumberingsOf(PrintingIndex printings) => Numberings.GetValue(printings, idx =>
        {
            var result = new Dictionary<string, Numbering>(StringComparer.OrdinalIgnoreCase);
            var names = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
            var cards = new Dictionary<(string prefix, string name, int region), HashSet<uint>>();
            foreach (var pair in idx.All)
                foreach (var p in pair.Value)
                {
                    var prefix = PrintingIndex.SetPrefix(p.SetCode);
                    var name = p.SetName ?? "";
                    if (!result.TryGetValue(prefix, out var numbering)) result[prefix] = numbering = new Numbering();
                    numbering.Printings.Add((pair.Key, p));
                    if (!names.TryGetValue(prefix, out var byName)) names[prefix] = byName = new Dictionary<string, int>(StringComparer.Ordinal);
                    byName[name] = (byName.TryGetValue(name, out var n) ? n : 0) + 1;
                    var key = (prefix.ToUpperInvariant(), name, RegionOf(p.SetCode));
                    if (!cards.TryGetValue(key, out var set)) cards[key] = set = new HashSet<uint>();
                    set.Add(pair.Key);
                }
            foreach (var pair in names)
            {
                var name = pair.Value.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).First().Key;
                int best = 0, bestCount = -1;
                for (int region = 0; region <= 3; region++)
                {
                    int count = cards.TryGetValue((pair.Key.ToUpperInvariant(), name, region), out var c) ? c.Count : 0;
                    if (count > bestCount) { best = region; bestCount = count; }
                }
                result[pair.Key].Name = name;
                result[pair.Key].Region = best;
            }
            return result;
        });

        /// <summary>A card's number in a set (region stripped; <see cref="Numbering.Resolve"/>); "" when the card has no printing with that prefix.</summary>
        private string NumberFor(string prefix, uint code)
        {
            if (!NumberingsOf(_printings).TryGetValue(prefix, out var numbering)) return "";
            Dictionary<uint, string> numbers;
            lock (numbering) numbers = numbering.Resolve();
            if (numbers.TryGetValue(code, out var n)) return n;
            var alias = _cards.Get(code)?.Alias ?? 0;
            return alias != 0 && numbers.TryGetValue(alias, out n) ? n : "";
        }

        /// <summary>
        /// A card's number in a set, as the Album shows it ("005" for Dark Magician in LOB): the set's one numbering region
        /// (the region with the most cards under the set's name; North American first on a tie), falling back to another
        /// region only for a card that region doesn't print. "" when the card has no printing with that prefix.
        /// </summary>
        public string NumberIn(string setPrefix, uint baseCode) => string.IsNullOrEmpty(setPrefix) ? "" : NumberFor(PrintingIndex.SetPrefix(setPrefix), baseCode);

        /// <summary>A card's earliest printing (by its set's release date, then prefix, then number); none for a card with no printings.</summary>
        private SetKey EarliestOf(uint code, uint alias)
        {
            if (_earliest.TryGetValue(code, out var known)) return known;
            SetKey best = default;
            Printing? first = null;
            bool any = false;
            foreach (var p in _printings.Of(code, alias))
            {
                // Dated by the printing's own set name (PrintingIndex.DateOf: its reprint date, else its set name's date), never
                // by the prefix's table entry, which for 148 prefixes is a promo or sneak peek's ("SDY" reads 2001 that way).
                var prefix = PrintingIndex.SetPrefix(p.SetCode);
                var date = _printings.DateOf(p);
                var number = NumberFor(prefix, code);
                var key = new SetKey(date, prefix, number, LabelOf(prefix, p.SetCode, number));
                if (!any || CompareKeys(key, best) < 0)
                {
                    best = key;
                    first = date.Length > 0 ? p : (Printing?)null;
                }
                any = true;
            }
            if (!any) best = new SetKey("", "", "", "");
            _earliest[code] = best;
            _first[code] = first is Printing f ? (f.SetName ?? "", best.Date.Length >= 4 ? best.Date.Substring(0, 4) : "") : ((string, string)?)null;
            return best;
        }

        private readonly Dictionary<uint, (string setName, string year)?> _first = new Dictionary<uint, (string, string)?>();

        /// <summary>
        /// A card's first printing as the Album names it: its earliest printing dated by its set name
        /// (<see cref="PrintingIndex.DateOf"/>, as copies are stamped), with that printing's own set name ("Legend of Blue Eyes
        /// White Dragon", "2002"), never a prefix's table name (a promo's or a sneak peek's). The same printing heads the
        /// set-number sort and orders theme checklists. Null for a card with no dated printing. Base code in.
        /// </summary>
        public (string setName, string year)? FirstPrinting(uint baseCode)
        {
            if (!_first.ContainsKey(baseCode)) EarliestOf(baseCode, _cards.Get(baseCode)?.Alias ?? 0);
            return _first.TryGetValue(baseCode, out var f) ? f : null;
        }

        private void BuildSets(PackCatalog catalog, ShopShelves? shelves)
        {
            var col = _profile.Collection;
            // (card, set prefix, rarity) of every copy with a recorded printing: the Every-rarity rule (owner decision 5).
            var printed = new HashSet<(uint code, string prefix, Rarity rarity)>();
            foreach (var r in _recs)
                if (!string.IsNullOrEmpty(r.Copy.Set)) printed.Add((r.Copy.Code, PrintingIndex.SetPrefix(r.Copy.Set).ToUpperInvariant(), r.Copy.Rarity));
            var onSale = shelves == null ? null : new HashSet<PackSet>(shelves.OnSale);
            var locked = new Dictionary<PackSet, int>();
            if (shelves != null)
                foreach (var row in shelves.Featured)
                    if (row.Locked && row.Set != null && !locked.ContainsKey(row.Set)) locked[row.Set] = row.OpensAtLevel;

            var open = new List<SetChecklist>();
            var sealedSets = new List<SetChecklist>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var set in catalog.Sets)
            {
                // CardUnlocks.Progress reads the first set with a code: one checklist per code.
                if (!seen.Add(set.Info.Code)) continue;
                int year = int.TryParse(set.Year, out var y) ? y : 0;
                bool isOpen = year > 0 && year <= _shopYear && (onSale == null || onSale.Contains(set));
                var list = new SetChecklist { Set = set, Sealed = !isOpen };
                if (!isOpen)
                    list.SealedNote = locked.TryGetValue(set, out var level) ? $"ARRIVES AT LEVEL {level}" : $"SEALED · {(year > 0 ? year.ToString(CultureInfo.InvariantCulture) : "?")}";
                var rarities = new Dictionary<uint, List<Rarity>>();
                foreach (var pair in set.Pool.OrderBy(p => p.Key))
                    foreach (var code in pair.Value)
                    {
                        if (!rarities.TryGetValue(code, out var rs)) rarities[code] = rs = new List<Rarity>();
                        if (!rs.Contains(pair.Key)) rs.Add(pair.Key);
                    }
                var prefix = set.Info.Code.ToUpperInvariant();
                foreach (var pair in rarities)
                {
                    uint code = pair.Key;
                    bool owned = col.Owns(code);
                    var slot = new ChecklistSlot { Number = NumberFor(set.Info.Code, code), Owned = owned };
                    foreach (var r in pair.Value)
                    {
                        list.EveryRarityTotal++;
                        if (printed.Contains((code, prefix, r)))
                        {
                            list.EveryRarityOwned++;
                            slot.OwnedRarities.Add(r);
                        }
                    }
                    if (owned || isOpen)
                    {
                        slot.Code = code;
                        slot.Rarities = pair.Value;
                    }
                    else slot.Sealed = true;
                    if (owned) list.Owned++;
                    list.Slots.Add(slot);
                }
                list.Total = rarities.Count;
                list.Complete = list.Total > 0 && list.Owned == list.Total;
                // Set-number order; a sealed pocket's code is hidden, so ties fall back to the pool's order (rarity, then the pool's list).
                list.Slots = list.Slots.Select((s, i) => (s, i)).OrderBy(x => x.s.Number, NumberComparer.Instance).ThenBy(x => x.i).Select(x => x.s).ToList();
                (isOpen ? open : sealedSets).Add(list);
                if (isOpen) _onSaleSets.Add(set);
            }
            if (shelves != null)
                foreach (var set in shelves.OnSale)
                    if (!_onSaleSets.Contains(set) && !catalog.Sets.Contains(set)) _onSaleSets.Add(set); // house packs and imports
            int Order(SetChecklist a, SetChecklist b)
            {
                int c = string.CompareOrdinal(a.Set.Info.Date, b.Set.Info.Date);
                return c != 0 ? c : string.Compare(a.Set.Info.Name, b.Set.Info.Name, StringComparison.OrdinalIgnoreCase);
            }
            open.Sort(Order);
            sealedSets.Sort(Order);
            _sets.AddRange(open);
            _sets.AddRange(sealedSets);
        }

        private void BuildStats()
        {
            var s = Stats;
            s.Copies = _recs.Count;
            s.Cards = _cardRecs.Count;
            s.Versions = _cardRecs.Sum(c => c.Versions);
            s.SetsOpen = _sets.Count(x => !x.Sealed);
            s.SetsComplete = _sets.Count(x => x.Complete);
            long worth = 0, sells = 0;
            Rec? rarest = null, newest = null;
            foreach (var r in _recs)
            {
                worth += r.Value;
                sells += r.Sell;
                if (rarest == null || CompareRarity(r, rarest) > 0 || (CompareRarity(r, rarest) == 0 && (r.Value > rarest.Value || (r.Value == rarest.Value && r.Copy.Id < rarest.Copy.Id))))
                    rarest = r;
                if (newest == null || r.Copy.Id > newest.Copy.Id) newest = r;
            }
            s.Worth = (int)Math.Min(int.MaxValue, worth);
            s.SellsFor = (int)Math.Min(int.MaxValue, sells);
            s.Rarest = rarest?.Copy;
            s.Newest = newest?.Copy;
        }

        // ---- Archetypes (the editor's: CardSearch.ArchetypesOf, Archetypes.IsIn) ------------------------------------

        /// <summary>
        /// The named archetypes a card belongs to, sub-archetypes included, as the editor's detail chips list them
        /// (<see cref="CardSearch.ArchetypesOf"/>'s rule, reimplemented here on the same <see cref="Archetypes"/> list): for
        /// each of its set codes, every named archetype with its low 12 bits whose bits the set code all has.
        /// </summary>
        private List<ushort> ArchetypeCodes(CardInfo card)
        {
            var found = new List<ushort>();
            if (_archetypes == null) return found;
            if (_families == null)
            {
                _families = new Dictionary<int, List<ushort>>();
                foreach (var (code, _) in _archetypes.All.OrderBy(a => a.code))
                {
                    if (!_families.TryGetValue(code & 0xfff, out var list)) _families[code & 0xfff] = list = new List<ushort>();
                    list.Add(code);
                }
            }
            foreach (var s in card.Setcodes)
            {
                if (s == 0 || !_families.TryGetValue(s & 0xfff, out var codes)) continue;
                foreach (var a in codes)
                    if ((s & a) == a && !found.Contains(a)) found.Add(a);
            }
            found.Sort((a, b) => (a & 0xfff) != (b & 0xfff) ? (a & 0xfff).CompareTo(b & 0xfff) : a.CompareTo(b));
            return found;
        }

        private string ThemeName(ushort code) => _archetypes?.Name(code) ?? $"0x{code:x}";

        // ---- Pockets ----------------------------------------------------------------------------------------------

        /// <summary>
        /// The Cards tab's pockets for a query: one per card (its face the card's top copy for the sort among the copies the
        /// filters leave: the most valuable for Value, the best <see cref="CardCopy.Shown"/> for Condition, the rarest for
        /// Rarity, the newest for Newest, else the best copy), or one per copy with <see cref="AlbumQuery.EveryCopy"/>. Card
        /// filters (search, set, type, archetype, wanted) pick cards; copy filters (rarity, slabs, spares, picked, at desk,
        /// original text, new) pick copies, and a card shows when any copy passes. Theme: the groups of <see cref="Themes"/>
        /// one after another (a card in two archetypes appears twice). A search box with "#" tags or "-" words is read by
        /// <see cref="AlbumSearch.Parse"/> (JAK-43): card tags pick cards, copy and rarity tags must all hold on one copy (with
        /// the copy filters), and the face is chosen among the copies that pass; "#missing CODE" leaves the box out here.
        /// </summary>
        public IReadOnlyList<AlbumEntry> Pockets(AlbumQuery query)
        {
            query ??= new AlbumQuery();
            if (query.Sort == AlbumSort.Theme) return Themes(query).SelectMany(t => t.pockets).ToList();
            return Rows(query, query.Sort, query.Descending).Select(r => r.Entry).ToList();
        }

        /// <summary>Theme sort: (archetype name, its pockets) groups, a card under each of its archetypes; "No archetype" last.</summary>
        public IReadOnlyList<(string theme, IReadOnlyList<AlbumEntry> pockets)> Themes(AlbumQuery query)
        {
            query ??= new AlbumQuery();
            // Cards inside a theme stay in set-number order; Descending (with the Theme sort) reverses the themes only.
            var rows = Rows(query, AlbumSort.SetNumber, false);
            var groups = new Dictionary<ushort, List<AlbumEntry>>();
            var none = new List<AlbumEntry>();
            foreach (var row in rows)
            {
                if (row.Card.Archetypes.Count == 0) { none.Add(row.Entry); continue; }
                foreach (var a in row.Card.Archetypes)
                {
                    if (!groups.TryGetValue(a, out var list)) groups[a] = list = new List<AlbumEntry>();
                    list.Add(row.Entry);
                }
            }
            var named = groups.Select(g => (code: g.Key, name: ThemeName(g.Key), pockets: g.Value))
                .OrderBy(g => g.name, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.code).ToList();
            if (query.Sort == AlbumSort.Theme && query.Descending) named.Reverse();
            var result = named.Select(g => (g.name, (IReadOnlyList<AlbumEntry>)g.pockets)).ToList();
            if (none.Count > 0) result.Add((NoArchetype, none));
            return result;
        }

        private List<Row> Rows(AlbumQuery q, AlbumSort sort, bool descending)
        {
            var rows = new List<Row>();
            var search = (q.Search ?? "").Trim();
            // "#" tags (JAK-43, AlbumSearch): a box with a tag or a "-" word is read; its name words left over search as v1.
            // "#missing CODE" belongs to the Sets tab's checklist, so the Cards tab ignores the box then.
            var tags = AlbumSearch.MayHaveTags(search) ? AlbumSearch.Parse(search) : null;
            if (tags != null && tags.MissingSet.Length > 0) { search = ""; tags = null; }
            else if (tags != null && !tags.HasTags) tags = null;
            else if (tags != null) search = tags.Name;
            var shown = tags != null && AlbumSearch.NeedsShown(tags) ? AlbumFront.ShownIds(_profile) : null;
            var searchLower = search.ToLowerInvariant();
            var setPrefix = string.IsNullOrWhiteSpace(q.SetPrefix) ? null : PrintingIndex.SetPrefix(q.SetPrefix!.Trim());
            var type = string.IsNullOrWhiteSpace(q.CardType) ? null : q.CardType!.Trim().ToLowerInvariant();
            var passing = new List<Rec>();
            foreach (var card in _cardRecs)
            {
                if (searchLower.Length > 0 && !card.NameLower.Contains(searchLower)
                    && !card.SetCodes.Any(s => s.StartsWith(search, StringComparison.OrdinalIgnoreCase))) continue;
                if (setPrefix != null && !card.Prefixes.Contains(setPrefix)) continue;
                if (type != null && !IsType(card.Info, type)) continue;
                if (q.Archetype is ushort arch && (card.Info == null || !Archetypes.IsIn(card.Info, arch))) continue;
                if (q.WantedOnly && !card.Wanted) continue;
                if (tags != null && (!AlbumSearch.CardPasses(tags, card.Info, card.Wanted) || AnyFinds(card, tags.NotWords))) continue;
                passing.Clear();
                foreach (var r in card.Recs)
                    if (CopyPasses(q, r) && (tags == null || AlbumSearch.CopyPasses(tags, r.Copy, Facts(r, shown)))) passing.Add(r);
                if (passing.Count == 0) continue;
                if (q.EveryCopy)
                    foreach (var r in passing)
                        rows.Add(new Row(CopyEntry(r), card, r, r.Key));
                else
                {
                    var face = TopFor(sort, passing);
                    var entry = new AlbumEntry
                    {
                        Code = card.Code, Face = face.Copy, Copies = card.Recs.Count, Versions = card.Versions, Value = face.Value,
                        AnyDesk = card.AnyDesk, AllDesk = card.AllDesk, AnyPicked = card.AnyPicked, AnySlab = card.AnySlab, IsNew = card.AnyNew,
                        Wanted = card.Wanted, SetNumber = card.Earliest.Label,
                    };
                    rows.Add(new Row(entry, card, face, card.Earliest));
                }
            }
            rows.Sort((a, b) => CompareRows(a, b, sort, descending));
            return rows;
        }

        private static AlbumEntry CopyEntry(Rec r) => new AlbumEntry
        {
            Code = r.Card.Code, Face = r.Copy, Copies = r.Card.Recs.Count, Versions = r.Card.Versions, Value = r.Value,
            AnyDesk = r.Copy.AtDesk, AllDesk = r.Copy.AtDesk, AnyPicked = r.Picked, AnySlab = r.Copy.IsSlab, IsNew = r.New,
            Wanted = r.Card.Wanted, SetNumber = r.Key.Label,
        };

        /// <summary>
        /// Whether v1's search would find the card with any of <paramref name="lowered"/> (lower-case words, "-" words): the
        /// name holds it or one of its set codes starts with it (case ignored). No allocation per card.
        /// </summary>
        private static bool AnyFinds(CardRec card, List<string> lowered)
        {
            for (int i = 0; i < lowered.Count; i++)
            {
                var w = lowered[i];
                if (card.NameLower.Contains(w)) return true;
                foreach (var s in card.SetCodes)
                    if (s.StartsWith(w, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>A copy's chip facts for <see cref="AlbumSearch.CopyPasses"/> (<paramref name="shown"/>: the placed ids, when #front asks).</summary>
        private static AlbumCopyFacts Facts(Rec r, HashSet<int>? shown) =>
            new AlbumCopyFacts(r.Spare, r.Picked, r.New, r.Original, shown != null && shown.Contains(r.Copy.Id));

        private static bool CopyPasses(AlbumQuery q, Rec r)
        {
            var c = r.Copy;
            if (q.Rarities != null && q.Rarities.Count > 0 && !q.Rarities.Contains(c.Rarity)) return false;
            if (q.SlabsOnly && !c.IsSlab) return false;
            if (q.SparesOnly && !r.Spare) return false;
            if (q.PickedOnly && !r.Picked) return false;
            if (q.AtDeskOnly && !c.AtDesk) return false;
            if (q.OriginalOnly && !r.Original) return false;
            if (q.NewOnly && !r.New) return false;
            return true;
        }

        /// <summary>
        /// The card-type filter's words (case ignored): monster, normal, effect (Main Deck Effect monsters), ritual (monsters),
        /// extra, fusion, synchro, xyz, link, pendulum, tuner, spell, trap. Any other word matches nothing.
        /// </summary>
        internal static bool IsType(CardInfo? info, string type)
        {
            if (info == null) return false;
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

        /// <summary>A card's top copy for a sort among <paramref name="recs"/> (best first, as the collection orders them).</summary>
        private static Rec TopFor(AlbumSort sort, List<Rec> recs)
        {
            var top = recs[0];
            for (int i = 1; i < recs.Count; i++)
            {
                var r = recs[i];
                switch (sort)
                {
                    case AlbumSort.Condition:
                        if (CompareCondition(r, top) > 0) top = r;
                        break;
                    case AlbumSort.Rarity:
                        if (CompareRarity(r, top) > 0) top = r;
                        break;
                    case AlbumSort.Newest:
                        if (r.Copy.Id > top.Copy.Id) top = r;
                        break;
                }
            }
            return top; // Value, SetNumber, Name, Theme: the best copy (the collection's order is by value)
        }

        /// <summary>Condition as anyone can see it: <see cref="CardCopy.Shown"/> (Raw 9 and 10 alike), then a slab before a Raw copy. Never the true grade.</summary>
        private static int CompareCondition(Rec a, Rec b)
        {
            int c = a.Copy.Shown.CompareTo(b.Copy.Shown);
            return c != 0 ? c : a.Copy.IsSlab.CompareTo(b.Copy.IsSlab);
        }

        /// <summary>Rarity by price (<see cref="Pricing.Unit"/>), ties by the enum's order.</summary>
        private static int CompareRarity(Rec a, Rec b)
        {
            int c = a.RarityPrice.CompareTo(b.RarityPrice);
            return c != 0 ? c : ((int)a.Copy.Rarity).CompareTo((int)b.Copy.Rarity);
        }

        private static int CompareRows(Row a, Row b, AlbumSort sort, bool descending)
        {
            // Primary key, in its default direction (descending flips it).
            int primary = sort switch
            {
                AlbumSort.Name => string.Compare(a.Card.Name, b.Card.Name, StringComparison.OrdinalIgnoreCase),
                AlbumSort.Rarity => -CompareRarity(a.Face, b.Face),
                AlbumSort.Condition => -CompareCondition(a.Face, b.Face),
                AlbumSort.Value => -a.Face.Value.CompareTo(b.Face.Value),
                AlbumSort.Newest => -a.Face.Copy.Id.CompareTo(b.Face.Copy.Id),
                _ => CompareKeys(a.Key, b.Key),
            };
            if (primary != 0) return descending ? -primary : primary;
            // Secondary: set number, then name, then code, then copy id (so the order is always the same).
            int c = sort == AlbumSort.SetNumber || sort == AlbumSort.Theme ? 0 : CompareKeys(a.Key, b.Key);
            if (c != 0) return c;
            c = sort == AlbumSort.Name ? 0 : string.Compare(a.Card.Name, b.Card.Name, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
            c = a.Card.Code.CompareTo(b.Card.Code);
            return c != 0 ? c : a.Face.Copy.Id.CompareTo(b.Face.Copy.Id);
        }

        /// <summary>Set-number order: release date, set prefix, number (numerically when both are numbers); no printing last.</summary>
        private static int CompareKeys(SetKey a, SetKey b)
        {
            if (a.None != b.None) return a.None ? 1 : -1;
            if (a.None) return 0;
            bool da = a.Date.Length == 0, db = b.Date.Length == 0;
            if (da != db) return da ? 1 : -1;
            int c = string.CompareOrdinal(a.Date, b.Date);
            if (c != 0) return c;
            c = string.Compare(a.Prefix, b.Prefix, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : NumberComparer.Instance.Compare(a.Number, b.Number);
        }

        /// <summary>Card numbers: numbers by value ("9" before "10"), numbers before lettered ones ("K01"), then ordinal.</summary>
        private sealed class NumberComparer : IComparer<string>
        {
            public static readonly NumberComparer Instance = new NumberComparer();

            public int Compare(string? a, string? b)
            {
                a ??= "";
                b ??= "";
                if (a.Length == 0 || b.Length == 0) return a.Length == b.Length ? 0 : a.Length == 0 ? 1 : -1;
                bool na = int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out var x);
                bool nb = int.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out var y);
                if (na && nb && x != y) return x.CompareTo(y);
                if (na != nb) return na ? -1 : 1;
                return string.CompareOrdinal(a, b);
            }
        }

        // ---- Appraisal --------------------------------------------------------------------------------------------

        /// <summary>Appraisal: copies by value (highest first; at equal value a slab first, then the older copy), slabs and desk copies included.</summary>
        public IReadOnlyList<AlbumEntry> Top(int n)
        {
            _top ??= _recs.OrderByDescending(r => r.Value).ThenBy(r => r.Copy.IsSlab ? 0 : 1).ThenBy(r => r.Copy.Id).Select(CopyEntry).ToList();
            return _top.Take(Math.Max(0, n)).ToList();
        }

        // ---- Themes -----------------------------------------------------------------------------------------------

        /// <summary>
        /// Archetype checklists (every card of the archetype; owned, ghost, or sealed when no printing is on sale): one per
        /// named archetype with 2 or more cards that have a TCG printing (or that you own), listed only when you own one of
        /// its cards or one is on sale (<see cref="OnSale"/>; a theme with neither stays hidden, name and all:
        /// <see cref="HiddenThemeCount"/>). A missing card that no pack on sale holds is a sealed pocket (no code, number or
        /// rarities), even when an earlier promo or tin printed it; a ghost's rarities are the ones it is on sale at. Slot
        /// numbers are the card's earliest printing ("LOB-005"). Built on first use, then kept.
        /// By name; empty without archetype names.
        /// </summary>
        public IReadOnlyList<SetChecklist> ThemeChecklists => _themeChecklists ??= BuildThemes();

        /// <summary>
        /// Themes <see cref="ThemeChecklists"/> leaves out because none of their cards is owned or on sale yet (counted the same
        /// way: named archetypes, sub-archetypes included, with 2 or more cards that have a TCG printing or that you own): the
        /// "N more arrive with later sets" line.
        /// </summary>
        public int HiddenThemeCount
        {
            get
            {
                _ = ThemeChecklists;
                return _hiddenThemes;
            }
        }

        /// <summary>
        /// Whether a card can be bought in a pack on sale now: it is in the pool of an open shop set (on sale by the shop year
        /// and level, as <see cref="Sets"/> opens them) or of another pack on the shelves (a house pack, an import). A theme's
        /// missing card is a ghost only when this holds, else a sealed pocket; the detail panel's Related tiles use it too.
        /// Base code in.
        /// </summary>
        public bool OnSale(uint baseCode) => OnSaleRarities(baseCode) != null;

        /// <summary>The rarities a card is on sale at (lowest first), or null when no pack on sale holds it.</summary>
        private List<Rarity>? OnSaleRarities(uint code)
        {
            if (_onSaleCards == null)
            {
                _onSaleCards = new Dictionary<uint, List<Rarity>>();
                foreach (var set in _onSaleSets)
                    foreach (var pair in set.Pool)
                        foreach (var c in pair.Value)
                        {
                            if (!_onSaleCards.TryGetValue(c, out var list)) _onSaleCards[c] = list = new List<Rarity>();
                            if (!list.Contains(pair.Key)) list.Add(pair.Key);
                        }
                foreach (var list in _onSaleCards.Values) list.Sort();
            }
            return _onSaleCards.TryGetValue(code, out var found) ? found : null;
        }

        private List<SetChecklist> BuildThemes()
        {
            var result = new List<SetChecklist>();
            if (_archetypes == null) return result;
            var col = _profile.Collection;
            var members = new Dictionary<ushort, List<CardInfo>>();
            foreach (var c in _cards.All)
            {
                // The editor's search set: no alternate artworks, no tokens, no nameless entries.
                if (c.Code == 0 || (c.Alias != 0 && _cards.Get(c.Alias) != null) || (c.Type & CardType.Token) != 0 || c.Name.Length == 0) continue;
                if (_printings.Of(c.Code, c.Alias).Length == 0 && !col.Owns(c.Code)) continue;
                foreach (var a in ArchetypeCodes(c))
                {
                    if (!members.TryGetValue(a, out var list)) members[a] = list = new List<CardInfo>();
                    list.Add(c);
                }
            }
            foreach (var pair in members)
            {
                if (pair.Value.Count < 2) continue;
                var name = ThemeName(pair.Key);
                var list = new SetChecklist
                {
                    Archetype = pair.Key,
                    Set = new PackSet { Info = new SetInfo { Code = CardSearch.ArchetypeTerm(name), Name = name } },
                };
                var slots = new List<(ChecklistSlot slot, SetKey key, string name)>();
                bool anyVisible = false;
                foreach (var c in pair.Value)
                {
                    bool owned = col.Owns(c.Code);
                    var sale = OnSaleRarities(c.Code);
                    var key = EarliestOf(c.Code, c.Alias);
                    var slot = new ChecklistSlot { Owned = owned };
                    if (owned || sale != null)
                    {
                        anyVisible = true;
                        slot.Code = c.Code;
                        slot.Number = key.Label;
                        if (sale != null) slot.Rarities.AddRange(sale);
                        if (owned)
                        {
                            foreach (var copy in col.CopiesOf(c.Code))
                                if (!slot.OwnedRarities.Contains(copy.Rarity)) slot.OwnedRarities.Add(copy.Rarity);
                            slot.OwnedRarities.Sort();
                            list.Owned++;
                        }
                    }
                    else slot.Sealed = true;
                    slots.Add((slot, key, c.Name));
                }
                if (!anyVisible)
                {
                    _hiddenThemes++;
                    continue;
                }
                // Visible pockets in set-number order, then the sealed ones (in the same hidden order: nothing to read from it).
                list.Slots = slots.OrderBy(s => s.slot.Sealed ? 1 : 0).ThenBy(s => s.key, Comparer<SetKey>.Create(CompareKeys))
                    .ThenBy(s => s.name, StringComparer.OrdinalIgnoreCase).Select(s => s.slot).ToList();
                list.Total = list.Slots.Count;
                list.Complete = list.Owned == list.Total;
                result.Add(list);
            }
            return result.OrderBy(t => t.Set.Info.Name, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Archetype).ToList();
        }

        // ---- Related ----------------------------------------------------------------------------------------------

        /// <summary>
        /// Related cards for the detail panel (the editor's Related button: <see cref="CardSearch.Related"/>: archetype mates,
        /// cards that name it, cards it names; itself excluded; archetype mates first), owned or not. Base codes; empty for
        /// an unknown card. Each card's list is worked out once per index (the panel asks on every cursor move).
        /// </summary>
        public IReadOnlyList<uint> Related(uint baseCode)
        {
            if (_related.TryGetValue(baseCode, out var known)) return known;
            var info = _cards.Get(baseCode);
            if (info == null) return Array.Empty<uint>();
            _search ??= new CardSearch(_cards);
            return _related[baseCode] = _search.Related(info).Select(c => c.Code).ToList();
        }
    }
}
