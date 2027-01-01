using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ygo.Engine.AI;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// A batch of story scenes queued for the next campaign screen (<see cref="Profile.StoryQueue"/>): a result's or a notice's
    /// events, the placeholders its scenes fill, its card unlocks (display only) and its Tag Cup partner (who speaks a
    /// "partner:" line).
    /// </summary>
    public sealed class StoryBatch
    {
        public List<string> Events = new List<string>();
        public Dictionary<string, string> Fill = new Dictionary<string, string>();
        /// <summary>The result's card unlocks, for the scenes' {card} and {set} only (<see cref="Shown"/>): replaying a batch never pays.</summary>
        public List<Grant> Grants = new List<Grant>();
        public string Partner = "";

        /// <summary>
        /// A grant as a queued scene shows it: what <see cref="CardUnlocks.For"/> and the results line read (kind, card, rarity,
        /// event, names, text), never its copy (<see cref="Grant.Copy"/> is null): the copy was paid at the duel, and nothing
        /// that replays the queue pays a grant (the story screen only reads its names).
        /// </summary>
        public static Grant Shown(Grant g) => new Grant
        {
            Kind = g.Kind, Character = g.Character, Code = g.Code, Rarity = g.Rarity, Text = g.Text, Event = g.Event,
            CardName = g.CardName, SetName = g.SetName, SetCode = g.SetCode, Owed = g.Owed,
        };
    }

    /// <summary>
    /// What happened to a new copy: kept, or turned into DP (a 4th Raw copy identical to three you own: see
    /// <see cref="Collection.Take"/>). Nothing you own is ever pushed out, so <see cref="Replaced"/> is always null in play
    /// (only the harness's old rule, <see cref="Collection.KeepRule.Three"/>, still swaps a copy out).
    /// </summary>
    public readonly struct Added
    {
        /// <summary>The card is in your collection now (false: a 4th identical copy, sold for DP).</summary>
        public readonly bool Kept;
        /// <summary>The copy it replaced (sold for DP): always null under the version rule (kept for the old rule and the UI protocol).</summary>
        public readonly Rarity? Replaced;
        public readonly int Dp;
        /// <summary>The copy kept (null when it was sold).</summary>
        public readonly CardCopy? Copy;
        /// <summary>
        /// A kept copy that is the first of its version you own (<see cref="Collection.KeyOf"/>: no copy you held, desk and slabs
        /// included, had its rarity, printing, text and condition word): the shop's NEW VERSION badge. False when it wasn't kept.
        /// </summary>
        public readonly bool NewVersion;

        public Added(bool kept, Rarity? replaced, int dp, CardCopy? copy = null, bool newVersion = false)
        {
            Kept = kept;
            Replaced = replaced;
            Dp = dp;
            Copy = copy;
            NewVersion = kept && newVersion;
        }
    }

    /// <summary>Where a copy came from; it sets the copy's grade odds (see <see cref="Grades"/>).</summary>
    public enum CopySource
    {
        /// <summary>A booster's regular slots.</summary>
        Pack,
        /// <summary>A booster's foil slot (Super Rare and up).</summary>
        Foil,
        /// <summary>Bought outright or traded for: the shop, the Card Trader, recipe packs, structure decks.</summary>
        Shop,
        /// <summary>The starter deck.</summary>
        Starter,
        /// <summary>A level-up or story reward.</summary>
        Reward,
        /// <summary>The used market (the post-game's second-hand copies).</summary>
        Used,
        /// <summary>A copy from a save made before copies were recorded one by one.</summary>
        Old,
        /// <summary>A bracket's Prize Pack (see <see cref="PrizePacks"/>): graded at the foil odds, paid 0, so it never sells for DP.</summary>
        Prize,
        /// <summary>Won at ante in the Back Alley (see <see cref="Ante"/>): its stake's grade and seed, paid 0, so it never sells for DP.</summary>
        Ante,
    }

    /// <summary>
    /// One copy of a card you own: the rarity it was printed at, its true grade (1-10, set when you got it and never
    /// rerolled), a seed for how its wear looks, and an id that stays with it (a deck's pins point at copies by id: <see cref="CopyPins"/>).
    /// </summary>
    public sealed class CardCopy
    {
        public uint Code;
        public Rarity Rarity;
        /// <summary>The true grade, 1 (Damaged) to 10 (Gem Mint). A Raw copy shows only its condition word.</summary>
        public int Grade;
        public uint Seed;
        public int Id;
        public CopySource Source;
        /// <summary>DP put into this copy (its share of a pack, its price, grading fees); the Sell desk pays at most half.</summary>
        public int Paid;
        /// <summary>The grade on its Gauge &amp; Gilt slab (0: Raw). It can differ from <see cref="Grade"/> by one.</summary>
        public int Slab;
        /// <summary>The lowest a resubmission can come back: the slab it was cracked out of (0: never graded).</summary>
        public int Floor;
        /// <summary>Times it has been graded (each attempt's result is fixed by the seed and this count).</summary>
        public int Submissions;
        /// <summary>At the Grading Desk: the duel count it's back at (0: not at the desk).</summary>
        public int ReadyAt;
        /// <summary>
        /// The text its printing carries (a texts.txt row's version id, 0 = current), the printing's set code ("MRD-069") and
        /// month ("2002-06", by set name) (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 4.1). Set when the copy is made
        /// (<see cref="Collection.Stamp(CardCopy, string, string)"/>) and saved; a copy from an older save, or one whose
        /// source names no real printing, is current text, printing unknown (0, "", ""). <see cref="Text"/> is stored, not
        /// derived again, so a later correction to texts.txt never changes a copy you own.
        /// </summary>
        public uint Text;
        public string Set = "", Printed = "";
        /// <summary>
        /// A keepsake's id ("" = an ordinary copy): "gus-album" (Gus's, <see cref="Keepsakes"/>), later "road:&lt;rank&gt;". A keepsake
        /// can't be sold, staked, traded or graded, and the arrival rule never counts or displaces it (ALBUM-NEXT-ECONOMY 5.2). Set
        /// only by <see cref="CardUnlocks.GiveKeepsake"/> and the save's readers; saved as the copy line's optional 15th field.
        /// </summary>
        public string Keepsake = "";

        public bool IsSlab => Slab > 0;
        public bool IsKeepsake => Keepsake.Length > 0;
        public bool AtDesk => ReadyAt > 0;

        /// <summary>The grade you can see: the slab's, or a Raw copy's word (Raw 9 and 10 both read Mint: the desk tells them apart).</summary>
        public int Shown => IsSlab ? Slab : Math.Min(Grade, 9);

        /// <summary>The look a replay keeps: rarity, grade and wear seed.</summary>
        public CopyLook Look => new CopyLook(Rarity, Grade, Seed, Slab);
    }

    /// <summary>
    /// Card grades: the odds a copy's true grade is drawn with, by where it came from, and the labels. The odds are the
    /// post-game plan's (POST-GAME-PLAN-2026-10-31, "Where grades come from"); shop-bought copies are always 8.
    /// </summary>
    public static class Grades
    {
        /// <summary>Per-mille odds of grades 10 down to 1.</summary>
        private static readonly int[] PackOdds = { 100, 350, 230, 220, 50, 40, 5, 5, 0, 0 };
        private static readonly int[] FoilOdds = { 60, 340, 240, 240, 50, 50, 10, 10, 0, 0 };
        private static readonly int[] UsedOdds = { 10, 60, 180, 170, 160, 160, 90, 80, 50, 40 };
        /// <summary>Copies from older saves: 7 to 10 only, so a collection looks as it did.</summary>
        private static readonly int[] OldOdds = { 100, 250, 400, 250, 0, 0, 0, 0, 0, 0 };
        /// <summary>The grade of a copy bought new (shop, trader, recipe packs, structure decks, starters, rewards): Raw Near Mint.</summary>
        public const int Fresh = 8;

        /// <summary>The true grade for a copy from this source with this seed: always the same for the same pair.</summary>
        public static int Roll(CopySource source, uint seed)
        {
            var odds = source switch
            {
                CopySource.Pack => PackOdds,
                CopySource.Foil or CopySource.Prize => FoilOdds,
                CopySource.Used or CopySource.Ante => UsedOdds,
                CopySource.Old => OldOdds,
                _ => null,
            };
            if (odds == null) return Fresh;
            int roll = (int)(Hash.Mix(seed, 0x6A09E667u) % 1000), sum = 0;
            for (int i = 0; i < odds.Length; i++)
                if (roll < (sum += odds[i])) return 10 - i;
            return Fresh;
        }

        /// <summary>
        /// The per-mille odds of a copy's true grade from this source, grades 10 down to 1 (a copy bought new: all at
        /// <see cref="Fresh"/>). For the shop's "Condition when pulled" line (see <see cref="ConditionOdds"/>).
        /// </summary>
        public static int[] OddsFor(CopySource source)
        {
            var odds = source switch
            {
                CopySource.Pack => PackOdds,
                CopySource.Foil or CopySource.Prize => FoilOdds,
                CopySource.Used or CopySource.Ante => UsedOdds,
                CopySource.Old => OldOdds,
                _ => null,
            };
            if (odds != null) return (int[])odds.Clone();
            var fresh = new int[10];
            fresh[10 - Fresh] = 1000;
            return fresh;
        }

        /// <summary>
        /// The odds by condition word as a Raw copy shows it (9 and 10 both read Mint), best first, words with no chance
        /// left out: "Mint 45%, Near Mint 45%, Excellent 9%, Played 1%" for a pack's regular slots.
        /// </summary>
        public static List<(string word, double share)> ConditionOdds(CopySource source)
        {
            var odds = OddsFor(source);
            var words = new List<(string word, double share)>();
            for (int i = 0; i < odds.Length; i++)
            {
                var word = Word(Math.Min(9, 10 - i));
                if (words.Count > 0 && words[words.Count - 1].word == word) words[words.Count - 1] = (word, words[words.Count - 1].share + odds[i] / 1000.0);
                else words.Add((word, odds[i] / 1000.0));
            }
            return words.Where(w => w.share > 0).ToList();
        }

        /// <summary>The word for a grade: Gem Mint, Mint, Near Mint, Excellent, Played, Damaged.</summary>
        public static string Word(int grade) => grade switch
        {
            >= 10 => "Gem Mint",
            9 => "Mint",
            >= 7 => "Near Mint",
            >= 5 => "Excellent",
            >= 3 => "Played",
            _ => "Damaged",
        };

        /// <summary>"Raw · Near Mint": what an ungraded copy shows (its number stays hidden until it's graded).</summary>
        public static string RawLabel(int grade) => $"Raw · {Word(grade)}";

        /// <summary>"9 Mint": a graded copy's label.</summary>
        public static string Label(int grade) => $"{grade} {Word(grade)}";

        /// <summary>The band's glyph, shown beside its word so a condition never reads by color alone.</summary>
        public static string Glyph(int grade) => grade switch
        {
            >= 10 => "✦",
            9 => "★",
            >= 7 => "◆",
            >= 5 => "●",
            >= 3 => "▲",
            _ => "✕",
        };

        /// <summary>The band's color (#RRGGBB), readable on the game's dark panels.</summary>
        public static string Color(int grade) => grade switch
        {
            >= 10 => "#9CF5D0",
            9 => "#6FE39A",
            >= 7 => "#B7E07A",
            >= 5 => "#F2B65E",
            >= 3 => "#F2925A",
            _ => "#F06A6A",
        };

        /// <summary>
        /// What the wear looks like. A Raw copy describes its band only (so the words never give away the hidden
        /// number); a graded copy, its exact grade.
        /// </summary>
        public static string Flavor(int grade, bool raw) => raw
            ? grade switch
            {
                >= 10 => "flawless",
                9 => "sharp corners",
                >= 7 => "a soft corner",
                >= 5 => "whitened edges",
                >= 3 => "scratched, faded",
                _ => "creased, chipped",
            }
            : grade switch
            {
                >= 10 => "flawless",
                9 => "sharp corners",
                8 => "one soft corner",
                7 => "two soft corners",
                6 => "whitened edges",
                5 => "edge wear, scratch",
                4 => "scratched, faded",
                3 => "grimy, faded",
                2 => "creased, chipped",
                _ => "creased, stained",
            };

        /// <summary>A Raw copy's condition line: "Raw · Near Mint: a soft corner" (Raw 9 and 10 both read Mint).</summary>
        public static string Condition(int grade) => $"{RawLabel(Math.Min(grade, 9))}: {Flavor(Math.Min(grade, 9), raw: true)}";

        /// <summary>A copy's condition as anyone can see it: "Raw · Mint: sharp corners", or for a slab "Grade 9 · Mint: sharp corners".</summary>
        public static string Describe(CardCopy copy) => copy.IsSlab
            ? $"Grade {copy.Slab} · {Word(copy.Slab)}: {Flavor(copy.Slab, raw: false)}"
            : Condition(copy.Grade);
    }

    /// <summary>A small integer hash, the same on every machine (copy seeds and grades must never change between runs).</summary>
    public static class Hash
    {
        public static uint Mix(uint a, uint b, uint c = 0)
        {
            ulong x = a * 0x9E3779B97F4A7C15UL ^ (b + 0x632BE59BD9B4E019UL) * 0xBF58476D1CE4E5B9UL ^ (c + 0x94D049BB133111EBUL);
            x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27; x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return (uint)x;
        }
    }

    /// <summary>
    /// The cards you own, one record per copy (<see cref="CardCopy"/>: rarity, grade, seed, id). Alternate artworks count as
    /// their base card. A copy's seed comes from the save's salt, its id and the card, so its grade is fixed the moment you
    /// get it. Every version of a card is kept (docs/dev/KEEP-COPIES-SPEC-2026-11-28.md, JAK-38): a new Raw copy sells on
    /// arrival only when you already hold <see cref="IdenticalCopies"/> Raw copies identical to it (<see cref="KeyOf"/>), and
    /// nothing you own is ever pushed out. A deck plays at most <see cref="DeckCopies"/> of a card. Copies are ordered by
    /// value (<see cref="Pricing.V"/>): the best one plays first. Copies at the Grading Desk stay yours but can't be played
    /// or sold until they're back. Decks name the copy a slot plays with an optional <see cref="CopyPins"/> note.
    /// </summary>
    public sealed class Collection
    {
        /// <summary>The most copies of a card a deck plays (AutoDeck, Ban Passes, loaner top-ups, the editor, validation), and
        /// what the deck-completion services (the Card Trader, recipes, Make it yours, gifts, drops, bounties, trades) stop at.</summary>
        public const int DeckCopies = 3;
        /// <summary>Raw, not-at-desk copies of one version (<see cref="KeyOf"/>) kept before a new identical one sells on arrival.</summary>
        public const int IdenticalCopies = 3;
        /// <summary>What the shops that sell single copies (used market, special orders, Moth's van, the rail) say instead of selling a 4th identical copy.</summary>
        public const string ExactCopyRefusal = "You have 3 of this exact copy.";

        /// <summary>
        /// Which copies stay on arrival (a harness knob for side-by-side runs; the game always plays <see cref="KeepRule.Versions"/>).
        /// </summary>
        public enum KeepRule
        {
            /// <summary>The rule before JAK-38: at most 3 owned; a 4th copy sells, or displaces the lowest-valued Raw copy (keeping the lone text).</summary>
            Three,
            /// <summary>Every version is kept; a 4th Raw copy identical to three you own sells on arrival.</summary>
            Versions,
            /// <summary>Everything is kept (nothing sells on arrival).</summary>
            All,
        }

        /// <summary>The arrival rule in force (<see cref="KeepRule.Versions"/> in play).</summary>
        public static KeepRule Keep = KeepRule.Versions;

        /// <summary>
        /// A copy's version (spec 3): its card, rarity, printing (<see cref="CardCopy.Set"/>; "" is "printing not recorded", a
        /// version of its own), the text it plays (canonical row, 0 = current) and its condition word as anyone can see it
        /// (<see cref="Grades.Word"/> of min(grade, 9), so Raw 9 and 10 are both "Mint"; a slab reads its label, "9 Mint", so a
        /// slab is never the same version as a Raw copy).
        /// </summary>
        public readonly struct VersionKey : IEquatable<VersionKey>
        {
            public readonly uint Code;
            public readonly Rarity Rarity;
            public readonly string Set;
            public readonly uint Text;
            public readonly string Word;

            public VersionKey(uint code, Rarity rarity, string set, uint text, string word)
            {
                Code = code;
                Rarity = rarity;
                Set = set ?? "";
                Text = text;
                Word = word ?? "";
            }

            public bool Equals(VersionKey other) => Code == other.Code && Rarity == other.Rarity && Text == other.Text
                                                    && string.Equals(Set, other.Set, StringComparison.Ordinal) && string.Equals(Word, other.Word, StringComparison.Ordinal);
            public override bool Equals(object? obj) => obj is VersionKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Code, (int)Rarity, Set ?? "", Text, Word ?? "");
            public static bool operator ==(VersionKey a, VersionKey b) => a.Equals(b);
            public static bool operator !=(VersionKey a, VersionKey b) => !a.Equals(b);
            public override string ToString() => $"{Code} {Rarity} {(string.IsNullOrEmpty(Set) ? "(not recorded)" : Set)} text {Text} {Word}";
        }

        /// <summary>
        /// What a 4th copy paid before copies had prices (5 Common up to 300 Starlight/Ghost). Copies from older saves count
        /// twice this as what you paid, so the Sell desk pays them exactly that.
        /// </summary>
        public static int SellValue(Rarity r) => r switch
        {
            Rarity.Common or Rarity.ShortPrint => 5,
            Rarity.Rare or Rarity.NormalParallelRare => 10,
            Rarity.SuperRare or Rarity.RareParallelRare or Rarity.StarfoilRare or Rarity.MosaicRare or Rarity.ShatterfoilRare => 20,
            Rarity.SecretRare or Rarity.UltraParallelRare or Rarity.PharaohsRare or Rarity.PremiumGoldRare => 60,
            Rarity.StarlightRare or Rarity.GhostRare or Rarity.GhostGoldRare => 300,
            _ => 40, // Ultra, Ultimate, Gold, Platinum and the rest
        };

        /// <summary>Each card's copies, best first (see <see cref="Compare"/>).</summary>
        private readonly Dictionary<uint, List<CardCopy>> _cards = new Dictionary<uint, List<CardCopy>>();

        /// <summary>This save's salt for copy seeds (0 for a scratch collection), and the next copy's id.</summary>
        public uint Salt;
        public int NextId = 1;

        /// <summary>
        /// The text timeline a copy's text is read from when it's stamped (<see cref="Stamp(CardCopy, string, string)"/>), and
        /// what <see cref="Assign"/>, <see cref="Take"/> and <see cref="CollectionRules"/> tell texts apart by. Set it where
        /// <see cref="CommonestOf"/> is set, before any copy is made: with <see cref="CardTexts.Empty"/> every stamp reads current.
        /// </summary>
        public CardTexts Texts = CardTexts.Empty;

        /// <summary>
        /// The printings packs, boxes, structure decks and the starter stamp their copies from (the other sources pass their
        /// own). Set it with <see cref="Texts"/>; null: those copies are made unstamped (current text, printing unknown).
        /// </summary>
        public PrintingIndex? Printings;

        private Func<uint, Rarity>? _commonest;

        /// <summary>
        /// A card's commonest printing (base code), which sets its value floor; set once printings are loaded. Without it a
        /// copy is valued as if its own rarity were the commonest.
        /// </summary>
        public Func<uint, Rarity>? CommonestOf
        {
            get => _commonest;
            set
            {
                _commonest = value;
                foreach (var list in _cards.Values) list.Sort(Compare);
            }
        }

        public IEnumerable<uint> Codes => _cards.Keys;
        public int Total => _cards.Values.Sum(c => c.Count);
        public int Distinct => _cards.Count;

        /// <summary>A copy's value: the one price every screen shows (<see cref="Pricing.V"/>).</summary>
        public int Value(CardCopy copy) => Pricing.V(copy, _commonest?.Invoke(copy.Code) ?? copy.Rarity);

        /// <summary>The copy's Raw Near Mint value (its rarity against the card's commonest printing): the grading fee's basis.</summary>
        public int Basis(CardCopy copy) => Pricing.Basis(copy.Rarity, _commonest?.Invoke(copy.Code) ?? copy.Rarity);

        /// <summary>What every sale pays (the Sell desk, Sell spares, Moth's Sell tab, a 4th identical copy on arrival): a quarter of its value, at most half of what you paid.</summary>
        public int SellPrice(CardCopy copy) => copy.IsKeepsake ? 0 : Math.Min(Value(copy) / 4, copy.Paid / 2);

        /// <summary>Best first: the higher value, then a slab before a Raw copy, then the older, so the order never changes on its own.</summary>
        public int Compare(CardCopy a, CardCopy b)
        {
            int va = Value(a), vb = Value(b);
            if (va != vb) return vb.CompareTo(va);
            if (a.IsSlab != b.IsSlab) return a.IsSlab ? -1 : 1;
            return a.Id.CompareTo(b.Id);
        }

        /// <summary>
        /// Adds new copies (bought, traded, rewarded...), each graded for <paramref name="source"/> and stamped with the
        /// printing <paramref name="setCode"/> dated <paramref name="printedYm"/> ("" for none: unstamped).
        /// </summary>
        public void Add(uint baseCode, Rarity rarity, int copies = 1, CopySource source = CopySource.Shop, int paid = 0, string setCode = "", string printedYm = "")
        {
            for (int i = 0; i < copies; i++)
            {
                var copy = NewCopy(baseCode, rarity, source);
                copy.Paid = paid;
                Stamp(copy, setCode, printedYm);
                Insert(copy);
            }
        }

        /// <summary>
        /// Stamps a copy with its printing (spec 4.1): the set code, the month it was printed ("yyyy-mm"; a full date is cut
        /// to its month) and the text that printing carries (<see cref="CardTexts.PrintedText"/> by <see cref="Texts"/>; 0 for
        /// a card with no timeline row). An empty set code or date leaves it unstamped: current text, printing unknown.
        /// </summary>
        public void Stamp(CardCopy copy, string setCode, string printedYm)
        {
            // One token each (the copy line is space-separated: a space would shift its later fields, the keepsake's included).
            setCode = NoSpaces(setCode);
            printedYm = NoSpaces(printedYm);
            // No timeline loaded (a missing texts.txt, a caller that never set Texts): unstamped, so no copy is frozen as current.
            bool known = setCode.Length > 0 && printedYm.Length >= 7 && Texts.Count > 0;
            copy.Set = known ? setCode : "";
            copy.Printed = known ? printedYm.Substring(0, 7) : "";
            copy.Text = known ? Texts.PrintedText(copy.Code, copy.Printed) : 0;
        }

        /// <summary>A field with any whitespace taken out ("" for null).</summary>
        internal static string NoSpaces(string? field) =>
            string.IsNullOrEmpty(field) ? "" : field!.Any(char.IsWhiteSpace) ? new string(field!.Where(c => !char.IsWhiteSpace(c)).ToArray()) : field!;

        /// <summary>Stamps a copy with a printing dated by <see cref="PrintingIndex.DateOf"/> (null: unstamped).</summary>
        public void Stamp(CardCopy copy, Printing? printing, PrintingIndex printings)
        {
            if (printing is Printing p) Stamp(copy, p.SetCode, printings.DateOf(p));
            else Stamp(copy, "", "");
        }

        /// <summary>
        /// A stored text as it plays (as <see cref="PlayTexts"/> reads a copy): a collectible row's canonical id (a dup's
        /// canonical entry), else 0, the current text (0 itself, a row since removed or marked `never` or `cpu`, or no texts).
        /// </summary>
        private uint Canonical(uint text) => text != 0 && Texts.Row(text) is TextRow row && row.Collectible ? row.Code : 0;

        /// <summary>
        /// The text a deck slot asks for (spec 4.3): 0 for the current text (a base card or alternate art, and a version entry
        /// no copy can carry: a `never` or `cpu` row, a Pre-Errata entry with no row, a ruling-only GOAT entry); else the
        /// collectible row a copy must carry: a Pre-Errata entry's own row (a dup's canonical), a GOAT entry's card's earliest.
        /// </summary>
        public static uint AskedText(uint slot, CardTexts texts, ICardDataProvider cards)
        {
            var info = cards.Get(slot);
            if (info == null) return 0;
            var baseCode = Banlist.BaseCode(slot, cards);
            if (baseCode == slot) return 0;
            switch (CardVersions.KindOf(info))
            {
                case CardVersions.TextKind.Goat: return texts.Earliest(baseCode)?.Code ?? 0;
                case CardVersions.TextKind.PreErrata: return texts.Row(slot) is TextRow row && row.Collectible ? row.Code : 0;
                default: return 0;
            }
        }

        /// <summary>A new copy with the next id, its seed from the salt, id and card, and its grade from the seed.</summary>
        public CardCopy NewCopy(uint baseCode, Rarity rarity, CopySource source)
        {
            int id = NextId++;
            uint seed = Hash.Mix(Salt, (uint)id, baseCode);
            return new CardCopy { Code = baseCode, Rarity = rarity, Id = id, Seed = seed, Source = source, Grade = Grades.Roll(source, seed) };
        }

        /// <summary>Puts a copy in as it is (loading a save, or copying another collection's).</summary>
        public void Insert(CardCopy copy)
        {
            var list = Append(copy);
            list.Sort(Compare);
        }

        /// <summary>
        /// Puts many copies in as they are, each card's list sorted once at the end (a save's copy lines, a collection copied
        /// whole): <see cref="Insert"/> one by one re-sorts a card's list on every copy.
        /// </summary>
        public void InsertAll(IEnumerable<CardCopy> copies)
        {
            var touched = new HashSet<uint>();
            foreach (var copy in copies)
            {
                Append(copy);
                touched.Add(copy.Code);
            }
            foreach (var code in touched) _cards[code].Sort(Compare);
        }

        private List<CardCopy> Append(CardCopy copy)
        {
            if (!_cards.TryGetValue(copy.Code, out var list)) _cards[copy.Code] = list = new List<CardCopy>();
            list.Add(copy);
            if (copy.Id >= NextId) NextId = copy.Id + 1;
            return list;
        }

        /// <summary>Takes a copy out (sold); false if it isn't here.</summary>
        public bool Remove(CardCopy copy)
        {
            if (!_cards.TryGetValue(copy.Code, out var list) || !list.Remove(copy)) return false;
            if (list.Count == 0) _cards.Remove(copy.Code);
            return true;
        }

        /// <summary>Orders a card's copies again after one changed (graded, cracked).</summary>
        public void Resort(uint baseCode)
        {
            if (_cards.TryGetValue(baseCode, out var list)) list.Sort(Compare);
        }

        /// <summary>
        /// Adds a pulled card, stamped with the printing <paramref name="setCode"/> dated <paramref name="printedYm"/> ("": unstamped),
        /// by the arrival rule (<see cref="Take"/>): kept unless it's a 4th Raw copy identical to three you own, which sells
        /// (<see cref="SellPrice"/>). A booster's Super Rare and up are graded at the foil slot's odds. <paramref name="paid"/>
        /// is its share of what you paid (-1: as an old save's copy).
        /// </summary>
        public Added AddPulled(uint baseCode, Rarity rarity, CopySource source = CopySource.Pack, int paid = -1, string setCode = "", string printedYm = "")
        {
            if (source == CopySource.Pack && rarity >= Rarity.SuperRare) source = CopySource.Foil;
            var copy = NewCopy(baseCode, rarity, source);
            copy.Paid = paid >= 0 ? paid : 2 * SellValue(rarity);
            Stamp(copy, setCode, printedYm);
            return Take(copy);
        }

        /// <summary>A copy's version (spec 3): see <see cref="VersionKey"/>.</summary>
        public VersionKey KeyOf(CardCopy copy) =>
            new VersionKey(copy.Code, copy.Rarity, copy.Set ?? "", Canonical(copy.Text), copy.IsSlab ? Grades.Label(copy.Slab) : Grades.Word(Math.Min(copy.Grade, 9)));

        /// <summary>
        /// Raw, not-at-desk copies you own with this copy's version (the copy itself not counted, if it's yours). Keepsakes never
        /// count, and a keepsake has none (it always arrives: ALBUM-NEXT-ECONOMY 5.2 row 9).
        /// </summary>
        public int Identical(CardCopy copy)
        {
            if (copy.IsSlab || copy.IsKeepsake || !_cards.TryGetValue(copy.Code, out var list)) return 0;
            var key = KeyOf(copy);
            int n = 0;
            foreach (var c in list)
                if (!ReferenceEquals(c, copy) && !c.IsSlab && !c.AtDesk && !c.IsKeepsake && KeyOf(c) == key) n++;
            return n;
        }

        /// <summary>
        /// Distinct versions owned of a card (desk copies included), each group best first, the groups in the order of their
        /// best copy (for the binder later, and the editor's lines).
        /// </summary>
        public IReadOnlyList<IGrouping<VersionKey, CardCopy>> Versions(uint baseCode) => CopiesOf(baseCode).GroupBy(KeyOf).ToList();

        /// <summary>
        /// The old rule's copy a 4th copy displaces, or the new copy itself when it isn't kept (<see cref="KeepRule.Three"/> only,
        /// a harness knob): of your Raw copies not at the desk and the new one, the lowest value goes, only among those whose text
        /// the four copies hold at least twice when any does (the lone text stays), else the lowest value.
        /// </summary>
        private CardCopy Outgoing(CardCopy copy)
        {
            var mine = _cards[copy.Code];
            var raw = mine.Where(c => !c.IsSlab && !c.AtDesk && !c.IsKeepsake).ToList();
            var order = Comparer<CardCopy>.Create(Compare);
            var held = mine.Append(copy).Select(c => Canonical(c.Text)).ToList();
            var eligible = raw.Append(copy).Where(c => held.Count(t => t == Canonical(c.Text)) >= 2).ToList();
            if (eligible.Count > 0) return eligible.OrderBy(c => c, order).Last();
            return raw.Append(copy).OrderBy(c => c, order).Last();
        }

        /// <summary>
        /// Whether a copy would stay if it joined: false only for a Raw copy identical to <see cref="IdenticalCopies"/> Raw,
        /// not-at-desk copies you own (<see cref="Identical"/>). Slabs always stay.
        /// </summary>
        public bool WouldKeep(CardCopy copy) => copy.IsKeepsake || Keep switch
        {
            KeepRule.All => true,
            KeepRule.Three => Owned(copy.Code) < DeckCopies || Outgoing(copy) != copy,
            _ => copy.IsSlab || Identical(copy) < IdenticalCopies,
        };

        /// <summary>
        /// Adds a copy made elsewhere (a pull, a purchase, a gift, a win) by the arrival rule: kept, unless it's a 4th Raw copy
        /// identical to three you own (<see cref="WouldKeep"/>), which isn't added and sells for <see cref="SellPrice"/> (the
        /// result's Dp: the caller pays it under its own refund kind, capped as it caps). The copy that sells is always the new
        /// one, so nothing you own is ever displaced: <see cref="Added.Replaced"/> is null.
        /// </summary>
        public Added Take(CardCopy copy)
        {
            bool isNew = !HasVersion(copy);
            if (Keep == KeepRule.Three)
            {
                // A keepsake always arrives and pushes nothing out (ALBUM-NEXT-ECONOMY 5.2 row 9), under the old rule too.
                if (Owned(copy.Code) < DeckCopies || copy.IsKeepsake)
                {
                    Insert(copy);
                    return new Added(true, null, 0, copy, isNew);
                }
                var worst = Outgoing(copy);
                if (worst == copy) return new Added(false, null, SellPrice(copy), null);
                Remove(worst);
                Insert(copy);
                return new Added(true, worst.Rarity, SellPrice(worst), copy, isNew);
            }
            if (!WouldKeep(copy)) return new Added(false, null, SellPrice(copy), null);
            Insert(copy);
            return new Added(true, null, 0, copy, isNew);
        }

        /// <summary>Whether you own a copy (other than this one) of this copy's version, desk copies and slabs included.</summary>
        public bool HasVersion(CardCopy copy)
        {
            if (!_cards.TryGetValue(copy.Code, out var list)) return false;
            var key = KeyOf(copy);
            foreach (var c in list)
                if (!ReferenceEquals(c, copy) && KeyOf(c) == key) return true;
            return false;
        }

        /// <summary>The copy ids the owning profile shows on the Album's front page and shelf (set by <see cref="Profile"/>'s constructor; null: none).</summary>
        public Func<ISet<int>>? ShownIds;

        /// <summary>
        /// What Sell spares would sell (spec 3), per card: every copy but the best <see cref="DeckCopies"/> playable copies of
        /// each text, the best copy of every version, slabs, copies at the desk, gifts (Paid 0) and pinned copies
        /// (<paramref name="pinnedIds"/>, <see cref="CopyPins.PinnedIds"/>), copies on the Album's front page or a stand
        /// (<see cref="AlbumFront.IsShown"/>, through <see cref="ShownIds"/>), and never so many that a card's playable copies
        /// drop below what a saved deck needs (<paramref name="neededByDecks"/>: the worst go first). Keepsakes are never spares. Cards in code order.
        /// </summary>
        public List<CardCopy> Spares(Func<uint, int> neededByDecks, ISet<int> pinnedIds)
        {
            var spares = new List<CardCopy>();
            var shown = ShownIds?.Invoke() ?? (ISet<int>)new HashSet<int>();
            foreach (var code in _cards.Keys.OrderBy(c => c).ToList())
            {
                var list = _cards[code];
                var keep = new HashSet<CardCopy>();
                foreach (var text in list.Where(c => !c.AtDesk).GroupBy(c => Canonical(c.Text)))
                    foreach (var c in text.Take(DeckCopies)) keep.Add(c);
                // The best copy in hand of each version (desk copies are kept anyway, and may come back slabs: another version).
                foreach (var version in list.Where(c => !c.AtDesk).GroupBy(KeyOf)) keep.Add(version.First());
                int room = Count(code) - Math.Max(0, neededByDecks(code));
                if (room <= 0) continue;
                // Worst first (the list is best first), so the copies a deck would play stay.
                var sell = list.Where(c => !keep.Contains(c) && !c.IsSlab && !c.AtDesk && c.Paid > 0 && !c.IsKeepsake && !pinnedIds.Contains(c.Id) && !shown.Contains(c.Id)).Reverse().Take(room);
                spares.AddRange(sell);
            }
            return spares;
        }

        /// <summary>
        /// Copies you can play of a card: every one but those at the Grading Desk. Decks, the editor and legality count
        /// these; <see cref="Owned"/> counts them all.
        /// </summary>
        public int Count(uint baseCode) => _cards.TryGetValue(baseCode, out var c) ? c.Count(x => !x.AtDesk) : 0;

        /// <summary>Copies you can play of a card with one text (0: the current text; a dup counts as its canonical row).</summary>
        public int Count(uint baseCode, uint text)
        {
            if (!_cards.TryGetValue(baseCode, out var c)) return 0;
            var want = Canonical(text);
            return c.Count(x => !x.AtDesk && Canonical(x.Text) == want);
        }

        /// <summary>Every copy you own of a card, those at the desk included (the deck-completion services' "you have 3" counts these).</summary>
        public int Owned(uint baseCode) => _cards.TryGetValue(baseCode, out var c) ? c.Count : 0;

        public bool Owns(uint baseCode) => _cards.ContainsKey(baseCode);

        /// <summary>The rarest copy you own, or null.</summary>
        public Rarity? Best(uint baseCode) => _cards.TryGetValue(baseCode, out var c) && c.Count > 0 ? c.Max(x => x.Rarity) : (Rarity?)null;

        /// <summary>A card's copies, best first (those at the desk included).</summary>
        public IReadOnlyList<CardCopy> CopiesOf(uint baseCode) =>
            _cards.TryGetValue(baseCode, out var c) ? c : (IReadOnlyList<CardCopy>)Array.Empty<CardCopy>();

        /// <summary>Every copy you own.</summary>
        public IEnumerable<CardCopy> All => _cards.Values.SelectMany(c => c);

        /// <summary>Owned copies by rarity, rarest first.</summary>
        public IEnumerable<(Rarity rarity, int copies)> Copies(uint baseCode) =>
            CopiesOf(baseCode).GroupBy(c => c.Rarity).OrderByDescending(g => g.Key).Select(g => (g.Key, g.Count()));

        /// <summary>
        /// The copy each slot of a deck plays (main deck, then extra deck, in the deck's order), per text (spec 4.3): a slot
        /// asking for an original (<see cref="AskedText"/>) takes a copy of that text, best first; then the current slots take
        /// the rest, current-text copies first (so originals stay free), then originals; a slot still without one takes
        /// whatever is left (it plays its current text). Within each pass a card's slots go in deck order and copies best
        /// first, so the same deck shows the same copies every duel. Null where you don't own enough (a borrowed card in a
        /// loaner) or the copy is at the Grading Desk. Alternate artworks use their base card's copies.
        /// A deck's pins (<see cref="CopyPins"/>, the "#pins" note: per card, the picked copy ids in pick order) come first: of a
        /// card's first n picks (n = its Main+Extra slots), each pick that is yours, isn't at the desk and isn't already placed
        /// goes into the first free slot of that card (deck order) its text fits: slots asking for an original first (its own
        /// text, then a GOAT slot for any original), then current slots (any copy). Picks that fit no free slot, and the slots
        /// no pick fills, fall back to the passes above. Pick order, not slot position, is what's saved, so a sort, a removal or
        /// a text switch never loses or misplaces a pick.
        /// </summary>
        public List<CardCopy?> Assign(Deck deck, ICardDataProvider cards) => Assign(deck, cards, usePins: true);

        /// <summary>
        /// <see cref="Assign(Deck, ICardDataProvider)"/>, with the deck's pins honoured or not (<paramref name="usePins"/> false:
        /// a Tag Cup partner's lent deck, which assigns from the same collection as today: pins are your seat's only).
        /// </summary>
        public List<CardCopy?> Assign(Deck deck, ICardDataProvider cards, bool usePins)
        {
            var codes = deck.Main.Concat(deck.Extra).ToList();
            var bases = codes.Select(c => Banlist.BaseCode(c, cards)).ToList();
            var asked = codes.Select(c => AskedText(c, Texts, cards)).ToList();
            // A GOAT slot plays with any collectible original of its card (PlayTexts), not only the earliest it asks for.
            var goat = codes.Select((c, i) => asked[i] != 0 && cards.Get(c) is CardInfo info && CardVersions.KindOf(info) == CardVersions.TextKind.Goat).ToList();
            var free = new Dictionary<uint, List<CardCopy>>();
            List<CardCopy> Free(uint baseCode) => free.TryGetValue(baseCode, out var l) ? l : free[baseCode] = CopiesOf(baseCode).Where(c => !c.AtDesk).ToList();
            var slots = new CardCopy?[codes.Count];
            void Pass(Func<int, bool> slot, Func<int, CardCopy, bool> fits)
            {
                for (int i = 0; i < codes.Count; i++)
                {
                    if (slots[i] != null || !slot(i)) continue;
                    var list = Free(bases[i]);
                    var copy = list.FirstOrDefault(c => fits(i, c));
                    if (copy == null) continue;
                    list.Remove(copy);
                    slots[i] = copy;
                }
            }
            // The deck's pins: per card, its first n picks (n = its slots), placed into the slots they fit, originals' slots first.
            var pins = usePins ? CopyPins.Read(deck) : null;
            if (pins != null && pins.Count > 0)
            {
                foreach (var card in pins.GroupBy(p => p.Key.code))
                {
                    var cardSlots = Enumerable.Range(0, codes.Count).Where(i => bases[i] == card.Key).ToList();
                    if (cardSlots.Count == 0) continue;
                    var list = Free(card.Key);
                    var picks = card.OrderBy(p => p.Key.k).Take(cardSlots.Count).Select(p => list.FirstOrDefault(c => c.Id == p.Value)).ToList();
                    void Place(Func<int, CardCopy, bool> fits)
                    {
                        for (int j = 0; j < picks.Count; j++)
                        {
                            var copy = picks[j];
                            if (copy == null || !list.Contains(copy)) continue;
                            foreach (var i in cardSlots)
                            {
                                if (slots[i] != null || !fits(i, copy)) continue;
                                list.Remove(copy);
                                slots[i] = copy;
                                break;
                            }
                        }
                    }
                    Place((i, c) => asked[i] != 0 && !goat[i] && Canonical(c.Text) == asked[i]);
                    Place((i, c) => goat[i] && Canonical(c.Text) != 0);
                    Place((i, c) => asked[i] == 0);
                }
            }
            Pass(i => asked[i] != 0 && !goat[i], (i, c) => Canonical(c.Text) == asked[i]);
            Pass(i => goat[i], (i, c) => Canonical(c.Text) != 0);
            Pass(i => asked[i] == 0, (i, c) => Canonical(c.Text) == 0);
            Pass(i => asked[i] == 0, (i, c) => true);
            Pass(i => true, (i, c) => true);
            return slots.ToList();
        }

        /// <summary>
        /// Rebuilds a save's old "card code rarity copies" line as copies: Raw, graded 7 to 10 from a seed of the card,
        /// rarity and copy number (the same for every save), so collections look as they did. They count as paid twice
        /// the old 4th-copy price, so the Sell desk pays that.
        /// </summary>
        public void AddOld(uint baseCode, Rarity rarity, int copies)
        {
            for (int i = 0; i < copies; i++)
            {
                uint seed = Hash.Mix(baseCode, (uint)rarity, (uint)(Owned(baseCode) + 1));
                Insert(new CardCopy
                {
                    Code = baseCode, Rarity = rarity, Id = NextId++, Seed = seed, Source = CopySource.Old,
                    Grade = Grades.Roll(CopySource.Old, seed), Paid = 2 * SellValue(rarity),
                });
            }
        }

        internal IEnumerable<(uint code, Rarity rarity, int copies)> Entries() =>
            _cards.SelectMany(c => c.Value.GroupBy(x => x.Rarity).Select(g => (c.Key, g.Key, g.Count())));
    }

    /// <summary>
    /// The DP ledger's names (plan step 11): every DP change goes through <see cref="Profile.Earn"/> from one of these sources
    /// or <see cref="Profile.Spend"/> at one of these sinks. Stable: they're saved ("earned"/"spent" lines) and measured.
    /// </summary>
    public static class Ledger
    {
        // ---- Sources ----
        /// <summary>Duel wins by kind (first-win bonus included): circuits, Tag Cups, guests, Library cups, the final's rounds.</summary>
        public const string Circuit = "circuit", Tag = "tag", Guest = "guest", Cup = "cup", Final = "final";
        /// <summary>A Library cup's Locals placement pay.</summary>
        public const string Locals = "locals";
        /// <summary>The DP a lost or drawn duel pays: "circuit.loss", "tag.loss", ...</summary>
        public static string Loss(string kind) => kind + ".loss";
        /// <summary>A clear's prize (or a guest's first-win prize): "circuit.prize", "tag.prize", "guest.prize", "cup.prize", "final.prize".</summary>
        public static string Prize(string kind) => kind + ".prize";
        public const string LevelUp = "levelup";
        /// <summary>
        /// 4th identical copies turned into DP: boosters and selection packs, recipe packs, structure decks; the used market and
        /// special orders (unreachable since JAK-38: those shops refuse a 4th identical copy; kept, saves hold lines under them).
        /// </summary>
        public const string PackRefund = "refund.pack", RecipeRefund = "refund.recipe", StructureRefund = "refund.structure",
            UsedRefund = "refund.used", OrderRefund = "refund.order";
        public const string Sell = "sell";
        /// <summary>Ban Pass slots bought when they were sold, refunded at load.</summary>
        public const string PassRefund = "passrefund";
        /// <summary>DP a check or a debug tool added (never in play).</summary>
        public const string Debug = "debug";
        /// <summary>
        /// The Back Alley's: bracket placement pay (Alley Brawl, the Midnight Open), and a copy a van purchase or a rail claim
        /// displaced (the old 4th-copy rule; unreachable since JAK-38, which refuses a 4th identical copy there; kept for saves).
        /// </summary>
        public const string Alley = "alley", AlleyRefund = "refund.alley";
        /// <summary>The Midnight Open's finish bonus (JAK-156): paid at the knockout or the title when no game of yours was conceded or left (a source).</summary>
        public const string AlleyFinish = "alley.finish";
        /// <summary>Accomplishments (docs/dev/CAREER-SPEC-2026-12-01.md), sources only: an in-duel one's first earning, its
        /// repeat pay (4.1), a career tier crossed in play, and the tiers an old save's one-time back-fill met.</summary>
        public const string AccomplishDuel = "accomplish.duel", AccomplishRepeat = "accomplish.repeat",
            AccomplishCareer = "accomplish.career", AccomplishBackfill = "accomplish.backfill";
        /// <summary>The week at Gus's, Stage 2 (docs/dev/CALENDAR-SPEC-2026-12-01.md 7.3), sources only: a daily challenge and a
        /// weekly challenge paid once their duel minimum is met, together at most the week cap (<see cref="Accomplishments.AfterDuel"/>).</summary>
        public const string AccomplishDay = "accomplish.day", AccomplishWeek = "accomplish.week";

        // ---- Sinks ----
        /// <summary>Real boosters and selection (house) packs (<see cref="PackSet.Sink"/>), and booster boxes (<see cref="BoosterBox"/>).</summary>
        public const string Packs = "packs", SelectionPacks = "packs.selection", Boxes = "packs.box";
        /// <summary>The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md), sinks: Gus's Pick single packs at the day's
        /// discount (packs past the day's limit go to the set's own sink), and the Saturday Tournament Pack.</summary>
        public const string PickPacks = "packs.pick", TournamentPacks = "packs.tournament";
        /// <summary>The day at Gus's (docs/dev/DAYTIME-SPEC-2026-12-02.md), sinks: Overtime; Last call's One short and Binder page;
        /// Last call's packs (Box end, Unmarked bag, the Last Tournament Pack).</summary>
        public const string Overtime = "calendar.overtime", LastCallCard = "lastcall.card", LastCallBinder = "lastcall.binder",
            LastCallPacks = "packs.lastcall";
        /// <summary>The Weekend Cup (docs/dev/DAYTIME-SPEC-2026-12-02.md 6.6): its entry (a sink) and its placement pay (a source, outside
        /// the calendar's weekly cap; every placement below the entry).</summary>
        public const string WeekendEntry = "weekend.entry", Weekend = "weekend";
        /// <summary>The Weekend Cup's finish bonus (JAK-156; docs/dev/WEEKEND-OPEN-PAY-SPEC-2026-12-24.md): the entry less 50 plus W a
        /// Saturday win, paid once when all three Saturday rounds were played (a source).</summary>
        public const string WeekendFinish = "weekend.finish";
        /// <summary>Recipe packs, a recipe bought outright, and Make it yours (a loaner's list bought outright).</summary>
        public const string RecipePack = "recipe.pack", RecipeOutright = "recipe.outright", MakeItYours = "makeityours";
        public const string Structure = "structure", Tokens = "tokens", Grading = "grading", Used = "used", Order = "order";
        /// <summary>The Library's sinks: era mats, engraved plates, Locals entries (<see cref="Cosmetics"/>, <see cref="Brackets"/>).</summary>
        public const string Mats = "mats", Engrave = "engrave", Brackets = "brackets";
        /// <summary>
        /// The Back Alley's sinks: a held DP stake lost (a loss or a quit; a stake that comes back writes no line), Moth's rail
        /// buy-backs, the contraband shelf, Moth's used contraband, Alley Brawl and Midnight Open entries.
        /// </summary>
        public const string AlleyStake = "alley.stake", AlleyRail = "alley.rail", AlleyShelf = "alley.shelf", AlleyUsed = "alley.used",
            AlleyBrackets = "alley.brackets";
        /// <summary>
        /// No Limits (docs/dev/NO-LIMITS-ECONOMY-2026-11-02.md 6.2): a No Limits stake lost (a loss or a quit; a stake that comes
        /// back writes no line), Invitational entries; and, a source, Invitational placement pay.
        /// </summary>
        public const string NoLimitsStake = "nolimits.stake", NoLimitsEntry = "nolimits.entry", NoLimits = "nolimits";
        /// <summary>The Champion's Ladder's duels (docs/dev/CHAMPIONS-LADDER-SPEC-2026-11-06.md section 5): "ladder", "ladder.loss", "ladder.prize".</summary>
        public const string Ladder = Campaign.Ladder.LedgerKind;
        /// <summary>The Album's premium covers (JAK-41, <see cref="AlbumCovers.BuyCover"/>): a sink only; nothing ever earns it.</summary>
        public const string AlbumCover = "album.cover";
        /// <summary>The Borrowed Road's sinks (ENDGAME-ECONOMY section 6): a run's fare and the bus's stages. No Road source exists.</summary>
        public const string RoadFare = "road.fare", RoadBus = "road.bus";
        /// <summary>
        /// Gus's Time Capsule's sinks (CAPSULE-BUILD-SPEC 3.4; JAK-153): a sitting's entry (the seat, kept), its deposit (held, back
        /// when round 5 settles) and a 5-0's frame.
        /// </summary>
        public const string CapsuleEntry = "capsule.entry", CapsuleDeposit = "capsule.deposit", CapsuleFrame = "capsule.frame";
        /// <summary>
        /// Gus's Time Capsule's three sources (JAK-153, CAPSULE-PAY-PROPOSAL R2 and R7), all earned in CapsulePlay alone: a round's pay
        /// (a win or a loss played out, in RecordDuel), the finish (the finish bonus and the prizes, in Finish) and the deposit's
        /// return (in Finish). Nothing else under capsule.* is ever earned.
        /// </summary>
        public const string CapsuleRound = "capsule.round", CapsuleFinish = "capsule.finish", CapsuleDepositBack = "capsule.deposit.back";

        /// <summary>sum(earned) - sum(spent): what the ledger says DP moved since a save started (== Dp - StartingDp for a save started with it).</summary>
        public static int Net(Profile profile) => profile.DpEarned.Values.Sum() - profile.DpSpent.Values.Sum();
    }

    /// <summary>
    /// Your campaign save: Duel Points, wins and losses against each character, your cards, and your duel deck.
    /// Stored as plain text (mods/save/profile.txt), so it's easy to back up or inspect.
    /// </summary>
    public sealed class Profile
    {
        public const int StartingDp = 1000;

        public int Dp = StartingDp;
        public Dictionary<string, int> Wins { get; } = new Dictionary<string, int>();
        /// <summary>The Tag Cup partner you picked last (a character id; "" = the default), and the deck each partner brings.</summary>
        public string TagPartner = "";
        public Dictionary<string, string> PartnerDecks { get; } = new Dictionary<string, string>();
        public Dictionary<string, int> Losses { get; } = new Dictionary<string, int>();
        /// <summary>Campaign matches won, keyed "circuit.match" (0-based), with how many times.</summary>
        public Dictionary<string, int> MatchWins { get; } = new Dictionary<string, int>();
        /// <summary>Losses in a row at a match (circuit, Tag Cup or guest, by its match key), until you win it.</summary>
        public Dictionary<string, int> LossStreaks { get; } = new Dictionary<string, int>();
        /// <summary>
        /// The circuits and Tag Cups (names, in order) this save's match keys count by; null for a save from before they
        /// were recorded. <see cref="Circuits.Migrate"/> moves the keys when circuits are added in between.
        /// </summary>
        public List<string>? CircuitLayout, TagCupLayout;

        /// <summary>After a duel at a match: a loss adds to its run of losses, a win ends it (a draw leaves it).</summary>
        public void NoteResult(string matchKey, int winner)
        {
            DuelsPlayed++;
            _lossRunBefore = LossesInARow(matchKey);
            if (winner == 0) LossStreaks.Remove(matchKey);
            else if (winner == 1) LossStreaks[matchKey] = LossesInARow(matchKey) + 1;
        }

        /// <summary>The run of losses the last NoteResult read before it updated; -1 once taken, or when none ran. Not saved.</summary>
        public int TakeLossRunBefore()
        {
            int run = _lossRunBefore;
            _lossRunBefore = -1;
            return run;
        }

        private int _lossRunBefore = -1;

        public int LossesInARow(string matchKey) => LossStreaks.TryGetValue(matchKey, out var n) ? n : 0;

        public static string MatchKey(int circuit, int match) => $"{circuit}.{match}";

        /// <summary>Campaign duels recorded (circuits, Tag Cups, guests): the Grading Desk and the used market count by them.</summary>
        public int DuelsPlayed;
        /// <summary>The used market's period on show and the listings sold in it (they come back when it changes).</summary>
        public int MarketEpoch = -1;
        /// <summary>Odile's notebook (JAK-160): the Grading Desk's tries since the last 9 and the last 10, per card at each rarity.</summary>
        public readonly GradeNotebook Notebook = new GradeNotebook();
        public HashSet<int> MarketSold { get; } = new HashSet<int>();
        public bool HasWon(int circuit, int match) => MatchWins.ContainsKey(MatchKey(circuit, match));
        public Collection Collection { get; } = new Collection();
        /// <summary>Name of the deck you take into campaign duels.</summary>
        public string Deck = "";
        public int PacksOpened;
        /// <summary>Duelist EXP (see <see cref="Leveling"/>); the level follows from it.</summary>
        public int Exp;
        public int Level => Leveling.LevelFor(Exp);
        /// <summary>Card Tokens to spend at the Card Trader, and how many were spent.</summary>
        public int Tokens, TokensSpent;
        /// <summary>Card Tokens bought with DP (see <see cref="DpServices"/>; each one raises the next price).</summary>
        public int TokensBought;
        /// <summary>
        /// Ban Pass slots bought with DP, from saves made when they were sold. Loading refunds them (<see cref="PassRefund"/>)
        /// and sets this to 0.
        /// </summary>
        public int PassesBought;
        /// <summary>DP refunded at load for bought Ban Pass slots (not saved; for a one-time note).</summary>
        public int PassRefund;
        /// <summary>Story scenes already shown (see <see cref="Story"/>).</summary>
        public HashSet<string> Seen { get; } = new HashSet<string>();

        /// <summary>
        /// Story scenes queued and not played yet, a batch per result or notice in the order queued (the app's queue: a result
        /// whose results screen never showed, or was left before its Continue), so quitting the app can't lose them; the next
        /// campaign screen after a load plays them. Saved as optional "storyq" lines (an older build ignores them; an old save
        /// loads with none). A batch's grants are display only (<see cref="StoryBatch.Shown"/>): the card unlocks were paid at
        /// the duel, and a batch keeps only what its scenes' {card} and {set} need, never the copy.
        /// </summary>
        public List<StoryBatch> StoryQueue { get; } = new List<StoryBatch>();

        /// <summary>
        /// No Limits Packs owed by an Invitational finished while its packs couldn't be opened (<see cref="Brackets.SettleHeld"/>):
        /// each pack's seed, the one its Finish would have opened it from. <see cref="Brackets.PayOwedPacks"/> opens them once
        /// the pool can fill a pack. Saved as optional "nlowed" lines; New Game+ keeps them.
        /// </summary>
        public List<uint> NoLimitsPacksOwed { get; } = new List<uint>();

        /// <summary>New Game+ cycles started (0 = the first playthrough).</summary>
        public int Cycle;

        /// <summary>
        /// Card unlocks paid or offered (see <see cref="CardUnlocks"/>), each once per save: "gift:&lt;id&gt;" (a rival's
        /// first-win gift), "giftowed:&lt;id&gt;" (held until it's in the shop's era), "bondtrade:&lt;id&gt;" (the bond 3
        /// trade offered), "bondtraded:&lt;id&gt;" (taken), "bondgift:&lt;id&gt;" (the bond 5 gift), "bondgiftowed:&lt;id&gt;",
        /// "bounty:&lt;id&gt;" (claimed) and "bountytoken:&lt;band&gt;" (that band's one token paid). New Game+ keeps them.
        /// </summary>
        public HashSet<string> Unlocks { get; } = new HashSet<string>();
        /// <summary>Shop sets completed (set code -> the card Gus framed for it, its poster's art).</summary>
        public Dictionary<string, uint> SetsDone { get; } = new Dictionary<string, uint>();
        /// <summary>Bounties claimed while there was no Recipe to pay from (and the band's token was paid): paid later.</summary>
        public int BountyOwed;
        /// <summary>
        /// Whether a save from before card unlocks has had the gifts for duelists it already beat (a new save: true).
        /// Saved as "unlocks 1"; <see cref="CardUnlocks.CatchUp"/> pays them once.
        /// </summary>
        public bool UnlocksCaughtUp;

        /// <summary>
        /// Counts a win against a duelist and notes it on the reward (<see cref="DuelReward.WinsAdded"/>), so
        /// <see cref="CardUnlocks.AfterDuel"/> can see which wins crossed a bond. Every win against a character goes through here.
        /// </summary>
        public void AddWin(string id, DuelReward reward)
        {
            int wins = WinsAgainst(id) + 1;
            Wins[id] = wins;
            reward.WinsAdded.Add((id, wins));
        }

        /// <summary>
        /// The Format Library (see <see cref="Library"/>): open once the Tier 0 Gauntlet was cleared, its match wins (keyed
        /// <see cref="Library.Key"/>, by cup name) and the wins taken with a deck of yours and no Ban Passes (for its stamps).
        /// New Game+ keeps all three: the Library is the post-game, and its first clears pay once.
        /// </summary>
        public bool LibraryOpen;
        public Dictionary<string, int> LibraryWins { get; } = new Dictionary<string, int>();
        public HashSet<string> LibraryBuilt { get; } = new HashSet<string>();
        /// <summary>Your own decks (no loaners) that have won a match at each Library cup (cup id -> deck names): the ones its binder can be engraved with.</summary>
        public Dictionary<string, HashSet<string>> LibraryDecks { get; } = new Dictionary<string, HashSet<string>>();

        /// <summary>
        /// The Library's cosmetics (see <see cref="Cosmetics"/>): the era mats you own, the one on your side of the board
        /// ("" for the free space mat), and the cups whose binders are engraved (cup id -> the deck's title as engraved:
        /// a later rename doesn't change the plate).
        /// </summary>
        public HashSet<string> Mats { get; } = new HashSet<string>();
        public string Mat = "";
        public Dictionary<string, string> Engravings { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Brackets (see <see cref="Brackets"/>): the one running (null for none), brackets entered (each entry's seed counts
        /// by it), and each cup's Locals history (cup id -> entries, titles, best placement). New Game+ keeps all three.
        /// </summary>
        public Bracket? Bracket;
        public int BracketsEntered;
        public Dictionary<string, LocalsRecord> Locals { get; } = new Dictionary<string, LocalsRecord>();

        /// <summary>
        /// The Back Alley (see <see cref="BackAlley"/>, <see cref="Ante"/>; docs/dev/ALLEY-SPEC-2026-11-01.md section 14): open once a
        /// Library cup is cleared; alley duels played (binder refills count by them); each table's night and first clear
        /// (table id -> state); the alley brackets' records (kind -> entries, titles, best; apart from <see cref="Locals"/>);
        /// tonight's opponents as built (and an encore, seat 0); your record against each headliner; each CPU's stake binder
        /// (owner key -> binder); the stakes of a duel being played (null between duels: a save loaded with one settles it
        /// as a loss); your cards on Moth's rail; the Unlisted binder's pages; the van's periods on show and their sold
        /// slots; stakes won and lost. New Game+ keeps all of it: the alley is post-game, and its first clears pay once.
        /// </summary>
        public bool AlleyOpen;
        public int AlleyDuels;
        public Dictionary<string, AlleyTableState> AlleyTables { get; } = new Dictionary<string, AlleyTableState>();
        public Dictionary<string, LocalsRecord> AlleyBrackets { get; } = new Dictionary<string, LocalsRecord>();
        public List<AlleyOpponent> AlleyOpponents { get; } = new List<AlleyOpponent>();
        public Dictionary<string, HeadlinerState> Headliners { get; } = new Dictionary<string, HeadlinerState>();
        public Dictionary<string, StakeBinder> Binders { get; } = new Dictionary<string, StakeBinder>();
        public AnteLive? AnteLive;
        public List<RailEntry> Rail { get; } = new List<RailEntry>();
        public List<UnlistedPage> UnlistedPages { get; } = new List<UnlistedPage>();
        public int VanUsedEpoch = -1, VanShelfEpoch = -1;
        public HashSet<int> VanUsedSold { get; } = new HashSet<int>();
        public HashSet<int> VanShelfSold { get; } = new HashSet<int>();
        /// <summary>The shelf's slabs bought this period, by what they are (<see cref="MothsVan.ShelfKey"/>); VanShelfSold keeps an older save's sold slots.</summary>
        public HashSet<string> VanShelfSoldCards { get; } = new HashSet<string>();
        public int AnteWins, AnteLosses;

        /// <summary>
        /// The campaign duel of yours being played (a circuit match, a Tag Cup match, a guest, a Library cup match or the
        /// champion's table, an "Every Era" round, a Locals game), saved from its Duel! until its result is recorded; null
        /// between duels. A save loaded with one settles it as a loss (<see cref="LiveDuels.Settle"/>). New Game+ clears it.
        /// </summary>
        public LiveDuel? LiveDuel;

        /// <summary>
        /// The Champion's Ladder (see <see cref="Campaign.Ladder"/>): your rungs, the visitors beaten, the top, and Ilse's sitting.
        /// Saved as optional "ladwin"/"ladsit" lines (a save without them reads as unclimbed). New Game+ leaves it alone, so a
        /// first climb never pays twice.
        /// </summary>
        public LadderState Ladder = new LadderState();

        /// <summary>
        /// The Borrowed Road (see <see cref="Campaign.Road"/>, <see cref="RoadPlay"/>): rank, Pilot's Log, Miles, souvenirs, bus,
        /// counters and the run in progress. Saved as optional "road*" lines (a default state writes none); New Game+ leaves it alone.
        /// </summary>
        public RoadState Road = new RoadState();

        /// <summary>
        /// Gus's Time Capsule (see <see cref="Capsules"/>, <see cref="CapsulePlay"/>): the shelves, the Log, pins, frames and the
        /// sitting in progress. Saved as optional "capsule*" lines (a default state writes none); New Game+ leaves it alone.
        /// </summary>
        public CapsuleState Capsule = new CapsuleState();

        /// <summary>
        /// Gus's Scorebook (see <see cref="CareerStats"/>, <see cref="Accomplishments"/>; docs/dev/CAREER-SPEC-2026-12-01.md): career
        /// totals, bests, the card, deck, partner and Many Hands tables, accomplishments earned and the title worn. Saved as optional
        /// "career*", "acc" and "title" lines (a default record writes none); New Game+ leaves it alone.
        /// </summary>
        public CareerStats Career = new CareerStats();

        /// <summary>
        /// The week at Gus's (see <see cref="CalendarState"/>, <see cref="GameCalendar"/>; docs/dev/CALENDAR-SPEC-2026-12-01.md): the
        /// clock, today's events and purchases, this week's Picks. Saved as optional "calendar*" lines (a default state writes
        /// none); New Game+ leaves it alone.
        /// </summary>
        public CalendarState Calendar = new CalendarState();

        /// <summary>
        /// The weekend at Gus's (see <see cref="WeekendState"/>, <see cref="WeekendCup"/>; docs/dev/DAYTIME-SPEC-2026-12-02.md section 6):
        /// the Weekend Cup entry, Gus's board and the prize packs owed at the counter. Saved as optional "weekend*" lines (a default
        /// state writes none); New Game+ leaves it alone.
        /// </summary>
        public WeekendState Weekend = new WeekendState();

        /// <summary>
        /// The DP ledger (plan step 11): DP spent at each sink and earned from each source (<see cref="Ledger"/> names them).
        /// Every DP change goes through <see cref="Spend"/> or <see cref="Earn"/>, so for a save started with the ledger,
        /// sum(earned) - sum(spent) == Dp - <see cref="StartingDp"/>. Saved as "spent" and "earned" lines; New Game+ keeps them.
        /// </summary>
        public Dictionary<string, int> DpSpent { get; } = new Dictionary<string, int>();
        public Dictionary<string, int> DpEarned { get; } = new Dictionary<string, int>();

        /// <summary>Pays <paramref name="dp"/> at a sink and counts it; false (nothing paid) when you can't afford it.</summary>
        public bool Spend(string sink, int dp)
        {
            if (dp < 0 || Dp < dp) return false;
            Dp -= dp;
            if (dp > 0) DpSpent[sink] = DpSpent.GetValueOrDefault(sink) + dp;
            return true;
        }

        /// <summary>Credits <paramref name="dp"/> from a source and counts it (0 or less: nothing happens).</summary>
        public void Earn(string source, int dp)
        {
            if (dp <= 0) return;
            Dp += dp;
            DpEarned[source] = DpEarned.GetValueOrDefault(source) + dp;
        }

        /// <summary>
        /// The one DP move with no ledger line: a duel's alley stakes put on the table (<see cref="Ante.Hold"/>). The DP stake
        /// leaves Dp into <paramref name="live"/>'s <see cref="AnteLive.Held"/>, since it isn't spent yet (mid-duel the ledger
        /// reconciles as Dp + held), and <paramref name="live"/> becomes <see cref="AnteLive"/>. Only when nothing is held
        /// (false, and nothing moves, otherwise): every DP held is <see cref="AnteLive"/>'s, so it can't go missing.
        /// </summary>
        public bool HoldStake(AnteLive live)
        {
            if (AnteLive != null) return false;
            if (live.Held > 0) Dp -= live.Held;
            AnteLive = live;
            return true;
        }

        /// <summary>
        /// The held stakes taken off the table as a duel settles (<see cref="Ante.Settle"/>'s first step, still no ledger
        /// line): <paramref name="live"/>'s held DP back into Dp, before a loss <see cref="Spend"/>s it, and
        /// <see cref="AnteLive"/> cleared. Returns the DP returned; 0 (a no-op) unless <paramref name="live"/> is the
        /// stake being held, so it returns only what <see cref="HoldStake"/> took, once.
        /// </summary>
        public int ReturnStake(AnteLive live)
        {
            if (AnteLive == null || !ReferenceEquals(AnteLive, live)) return 0;
            AnteLive = null;
            int held = Math.Max(0, live.Held);
            Dp += held;
            return held;
        }

        /// <summary>
        /// New Game+: the circuits start over from the first one, and everything you've earned stays (cards, decks, DP,
        /// level, tokens, and your record against each duelist). Seen story and shop lines stay seen; only the shop's
        /// once-per-opponent-per-circuit marks go, since the circuits they count are played again. The Library, the
        /// Back Alley and the Champion's Ladder are untouched (New Game+ can't start mid-duel, so no alley stakes are held across it).
        /// With <paramref name="circuits"/>, the recipes unlocked now are kept first (<see cref="Circuits.KeepRecipes"/>: the Recipe
        /// Book stays open across the cycles). Without them, the champion migration is due again (<see cref="Circuits.PrizesMigrated"/>
        /// removed), so the next load's <see cref="Circuits.Migrate"/> keeps them through its New Game+ rule instead. The recipes' unlock
        /// numbers (<see cref="RecipeStamps"/>, <see cref="RecipeSeq"/>) and <see cref="DeckUsed"/> stay.
        /// </summary>
        public void NewGamePlus(Circuits? circuits = null)
        {
            LiveDuel = null;
            if (circuits != null) circuits.KeepRecipes(this);
            else Unlocks.Remove(Circuits.PrizesMigrated);
            // A guest's prize won this cycle stays paid (GuestList.PrizeKey, GuestList.TagPrizeKey: every guest's prize pays once per
            // save): marked here too, so a save from before the marks keeps them through its next New Game+.
            foreach (var key in MatchWins.Keys.Where(k => k.StartsWith("guest:", StringComparison.Ordinal)).ToList()) Unlocks.Add(GuestList.PrizeKey(key.Substring(6)));
            foreach (var key in MatchWins.Keys.Where(k => k.StartsWith("guesttag:", StringComparison.Ordinal)).ToList()) Unlocks.Add(GuestList.TagPrizeKey(key.Substring(9)));
            MatchWins.Clear();
            LossStreaks.Clear();
            Seen.RemoveWhere(key => key.StartsWith(ShopVoice.OpponentSeen, StringComparison.Ordinal));
            Cycle++;
        }

        /// <summary>
        /// The historic challenge, chosen when the campaign starts (off by default): tokens only buy cards released up to
        /// the shop's era, and a circuit with a ban list only allows cards released by its format.
        /// </summary>
        public bool EraLimited;
        /// <summary>The poster on your plate (a <see cref="Posters"/> id, "emblem" for the gold emblem, "" for the first poster).</summary>
        public string Poster = "";
        /// <summary>Cards you're after (base code -> copies wanted), set by the deck editor's Recipe; the shop ranks sets by it.</summary>
        public Dictionary<uint, int> Wishlist { get; } = new Dictionary<uint, int>();
        /// <summary>Your level when each band's era opened in the shop (era -> level): levels since then open later sets.</summary>
        public Dictionary<int, int> BandStartLevel { get; } = new Dictionary<int, int>();

        /// <summary>The deck the wishlist is for.</summary>
        public string WishlistFor = "";

        /// <summary>
        /// The Album (JAK-39, docs/dev/ALBUM-SPEC-2026-11-29.md): the highest copy id seen when it last closed (copies above it
        /// are "new": <see cref="AlbumIndex"/>) and whether it has been opened (Gus's first-open scene). Saved as one optional
        /// "album &lt;last seen&gt; &lt;opened 0/1&gt;" line; an older save has none (0, false), an older build ignores it.
        /// </summary>
        public int AlbumLastSeen;
        public bool AlbumOpened;

        /// <summary>
        /// When each recipe unlocked, as an order number (recipe Key (<see cref="RecipeBook.Key"/>) -> number; higher = unlocked later),
        /// given by <see cref="RecipeBook.Stamp"/> (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md section D). Never removed (New Game+
        /// keeps them). Saved as optional "recipeat &lt;seq&gt; &lt;key&gt;" lines; an older save has none (its first Stamp numbers what it
        /// has unlocked in circuit order), an older build ignores them.
        /// </summary>
        public Dictionary<string, int> RecipeStamps { get; } = new Dictionary<string, int>();
        /// <summary>The last number <see cref="RecipeBook.Stamp"/> gave (an optional "recipeseq &lt;n&gt;" line).</summary>
        public int RecipeSeq;
        /// <summary>Your own decks last duelled with, most recent first, at most 8 (optional "deckused &lt;name&gt;" lines, in this order).</summary>
        public List<string> DeckUsed { get; } = new List<string>();
        /// <summary>How many decks <see cref="DeckUsed"/> remembers.</summary>
        public const int DeckUsedMax = 8;

        /// <summary>Puts <paramref name="deck"/> first in <see cref="DeckUsed"/> (once; the list keeps <see cref="DeckUsedMax"/>); an empty name is ignored.</summary>
        public void MarkDeckUsed(string deck)
        {
            if (string.IsNullOrEmpty(deck)) return;
            DeckUsed.RemoveAll(d => string.Equals(d, deck, StringComparison.Ordinal));
            DeckUsed.Insert(0, deck);
            if (DeckUsed.Count > DeckUsedMax) DeckUsed.RemoveRange(DeckUsedMax, DeckUsed.Count - DeckUsedMax);
        }

        /// <summary>
        /// The Album's front page and Champion's shelf (JAK-40, <see cref="AlbumFront"/>): the copies you placed in the 10
        /// front-page slots (0 = the hero) and on the 10 stands (null: Odile's pick fills it), and the plates engraved for
        /// copies (copy id -> plate). Saved as optional "front &lt;slot&gt; &lt;copy id&gt; &lt;code&gt;", "shelf &lt;stand&gt; &lt;copy id&gt; &lt;code&gt;"
        /// and "plate &lt;copy id&gt; &lt;kind&gt; &lt;yyyy-mm-dd&gt;" lines, written only when set; load keeps them as read
        /// (<see cref="AlbumFront.Prune"/> clears dead ones when the Album opens). New Game+ keeps them.
        /// </summary>
        public ShownSlot?[] Front = new ShownSlot?[AlbumFront.Slots];
        public ShownSlot?[] Shelf = new ShownSlot?[AlbumFront.Stands];
        public Dictionary<int, Plate> Plates = new Dictionary<int, Plate>();

        /// <summary>
        /// The Album's stamps and covers (JAK-41, <see cref="AlbumStamps"/>, <see cref="AlbumCovers"/>): each stamp recorded (id ->
        /// its date and whether it has landed), the premium covers bought, and the cover worn ("" = the default). Saved as
        /// optional "albumstamp &lt;id&gt; &lt;yyyy-mm-dd&gt; &lt;0|1&gt;", "albumcover &lt;id&gt;" and "albumwear &lt;id&gt;" lines, written only when set,
        /// so an old save re-saves byte-identical. New Game+ keeps them.
        /// </summary>
        public Dictionary<string, StampRecord> Stamps { get; } = new Dictionary<string, StampRecord>(StringComparer.Ordinal);
        public HashSet<string> CoversBought { get; } = new HashSet<string>(StringComparer.Ordinal);
        public string CoverWorn = "";

        /// <summary>
        /// How you like to look at the Album (JAK-43, <see cref="Campaign.AlbumView"/>): the Cards tab's sort, direction, layout and
        /// Every copy, the Sets tab's shelf and sorts. Saved as one optional "albumview key=value ..." line, written only when
        /// not v1's defaults, so an old save re-saves byte-identical. Unknown keys and bad values fall back to defaults.
        /// </summary>
        public AlbumView AlbumView = new();

        /// <summary>Hooks the collection to this profile's front page and shelf, so <see cref="Collection.Spares"/> keeps shown copies.</summary>
        public Profile()
        {
            Collection.ShownIds = () => AlbumFront.ShownIds(this);
        }

        /// <summary>
        /// The card shop's memory (SHOP-REWORK-SPEC section 7): visits from the campaign (<see cref="Arrivals.Visit"/>), the
        /// newest shop year seen (0: never visited; it only grows, so New Game+ brings nothing back as new), the years whose
        /// sets arrived on which visit (dropped once they're no longer new), and each voice hook's count of lines played once
        /// all were heard (<see cref="ShopVoice"/>). New Game+ leaves all four.
        /// </summary>
        public int ShopVisits, ShopYearSeen;
        public Dictionary<int, int> Arrivals { get; } = new Dictionary<int, int>();
        public Dictionary<string, int> VoiceCounts { get; } = new Dictionary<string, int>();

        /// <summary>
        /// Opens a pack you've paid for: every card goes into the collection, and a 4th copy identical to three you own turns
        /// into DP (<see cref="Collection.Take"/>), at most half the pack's price per pack, so packs of a finished set never make
        /// DP. <paramref name="refund"/> is the DP credited.
        /// </summary>
        public List<(Pull pull, bool isNew, Added added)> OpenPack(PackSet set, Random rng, out int refund) => OpenPack(set, rng, set.Price, out refund);

        /// <summary>
        /// <see cref="OpenPack(PackSet, Random, out int)"/> for a pack bought at <paramref name="price"/> (Gus's Pick, a Tournament
        /// Pack; docs/dev/CALENDAR-SPEC-2026-12-01.md 5.1): the copies' Paid shares sum to <paramref name="price"/> and the 4th-copy
        /// refund is capped at <paramref name="price"/> / 2. <see cref="PackSet.Price"/> is never read or written here.
        /// </summary>
        public List<(Pull pull, bool isNew, Added added)> OpenPack(PackSet set, Random rng, int price, out int refund)
        {
            var opened = new List<(Pull, bool, Added)>();
            int sold = 0;
            var pulls = PackCatalog.Open(set, rng).ToList();
            // Each pull's share of the price (by what it's worth), so the Sell desk knows what you paid for it.
            var shares = Pricing.Shares(price, pulls.Select(p => Pricing.Basis(p.Rarity, Collection.CommonestOf?.Invoke(p.Code) ?? p.Rarity)).ToList());
            for (int i = 0; i < pulls.Count; i++)
            {
                var pull = pulls[i];
                bool isNew = !Collection.Owns(pull.Code);
                var (setCode, printed) = PackPrint(set, pull, Collection.Printings);
                var added = Collection.AddPulled(pull.Code, pull.Rarity, CopySource.Pack, shares[i], setCode, printed);
                sold += added.Dp;
                opened.Add((pull, isNew, added));
            }
            refund = Math.Min(sold, price / 2);
            Earn(Ledger.PackRefund, refund);
            PacksOpened++;
            return opened;
        }

        /// <summary>
        /// The printing a pack's pull is (spec 4.2), as (set code, date), ("", "") for none: a real booster's card in that set
        /// at the pulled rarity (<see cref="CopyPrints.InSet"/>), dated as the pack's set (so a 2002 booster's pull is the 2002
        /// printing even where a later reprint shares its code); a house pack's, as a shop copy by the shop's year it was
        /// built for; an OCG import's, none (no TCG printing: current text). Nothing here touches the pack's Random.
        /// </summary>
        public static (string setCode, string printed) PackPrint(PackSet set, Pull pull, PrintingIndex? printings)
        {
            if (printings == null || ImportShelf.IsImport(set)) return ("", "");
            if (SelectionPacks.IsHousePack(set))
                return CopyPrints.Shop(pull.Code, pull.Rarity, set.StampYear, printings, null) is Printing h ? (h.SetCode, printings.DateOf(h)) : ("", "");
            var p = CopyPrints.InSet(pull.Code, pull.Rarity, set.Info.Code, printings, null);
            if (p == null) return ("", "");
            return (p.Value.SetCode, set.Info.Date.Length >= 7 ? set.Info.Date : printings.DateOf(p.Value));
        }

        /// <summary>
        /// Buys a structure deck: every card goes into the collection (a 4th identical copy pays DP like a pack's would:
        /// a deck's copies are one printing, Raw Near Mint, so a second deck's are identical to the first's). Returns the cards kept. The caller saves the deck as a campaign deck. Each copy is the deck's set's
        /// printing when the deck file names it (`#set &lt;prefix&gt;`), else a shop copy by <paramref name="shopYear"/>.
        /// </summary>
        public int BuyStructureDeck(Deck deck, int price, ICardDataProvider cards, int shopYear = 9999)
        {
            if (!Spend(Ledger.Structure, price)) return 0;
            int kept = 0, sold = 0;
            var codes = deck.Main.Concat(deck.Extra).Select(c => Banlist.BaseCode(c, cards)).ToList();
            var shares = Pricing.Shares(price, codes.Select(c => Pricing.Basis(Rarity.Common, Collection.CommonestOf?.Invoke(c) ?? Rarity.Common)).ToList());
            var prefix = deck.Note("set").Trim();
            for (int i = 0; i < codes.Count; i++)
            {
                string setCode = "", printed = "";
                if (Collection.Printings is PrintingIndex printings)
                {
                    Printing? p = null;
                    if (prefix.Length > 0)
                        p = CopyPrints.InSet(codes[i], Rarity.Common, prefix, printings, cards)
                            ?? printings.Of(codes[i], cards.Get(codes[i])?.Alias ?? 0).Where(x => PrintingIndex.SetPrefix(x.SetCode) == prefix)
                                .OrderBy(x => x.SetCode, StringComparer.Ordinal).Select(x => (Printing?)x).FirstOrDefault();
                    p ??= CopyPrints.Shop(codes[i], Rarity.Common, shopYear, printings, cards) ?? CopyPrints.NewestOfAny(codes[i], shopYear, printings, cards);
                    if (p is Printing found) { setCode = found.SetCode; printed = printings.DateOf(found); }
                }
                var added = Collection.AddPulled(codes[i], Rarity.Common, CopySource.Shop, shares[i], setCode, printed);
                if (added.Kept) kept++;
                sold += added.Dp;
            }
            // Extra copies pay back at most half the price, like a pack's.
            Earn(Ledger.StructureRefund, Math.Min(sold, price / 2));
            return kept;
        }

        /// <summary>Wishlist cards you still have fewer copies of than you want.</summary>
        public HashSet<uint> Wanted() => new HashSet<uint>(Wishlist.Where(w => Collection.Count(w.Key) < w.Value).Select(w => w.Key));
        public DateTime Started = DateTime.Now;

        public int WinsAgainst(string id) => Wins.TryGetValue(id, out var n) ? n : 0;
        public bool HasBeaten(string id) => WinsAgainst(id) > 0;

        /// <summary>
        /// A new save: the starter deck's cards (at their most common printing, 3 copies at most, each the newest printing at
        /// that rarity: current text) and some DP. <paramref name="texts"/> is the text timeline the collection stamps by
        /// (<see cref="Collection.Texts"/>).
        /// </summary>
        public static Profile New(Deck starter, ICardDataProvider cards, PrintingIndex? printings, CardTexts? texts = null)
        {
            var profile = new Profile { Deck = starter.Name, UnlocksCaughtUp = true };
            // A new save never looks old to the Career's one-time back-fill (spec 6.2): counted from its start.
            profile.Career.BackfillDone = true;
            profile.Career.Since = profile.Started.Date;
            // A new save starts its week on a Wednesday, the first day (CALENDAR-SPEC 6.1).
            profile.Calendar = CalendarState.NewSave();
            profile.Collection.Salt = (uint)Guid.NewGuid().GetHashCode();
            if (texts != null) profile.Collection.Texts = texts;
            profile.Collection.Printings = printings;
            if (printings != null) profile.Collection.CommonestOf = code => printings.Commonest(code, cards.Get(code)?.Alias ?? 0);
            foreach (var code in starter.Main.Concat(starter.Extra).Concat(starter.Side))
            {
                var baseCode = Banlist.BaseCode(code, cards);
                var info = cards.Get(baseCode);
                var list = printings?.Of(baseCode, info?.Alias ?? 0);
                var rarity = list != null && list.Length > 0 ? list[list.Length - 1].Rarity : Rarity.Common;
                var print = printings != null ? CopyPrints.Newest(baseCode, rarity, 9999, printings, cards) : null;
                if (profile.Collection.Count(baseCode) < Collection.DeckCopies)
                    profile.Collection.Add(baseCode, rarity, 1, CopySource.Starter, 0, print?.SetCode ?? "", print is Printing p ? printings!.DateOf(p) : "");
            }
            return profile;
        }

        // ---- Save file -------------------------------------------------------------------------------

        /// <summary>
        /// Writes the save (via a temporary file, so a crash mid-save never loses the old one). <paramref name="backup"/>: the old
        /// save becomes profile.txt.bak first (one step back); a progress-only save (the story queue, a scene seen) passes false,
        /// so the backup stays the last real save's.
        /// </summary>
        public void Save(string path, bool backup = true)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# YgoCampaign save. One fact per line; one line per card copy: copy <id> <rarity> <grade> <wear seed> <copy id> <source>.");
            sb.AppendLine("version 1");
            sb.AppendLine($"started {Started.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"dp {Dp}");
            sb.AppendLine($"deck {Deck}");
            sb.AppendLine($"packs {PacksOpened}");
            sb.AppendLine($"exp {Exp}");
            sb.AppendLine($"tokens {Tokens} {TokensSpent}");
            sb.AppendLine($"bought {TokensBought} {PassesBought}");
            if (TagPartner.Length > 0) sb.AppendLine($"partner {TagPartner}");
            foreach (var d in PartnerDecks.OrderBy(p => p.Key)) sb.AppendLine($"partnerdeck {d.Key} {d.Value}");
            sb.AppendLine($"eralimited {(EraLimited ? 1 : 0)}");
            if (Poster.Length > 0) sb.AppendLine($"poster {Poster}");
            sb.AppendLine($"cycle {Cycle}");
            if (UnlocksCaughtUp) sb.AppendLine("unlocks 1");
            foreach (var u in Unlocks.OrderBy(k => k, StringComparer.Ordinal)) sb.AppendLine($"unlock {u}");
            foreach (var d in SetsDone.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.AppendLine($"setdone {d.Key} {d.Value}");
            if (BountyOwed > 0) sb.AppendLine($"bountyowed {BountyOwed}");
            if (LibraryOpen) sb.AppendLine("library 1");
            foreach (var w in LibraryWins.OrderBy(p => p.Key)) sb.AppendLine($"libwin {w.Key} {w.Value}");
            foreach (var b in LibraryBuilt.OrderBy(k => k)) sb.AppendLine($"libbuilt {b}");
            foreach (var d in LibraryDecks.OrderBy(p => p.Key)) foreach (var deck in d.Value.OrderBy(n => n)) sb.AppendLine($"libdeck {d.Key} {deck}");
            foreach (var m in Mats.OrderBy(k => k)) sb.AppendLine($"matown {m}");
            if (Mat.Length > 0) sb.AppendLine($"mat {Mat}");
            foreach (var e in Engravings.OrderBy(p => p.Key)) sb.AppendLine($"engrave {e.Key} {e.Value}");
            foreach (var s in DpSpent.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.AppendLine($"spent {s.Key} {s.Value}");
            foreach (var e in DpEarned.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.AppendLine($"earned {e.Key} {e.Value}");
            Brackets.Write(this, sb);
            LiveDuels.Write(this, sb);
            WriteAlley(sb);
            Ladder.Write(sb);
            Road.Write(sb);
            Capsule.Write(sb);
            Career.Write(sb);
            Calendar.Write(sb);
            Weekend.Write(sb);
            foreach (var id in Seen.OrderBy(s => s, StringComparer.Ordinal)) sb.AppendLine($"seen {id}");
            WriteStoryQueue(sb);
            foreach (var w in Wins.OrderBy(p => p.Key)) sb.AppendLine($"win {w.Key} {w.Value}");
            foreach (var l in Losses.OrderBy(p => p.Key)) sb.AppendLine($"loss {l.Key} {l.Value}");
            foreach (var m in MatchWins.OrderBy(p => p.Key)) sb.AppendLine($"match {m.Key} {m.Value}");
            foreach (var r in LossStreaks.OrderBy(p => p.Key)) sb.AppendLine($"streak {r.Key} {r.Value}");
            // The Recipe Book's unlock order and your recently used decks (all optional: nothing written when empty).
            if (RecipeSeq > 0) sb.AppendLine($"recipeseq {RecipeSeq}");
            foreach (var s in RecipeStamps.OrderBy(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)) sb.AppendLine($"recipeat {s.Value} {s.Key}");
            foreach (var d in DeckUsed) sb.AppendLine($"deckused {d}");
            if (CircuitLayout != null) sb.AppendLine($"circuits {string.Join("|", CircuitLayout)}");
            if (TagCupLayout != null) sb.AppendLine($"tagcups {string.Join("|", TagCupLayout)}");
            if (WishlistFor.Length > 0) sb.AppendLine($"wishfor {WishlistFor}");
            foreach (var w in Wishlist.OrderBy(p => p.Key)) sb.AppendLine($"wish {w.Key} {w.Value}");
            if (AlbumLastSeen > 0 || AlbumOpened) sb.AppendLine($"album {AlbumLastSeen} {(AlbumOpened ? 1 : 0)}");
            for (int i = 0; i < Front.Length; i++) if (Front[i] is ShownSlot f) sb.AppendLine($"front {i} {f.CopyId} {f.Code}");
            for (int i = 0; i < Shelf.Length; i++) if (Shelf[i] is ShownSlot f) sb.AppendLine($"shelf {i} {f.CopyId} {f.Code}");
            foreach (var pl in Plates.OrderBy(p => p.Key)) sb.AppendLine($"plate {pl.Key} {pl.Value.Kind.ToString().ToLowerInvariant()} {pl.Value.Date}");
            foreach (var st in Stamps.Values.OrderBy(x => x.Id, StringComparer.Ordinal)) sb.AppendLine($"albumstamp {st.Id} {st.Date} {(st.Landed ? 1 : 0)}");
            foreach (var cv in CoversBought.OrderBy(x => x, StringComparer.Ordinal)) sb.AppendLine($"albumcover {cv}");
            if (CoverWorn.Length > 0) sb.AppendLine($"albumwear {CoverWorn}");
            if (AlbumView?.Line() is string albumView) sb.AppendLine(albumView);
            foreach (var b in BandStartLevel.OrderBy(p => p.Key)) sb.AppendLine($"bandlevel {b.Key} {b.Value}");
            if (ShopVisits > 0) sb.AppendLine($"shopvisits {ShopVisits}");
            if (ShopYearSeen > 0) sb.AppendLine($"shopseen {ShopYearSeen}");
            foreach (var a in Arrivals.OrderBy(p => p.Key)) sb.AppendLine($"arrival {a.Key} {a.Value}");
            foreach (var v in VoiceCounts.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.AppendLine($"voice {v.Key} {v.Value}");
            // One line per copy: card, rarity, grade, wear seed, id, source.
            sb.AppendLine($"copies {Collection.Salt} {Collection.NextId}");
            foreach (var c in Collection.All.OrderBy(c => c.Code).ThenBy(c => c.Id))
                sb.AppendLine($"copy {CopyFields(c)}");
            Notebook.Write(sb);
            sb.AppendLine($"duels {DuelsPlayed}");
            if (MarketSold.Count > 0) sb.AppendLine($"market {MarketEpoch} {string.Join(",", MarketSold.OrderBy(x => x))}");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Write to a temporary file first so a crash mid-save never loses the old one.
            var temp = path + ".tmp";
            // UTF-8 without a BOM, as File.WriteAllText writes, but never throwing: a lone UTF-16 surrogate in free text (a deck
            // name) is written as U+FFFD instead of failing the whole save. A save without one is byte-identical.
            // LF on every platform (JAK-147): AppendLine ends lines with CRLF on Windows, so a save re-saved on a PC differed
            // from the same save on a Mac. Load reads either.
            var text = sb.ToString();
            if (Environment.NewLine != "\n") text = text.Replace(Environment.NewLine, "\n");
            File.WriteAllText(temp, text, SaveEncoding);
            if (File.Exists(path))
            {
                if (backup) File.Copy(path, path + ".bak", overwrite: true);
                File.Delete(path);
            }
            File.Move(temp, path);
        }

        /// <summary>The save's encoding: UTF-8, no BOM, a lone surrogate replaced rather than thrown on.</summary>
        private static readonly UTF8Encoding SaveEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

        public static Profile? Load(string path)
        {
            if (!File.Exists(path)) return null;
            var profile = new Profile();
            var oldCards = new List<(uint code, Rarity rarity, int copies)>();
            var loadedCopies = new List<CardCopy>();
            // Cards the card data renumbered (campaign/card-renumbers.txt): an old id reads as its new one, on every line.
            foreach (var raw in CardRenumbers.Current.SaveLines(File.ReadAllLines(path)))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var space = line.IndexOf(' ');
                var key = space < 0 ? line : line.Substring(0, space);
                var rest = space < 0 ? "" : line.Substring(space + 1);
                var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                switch (key)
                {
                    case "dp": int.TryParse(rest, out profile.Dp); break;
                    case "deck": profile.Deck = rest; break;
                    case "packs": int.TryParse(rest, out profile.PacksOpened); break;
                    case "exp": int.TryParse(rest, out profile.Exp); break;
                    case "tokens" when parts.Length >= 1:
                        int.TryParse(parts[0], out profile.Tokens);
                        if (parts.Length > 1) int.TryParse(parts[1], out profile.TokensSpent);
                        break;
                    case "bought" when parts.Length >= 1:
                        int.TryParse(parts[0], out profile.TokensBought);
                        if (parts.Length > 1) int.TryParse(parts[1], out profile.PassesBought);
                        break;
                    case "partner": profile.TagPartner = rest; break;
                    case "partnerdeck" when parts.Length >= 2:
                        profile.PartnerDecks[parts[0]] = rest.Substring(parts[0].Length).Trim();
                        break;
                    case "eralimited": profile.EraLimited = rest != "0"; break;
                    case "poster": profile.Poster = rest; break;
                    case "duels": int.TryParse(rest, out profile.DuelsPlayed); break;
                    case "market" when parts.Length >= 1 && int.TryParse(parts[0], out var epoch):
                        profile.MarketEpoch = epoch;
                        if (parts.Length > 1) foreach (var slot in parts[1].Split(',')) if (int.TryParse(slot, out var k)) profile.MarketSold.Add(k);
                        break;
                    case "cycle": int.TryParse(rest, out profile.Cycle); break;
                    case GradeNotebook.Key: profile.Notebook.Read(parts); break;
                    case "unlocks": profile.UnlocksCaughtUp = rest != "0"; break;
                    case "unlock": if (rest.Length > 0) profile.Unlocks.Add(rest); break;
                    case "setdone" when parts.Length == 2 && uint.TryParse(parts[1], out var doneCard): profile.SetsDone[parts[0]] = doneCard; break;
                    case "bountyowed": int.TryParse(rest, out profile.BountyOwed); break;
                    case "library": profile.LibraryOpen = rest != "0"; break;
                    case "libwin" when parts.Length == 2 && int.TryParse(parts[1], out var lw): profile.LibraryWins[parts[0]] = lw; break;
                    case "libbuilt": if (rest.Length > 0) profile.LibraryBuilt.Add(rest); break;
                    case "libdeck" when parts.Length >= 2:
                        if (!profile.LibraryDecks.TryGetValue(parts[0], out var libDecks)) profile.LibraryDecks[parts[0]] = libDecks = new HashSet<string>();
                        libDecks.Add(rest.Substring(parts[0].Length + 1).Trim());
                        break;
                    case "spent" when parts.Length == 2 && int.TryParse(parts[1], out var spentDp): profile.DpSpent[parts[0]] = spentDp; break;
                    case "earned" when parts.Length == 2 && int.TryParse(parts[1], out var earnedDp): profile.DpEarned[parts[0]] = earnedDp; break;
                    case "matown": if (rest.Length > 0) profile.Mats.Add(rest); break;
                    case "mat": profile.Mat = rest; break;
                    case "engrave" when parts.Length >= 2: profile.Engravings[parts[0]] = rest.Substring(parts[0].Length + 1).Trim(); break;
                    case "seen": if (rest.Length > 0) profile.Seen.Add(rest); break;
                    case "storyq": case "storyqevent": case "storyqfill": case "storyqgrant": profile.ReadStoryQueue(key, rest, parts); break;
                    case "brackets": case "locals": case "bracket": case "bracketslot": case "bracketresult": case "bracketsize": case "bracketgames": case "bracketsplash":
                    case "nlowed": case "bracketforfeit":
                        Brackets.Read(profile, key, rest, parts);
                        break;
                    case "liveduel": profile.LiveDuel = LiveDuels.Read(parts); break;
                    case LadderState.WinLine: case LadderState.SittingLine: profile.Ladder.ReadLine(key, parts); break;
                    case "alley": case "alleyduels": case "alleytable": case "alleybracket": case "alleyopp": case "headliner": case "binder": case "stake":
                    case "antelive": case "antetheirs": case "anteyours": case "rail": case "unlisted": case "vanused": case "vanshelf": case "ante":
                        profile.ReadAlley(key, rest, parts);
                        break;
                    case "started":
                        if (DateTime.TryParse(rest, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started))
                            profile.Started = started.ToLocalTime();
                        break;
                    case "win" when parts.Length == 2 && int.TryParse(parts[1], out var w): profile.Wins[parts[0]] = w; break;
                    case "loss" when parts.Length == 2 && int.TryParse(parts[1], out var l): profile.Losses[parts[0]] = l; break;
                    case "match" when parts.Length == 2 && int.TryParse(parts[1], out var m): profile.MatchWins[parts[0]] = m; break;
                    case "streak" when parts.Length == 2 && int.TryParse(parts[1], out var r): profile.LossStreaks[parts[0]] = r; break;
                    case "recipeseq": int.TryParse(rest, out profile.RecipeSeq); break;
                    // "recipeat <seq> <key>": the key (owner|deck) may contain spaces, so it is the rest of the line.
                    case "recipeat" when parts.Length >= 2 && int.TryParse(parts[0], out var stampSeq) && stampSeq > 0:
                        profile.RecipeStamps[rest.Substring(rest.IndexOf(' ') + 1).Trim()] = stampSeq;
                        break;
                    case "deckused":
                        if (rest.Length > 0 && !profile.DeckUsed.Contains(rest) && profile.DeckUsed.Count < DeckUsedMax) profile.DeckUsed.Add(rest);
                        break;
                    case "circuits": profile.CircuitLayout = rest.Split('|').ToList(); break;
                    case "tagcups": profile.TagCupLayout = rest.Split('|').ToList(); break;
                    case "wishfor": profile.WishlistFor = rest; break;
                    case "bandlevel" when parts.Length == 2 && int.TryParse(parts[0], out var era) && int.TryParse(parts[1], out var lvl):
                        profile.BandStartLevel[era] = lvl;
                        break;
                    case "shopvisits": int.TryParse(rest, out profile.ShopVisits); break;
                    case "shopseen": int.TryParse(rest, out profile.ShopYearSeen); break;
                    case "arrival" when parts.Length == 2 && int.TryParse(parts[0], out var arrivedYear) && int.TryParse(parts[1], out var arrivedAt):
                        profile.Arrivals[arrivedYear] = arrivedAt;
                        break;
                    // "voice <hook> N": the hook may contain spaces ("shelf:Beginner Circuit"), so the count is the last word.
                    case "voice" when parts.Length >= 2 && int.TryParse(parts[parts.Length - 1], out var voiced):
                        profile.VoiceCounts[rest.Substring(0, rest.LastIndexOf(' ')).Trim()] = voiced;
                        break;
                    case "wish" when parts.Length == 2 && uint.TryParse(parts[0], out var wish) && int.TryParse(parts[1], out var want):
                        profile.Wishlist[wish] = want;
                        break;
                    // The Album: "album <last seen id> <opened 0/1>" (later fields, if any, are ignored).
                    case "album" when parts.Length >= 1 && int.TryParse(parts[0], out var albumSeen):
                        profile.AlbumLastSeen = Math.Max(0, albumSeen);
                        profile.AlbumOpened = parts.Length > 1 && parts[1] != "0";
                        break;
                    // The Album's front page and shelf: "front|shelf <slot> <copy id> <code>", "plate <copy id> <kind> <yyyy-mm-dd>" (bad lines skipped).
                    case "front" or "shelf" when parts.Length >= 3 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var shownAt)
                                                 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var shownId)
                                                 && uint.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var shownCode):
                    {
                        var slots = key == "front" ? profile.Front : profile.Shelf;
                        if (shownAt < slots.Length) slots[shownAt] = new ShownSlot { CopyId = shownId, Code = shownCode };
                        break;
                    }
                    case "plate" when parts.Length >= 3 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var plateId)
                                      && Enum.TryParse<PlateKind>(parts[1], true, out var plateKind) && Enum.IsDefined(typeof(PlateKind), plateKind)
                                      && parts[1].All(char.IsLetter)
                                      && DateTime.TryParseExact(parts[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _):
                        profile.Plates[plateId] = new Plate { Kind = plateKind, Date = parts[2] };
                        break;
                    // The Album's stamps and covers (JAK-41): "albumstamp <id> <yyyy-mm-dd> <0|1 landed>", "albumcover <id>", "albumwear <id>" (bad lines skipped).
                    case "albumstamp" when parts.Length >= 2 && parts[0].Length > 0
                                           && DateTime.TryParseExact(parts[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _):
                        profile.Stamps[parts[0]] = new StampRecord { Id = parts[0], Date = parts[1], Landed = parts.Length > 2 && parts[2] != "0" };
                        break;
                    case "albumcover" when parts.Length == 1 && rest.Length > 0: profile.CoversBought.Add(rest); break;
                    case "albumwear" when parts.Length == 1 && rest.Length > 0: profile.CoverWorn = rest; break;
                    // The Album's view (JAK-43): "albumview sort=Value desc=1 layout=grid ..." (unknown keys and bad values: defaults).
                    case AlbumView.Key: profile.AlbumView = AlbumView.Read(rest); break;
                    case "copies" when parts.Length == 2 && uint.TryParse(parts[0], out var salt) && int.TryParse(parts[1], out var next):
                        profile.Collection.Salt = salt;
                        profile.Collection.NextId = Math.Max(profile.Collection.NextId, next);
                        break;
                    case "copy" when parts.Length >= 5 && uint.TryParse(parts[0], out var copyCode) && Enum.TryParse<Rarity>(parts[1], out var copyRarity)
                                     && int.TryParse(parts[2], out var grade) && uint.TryParse(parts[3], out var seed) && int.TryParse(parts[4], out var id):
                        // Sorted once, after the last line (InsertAll): a card held many times would re-sort its list on every copy.
                        loadedCopies.Add(new CardCopy
                        {
                            Code = copyCode, Rarity = copyRarity, Grade = Math.Max(1, Math.Min(10, grade)), Seed = seed, Id = id,
                            Source = parts.Length > 5 && Enum.TryParse<CopySource>(parts[5], out var source) ? source : CopySource.Old,
                            // A copy saved before prices: paid twice the old 4th-copy price.
                            Paid = parts.Length > 6 && int.TryParse(parts[6], out var paid) ? paid : 2 * Collection.SellValue(copyRarity),
                            Slab = parts.Length > 7 && int.TryParse(parts[7], out var slab) ? Math.Max(0, Math.Min(10, slab)) : 0,
                            Floor = parts.Length > 8 && int.TryParse(parts[8], out var floor) ? floor : 0,
                            Submissions = parts.Length > 9 && int.TryParse(parts[9], out var subs) ? subs : 0,
                            ReadyAt = parts.Length > 10 && int.TryParse(parts[10], out var ready) ? ready : 0,
                            // Its printing (card versions, phase 2: optional trailing fields; an older line is current text, printing unknown).
                            Text = parts.Length > 11 && uint.TryParse(parts[11], out var copyText) ? copyText : 0,
                            Set = parts.Length > 12 ? Undash(parts[12]) : "",
                            Printed = parts.Length > 13 ? Undash(parts[13]) : "",
                            // A keepsake (JAK-42: the optional 15th field; an older line is an ordinary copy).
                            Keepsake = parts.Length > 14 && Keepsakes.ValidId(parts[14]) ? parts[14] : "",
                        });
                        break;
                    // Saves from before copies were recorded one by one: counts by rarity.
                    case "card" when parts.Length == 3 && uint.TryParse(parts[0], out var code)
                                     && Enum.TryParse<Rarity>(parts[1], out var rarity) && int.TryParse(parts[2], out var copies):
                        oldCards.Add((code, rarity, copies));
                        break;
                    // The Scorebook's "acc" and "title" lines (CareerStats.Write; "plate" is the binder engravings').
                    case "acc":
                    case "title":
                    // The week at Gus's Stage 2 challenge records (CareerStats.Write): matched whole, never by the "acc" line.
                    case "accday":
                    case "accweek":
                        profile.Career.ReadLine(key, parts, rest);
                        break;
                    // The Borrowed Road's "road*" lines (RoadState.Write), the Scorebook's "career*" lines (CareerStats.Write); any
                    // other unknown key is ignored, as before.
                    default:
                        if (key.StartsWith(RoadState.Prefix, StringComparison.Ordinal)) profile.Road.ReadLine(key, parts);
                        // Gus's Time Capsule's "capsule*" lines (CapsuleState.Write); a malformed one is skipped.
                        else if (key.StartsWith(CapsuleState.Prefix, StringComparison.Ordinal)) profile.Capsule.ReadLine(key, parts, rest);
                        else if (key.StartsWith(CareerStats.Prefix, StringComparison.Ordinal)) profile.Career.ReadLine(key, parts, rest);
                        // The week at Gus's "calendar*" lines (CalendarState.Write); an unknown or malformed one is skipped.
                        else if (key.StartsWith(CalendarState.Prefix, StringComparison.Ordinal)) profile.Calendar.ReadLine(key, parts, rest);
                        // The weekend's "weekend*" lines (WeekendState.Write); an unknown or malformed one is skipped.
                        else if (key.StartsWith(WeekendState.Prefix, StringComparison.Ordinal)) profile.Weekend.ReadLine(key, parts, rest);
                        break;
                }
            }
            // The next stamp always comes after every saved one (a missing or low "recipeseq" line never reuses a number).
            if (profile.RecipeStamps.Count > 0) profile.RecipeSeq = Math.Max(profile.RecipeSeq, profile.RecipeStamps.Values.Max());
            profile.Collection.InsertAll(loadedCopies);
            // An old save's counts become copies, in a fixed order (by card, then rarity) so their grades never change.
            if (oldCards.Count > 0)
            {
                if (profile.Collection.Salt == 0) profile.Collection.Salt = (uint)Guid.NewGuid().GetHashCode();
                foreach (var (code, rarity, copies) in oldCards.OrderBy(c => c.code).ThenBy(c => c.rarity))
                    profile.Collection.AddOld(code, rarity, copies);
            }
            Brackets.AfterLoad(profile);
            profile.Calendar.AfterLoad();   // only today's events and purchases, this week's Picks
            profile.Weekend.AfterLoad();    // the entry's seats and tables rebuilt (a broken entry is dropped)
            // Stage 2's day and week records: only today's and this week's (a stale line is a held challenge forfeited).
            profile.Career.AfterLoad(profile.Calendar.Day, profile.Calendar.WeekOf(profile.Calendar.Day));
            profile.Road.DropBroken();   // a Road run that didn't load whole is dropped (nothing counted)
            profile.Capsule.DropBroken();   // a capsule sitting that didn't load whole is dropped (nothing counted, no refund)
            foreach (var b in profile.Binders.Values) b.Cards.RemoveAll(c => c == null);
            // Ban Passes are earned only now: slots bought when they were sold come back as DP.
            if (profile.PassesBought > 0)
            {
                profile.PassRefund = DpServices.BoughtPassRefund(profile.PassesBought);
                profile.Earn(Ledger.PassRefund, profile.PassRefund);
                profile.PassesBought = 0;
            }
            return profile;
        }

        // ---- The story queue's save lines (TODO 2026-11-06: queued scenes survive quitting) ------------------------------

        /// <summary>A text field as one space-free token: "-" for empty, else escaped (a literal "-" as "%2D").</summary>
        private static string Esc(string? field)
        {
            field ??= "";
            if (field.Length == 0) return "-";
            if (field == "-") return "%2D";
            // A text the escaper refuses (a lone surrogate) is written empty rather than breaking every save.
            try { return Uri.EscapeDataString(field); }
            catch (Exception) { return "-"; }
        }
        private static string Unesc(string field) => field == "-" ? "" : Uri.UnescapeDataString(field);

        /// <summary>
        /// The queue, a batch at a time: "storyq &lt;partner&gt;" starts a batch, then its "storyqevent &lt;event&gt;", "storyqfill
        /// &lt;key&gt; &lt;value&gt;" and "storyqgrant &lt;kind&gt; &lt;code&gt; &lt;rarity&gt; &lt;owed&gt; &lt;character&gt; &lt;event&gt; &lt;set code&gt;
        /// &lt;card name&gt; &lt;set name&gt; &lt;text&gt;" lines (text fields escaped, <see cref="Esc"/>). All optional: an older build skips them.
        /// </summary>
        private void WriteStoryQueue(StringBuilder sb)
        {
            foreach (var batch in StoryQueue)
            {
                sb.AppendLine($"storyq {Esc(batch.Partner)}");
                foreach (var e in batch.Events) sb.AppendLine($"storyqevent {Esc(e)}");
                foreach (var f in batch.Fill.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.AppendLine($"storyqfill {Esc(f.Key)} {Esc(f.Value)}");
                foreach (var g in batch.Grants)
                    sb.AppendLine($"storyqgrant {g.Kind} {g.Code} {g.Rarity} {(g.Owed ? 1 : 0)} {Esc(g.Character)} {Esc(g.Event)} {Esc(g.SetCode)} {Esc(g.CardName)} {Esc(g.SetName)} {Esc(g.Text)}");
            }
        }

        /// <summary>Reads one of <see cref="WriteStoryQueue"/>'s lines (a batch's lines before any "storyq" are skipped).</summary>
        private void ReadStoryQueue(string key, string rest, string[] p)
        {
            if (key == "storyq") { StoryQueue.Add(new StoryBatch { Partner = p.Length > 0 ? Unesc(p[0]) : "" }); return; }
            if (StoryQueue.Count == 0) return;
            var batch = StoryQueue[StoryQueue.Count - 1];
            switch (key)
            {
                case "storyqevent" when p.Length == 1 && Unesc(p[0]) is { Length: > 0 } e:
                    batch.Events.Add(e);
                    break;
                case "storyqfill" when p.Length == 2:
                    batch.Fill[Unesc(p[0])] = Unesc(p[1]);
                    break;
                case "storyqgrant" when p.Length == 10 && Enum.TryParse<GrantKind>(p[0], out var kind) && uint.TryParse(p[1], out var code)
                                       && Enum.TryParse<Rarity>(p[2], out var rarity):
                    batch.Grants.Add(new Grant
                    {
                        Kind = kind, Code = code, Rarity = rarity, Owed = p[3] == "1", Character = Unesc(p[4]), Event = Unesc(p[5]),
                        SetCode = Unesc(p[6]), CardName = Unesc(p[7]), SetName = PrintingIndex.DecodeEntities(Unesc(p[8])), Text = Unesc(p[9]), // JAK-193: an older printings.bin's "5D&apos;s"
                    });
                    break;
            }
        }

        // ---- The Back Alley's save lines (docs/dev/ALLEY-SPEC-2026-11-01.md section 14) ------------------------------------

        /// <summary>A positional field that may be empty ("-").</summary>
        private static string Dash(string field) => field.Length > 0 ? field : "-";
        /// <summary>A copy's printing field as one token: whitespace taken out, "-" for none (a stray space must not shift field 15).</summary>
        private static string Token(string field) => Collection.NoSpaces(field) is { Length: > 0 } t ? t : "-";
        private static string Undash(string field) => field == "-" ? "" : field;

        private static string Csv(IEnumerable<uint> codes) => codes.Any() ? string.Join(",", codes) : "-";

        private static List<uint> Codes(string csv) =>
            csv == "-" ? new List<uint>() : csv.Split(',').Select(c => uint.TryParse(c, out var v) ? v : 0).Where(v => v != 0).ToList();

        private static string Csv(IEnumerable<int> slots) => slots.Any() ? string.Join(",", slots.OrderBy(x => x)) : "-";

        private static IEnumerable<int> Slots(string csv) =>
            csv == "-" ? Enumerable.Empty<int>() : csv.Split(',').Select(c => int.TryParse(c, out var v) ? v : -1).Where(v => v >= 0);

        /// <summary>
        /// A copy's fields as the "copy" line writes them: code rarity grade seed id source paid slab floor submissions readyAt,
        /// then its printing (text set printed; "-" for none) when it has one (spec 9.2: optional trailing fields, which an
        /// older build ignores; an unstamped copy writes the 11 fields it always did), then a keepsake's id (JAK-42, the 15th
        /// field, only when set: its printing triple is written too, "0 - - gus-album" for a copy with no printing).
        /// </summary>
        private static string CopyFields(CardCopy c) =>
            $"{c.Code} {c.Rarity} {c.Grade} {c.Seed} {c.Id} {c.Source} {c.Paid} {c.Slab} {c.Floor} {c.Submissions} {c.ReadyAt}"
            + (c.Text != 0 || c.Set.Length > 0 || c.Printed.Length > 0 || c.IsKeepsake ? $" {c.Text} {Token(c.Set)} {Token(c.Printed)}" : "")
            + (c.IsKeepsake ? $" {c.Keepsake}" : "");

        private static CardCopy? ReadCopy(string[] p, int at)
        {
            if (p.Length < at + 11 || !uint.TryParse(p[at], out var code) || !Enum.TryParse<Rarity>(p[at + 1], out var rarity)
                || !int.TryParse(p[at + 2], out var grade) || !uint.TryParse(p[at + 3], out var seed) || !int.TryParse(p[at + 4], out var id)
                || !Enum.TryParse<CopySource>(p[at + 5], out var source)) return null;
            int.TryParse(p[at + 6], out var paid);
            int.TryParse(p[at + 7], out var slab);
            int.TryParse(p[at + 8], out var floor);
            int.TryParse(p[at + 9], out var subs);
            int.TryParse(p[at + 10], out var ready);
            uint text = 0;
            if (p.Length > at + 11) uint.TryParse(p[at + 11], out text);
            return new CardCopy
            {
                Code = code, Rarity = rarity, Grade = Math.Max(1, Math.Min(10, grade)), Seed = seed, Id = id, Source = source, Paid = paid,
                Slab = Math.Max(0, Math.Min(10, slab)), Floor = floor, Submissions = subs, ReadyAt = ready,
                Text = text, Set = p.Length > at + 12 ? Undash(p[at + 12]) : "", Printed = p.Length > at + 13 ? Undash(p[at + 13]) : "",
                Keepsake = p.Length > at + 14 && Keepsakes.ValidId(p[at + 14]) ? p[at + 14] : "",
            };
        }

        /// <summary>A stake's fields: code rarity grade slab seed flag ("-" for none), then its printing (set printed) when it has one (spec 9.2).</summary>
        private static string StakeFields(Stake s) => $"{s.Code} {s.Rarity} {s.Grade} {s.Slab} {s.Seed} {(s.Flag.Length > 0 ? s.Flag : "-")}"
            + (s.Set.Length > 0 || s.Printed.Length > 0 ? $" {Dash(s.Set)} {Dash(s.Printed)}" : "");

        private static Stake? ReadStake(string[] p, int at)
        {
            if (p.Length < at + 6 || !uint.TryParse(p[at], out var code) || !Enum.TryParse<Rarity>(p[at + 1], out var rarity)
                || !int.TryParse(p[at + 2], out var grade) || !int.TryParse(p[at + 3], out var slab) || !uint.TryParse(p[at + 4], out var seed)) return null;
            return new Stake
            {
                Code = code, Rarity = rarity, Grade = Math.Max(1, Math.Min(10, grade)), Slab = Math.Max(0, Math.Min(10, slab)), Seed = seed, Flag = p[at + 5] == "-" ? "" : p[at + 5],
                Set = p.Length > at + 6 ? Undash(p[at + 6]) : "", Printed = p.Length > at + 7 ? Undash(p[at + 7]) : "",
            };
        }

        /// <summary>The words after the first <paramref name="skip"/> in a line (a handle with spaces in it).</summary>
        private static string Tail(string rest, int skip)
        {
            var fields = rest.Split(new[] { ' ' }, skip + 1, StringSplitOptions.RemoveEmptyEntries);
            return fields.Length > skip ? fields[skip].Trim() : "";
        }

        private void WriteAlley(StringBuilder sb)
        {
            if (AlleyOpen) sb.AppendLine("alley 1");
            if (AlleyDuels > 0) sb.AppendLine($"alleyduels {AlleyDuels}");
            if (AnteWins + AnteLosses > 0) sb.AppendLine($"ante {AnteWins} {AnteLosses}");
            foreach (var t in AlleyTables.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.AppendLine($"alleytable {t.Key} {t.Value.Night} {t.Value.WonMask} {(t.Value.Cleared ? 1 : 0)}");
            foreach (var r in AlleyBrackets.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.AppendLine($"alleybracket {r.Key} {r.Value.Entries} {r.Value.Titles} {r.Value.Best}");
            foreach (var o in AlleyOpponents.OrderBy(o => o.Table, StringComparer.Ordinal).ThenBy(o => o.Seat))
                sb.AppendLine($"alleyopp {o.Table} {o.Seat} {o.Night} {Dash(o.Kind)} {Dash(o.Character)} {Dash(o.Base)} {o.Tint} {Csv(o.Added)} {Csv(o.Cut)} {o.Handle}");
            foreach (var h in Headliners.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.AppendLine($"headliner {h.Key} {h.Value.Met} {h.Value.Beaten} {h.Value.Encores} {h.Value.Breaker}");
            foreach (var b in Binders.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                sb.AppendLine($"binder {b.Key} {b.Value.Serial} {b.Value.RefilledAt}");
                for (int i = 0; i < b.Value.Cards.Count; i++) sb.AppendLine($"stake {b.Key} {i} {StakeFields(b.Value.Cards[i])}");
            }
            if (AnteLive is AnteLive live)
            {
                sb.AppendLine($"antelive {live.Table} {live.Seat} {live.Held} {live.StartedAt} {(live.Binder.Length > 0 ? live.Binder : "-")}");
                if (live.Theirs != null) sb.AppendLine($"antetheirs {StakeFields(live.Theirs)}");
                if (live.Yours != null) sb.AppendLine($"anteyours {CopyFields(live.Yours)}");
            }
            foreach (var r in Rail) sb.AppendLine($"rail {r.Price} {r.ExpiresAt} {CopyFields(r.Copy)}");
            foreach (var u in UnlistedPages)
                sb.AppendLine($"unlisted {u.Key} {u.Table} {u.Kind} {(u.Base.Length > 0 ? u.Base : "-")} {Csv(u.Added)} {Csv(u.Cut)} {u.Handle}");
            if (VanUsedEpoch >= 0) sb.AppendLine($"vanused {VanUsedEpoch} {Csv(VanUsedSold)}");
            if (VanShelfEpoch >= 0)
                sb.AppendLine($"vanshelf {VanShelfEpoch} {Csv(VanShelfSold)} {(VanShelfSoldCards.Count > 0 ? string.Join(",", VanShelfSoldCards.OrderBy(k => k, StringComparer.Ordinal)) : "-")}");
        }

        private void ReadAlley(string key, string rest, string[] p)
        {
            StakeBinder BinderOf(string owner)
            {
                if (!Binders.TryGetValue(owner, out var b)) Binders[owner] = b = new StakeBinder { Owner = owner };
                return b;
            }
            switch (key)
            {
                case "alley": AlleyOpen = rest != "0"; break;
                case "alleyduels": int.TryParse(rest, out AlleyDuels); break;
                case "ante" when p.Length == 2:
                    int.TryParse(p[0], out AnteWins);
                    int.TryParse(p[1], out AnteLosses);
                    break;
                case "alleytable" when p.Length == 4 && int.TryParse(p[1], out var night) && int.TryParse(p[2], out var mask):
                    AlleyTables[p[0]] = new AlleyTableState { Night = night, WonMask = mask, Cleared = p[3] != "0" };
                    break;
                case "alleybracket" when p.Length == 4 && int.TryParse(p[1], out var entries) && int.TryParse(p[2], out var titles) && int.TryParse(p[3], out var best):
                    AlleyBrackets[p[0]] = new LocalsRecord { Entries = entries, Titles = titles, Best = best };
                    break;
                case "alleyopp" when p.Length >= 10 && int.TryParse(p[1], out var seat) && int.TryParse(p[2], out var oppNight) && uint.TryParse(p[6], out var tint):
                    AlleyOpponents.Add(new AlleyOpponent
                    {
                        Table = p[0], Seat = seat, Night = oppNight, Kind = Undash(p[3]), Character = Undash(p[4]), Base = Undash(p[5]), Tint = tint,
                        Added = Codes(p[7]), Cut = Codes(p[8]), Handle = Tail(rest, 9),
                    });
                    break;
                case "headliner" when p.Length == 5:
                    int.TryParse(p[1], out var met); int.TryParse(p[2], out var beaten); int.TryParse(p[3], out var encores); int.TryParse(p[4], out var breaker);
                    Headliners[p[0]] = new HeadlinerState { Met = met, Beaten = beaten, Encores = encores, Breaker = breaker };
                    break;
                case "binder" when p.Length == 3:
                {
                    var b = BinderOf(p[0]);
                    int.TryParse(p[1], out b.Serial);
                    int.TryParse(p[2], out b.RefilledAt);
                    break;
                }
                case "stake" when p.Length >= 8 && int.TryParse(p[1], out var i) && i >= 0 && i < 64 && ReadStake(p, 2) is Stake stake:
                {
                    var cards = BinderOf(p[0]).Cards;
                    while (cards.Count <= i) cards.Add(null!);
                    cards[i] = stake;
                    break;
                }
                case "antelive" when p.Length >= 4 && int.TryParse(p[1], out var liveSeat) && int.TryParse(p[2], out var held) && int.TryParse(p[3], out var started):
                    AnteLive = new AnteLive { Table = p[0], Seat = liveSeat, Held = held, StartedAt = started, Binder = p.Length > 4 && p[4] != "-" ? p[4] : "" };
                    break;
                case "antetheirs" when AnteLive != null: AnteLive.Theirs = ReadStake(p, 0); break;
                case "anteyours" when AnteLive != null: AnteLive.Yours = ReadCopy(p, 0); break;
                case "rail" when p.Length >= 13 && int.TryParse(p[0], out var price) && int.TryParse(p[1], out var expires) && ReadCopy(p, 2) is CardCopy railed:
                    Rail.Add(new RailEntry { Copy = railed, Price = price, ExpiresAt = expires });
                    if (railed.Id >= Collection.NextId) Collection.NextId = railed.Id + 1;
                    break;
                case "unlisted" when p.Length >= 6:
                    UnlistedPages.Add(new UnlistedPage
                    {
                        Key = p[0], Table = p[1], Kind = p[2], Base = p[3] == "-" ? "" : p[3], Added = Codes(p[4]), Cut = Codes(p[5]), Handle = Tail(rest, 6),
                    });
                    break;
                case "vanused" when p.Length >= 1 && int.TryParse(p[0], out var usedEpoch):
                    VanUsedEpoch = usedEpoch;
                    if (p.Length > 1) foreach (var slot in Slots(p[1])) VanUsedSold.Add(slot);
                    break;
                case "vanshelf" when p.Length >= 1 && int.TryParse(p[0], out var shelfEpoch):
                    VanShelfEpoch = shelfEpoch;
                    if (p.Length > 1) foreach (var slot in Slots(p[1])) VanShelfSold.Add(slot);
                    // The slabs bought by what they are (an older save has no third field).
                    if (p.Length > 2 && p[2] != "-") foreach (var k in p[2].Split(',')) if (k.Length > 0) VanShelfSoldCards.Add(k);
                    break;
            }
        }
    }

    /// <summary>What a campaign duel paid out, and what it unlocked.</summary>
    public sealed class DuelReward
    {
        public int Dp;
        /// <summary>Card Tokens paid for clearing a circuit or Tag Cup.</summary>
        public int Tokens;
        public bool FirstWin;
        /// <summary>A win in a match already won before this duel (circuit, Tag Cup or guest): paid <see cref="Circuits.RepeatWinDp"/>.</summary>
        public bool Repeat;
        /// <summary>A first win paid at the champion rate (Circuits.ChampionWinDp): the circuit's prize was paid before.</summary>
        public bool Champion;
        public Circuit? ClearedCircuit, UnlockedCircuit;
        /// <summary>A Library cup whose Format Master stamp this win earned.</summary>
        public Circuit? StampedCup;
        /// <summary>A Library cup whose Champion's table this win took for the first time.</summary>
        public Circuit? TableCup;
        /// <summary>The "Every Era" final's round this win opened (1-based, the next to play), or 0.</summary>
        public int RoundOpened;
        public string Summary = "";
        public int Exp;
        public List<LevelUp> LevelUps = new List<LevelUp>();
        /// <summary>Every win this result counted against a character, with their wins after it (see <see cref="Profile.AddWin"/>).</summary>
        public List<(string id, int wins)> WinsAdded = new List<(string id, int wins)>();
        /// <summary>The card unlocks this result paid or offered (filled by <see cref="CardUnlocks.AfterDuel"/>).</summary>
        public List<Grant> Grants = new List<Grant>();
        /// <summary>
        /// A loss you conceded, or a duel left mid-way and settled as a loss (<see cref="LiveDuels.Settle"/>): counted as a loss,
        /// paid nothing (no DP, no EXP: <see cref="Circuits.Forfeits"/>; JAK-56). Never saved.
        /// </summary>
        public bool Conceded;
        /// <summary>The win's DP under its win kind (circuit, tag, guest, cup, final, ladder): first-win bonus and loaner
        /// share in, prize out. 0 for a loss, a draw and every other mode. What the Career's repeat pay reads
        /// (<see cref="Accomplishments.RepeatPay"/>). Never saved.</summary>
        public int WinDp;
    }

    /// <summary>
    /// A Tag Cup: tag duels (you and a partner against two duelists) that sit beside the circuits. It opens when its
    /// <see cref="After"/> circuit is cleared and doesn't block anything; clearing it pays a prize. Your partner is a
    /// duelist you've beaten, playing their own deck.
    /// </summary>
    public sealed class TagCup
    {
        public string Name = "";
        public string Blurb = "";
        public int Prize;
        /// <summary>The circuit (index) that opens this cup when cleared; its band and ban list apply.</summary>
        public int After;
        public List<(CircuitMatch lead, CircuitMatch partner)> Matches = new List<(CircuitMatch, CircuitMatch)>();
        /// <summary>
        /// "hidden: secret:&lt;id&gt;": the secret that puts this cup on the map; "" = an ordinary cup. A line that isn't that form is
        /// kept as "?" and its words: no secret is ever called that, so the cup stays hidden (<see cref="Circuits.HiddenCupProblems"/> names it).
        /// </summary>
        public string HiddenUntil = "";
        /// <summary>
        /// The cup has a "hidden:" line. It is never a source of decks, prices or meetings, not even once its secret is found; whether
        /// it shows is <see cref="Circuits.IsTagCupListed"/>, another question.
        /// </summary>
        public bool Hidden => HiddenUntil.Length > 0;
    }

    /// <summary>One opponent in a circuit: a character with a particular deck.</summary>
    public sealed class CircuitMatch
    {
        public Personality Character = Personality.Balanced;
        public string Deck = "";
        /// <summary>
        /// A Library cup's "Champion's table" ("champion:" in library.txt): an optional match the cup's clear doesn't need,
        /// though its Format Master stamp does.
        /// </summary>
        public bool Champion;
        /// <summary>The deck this match plays in a champion lap ("ngplus:" in circuits.txt); "" = its own deck.</summary>
        public string NgPlusDeck = "";
        /// <summary>The gated No Limits upgrade ("| nolimits &lt;deck&gt; &lt;pilot&gt;" on the ngplus: line) and its pilot's id; "" = none.</summary>
        public string NgPlusNoLimitsDeck = "", NgPlusNoLimitsPilot = "";
    }

    /// <summary>A campaign tournament: a few matches to clear, and a prize the first time you clear them all.</summary>
    public sealed class Circuit
    {
        public string Name = "";
        public string Blurb = "";
        public int Prize;
        /// <summary>Difficulty band the circuit belongs to ("Beginner", "Intermediate"...), shown as a heading.</summary>
        public string Band = "";
        /// <summary>The latest year its decks come from; card shop sets up to that year open with it.</summary>
        public int Era;
        /// <summary>The Forbidden/Limited list your deck must follow here (a list name from lflists/), or "" for none.</summary>
        public string Banlist = "";
        /// <summary>A Library cup's card pool: cards first printed up to this month ("2005-09"), or "" for none.</summary>
        public string Pool = "";
        public List<CircuitMatch> Matches = new List<CircuitMatch>();
        /// <summary>
        /// A Library cup's Locals field beyond its own decks ("local:" lines in library.txt, same syntax as "match:"): the
        /// three extra CPUs of its 8-player bracket (see <see cref="Brackets"/>). Not matches: nothing else counts them.
        /// </summary>
        public List<CircuitMatch> Locals = new List<CircuitMatch>();
        /// <summary>The last match's line before the circuit's deciding duel ("finalline:"), or "".</summary>
        public string FinalLine = "";
        /// <summary>The final's line before the deciding duel in a champion lap ("ngfinalline:"), or "".</summary>
        public string NgFinalLine = "";
        /// <summary>Matches as they were before a deck swap ("was: N character deck"): 0-based match index, the old pairing.</summary>
        public List<(int Match, CircuitMatch Was)> Former = new List<(int Match, CircuitMatch Was)>();
    }

    /// <summary>
    /// The campaign: circuits in order (campaign/circuits.txt). Only the first is open at the start; clearing one (every
    /// match won) opens the next. Wins pay DP by circuit, more the first time, and a rematch pays <see cref="RepeatWinDp"/>;
    /// losses and draws pay a little.
    /// </summary>
    public sealed class Circuits
    {
        public const int LossDp = 50, DrawDp = 100, FirstWinBonus = 200;

        /// <summary>
        /// Whether a result is a forfeit that pays nothing (JAK-56, the concede loop): a loss (<paramref name="winner"/> 1) you
        /// <paramref name="conceded"/>, from the duel's end reason (<see cref="DuelRunner.ReasonConceded"/>) or a duel left mid-way
        /// (<see cref="LiveDuels.Settle"/>). It still counts as a loss (the record, the run of losses, duels played) but pays no DP
        /// and no EXP (so no level-ups). A loss played to the end pays <see cref="LossDp"/> and its EXP as before; a draw or a
        /// turn-cap ending is never a concession.
        /// </summary>
        public static bool Forfeits(int winner, bool conceded) => conceded && winner == 1;

        /// <summary>A forfeit's results summary (<see cref="Forfeits"/>).</summary>
        public const string ConcededSummary = "Conceded: no DP or EXP for the duel";

        /// <summary>A rematch's DP: a win in a match (circuit, Tag Cup or guest) already won before, as the Library pays.</summary>
        public const int RepeatWinDp = Library.RepeatWinDp; // 150

        /// <summary>
        /// The first build's gate of <see cref="Migrate"/>'s former-recipe step (THE-CLIMB-SPEC section 4): a save that holds it has
        /// that day's three swaps applied. Migrate now writes a <see cref="FormerDoneKey"/> per swap instead, so a later swap still applies.
        /// </summary>
        public const string ClimbMigrated = "climb:2026-11-20";

        public IReadOnlyList<Circuit> All { get; }
        public IReadOnlyList<TagCup> TagCups { get; }

        /// <summary>A character from the roster Parse was given; null when unknown.</summary>
        public Personality? Character(string id) => Roster.TryGetValue(id, out var who) ? who : null;
        private IReadOnlyDictionary<string, Personality> Roster { get; set; } = new Dictionary<string, Personality>();

        public Circuits(IReadOnlyList<Circuit> circuits, IReadOnlyList<TagCup>? tagCups = null)
        {
            All = circuits;
            TagCups = tagCups ?? new List<TagCup>();
            lock (Seated)
                foreach (var m in All.SelectMany(c => c.Matches).Concat(TagCups.Where(t => !t.Hidden).SelectMany(t => t.Matches.SelectMany(x => new[] { x.lead, x.partner }))))
                    Seated.Add(m.Character.Id);
        }

        /// <summary>
        /// Every character with a circuit or Tag Cup match (a hidden cup's don't count) in any campaign loaded in this process: the duelists who have a champion
        /// deck. <see cref="TagPartners.Playing"/> and <see cref="TagPartners.Bond"/> take no <see cref="Circuits"/>, so they ask
        /// <see cref="HasChampionDeck"/> to leave a guest-only partner (a guest you've beaten, met in no match) as in the first lap.
        /// </summary>
        private static readonly HashSet<string> Seated = new HashSet<string>();

        /// <summary>Whether the character plays a circuit or Tag Cup match (in any loaded campaign), so has a champion deck in a champion lap.</summary>
        public static bool HasChampionDeck(Personality character)
        {
            lock (Seated) return Seated.Contains(character.Id);
        }

        // ---- The Champion's Circuit (JAK-31; docs/dev/CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md) ----

        /// <summary>How every duelist plays in a champion lap (<see cref="ChampionStyle"/>): full strength, as every CPU seat does.</summary>
        public const double ChampionSkill = Personality.FullSkill;
        /// <summary>The share of WinDp a champion-lap first win adds to RepeatWinDp.</summary>
        public const double ChampionShare = 0.25;
        /// <summary>The <see cref="Profile.Unlocks"/> mark of a save that has cleared the last circuit (the Tier 0 Gauntlet) once.</summary>
        public const string ChampionKey = "champion";
        /// <summary>The gate of <see cref="MigrateChampion"/>: a save that holds it has its prize and recipe keys.</summary>
        public const string PrizesMigrated = "prizes:2026-12";

        /// <summary>Band name (as in "band:") -> its champion-lap intro lines ("ngline: &lt;band&gt; | &lt;text&gt;"), in file order.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<string>> NgLines { get; private set; } = new Dictionary<string, IReadOnlyList<string>>();

        /// <summary>
        /// A champion lap: New Game+ (<see cref="Profile.Cycle"/> &gt;= 1) on a save with the champion mark (<see cref="ChampionKey"/>).
        /// Static: it reads only the profile, so TagPartners can ask it.
        /// </summary>
        public static bool IsChampionLap(Profile profile) => profile.Cycle >= 1 && profile.Unlocks.Contains(ChampionKey);

        /// <summary>
        /// The match as this save plays it now: in a champion lap a copy with the champion deck (NgPlusNoLimitsDeck when
        /// NoLimitsGateMet, else NgPlusDeck when set, else its own) and a ChampionStyle character; otherwise the match itself
        /// (same instance).
        /// </summary>
        public CircuitMatch Opponent(Profile profile, int circuit, int match) => AsPlayed(profile, All[circuit].Matches[match]);

        /// <summary>A Tag Cup match's two seats as this save plays them now (see <see cref="Opponent"/>).</summary>
        public (CircuitMatch lead, CircuitMatch partner) TagOpponents(Profile profile, int cup, int match)
        {
            var (lead, partner) = TagCups[cup].Matches[match];
            return (AsPlayed(profile, lead), AsPlayed(profile, partner));
        }

        /// <summary>The deck a circuit or Tag Cup seat plays on this save now (<see cref="Opponent"/>'s deck, without the copy).</summary>
        internal static string DeckAsPlayed(Profile profile, CircuitMatch m) =>
            !IsChampionLap(profile) ? m.Deck
            : m.NgPlusNoLimitsDeck.Length > 0 && NoLimitsGateMet(profile, m.NgPlusNoLimitsPilot) ? m.NgPlusNoLimitsDeck
            : m.NgPlusDeck.Length > 0 ? m.NgPlusDeck : m.Deck;

        private static CircuitMatch AsPlayed(Profile profile, CircuitMatch m)
        {
            if (!IsChampionLap(profile)) return m;
            return new CircuitMatch
            {
                Character = ChampionStyle(m.Character), Deck = DeckAsPlayed(profile, m), Champion = m.Champion,
                NgPlusDeck = m.NgPlusDeck, NgPlusNoLimitsDeck = m.NgPlusNoLimitsDeck, NgPlusNoLimitsPilot = m.NgPlusNoLimitsPilot,
            };
        }

        /// <summary>A copy of the character at ChampionSkill (the profile untouched), as Ladder.Opponent.</summary>
        public static Personality ChampionStyle(Personality character)
        {
            var p = character.Copy();
            p.Skill = ChampionSkill;
            return p;
        }

        /// <summary>The save has beaten the pilot's build at No Limits: profile.Headliners[pilot].Beaten > 0.</summary>
        public static bool NoLimitsGateMet(Profile profile, string pilot) =>
            pilot.Length > 0 && profile.Headliners.TryGetValue(pilot, out var state) && state != null && state.Beaten > 0;

        /// <summary>
        /// A partner's champion deck: the deck Opponent/TagOpponents gives their first match in campaign order (circuits,
        /// then Tag Cups, hidden ones apart); "" outside a champion lap, for the shop regular, or for someone with no match.
        /// </summary>
        public string ChampionDeckOf(Profile profile, Personality character)
        {
            if (!IsChampionLap(profile) || TagPartners.IsShopRegular(character)) return "";
            for (int c = 0; c < All.Count; c++)
                for (int m = 0; m < All[c].Matches.Count; m++)
                    if (All[c].Matches[m].Character.Id == character.Id) return Opponent(profile, c, m).Deck;
            for (int t = 0; t < TagCups.Count; t++)
                for (int m = 0; m < TagCups[t].Matches.Count && !TagCups[t].Hidden; m++)
                {
                    var (lead, partner) = TagCups[t].Matches[m];
                    if (lead.Character.Id == character.Id) return TagOpponents(profile, t, m).lead.Deck;
                    if (partner.Character.Id == character.Id) return TagOpponents(profile, t, m).partner.Deck;
                }
            return "";
        }

        /// <summary>
        /// The versus and row quote in a champion lap: the final's NgFinalLine, else an NgLines line of the circuit's band
        /// picked by (circuit * 7 + match) % count, else the character's intro; "" outside a champion lap.
        /// </summary>
        public string ChampionLine(Profile profile, int circuit, int match)
        {
            if (!IsChampionLap(profile) || circuit < 0 || circuit >= All.Count || match < 0 || match >= All[circuit].Matches.Count) return "";
            var c = All[circuit];
            if (IsFinal(c, match) && c.NgFinalLine.Length > 0) return c.NgFinalLine;
            if (NgLines.TryGetValue(c.Band, out var pool) && pool.Count > 0) return pool[(circuit * 7 + match) % pool.Count];
            return c.Matches[match].Character.Intro;
        }

        /// <summary>The <see cref="Profile.Unlocks"/> mark of a circuit's prize paid: "prize:" + its slug ("prize:rookie-cup").</summary>
        public static string PrizeKey(Circuit circuit) => "prize:" + AI.Playbooks.Playbooks.Slug(circuit.Name);

        /// <summary>The <see cref="Profile.Unlocks"/> mark of a Tag Cup's prize paid: "tagprize:" + its slug.</summary>
        public static string TagPrizeKey(TagCup cup) => "tagprize:" + AI.Playbooks.Playbooks.Slug(cup.Name);

        /// <summary>Whether the circuit's prize is still owed: it has never been paid in this save (any cycle).</summary>
        public bool PrizeDue(Profile profile, int circuit) => !profile.Unlocks.Contains(PrizeKey(All[circuit]));

        /// <summary>Whether the Tag Cup's prize is still owed (see <see cref="PrizeDue"/>).</summary>
        public bool TagPrizeDue(Profile profile, int cup) => !profile.Unlocks.Contains(TagPrizeKey(TagCups[cup]));

        /// <summary>A first win's DP once the circuit's prize was paid: RepeatWinDp plus ChampionShare of WinDp (188 to 797).</summary>
        public int ChampionWinDp(int circuit) => RepeatWinDp + (int)Math.Round(WinDp(circuit) * ChampionShare);

        /// <summary>
        /// What a first win pays before the loaner share: WinDp + FirstWinBonus while the circuit is prize-due, else
        /// ChampionWinDp. The row, the results and Record use it.
        /// </summary>
        public int FirstWinDp(Profile profile, int circuit) => PrizeDue(profile, circuit) ? WinDp(circuit) + FirstWinBonus : ChampionWinDp(circuit);

        /// <summary>A Tag Cup's first win (see <see cref="FirstWinDp"/>): on its own prize, at its After circuit's rates.</summary>
        public int TagFirstWinDp(Profile profile, int cup)
        {
            int after = TagCups[cup].After;
            return TagPrizeDue(profile, cup) ? WinDp(after) + FirstWinBonus : ChampionWinDp(after);
        }

        /// <summary>"ng:" + matchKey in a champion lap, else matchKey: the key the Stuck? advice and the toss tip read.</summary>
        public string AdviceKey(Profile profile, string matchKey) => IsChampionLap(profile) ? "ng:" + matchKey : matchKey;

        /// <summary>
        /// The story scenes whose "clear:&lt;circuit&gt;" trigger marks a circuit cleared, with that circuit, for
        /// <see cref="MigrateChampion"/> when no <see cref="Story"/> is at hand (--champions-test checks them against story.txt).
        /// </summary>
        public static readonly string[] ClearScenes =
        {
            "beginner-clear", "rookie-cup-clear", "novice", "intermediate", "advanced", "golden-age-clear", "expert", "fall-format",
            "master", "graveyard-kings-clear", "october-list", "gauntlet", "champion",
        };

        /// <summary>The circuit each of <see cref="ClearScenes"/> is triggered by (same order).</summary>
        public static readonly string[] ClearSceneCircuits =
        {
            "Beginner Circuit", "Rookie Cup", "Regional Qualifier", "Small Engines Invitational", "Link Age Open", "Golden Age Championship",
            "Hybrid Engines Invitational", "Expert Series: The New Wave", "Expert Series: Fall Format", "Master League: Graveyard Kings",
            "Master League: Houston 2026", "Master League: October 2026", "Tier 0 Gauntlet",
        };

        /// <summary>The story scenes whose "cupclear:&lt;Tag Cup&gt;" trigger marks a Tag Cup cleared, for <see cref="MigrateChampion"/>.</summary>
        public static readonly string[] CupClearScenes =
        {
            "tag-night-clear", "novice-tag-clear", "intermediate-tag-clear", "advanced-tag-clear", "advanced-tag-clear-late",
            "expert-tag-clear", "master-tag-clear",
        };

        /// <summary>The Tag Cup each of <see cref="CupClearScenes"/> is triggered by (same order).</summary>
        public static readonly string[] CupClearSceneCups =
        {
            "Card Shop Tag Night", "Novice Tag Cup", "Intermediate Tag Cup", "Advanced Tag Cup", "Advanced Tag Cup", "Expert Tag Cup", "Master Tag Cup",
        };

        /// <summary>
        /// The champion migration (spec section 4); idempotent, called at the end of <see cref="Migrate"/>. Once per save
        /// (<see cref="PrizesMigrated"/>): a prize key for every circuit up to the furthest one cleared (this cycle's wins, or
        /// its clear scene seen; in the first cycle only for the circuits cleared themselves), the champion mark when that is the last circuit, a Tag Cup prize key for every cup cleared
        /// this cycle or whose clear scene was seen, a guest tag prize key for each guest tag duel won this cycle, and a kept
        /// recipe for every recipe unlocked now (in a New Game+ cycle also for every one whose duelist you've beaten or whose
        /// page you opened). No DP moves; MatchWins isn't touched.
        /// </summary>
        public void MigrateChampion(Profile profile, Story? story = null)
        {
            if (profile.Unlocks.Contains(PrizesMigrated)) return;
            bool SceneSeen(string trigger, string[] ids, string[] names, string name) => story != null
                ? story.Scenes.Any(s => s.Trigger.Equals(trigger + name, StringComparison.OrdinalIgnoreCase) && profile.Seen.Contains(s.Id))
                : Enumerable.Range(0, ids.Length).Any(i => names[i].Equals(name, StringComparison.OrdinalIgnoreCase) && profile.Seen.Contains(ids[i]));
            int furthest = -1;
            var cleared = new bool[All.Count];
            for (int c = 0; c < All.Count; c++)
                if (cleared[c] = IsCleared(c, profile) || SceneSeen("clear:", ClearScenes, ClearSceneCircuits, All[c].Name)) furthest = c;
            // In a New Game+ cycle every circuit up to the furthest cleared was cleared (and paid) in some cycle. In the first
            // cycle only the circuits cleared themselves were: a circuit inserted later behind a cleared one still owes its prize.
            for (int c = 0; c <= furthest; c++)
                if (profile.Cycle >= 1 || cleared[c]) profile.Unlocks.Add(PrizeKey(All[c]));
            // The recipes first, read before the champion mark changes which deck each match plays (this cycle's wins were
            // against the old decks).
            foreach (var recipe in RecipeBook.All(this))
                if (RecipeBook.IsUnlocked(recipe, this, profile)
                    || (profile.Cycle >= 1 && !recipe.Former && (profile.WinsAgainst(recipe.Owner.Id) > 0 || profile.Seen.Contains(RecipeBook.SeenKey(recipe)))))
                    profile.Unlocks.Add(RecipeBook.KeptKey(recipe));
            if (All.Count > 0 && furthest == All.Count - 1) profile.Unlocks.Add(ChampionKey);
            for (int t = 0; t < TagCups.Count; t++)
                if (IsTagCupCleared(t, profile) || SceneSeen("cupclear:", CupClearScenes, CupClearSceneCups, TagCups[t].Name))
                    profile.Unlocks.Add(TagPrizeKey(TagCups[t]));
            foreach (var key in profile.MatchWins.Keys.Where(k => k.StartsWith("guesttag:", StringComparison.Ordinal)).ToList())
                profile.Unlocks.Add(GuestList.TagPrizeKey(key.Substring(9)));
            profile.Unlocks.Add(PrizesMigrated);
        }

        /// <summary>Writes RecipeBook.KeptKey for every recipe unlocked now (New Game+ calls it), but gifts: their own key stays.</summary>
        public void KeepRecipes(Profile profile)
        {
            foreach (var recipe in RecipeBook.Unlocked(this, profile).Where(r => !r.Gift)) profile.Unlocks.Add(RecipeBook.KeptKey(recipe));
        }

        /// <summary>Reads circuits.txt; matches with an unknown character are skipped.</summary>
        public static Circuits Parse(string text, IEnumerable<Personality> roster)
        {
            var byId = roster.ToDictionary(p => p.Id);
            var circuits = new List<Circuit>();
            var cups = new List<TagCup>();
            // "was:" lines, checked against their circuit's match count once the whole file is read.
            var former = new List<(Circuit circuit, int number, CircuitMatch was)>();
            // "ngplus:" lines (a circuit's or a Tag Cup's), applied once the whole file is read, like "was:".
            var ngPlus = new List<(Circuit? circuit, TagCup? cup, string value)>();
            var ngLines = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Circuit? current = null;
            TagCup? cup = null;
            // "<character> <deck name>" (the deck may contain spaces; missing = the character's first deck).
            CircuitMatch? Match(string text)
            {
                var t = text.Trim();
                var gap = t.IndexOf(' ');
                var id = gap < 0 ? t : t.Substring(0, gap);
                var deckName = gap < 0 ? "" : t.Substring(gap + 1).Trim();
                return byId.TryGetValue(id, out var who)
                    ? new CircuitMatch { Character = who, Deck = deckName.Length > 0 ? deckName : who.Decks.FirstOrDefault() ?? "" } : null;
            }
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                var hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash).Trim();
                var colon = line.IndexOf(':');
                if (colon <= 0) continue;
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "circuit":
                        current = new Circuit { Name = value };
                        circuits.Add(current);
                        cup = null;
                        break;
                    // A Tag Cup: "tagcup: <name>", then "after: <circuit name>", "blurb:", "prize:", and
                    // "tag: <character> <deck> + <character> <deck>" for each match.
                    case "tagcup":
                        cup = new TagCup { Name = value };
                        cups.Add(cup);
                        break;
                    case "after" when cup != null:
                        cup.After = circuits.FindIndex(c => c.Name.Equals(value, StringComparison.OrdinalIgnoreCase));
                        break;
                    case "blurb" when cup != null: cup.Blurb = value; break;
                    // "hidden: secret:<id>": listed once that secret is found. Anything else is kept as "?..." (TagCup.HiddenUntil).
                    case "hidden" when cup != null:
                        var secret = value.StartsWith("secret:", StringComparison.Ordinal) ? value.Substring(7).Trim() : "";
                        cup.HiddenUntil = Accomplishments.ValidId(secret) ? secret : "?" + value;
                        break;
                    case "prize" when cup != null: int.TryParse(value, out cup.Prize); break;
                    case "tag" when cup != null:
                        var pair = value.Split('+');
                        if (pair.Length == 2 && Match(pair[0]) is CircuitMatch first && Match(pair[1]) is CircuitMatch second)
                            cup.Matches.Add((first, second));
                        break;
                    case "blurb" when current != null && cup == null: current.Blurb = value; break;
                    case "prize" when current != null && cup == null: int.TryParse(value, out current.Prize); break;
                    case "band" when current != null: current.Band = value; break;
                    case "era" when current != null: int.TryParse(value, out current.Era); break;
                    case "banlist" when current != null: current.Banlist = value; break;
                    case "pool" when current != null: current.Pool = value; break;
                    // "finalline: <text>": the last match's character says it before the deciding duel (a Tag Cup ignores it).
                    case "finalline" when current != null && cup == null: current.FinalLine = value; break;
                    // The Champion's Circuit (docs/dev/CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md): "ngplus: <match number, 1-based> <deck>
                    // [| nolimits <deck> <pilot>]" under a circuit, "ngplus: <N> <lead deck> [| nolimits ...] + <partner deck>
                    // [| nolimits ...]" under a Tag Cup; "ngfinalline: <text>" under a circuit; "ngline: <band> | <text>" anywhere.
                    case "ngplus" when cup != null: ngPlus.Add((null, cup, value)); break;
                    case "ngplus" when current != null: ngPlus.Add((current, null, value)); break;
                    case "ngfinalline" when current != null && cup == null: current.NgFinalLine = value; break;
                    case "ngline":
                        var bar = value.IndexOf('|');
                        if (bar <= 0) break;
                        var band = value.Substring(0, bar).Trim();
                        var said = value.Substring(bar + 1).Trim();
                        if (band.Length == 0 || said.Length == 0) break;
                        if (!ngLines.TryGetValue(band, out var pool)) ngLines[band] = pool = new List<string>();
                        pool.Add(said);
                        break;
                    // "was: <match number, 1-based> <character> <deck>": that match as it was before a deck swap.
                    case "was" when current != null && cup == null:
                        var wasGap = value.IndexOf(' ');
                        if (wasGap > 0 && int.TryParse(value.Substring(0, wasGap), out var number) && Match(value.Substring(wasGap + 1)) is CircuitMatch was)
                            former.Add((current, number, was));
                        break;
                    case "match" when current != null:
                    case "champion" when current != null:
                    case "local" when current != null:
                        // "match: <character> <deck name>": the deck name is the rest of the line and may contain spaces.
                        var space = value.IndexOf(' ');
                        var who = space < 0 ? value : value.Substring(0, space);
                        var deck = space < 0 ? "" : value.Substring(space + 1).Trim();
                        if (byId.TryGetValue(who, out var character))
                            (key == "local" ? current.Locals : current.Matches).Add(new CircuitMatch { Character = character, Deck = deck.Length > 0 ? deck : character.Decks.FirstOrDefault() ?? "", Champion = key == "champion" });
                        break;
                }
            }
            foreach (var (circuit, number, was) in former)
                if (number >= 1 && number <= circuit.Matches.Count) circuit.Former.Add((number - 1, was));
            foreach (var (circuit, tagCup, value) in ngPlus)
            {
                var gap = value.IndexOf(' ');
                if (gap <= 0 || !int.TryParse(value.Substring(0, gap), out var number) || number < 1) continue;
                var rest = value.Substring(gap + 1);
                if (circuit != null)
                {
                    if (number <= circuit.Matches.Count) SetNgPlus(circuit.Matches[number - 1], rest);
                }
                else if (tagCup != null && number <= tagCup.Matches.Count)
                {
                    var seats = rest.Split('+');
                    if (seats.Length != 2) continue;
                    SetNgPlus(tagCup.Matches[number - 1].lead, seats[0]);
                    SetNgPlus(tagCup.Matches[number - 1].partner, seats[1]);
                }
            }
            var kept = circuits.Where(c => c.Matches.Count > 0).ToList();
            // Re-resolve "after" against the kept list (cups whose circuit is missing are dropped).
            foreach (var c in cups) c.After = c.After >= 0 && c.After < circuits.Count ? kept.IndexOf(circuits[c.After]) : -1;
            return new Circuits(kept, cups.Where(c => c.After >= 0 && c.Matches.Count > 0).ToList())
            {
                Roster = byId,
                NgLines = ngLines.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value, StringComparer.OrdinalIgnoreCase),
            };

            // "<deck> [| nolimits <deck> <pilot>]": unknown decks are kept as written (--champions-test reports them).
            static void SetNgPlus(CircuitMatch match, string text)
            {
                var bar = text.IndexOf('|');
                var deck = (bar < 0 ? text : text.Substring(0, bar)).Trim();
                if (deck.Length > 0) match.NgPlusDeck = deck;
                if (bar < 0) return;
                var words = text.Substring(bar + 1).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 3 && words[0].Equals("nolimits", StringComparison.OrdinalIgnoreCase))
                {
                    match.NgPlusNoLimitsDeck = words[1];
                    match.NgPlusNoLimitsPilot = words[2];
                }
            }
        }

        public static Circuits Load(string path, IEnumerable<Personality> roster) => Parse(File.ReadAllText(path), roster);

        /// <summary>Circuits and Tag Cups added on 2026-10-28, between existing ones: saves from before don't count them.</summary>
        private static readonly string[] AddedOctober2026 = { "Expert Series: Fall Format", "Master League: October 2026", "Fall Format Tag Cup" };

        /// <summary>
        /// Match keys count circuits and Tag Cups by position ("3.1", "tag2.0"), so adding one in between would move a
        /// save's wins onto other matches. This moves each key from the layout the save was written with (recorded in it;
        /// older saves: the current one without the circuits added since) to the same circuit's place now, by name, and
        /// records the current layout. Keys for circuits no longer in the campaign are dropped.
        /// </summary>
        public void Migrate(Profile profile)
        {
            var circuitNames = All.Select(c => c.Name).ToList();
            var cupNames = TagCups.Select(c => c.Name).ToList();
            var oldCircuits = profile.CircuitLayout ?? circuitNames.Where(n => !AddedOctober2026.Contains(n)).ToList();
            var oldCups = profile.TagCupLayout ?? cupNames.Where(n => !AddedOctober2026.Contains(n)).ToList();
            if (!oldCircuits.SequenceEqual(circuitNames) || !oldCups.SequenceEqual(cupNames))
            {
                string? Moved(string key)
                {
                    bool tag = key.StartsWith("tag");
                    var dot = key.IndexOf('.');
                    if (dot < 0 || !int.TryParse(key.Substring(tag ? 3 : 0, dot - (tag ? 3 : 0)), out var at)) return key; // guests and others
                    var (from, to) = tag ? (oldCups, cupNames) : (oldCircuits, circuitNames);
                    if (at < 0 || at >= from.Count) return null;
                    var now = to.IndexOf(from[at]);
                    return now < 0 ? null : (tag ? "tag" : "") + now + key.Substring(dot);
                }
                foreach (var keys in new[] { profile.MatchWins, profile.LossStreaks })
                {
                    var moved = keys.Select(p => (key: Moved(p.Key), p.Value)).Where(p => p.key != null).ToList();
                    keys.Clear();
                    foreach (var (key, value) in moved) keys[key!] = value;
                }
                // A duel left live moves with its circuit or Tag Cup (-1, so it isn't settled, when that one is gone).
                if (profile.LiveDuel is LiveDuel live && (live.Kind == LiveDuels.Circuit || live.Kind == LiveDuels.TagCup))
                {
                    var (from, to) = live.Kind == LiveDuels.TagCup ? (oldCups, cupNames) : (oldCircuits, circuitNames);
                    live.Event = live.Event >= 0 && live.Event < from.Count ? to.IndexOf(from[live.Event]) : -1;
                }
            }
            profile.CircuitLayout = circuitNames;
            profile.TagCupLayout = cupNames;
            // Last, on today's keys (moved above): each deck swap ("was:" line) once per save, whenever it arrives (its
            // FormerDoneKey records it). A save that beat the old pairing keeps its recipe (RecipeBook.FormerKey). No DP moves;
            // MatchWins isn't touched. A new save just records every swap as done.
            for (int ci = 0; ci < All.Count; ci++)
                foreach (var (match, was) in All[ci].Former)
                {
                    var done = FormerDoneKey(All[ci], match, was);
                    if (profile.Unlocks.Contains(done) || (profile.Unlocks.Contains(ClimbMigrated) && ClimbSwaps.Contains(done))) continue;
                    if (was.Deck.Length > 0 && BeatBeforeSwap(profile, ci, match, was))
                        profile.Unlocks.Add(RecipeBook.FormerPrefix + RecipeBook.Key(was.Character.Id, was.Deck));
                    profile.Unlocks.Add(done);
                }
            // Then the Champion's Circuit's keys, once per save (and again after a New Game+ without circuits).
            MigrateChampion(profile);
            // Last, every recipe unlocked now and not yet numbered gets its unlock number (an old save: all of them, in circuit order).
            RecipeBook.Stamp(this, profile);
        }

        /// <summary>
        /// The <see cref="Profile.Unlocks"/> mark that a deck swap was applied to a save: "wasdone:&lt;circuit slug&gt;.&lt;match, 1-based&gt;:&lt;owner&gt;|&lt;deck&gt;"
        /// ("wasdone:underdog-open.3:spellbook|spellbook").
        /// </summary>
        public static string FormerDoneKey(Circuit circuit, int match, CircuitMatch was) =>
            $"wasdone:{AI.Playbooks.Playbooks.Slug(circuit.Name)}.{match + 1}:{RecipeBook.Key(was.Character.Id, was.Deck)}";

        /// <summary>The swaps of 2026-11-20 (THE-CLIMB-SPEC section 1): a save holding the old <see cref="ClimbMigrated"/> gate has them applied.</summary>
        private static readonly string[] ClimbSwaps =
        {
            "wasdone:underdog-open.3:spellbook|spellbook", "wasdone:trap-masters-cup.1:geargia|geargia", "wasdone:small-engines-invitational.4:yummy|yummy",
        };

        /// <summary>
        /// Whether a save beat a swapped match's old pairing: it has won the match (this cycle), or, in a New Game+ cycle (which
        /// clears match wins but can start at any time), it has beaten that duelist or opened that recipe in the book.
        /// </summary>
        private static bool BeatBeforeSwap(Profile profile, int circuit, int match, CircuitMatch was) =>
            profile.HasWon(circuit, match)
            || (profile.Cycle >= 1 && (profile.WinsAgainst(was.Character.Id) > 0 || profile.Seen.Contains("recipe:" + RecipeBook.Key(was.Character.Id, was.Deck))));

        public bool IsCleared(int circuit, Profile profile) =>
            circuit >= 0 && circuit < All.Count && Enumerable.Range(0, All[circuit].Matches.Count).All(m => profile.HasWon(circuit, m));

        public bool IsUnlocked(int circuit, Profile profile) => circuit == 0 || IsCleared(circuit - 1, profile);

        /// <summary>The first circuit you haven't cleared (or the last one when you've cleared them all).</summary>
        public int Current(Profile profile)
        {
            for (int i = 0; i < All.Count; i++)
                if (!IsCleared(i, profile)) return i;
            return All.Count - 1;
        }

        /// <summary>The era of the latest circuit you've opened (2005 before any circuit has one): the shop's floor.</summary>
        public int BandEra(Profile profile)
        {
            int year = 2005;
            for (int i = 0; i < All.Count && IsUnlocked(i, profile); i++) year = Math.Max(year, All[i].Era);
            return year;
        }

        /// <summary>The next band's era after <see cref="BandEra"/>: the most the shop opens early (the floor itself at the end).</summary>
        public int NextEra(Profile profile)
        {
            int floor = BandEra(profile);
            return All.Select(c => c.Era).Where(e => e > floor).DefaultIfEmpty(floor).Min();
        }

        /// <summary>
        /// The newest year of card shop sets you can buy: your band's era, plus a year for every level you've gained
        /// since that era opened, up to the next band's era. You can start collecting for the next band's decks while
        /// you play this one, but end-game sets never open in the first circuits.
        /// </summary>
        public int ShopYear(Profile profile)
        {
            int floor = BandEra(profile);
            int start = profile.BandStartLevel.TryGetValue(floor, out var l) ? l : profile.Level;
            return Math.Min(NextEra(profile), floor + Math.Max(0, profile.Level - start));
        }

        /// <summary>Every circuit cleared (the Tier 0 Gauntlet too): the post-game.</summary>
        public bool AllCleared(Profile profile) => All.Count > 0 && ClearedCount(profile) == All.Count;

        /// <summary>
        /// The circuits whose decks have house (selection) packs in the shop: the current circuit and the next one, so you
        /// can prepare for the decks you're about to face. Empty once every circuit is cleared.
        /// </summary>
        public List<int> SelectionPackCircuits(Profile profile)
        {
            if (All.Count == 0 || AllCleared(profile)) return new List<int>();
            int current = Current(profile);
            return new[] { current, current + 1 }.Where(i => i < All.Count).ToList();
        }

        /// <summary>
        /// The matches whose decks get a house pack (SHOP-REWORK-SPEC section 3): walking the matches of
        /// <see cref="SelectionPackCircuits"/> in order, the first match of each deck that isn't won. One per deck; a beaten
        /// deck's pack leaves (its recipe unlocks on that win), and so does a deck met again later once any recipe of it is
        /// unlocked, so you never see both for one deck. Tag Cups add none.
        /// </summary>
        public List<(int circuit, int match, CircuitMatch entry)> HouseMatches(Profile profile)
        {
            var matches = new List<(int, int, CircuitMatch)>();
            var decks = new HashSet<string>(RecipeBook.Unlocked(this, profile).Select(r => r.Deck));
            foreach (var ci in SelectionPackCircuits(profile))
                for (int mi = 0; mi < All[ci].Matches.Count; mi++)
                {
                    var m = All[ci].Matches[mi];
                    if (profile.HasWon(ci, mi) || m.Deck.Length == 0 || !decks.Add(m.Deck)) continue;
                    matches.Add((ci, mi, m));
                }
            return matches;
        }

        /// <summary>Every character who plays a deck in the circuits, in match order (each once): a house pack's {opponents}.</summary>
        public List<Personality> PlayersOf(string deck) =>
            All.SelectMany(c => c.Matches).Where(m => m.Deck == deck).Select(m => m.Character).GroupBy(p => p.Id).Select(g => g.First()).ToList();

        /// <summary>Remembers your level when a band's era first opens (call after a win; old saves start counting now).</summary>
        public void NoteBand(Profile profile)
        {
            int floor = BandEra(profile);
            if (!profile.BandStartLevel.ContainsKey(floor)) profile.BandStartLevel[floor] = profile.Level;
        }

        public int ClearedCount(Profile profile) => Enumerable.Range(0, All.Count).Count(i => IsCleared(i, profile));

        // ---- Tag Cups ----

        public static string TagKey(int cup, int match) => $"tag{cup}.{match}";

        /// <summary>
        /// Open once its <see cref="TagCup.After"/> circuit is cleared, or once you've won a match there (a save from
        /// before the cup moved later keeps its cup). Never while it isn't listed (<see cref="IsTagCupListed"/>).
        /// </summary>
        public bool IsTagCupOpen(int cup, Profile profile) => IsTagCupListed(cup, profile)
            && (IsCleared(TagCups[cup].After, profile) || Enumerable.Range(0, TagCups[cup].Matches.Count).Any(m => profile.MatchWins.ContainsKey(TagKey(cup, m))));

        /// <summary>
        /// Whether the cup shows on this save (the map, the counts, the news): an ordinary cup, or a hidden one whose secret is found. A
        /// hidden cup whose secret the loaded accomplishments don't have never shows, whatever the save has earned (<see cref="HiddenCupProblems"/>).
        /// </summary>
        public bool IsTagCupListed(int cup, Profile profile) => cup >= 0 && cup < TagCups.Count
            && (!TagCups[cup].Hidden || (!_noSecret.Contains(cup) && Secrets.Found(profile, TagCups[cup].HiddenUntil)));

        /// <summary>The hidden cups <see cref="HiddenCupProblems"/> last found to name no secret.</summary>
        private readonly HashSet<int> _noSecret = new HashSet<int>();

        /// <summary>The cups that show on this save (<see cref="IsTagCupListed"/>), as indexes into <see cref="TagCups"/>, in order.</summary>
        public IReadOnlyList<int> ListedTagCups(Profile profile) =>
            Enumerable.Range(0, TagCups.Count).Where(t => IsTagCupListed(t, profile)).ToList();

        /// <summary>
        /// Checks the hidden cups against the loaded accomplishments: one line for each cup whose "hidden:" names no secret of
        /// <paramref name="data"/> (an ordinary entry isn't one; a mod may have removed it), and that cup stays hidden on every save from
        /// here on. The circuits load before the accomplishments, so whoever loads both must call this once, before a save is read, with
        /// <see cref="Accomplishments.Empty"/> too. Each call checks afresh: only the last one's data counts.
        /// </summary>
        public IReadOnlyList<string> HiddenCupProblems(Accomplishments data)
        {
            var problems = new List<string>();
            _noSecret.Clear();
            for (int t = 0; t < TagCups.Count; t++)
            {
                var until = TagCups[t].HiddenUntil;
                if (!TagCups[t].Hidden || data.Find(until)?.Hidden == true) continue;
                _noSecret.Add(t);
                problems.Add($"{TagCups[t].Name}: hidden: {(until == "?" ? "(empty)" : until[0] == '?' ? until.Substring(1) : "secret:" + until)} names no secret");
            }
            return problems;
        }

        public bool IsTagCupCleared(int cup, Profile profile) =>
            cup >= 0 && cup < TagCups.Count && Enumerable.Range(0, TagCups[cup].Matches.Count).All(m => profile.MatchWins.ContainsKey(TagKey(cup, m)));

        /// <summary>Duelists who can partner you: everyone you've beaten in the campaign (one met only in a hidden cup apart), best record first.</summary>
        public List<Personality> Partners(Profile profile) =>
            All.SelectMany(c => c.Matches).Select(m => m.Character).Concat(TagCups.Where(t => !t.Hidden).SelectMany(t => t.Matches.SelectMany(m => new[] { m.lead.Character, m.partner.Character })))
                .GroupBy(p => p.Id).Select(g => g.First()).Where(p => profile.HasBeaten(p.Id))
                .OrderByDescending(p => profile.WinsAgainst(p.Id)).ToList();

        /// <summary>
        /// Records a tag match (winner 0 your team, 1 theirs, 2 draw): pays like a match of the cup's circuit, with the
        /// cup's prize the first time it is cleared, and EXP. A rematch (a win in a tag match already won) pays
        /// <see cref="RepeatWinDp"/>, and any result there pays its level-ups in Card Tokens only. A win with your
        /// <paramref name="loaner"/> deck pays half the duel's DP (the prize in full). A hidden cup is never where you meet someone
        /// (SECRETS-R4-SPEC 2.5): a win there counts only against a duelist you've already beaten elsewhere.
        /// </summary>
        public DuelReward RecordTag(Profile profile, int cup, int match, int winner, bool loaner = false, bool conceded = false)
        {
            var reward = new DuelReward { Conceded = Forfeits(winner, conceded) };
            var c = TagCups[cup];
            var key = TagKey(cup, match);
            // A match already won before this duel: a win is a rematch (RepeatWinDp), and any result's level-ups pay tokens.
            bool wonBefore = profile.MatchWins.ContainsKey(key);
            int prize = 0;
            if (winner == 0)
            {
                bool wasCleared = IsTagCupCleared(cup, profile);
                // The cup's prize pays once per save (TagPrizeKey); a first win after it was paid pays the champion rate.
                bool prizeDue = TagPrizeDue(profile, cup);
                reward.FirstWin = !wonBefore;
                reward.Repeat = wonBefore;
                reward.Champion = !reward.Repeat && !prizeDue;
                reward.Dp = reward.Repeat ? RepeatWinDp : TagFirstWinDp(profile, cup);
                if (loaner) reward.Dp = (int)Math.Round(reward.Dp * Loaners.DpShare);
                profile.MatchWins[key] = (profile.MatchWins.TryGetValue(key, out var n) ? n : 0) + 1;
                foreach (var who in new[] { c.Matches[match].lead.Character, c.Matches[match].partner.Character })
                    if (!c.Hidden || profile.HasBeaten(who.Id)) profile.AddWin(who.Id, reward);
                var parts = new List<string> { WinPart(reward.Dp, reward.FirstWin, reward.Repeat, loaner, reward.Champion && IsChampionLap(profile), reward.Champion && !IsChampionLap(profile)) };
                if (!wasCleared && IsTagCupCleared(cup, profile))
                {
                    reward.Tokens = TagCupClearTokens;
                    profile.Tokens += reward.Tokens;
                    if (prizeDue)
                    {
                        reward.Dp += c.Prize;
                        prize = c.Prize;
                        profile.Unlocks.Add(TagPrizeKey(c));
                        parts.Add($"{c.Name} cleared! +{c.Prize} DP prize, +{reward.Tokens} Card Token");
                    }
                    else parts.Add($"{c.Name} cleared again! +{reward.Tokens} Card Token (prize paid on your first lap)");
                }
                // The recipes this win unlocked get the next unlock numbers (the Recipe Book's "Newest" order).
                RecipeBook.Stamp(this, profile);
                reward.Summary = string.Join(" · ", parts);
            }
            else
            {
                reward.Dp = reward.Conceded ? 0 : winner == 2 ? DrawDp : LossDp;
                reward.Summary = reward.Conceded ? ConcededSummary : $"+{reward.Dp} DP for the duel";
            }
            if (winner == 0) reward.WinDp = reward.Dp - prize;
            PayDuel(profile, Ledger.Tag, winner, reward.Dp, prize);
            profile.NoteResult(key, winner);
            reward.Exp = reward.Conceded ? 0 : Leveling.DuelExp(c.After, winner, reward.FirstWin);
            reward.LevelUps = Leveling.AddExp(profile, reward.Exp, payDp: !wonBefore);
            reward.Summary += LevelParts(reward.LevelUps);
            return reward;
        }

        /// <summary>
        /// Pays a duel's DP into the ledger (<see cref="Ledger"/>): a win's DP under its <paramref name="kind"/>, the prize in it
        /// (<paramref name="prize"/>, part of <paramref name="dp"/>) as "&lt;kind&gt;.prize", a loss or draw as "&lt;kind&gt;.loss".
        /// </summary>
        public static void PayDuel(Profile profile, string kind, int winner, int dp, int prize = 0)
        {
            if (winner != 0) { profile.Earn(Ledger.Loss(kind), dp); return; }
            profile.Earn(kind, dp - prize);
            profile.Earn(Ledger.Prize(kind), prize);
        }

        /// <summary>
        /// DP for winning a match in this circuit (before the first-win bonus). The late bands (Expert, Master, the
        /// Gauntlet) pay half as much again: by then a player needs several top decks, not one.
        /// </summary>
        public int WinDp(int circuit) => (int)Math.Round((150 + 75 * circuit) * (IsLateBand(circuit) ? 1.5 : 1.0));

        /// <summary>A win's DP before the first-win bonus and the loaner share: <see cref="WinDp"/>, or <see cref="RepeatWinDp"/> for a rematch.</summary>
        public int DuelDp(int circuit, bool repeat) => repeat ? RepeatWinDp : WinDp(circuit);

        /// <summary>The circuit's last match: its final (billed on the row and the versus).</summary>
        public static bool IsFinal(Circuit circuit, int match) => circuit.Matches.Count > 0 && match == circuit.Matches.Count - 1;

        /// <summary>A win's first DP part of the results summary: "+1050 DP (first win)", "+150 DP (rematch)", with the loaner note.</summary>
        /// <paramref name="champion"/>: a champion lap's first win; <paramref name="prizePaid"/>: a first win at the champion rate outside a
        /// champion lap (a New Game+ cycle before the Gauntlet is cleared, on a circuit whose prize was paid). Owner, 2026-11-30.
        internal static string WinPart(int dp, bool firstWin, bool repeat, bool loaner, bool champion = false, bool prizePaid = false) =>
            $"+{dp} DP" + (firstWin ? champion ? " (champion's first win)" : prizePaid ? " (first win, prize already paid)" : " (first win)" : "")
            + (repeat ? " (rematch)" : "") + (loaner ? " (half: loaner deck)" : "");

        /// <summary>The summary's level-up parts, as each paid (a rematch's pay Card Tokens only).</summary>
        internal static string LevelParts(List<LevelUp> ups) => string.Concat(ups.Select(up => " · " + Leveling.Describe(up)));

        /// <summary>Card Tokens for clearing a circuit the first time: one, and three in the late bands.</summary>
        public const int ClearTokens = 1, LateClearTokens = 3, TagCupClearTokens = 1;

        public int TokensForClearing(int circuit) => IsLateBand(circuit) ? LateClearTokens : ClearTokens;

        /// <summary>The late bands: they pay more (<see cref="WinDp"/>, <see cref="TokensForClearing"/>) and open the OCG import shelf.</summary>
        public static readonly string[] LateBands = { "Expert", "Master", "Gauntlet" };

        public bool IsLateBand(int circuit) => circuit >= 0 && circuit < All.Count && LateBands.Contains(All[circuit].Band);

        /// <summary>
        /// Records a match result and pays out. <paramref name="winner"/>: 0 you, 1 them, 2 draw. A rematch (a win in a match
        /// already won) pays <see cref="RepeatWinDp"/>, and any result in a won match pays its level-ups in Card Tokens only. A
        /// win with a <paramref name="loaner"/> deck pays half the duel's DP (the circuit's prize still in full).
        /// </summary>
        public DuelReward Record(Profile profile, int circuit, int match, int winner, bool loaner = false, bool conceded = false)
        {
            var reward = new DuelReward { Conceded = Forfeits(winner, conceded) };
            var opponent = All[circuit].Matches[match].Character;
            // A match already won before this duel: a win is a rematch (RepeatWinDp), and any result's level-ups pay tokens.
            bool wonBefore = profile.HasWon(circuit, match);
            int prize = 0;
            if (winner == 0)
            {
                bool wasCleared = IsCleared(circuit, profile);
                // The circuit's prize pays once per save (PrizeKey); a first win after it was paid pays the champion rate.
                bool prizeDue = PrizeDue(profile, circuit);
                // A New Game+ cycle without the champion mark plays the old decks: the recipes this cycle's wins unlocked so far
                // (before this one), read before the mark changes which deck each match plays, kept if this win writes the mark.
                var beforeMark = profile.Cycle >= 1 && circuit == All.Count - 1 && !profile.Unlocks.Contains(ChampionKey)
                    ? RecipeBook.Unlocked(this, profile) : null;
                reward.FirstWin = !wonBefore;
                reward.Repeat = wonBefore;
                reward.Champion = !reward.Repeat && !prizeDue;
                reward.Dp = reward.Repeat ? RepeatWinDp : FirstWinDp(profile, circuit);
                if (loaner) reward.Dp = (int)Math.Round(reward.Dp * Loaners.DpShare);
                var key = Profile.MatchKey(circuit, match);
                profile.MatchWins[key] = (profile.MatchWins.TryGetValue(key, out var n) ? n : 0) + 1;
                profile.AddWin(opponent.Id, reward);
                var parts = new List<string> { WinPart(reward.Dp, reward.FirstWin, reward.Repeat, loaner, reward.Champion && IsChampionLap(profile), reward.Champion && !IsChampionLap(profile)) };
                if (!wasCleared && IsCleared(circuit, profile))
                {
                    reward.ClearedCircuit = All[circuit];
                    reward.Tokens = TokensForClearing(circuit);
                    profile.Tokens += reward.Tokens;
                    var tokens = $"+{reward.Tokens} Card Token{(reward.Tokens == 1 ? "" : "s")}";
                    if (prizeDue)
                    {
                        reward.Dp += All[circuit].Prize;
                        prize = All[circuit].Prize;
                        profile.Unlocks.Add(PrizeKey(All[circuit]));
                        parts.Add($"{All[circuit].Name} cleared! +{All[circuit].Prize} DP prize");
                        parts.Add(tokens);
                    }
                    else parts.Add($"{All[circuit].Name} cleared again! {tokens} (prize paid on your first lap)");
                    // The champion mark: the last circuit (the Tier 0 Gauntlet) cleared, in any cycle. Arriving in a New Game+ cycle
                    // (beforeMark), the recipes won against the old decks this cycle stay open: those from before this win are kept,
                    // and this win's own pairing too when the mark's champion deck would leave it locked (when it stays unlocked,
                    // it isn't kept, so RecipeBook.JustUnlocked can still announce it).
                    if (circuit == All.Count - 1)
                    {
                        var pairing = All[circuit].Matches[match];
                        var own = beforeMark == null ? null
                            : RecipeBook.All(this).FirstOrDefault(r => r.Owner.Id == pairing.Character.Id && r.Deck == pairing.Deck);
                        if (beforeMark != null)
                            foreach (var recipe in beforeMark.Where(r => !r.Gift)) profile.Unlocks.Add(RecipeBook.KeptKey(recipe));
                        profile.Unlocks.Add(ChampionKey);
                        if (own != null && !RecipeBook.IsUnlocked(own, this, profile)) profile.Unlocks.Add(RecipeBook.KeptKey(own));
                    }
                    if (circuit + 1 < All.Count)
                    {
                        reward.UnlockedCircuit = All[circuit + 1];
                        parts.Add($"{All[circuit + 1].Name} unlocked");
                    }
                }
                // The recipes this win unlocked get the next unlock numbers (after the champion mark, which can change the decks played).
                RecipeBook.Stamp(this, profile);
                reward.Summary = string.Join(" · ", parts);
            }
            else
            {
                reward.Dp = reward.Conceded ? 0 : winner == 2 ? DrawDp : LossDp;
                if (winner == 1) profile.Losses[opponent.Id] = (profile.Losses.TryGetValue(opponent.Id, out var l) ? l : 0) + 1;
                reward.Summary = reward.Conceded ? ConcededSummary : $"+{reward.Dp} DP for the duel";
            }
            if (winner == 0) reward.WinDp = reward.Dp - prize;
            PayDuel(profile, Ledger.Circuit, winner, reward.Dp, prize);
            profile.NoteResult(Profile.MatchKey(circuit, match), winner);
            // EXP, and whatever the levels it reaches pay (a forfeit: none).
            reward.Exp = reward.Conceded ? 0 : Leveling.DuelExp(circuit, winner, reward.FirstWin) + (reward.ClearedCircuit != null ? Leveling.CircuitClearExp : 0);
            NoteBand(profile); // before the level-ups, so a new band counts from the level you reach it at
            reward.LevelUps = Leveling.AddExp(profile, reward.Exp, payDp: !wonBefore);
            reward.Summary += LevelParts(reward.LevelUps);
            return reward;
        }

        /// <summary>Characters you've met in the campaign (any match in an unlocked circuit), e.g. to unlock them elsewhere.</summary>
        public IEnumerable<Personality> Beaten(Profile profile) =>
            All.SelectMany((c, ci) => c.Matches.Where((m, mi) => profile.HasWon(ci, mi)).Select(m => m.Character)).Distinct();
    }

    /// <summary>Checks a deck against the cards you own.</summary>
    public static class CollectionRules
    {
        /// <summary>Cards the deck uses more copies of than you own (Main + Extra + Side together). Texts never refuse a deck: see <see cref="TextShortfalls"/>.</summary>
        public static List<DeckProblem> Validate(Deck deck, Collection collection, ICardDataProvider cards)
        {
            var problems = new List<DeckProblem>();
            foreach (var group in deck.Main.Concat(deck.Extra).Concat(deck.Side).GroupBy(c => Banlist.BaseCode(c, cards)))
            {
                var owned = collection.Count(group.Key);
                if (group.Count() <= owned) continue;
                var name = cards.Get(group.Key)?.Name ?? group.Key.ToString();
                problems.Add(new DeckProblem
                {
                    Code = group.Key,
                    Message = owned == 0 ? $"{name}: you don't own it." : $"{name}: the deck uses {group.Count()}, you own {owned}.",
                });
            }
            return problems;
        }

        /// <summary>
        /// Notes, not problems (spec 4.4, D3: downgrade, don't refuse): for each card whose Main/Extra slots ask for an
        /// original text (<see cref="Collection.AskedText"/>) more often than you own copies carrying it, one line: "Sangan: 2
        /// slots ask for the original text; you own 1 original copy, so 1 plays its current text". Those slots get current
        /// copies from <see cref="Collection.Assign"/> and play the current text (<see cref="PlayTexts.ForTable"/>). A card
        /// short of copies altogether is <see cref="Validate"/>'s, and isn't repeated here. The editor and versus show these.
        /// </summary>
        public static List<DeckProblem> TextShortfalls(Deck deck, Collection collection, CardTexts texts, ICardDataProvider cards)
        {
            var notes = new List<DeckProblem>();
            var all = deck.Main.Concat(deck.Extra).Concat(deck.Side).GroupBy(c => Banlist.BaseCode(c, cards)).ToDictionary(g => g.Key, g => g.Count());
            foreach (var group in deck.Main.Concat(deck.Extra).GroupBy(c => Banlist.BaseCode(c, cards)))
            {
                if (all[group.Key] > collection.Count(group.Key)) continue;
                var name = cards.Get(group.Key)?.Name ?? group.Key.ToString();
                // As Assign fills them: a Pre-Errata slot needs its own text, a GOAT slot any original left over.
                int need = 0, playing = 0;
                var left = collection.CopiesOf(group.Key).Where(c => !c.AtDesk).Select(c => texts.Row(c.Text) is TextRow r && r.Collectible ? r.Code : 0u).ToList();
                int originals = left.Count(t => t != 0);
                var goatSlots = 0;
                foreach (var slot in group)
                {
                    var asked = Collection.AskedText(slot, texts, cards);
                    if (asked == 0) continue;
                    need++;
                    if (cards.Get(slot) is CardInfo info && CardVersions.KindOf(info) == CardVersions.TextKind.Goat) { goatSlots++; continue; }
                    if (left.Remove(asked)) playing++;
                }
                for (int g = 0; g < goatSlots; g++)
                {
                    int at = left.FindIndex(t => t != 0);
                    if (at < 0) break;
                    left.RemoveAt(at);
                    playing++;
                }
                int short_ = need - playing;
                if (short_ <= 0) continue;
                notes.Add(new DeckProblem
                {
                    Code = group.Key,
                    Message = $"{name}: {need} slot{(need == 1 ? " asks" : "s ask")} for the original text; you own "
                              + $"{(originals == 0 ? "no" : originals.ToString())} original cop{(originals == 1 ? "y" : "ies")}, so {short_} play{(short_ == 1 ? "s its" : " their")} current text",
                });
            }
            return notes;
        }
    }
}
