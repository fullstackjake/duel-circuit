using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Today's Last call (<see cref="CalendarState.LastCall"/>, the save's "calendarlast" line). <see cref="Kind"/> is one of
    /// <see cref="LastCall"/>'s kinds, or <see cref="None"/> when nothing was offerable today. <see cref="Payload"/> by kind:
    /// one-short "&lt;code&gt;", box-end "&lt;set code&gt;", bag "&lt;code&gt;,&lt;code&gt;,&lt;code&gt;", binder "&lt;year&gt;
    /// &lt;code&gt;:&lt;rarity&gt;,...", last-tp "&lt;set code&gt;". <see cref="Price"/> is the quote when it was chosen.
    /// </summary>
    public sealed class LastCallOffer
    {
        public const string None = "-";
        /// <summary>The highest price a save line may carry (a hand-edited huge one is skipped).</summary>
        public const int MaxPrice = 10_000_000;

        public int Day;
        public string Kind = "", Payload = "";
        public int Price;
        public bool Bought;

        /// <summary>
        /// A kind a save line may carry: <see cref="None"/>, or one word of letters, digits and '-' (a kind a newer build knows
        /// is kept and written back, never shown: <see cref="LastCall.Shown"/>).
        /// </summary>
        public static bool ValidKind(string kind) =>
            kind == None || (kind.Length > 0 && kind.Length <= 32 && kind.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'));
    }

    /// <summary>What the day's choice and the purchase read (the app builds it from today's shop).</summary>
    public sealed class LastCallShop
    {
        public ShopShelves Shelves = null!;
        /// <summary>Today's Gus's Pick set (never a Box end or a bag's), or null.</summary>
        public PackSet? Pick;
        public TournamentShelf? Tournament;
        /// <summary>Today's counter product (calendar.Schedule.ProductToday), or null; null falls back to the calendar's.</summary>
        public CalendarProduct? Product;
        public PackCatalog Catalog = null!;
        public PrintingIndex Printings = null!;
        public ICardDataProvider Cards = null!;
        public Circuits Circuits = null!;
        public int ShopYear;
        /// <summary>A snapshot of the saved decks (main, extra, side) taken at the day's start, for One short.</summary>
        public IReadOnlyList<Deck> SavedDecks = Array.Empty<Deck>();
        /// <summary>
        /// The rules (lastcall: percentages, lastcall-packs, binder-min/max). Added beyond the spec's 11.2: <see cref="LastCall.Quote(LastCallOffer, Profile, LastCallShop)"/>
        /// has no calendar, so it reads them here. <see cref="LastCall.Choose"/>, <see cref="LastCall.EnsureToday"/>,
        /// <see cref="LastCall.BuyBlocked"/> and <see cref="LastCall.Buy(Profile, GameCalendar, LastCallShop)"/> set it from the
        /// calendar when it is empty.
        /// </summary>
        public DaytimeSchedule Daytime = DaytimeSchedule.Empty;
    }

    /// <summary>A bought Last call: the packs opened (Box end, bag, Last TP) or the copies kept (One short, Binder page), and the 4th-copy DP.</summary>
    public sealed class LastCallPurchase
    {
        public LastCallOffer Offer = null!;
        public List<List<(Pull pull, bool isNew, Added added)>> Packs = new List<List<(Pull pull, bool isNew, Added added)>>();
        /// <summary>The sets of <see cref="Packs"/>, in the same order.</summary>
        public List<PackSet> Sets = new List<PackSet>();
        public List<CardCopy> Copies = new List<CardCopy>();
        public int Refund;
    }

    /// <summary>
    /// Gus's Last call (docs/dev/DAYTIME-SPEC-2026-12-02.md 5.1; economy 3): one deal a day, chosen at the day's start and saved,
    /// shown only in lastcall's slot (Late) from Day 1. Buy-only, once a day; every copy's Paid is its share of the price paid
    /// (shares sum to it) and packs open through <see cref="Profile.OpenPack(PackSet, Random, int, out int)"/> at their share, so
    /// nothing is DP-positive. Never stacked with the Pick: a Box end or bag never draws today's Pick set, and no price reads
    /// the Pick's discount. Percent off, pack count and binder size are data (daytime.txt). Deterministic: candidates sorted by
    /// code before <see cref="GameCalendar.Seed"/>(<see cref="Salt"/>); packs seeded from it, so a reload gives the same contents.
    /// </summary>
    public static class LastCall
    {
        public const uint Salt = 0x4C415354u;
        public const string OneShort = DaytimeSchedule.OneShort, BoxEnd = DaytimeSchedule.BoxEnd, Bag = DaytimeSchedule.Bag,
            Binder = DaytimeSchedule.Binder, LastTp = DaytimeSchedule.LastTp;
        /// <summary>The choice's sub-seeds (Hash.Mix(seed, PickMix, k)) and the packs' (Hash.Mix(seed, PackMix, k)), spec 10.</summary>
        public const uint PickMix = 0x4B49u, PackMix = 0x9ACCu;
        /// <summary>Choose's retries after a dropped kind: Hash.Mix(seed, PickMix, RetryMix + attempt).</summary>
        public const uint RetryMix = 0x1000u;
        /// <summary>
        /// The thing a buy marks in <see cref="CalendarState.Bought"/> ("calendarbought &lt;day&gt; &lt;n&gt; lastcall"), a line
        /// older builds read and write back for today: a deal re-chosen after its calendarlast line was lost stays bought.
        /// </summary>
        public const string Thing = "lastcall";

        /// <summary>Today's buy mark (<see cref="Thing"/>) is set.</summary>
        public static bool MarkedToday(GameCalendar? calendar) =>
            calendar != null && calendar.State.Bought.TryGetValue(Thing, out var b) && b.Day == calendar.State.Day && b.Count > 0;

        /// <summary>The kinds this build knows.</summary>
        public static bool Known(string? kind) => kind != null && DaytimeSchedule.LastCallMaxOff.ContainsKey(kind);

        /// <summary>The shop-hours hook of a kind's lines: "lastcall:one-short", "lastcall:box-end", "lastcall:bag", "lastcall:binder", "lastcall:last-tp".</summary>
        public static string Hook(string kind) => ShopVoice.LastCallHookPrefix + kind;

        /// <summary>The ledger sink a kind spends under (8.2).</summary>
        public static string SinkOf(string kind) => kind switch
        {
            OneShort => Ledger.LastCallCard,
            Binder => Ledger.LastCallBinder,
            _ => Ledger.LastCallPacks,
        };

        // ---- The choice ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Today's deal (5.1), chosen and written to State.LastCall: the kinds with a lastcall: line, a weight above 0, today in
        /// their days, not <paramref name="yesterdayKind"/> and a candidate today, weighted, then a candidate; null (and a "-"
        /// line) when no kind has one. <paramref name="forceKind"/> (checks only) puts that kind on today through the same
        /// candidate and price code, ignoring its weight, days and yesterday's kind; null when it has no candidate.
        /// </summary>
        public static LastCallOffer? Choose(GameCalendar calendar, Profile profile, LastCallShop shop, string? yesterdayKind, string? forceKind = null)
        {
            var state = calendar.State;
            var daytime = Rules(shop, calendar);
            uint seed = calendar.Seed(Salt);
            int weekday = calendar.Weekday;
            var offer = new LastCallOffer { Day = state.Day, Kind = LastCallOffer.None };
            var kinds = daytime.LastCallKinds.Where(k => Known(k.Kind)).OrderBy(k => k.Kind, StringComparer.Ordinal).ToList();
            if (forceKind != null) kinds = kinds.Where(k => k.Kind == forceKind).ToList();
            else kinds = kinds.Where(k => k.Weight > 0 && (k.Days.Count == 0 || k.Days.Contains(weekday)) && k.Kind != yesterdayKind).ToList();

            var open = new List<(LastCallKind kind, Func<string?> draw)>();
            foreach (var k in kinds)
            {
                Func<string?>? draw;
                try { draw = Candidates(k.Kind, calendar, profile, shop, daytime, seed); }
                catch (Exception) { draw = null; }   // a broken shop never throws out of the day's choice
                if (draw != null) open.Add((k, draw));
            }
            // Weighted pick; a kind whose draw gives no payload or no price is dropped and the rest picked again (the first
            // pick reads Hash.Mix(seed, PickMix, 0), each retry Hash.Mix(seed, PickMix, RetryMix + attempt)).
            for (uint attempt = 0; open.Count > 0; attempt++)
            {
                int pick = 0;
                if (forceKind == null)
                {
                    long total = open.Sum(o => (long)o.kind.Weight);
                    long r = Hash.Mix(seed, PickMix, attempt == 0 ? 0u : RetryMix + attempt) % total;
                    while (r >= open[pick].kind.Weight) { r -= open[pick].kind.Weight; pick++; }
                }
                string? payload;
                try { payload = open[pick].draw(); }
                catch (Exception) { payload = null; }
                if (payload != null)
                {
                    var made = new LastCallOffer { Day = state.Day, Kind = open[pick].kind.Kind, Payload = payload };
                    int price = Quote(made, profile, shop);
                    if (price > 0) { made.Price = price; offer = made; break; }
                }
                open.RemoveAt(pick);
            }
            // Bought already today (the "calendarbought <day> <n> lastcall" mark: an older build dropped the calendarlast line).
            if (offer.Kind != LastCallOffer.None && MarkedToday(calendar)) offer.Bought = true;
            state.LastCall = offer;
            return offer.Kind == LastCallOffer.None ? null : offer;
        }

        /// <summary>
        /// Chooses today's deal when today has none saved (at the day's start, at the start, at load); true when it wrote one.
        /// Nothing while the calendar or the parts of the day are off (no rules to choose by).
        /// </summary>
        public static bool EnsureToday(GameCalendar calendar, Profile profile, Func<LastCallShop?> shop)
        {
            if (calendar == null || calendar.Schedule.IsEmpty || calendar.Daytime.IsEmpty || calendar.Daytime.Problems.Count > 0) return false;
            if (calendar.State.LastCall != null && calendar.State.LastCall.Day == calendar.Day) return false;
            var built = shop();
            if (built == null) return false;
            Choose(calendar, profile, built, calendar.YesterdayLastCallKind);
            return true;
        }

        private static DaytimeSchedule Rules(LastCallShop shop, GameCalendar? calendar)
        {
            if ((shop.Daytime == null || shop.Daytime.IsEmpty) && calendar != null && !calendar.Daytime.IsEmpty) shop.Daytime = calendar.Daytime;
            return shop.Daytime ?? DaytimeSchedule.Empty;
        }

        private static bool Real(PackSet s) => !SelectionPacks.IsHousePack(s) && !ImportShelf.IsImport(s);
        private static int YearOf(PackSet s) => int.TryParse(s.Year, out var y) ? y : 0;
        private static bool Token(string code) => code.Length > 0 && !code.Any(c => char.IsWhiteSpace(c) || c == ',' || c == ':');
        private static bool IsPick(PackSet s, PackSet? pick) => pick != null && (ReferenceEquals(s, pick) || s.Info.Code == pick.Info.Code);
        private static int Index(uint seed, uint k, int count) => (int)(Hash.Mix(seed, PickMix, k) % (uint)count);

        /// <summary>The year bracket of a booster year (ShopPrices.BoosterByYear's "up to" year).</summary>
        private static int BracketOf(int year) => ShopPrices.BoosterByYear.First(b => year <= b.upTo).upTo;

        /// <summary>Box end's sets: real sets on sale, not today's Pick, by code.</summary>
        public static List<PackSet> BoxEndSets(LastCallShop shop) =>
            shop.Shelves.OnSale.Where(s => Real(s) && !IsPick(s, shop.Pick) && Token(s.Info.Code) && s.Price > 0)
                .GroupBy(s => s.Info.Code, StringComparer.Ordinal).Select(g => g.First()).OrderBy(s => s.Info.Code, StringComparer.Ordinal).ToList();

        /// <summary>The bag's year brackets: real non-rarity sets on sale at or below the Pick's back median, not today's Pick, at least 2 per bracket.</summary>
        public static List<(int upTo, List<PackSet> sets)> BagBrackets(LastCallShop shop) =>
            GusPick.Candidates("back", shop.Shelves)
                .Where(s => Real(s) && !PackCatalog.IsRaritySet(s) && !IsPick(s, shop.Pick) && Token(s.Info.Code) && s.Price > 0 && YearOf(s) > 0)
                .GroupBy(s => s.Info.Code, StringComparer.Ordinal).Select(g => g.First())
                .GroupBy(s => BracketOf(YearOf(s)))
                .Select(g => (g.Key, g.OrderBy(s => s.Info.Code, StringComparer.Ordinal).ToList()))
                .Where(b => b.Item2.Count >= 2)
                .OrderBy(b => b.Key).ToList();

        /// <summary>The binder's shop years: each year with real sets on sale, and its cards (code -> the rarities printed in those sets).</summary>
        public static List<(int year, SortedDictionary<uint, List<Rarity>> cards)> BinderYears(LastCallShop shop, int min)
        {
            var years = new List<(int, SortedDictionary<uint, List<Rarity>>)>();
            foreach (var g in shop.Shelves.OnSale.Where(s => Real(s) && YearOf(s) > 0).GroupBy(YearOf).OrderBy(g => g.Key))
            {
                var cards = new SortedDictionary<uint, List<Rarity>>();
                foreach (var set in g)
                    foreach (var pool in set.Pool)
                        foreach (var code in pool.Value)
                        {
                            if (shop.Cards.Get(code) == null) continue;
                            if (!cards.TryGetValue(code, out var list)) cards[code] = list = new List<Rarity>();
                            if (!list.Contains(pool.Key)) list.Add(pool.Key);
                        }
                foreach (var list in cards.Values) list.Sort();
                if (cards.Count >= Math.Max(1, min)) years.Add((g.Key, cards));
            }
            return years;
        }

        /// <summary>One short's cards: base codes of the saved decks (not loaners) you own fewer copies of than one deck plays (at most 3), known with Alias 0, InEra.</summary>
        public static List<uint> OneShortCards(Profile profile, LastCallShop shop)
        {
            var want = new SortedSet<uint>();
            foreach (var deck in shop.SavedDecks ?? Array.Empty<Deck>())
            {
                if (deck == null || Loaners.IsLoanerDeck(deck)) continue;
                foreach (var g in deck.Main.Concat(deck.Extra).Concat(deck.Side).Select(c => Banlist.BaseCode(c, shop.Cards)).GroupBy(c => c))
                {
                    var info = shop.Cards.Get(g.Key);
                    if (info == null || info.Alias != 0) continue;
                    if (profile.Collection.Owned(g.Key) >= Math.Min(Collection.DeckCopies, g.Count())) continue;
                    if (!RecipeShop.InEra(g.Key, profile, shop.ShopYear, shop.Printings, shop.Cards)) continue;
                    want.Add(g.Key);
                }
            }
            return want.ToList();
        }

        /// <summary>Last TP's set: today's counter product sells and the Tournament shelf has a set for the shop's year.</summary>
        private static PackSet? LastTpSet(GameCalendar calendar, LastCallShop shop)
        {
            var product = shop.Product ?? calendar.Schedule.ProductToday(calendar.Weekday);
            if (product == null || !product.Days.Contains(calendar.Weekday)) return null;
            var set = shop.Tournament?.For(shop.ShopYear);
            return set != null && Token(set.Info.Code) && set.Price > 0 ? set : null;
        }

        /// <summary>A kind's draw today (its payload from the seed), or null when it has no candidate.</summary>
        private static Func<string?>? Candidates(string kind, GameCalendar calendar, Profile profile, LastCallShop shop, DaytimeSchedule daytime, uint seed)
        {
            if (shop.Shelves == null || shop.Cards == null || shop.Printings == null) return null;
            switch (kind)
            {
                case OneShort:
                {
                    var cards = OneShortCards(profile, shop);
                    if (cards.Count == 0) return null;
                    return () => cards[Index(seed, 1, cards.Count)].ToString(CultureInfo.InvariantCulture);
                }
                case BoxEnd:
                {
                    var sets = BoxEndSets(shop);
                    if (sets.Count == 0) return null;
                    return () => sets[Index(seed, 1, sets.Count)].Info.Code;
                }
                case Bag:
                {
                    var brackets = BagBrackets(shop);
                    int n = Math.Max(1, daytime.LastCallPacks);
                    if (brackets.Count == 0) return null;
                    return () =>
                    {
                        var sets = brackets[Index(seed, 1, brackets.Count)].sets;
                        return string.Join(",", Enumerable.Range(0, n).Select(k => sets[Index(seed, 10 + (uint)k, sets.Count)].Info.Code));
                    };
                }
                case Binder:
                {
                    int min = Math.Max(1, daytime.BinderMin), max = Math.Max(min, daytime.BinderMax);
                    var years = BinderYears(shop, min);
                    if (years.Count == 0) return null;
                    return () =>
                    {
                        var (year, cards) = years[Index(seed, 1, years.Count)];
                        int n = Math.Min(cards.Count, min + Index(seed, 2, max - min + 1));
                        var codes = cards.Keys.ToList();
                        // A partial shuffle by the seed: the first n of the sorted codes after n swaps.
                        for (int i = 0; i < n; i++)
                        {
                            int j = i + Index(seed, 10 + (uint)i, codes.Count - i);
                            (codes[i], codes[j]) = (codes[j], codes[i]);
                        }
                        var page = codes.Take(n).OrderBy(c => c).Select((c, i) =>
                        {
                            var rarities = cards[c];
                            return $"{c.ToString(CultureInfo.InvariantCulture)}:{rarities[Index(seed, 100 + (uint)i, rarities.Count)]}";
                        });
                        return $"{year.ToString(CultureInfo.InvariantCulture)} {string.Join(",", page)}";
                    };
                }
                case LastTp:
                {
                    var set = LastTpSet(calendar, shop);
                    if (set == null) return null;
                    return () => set.Info.Code;
                }
                default:
                    return null;
            }
        }

        // ---- Showing and pricing ---------------------------------------------------------------------------------------

        /// <summary>Today's offer while the slot is lastcall's (Late) and Day &gt;= 1, bought or not; null otherwise, for "-", and for a kind this build or today's data doesn't know.</summary>
        public static LastCallOffer? Shown(GameCalendar? calendar)
        {
            if (calendar == null || calendar.Schedule.IsEmpty || calendar.Day < 1) return null;
            var offer = calendar.State.LastCall;
            if (offer == null || offer.Day != calendar.Day || !Known(offer.Kind)) return null;
            if (calendar.Slot is not DaySlot now) return null;
            var slot = calendar.Daytime.LastCallSlot;
            if (slot.Length == 0 || !now.Id.Equals(slot, StringComparison.OrdinalIgnoreCase)) return null;
            if (!calendar.Daytime.LastCallKinds.Any(k => k.Kind == offer.Kind)) return null;
            if (MarkedToday(calendar)) offer.Bought = true;
            return offer;
        }

        /// <summary>Close up's clause (5.3): "Gus's last call goes with it." while today's deal is shown and not bought; else null.</summary>
        public static string? CloseUpLine(GameCalendar? calendar) =>
            Shown(calendar) is LastCallOffer offer && !offer.Bought ? "Gus's last call goes with it." : null;

        /// <summary>A kind's percent off from today's data, held to the parser's rail (<see cref="DaytimeSchedule.LastCallMaxOff"/>); -1 without a line.</summary>
        private static int OffOf(string kind, DaytimeSchedule daytime)
        {
            var line = daytime.LastCallKinds.FirstOrDefault(k => k.Kind == kind);
            if (line == null || !DaytimeSchedule.LastCallMaxOff.TryGetValue(kind, out var max)) return -1;
            return Math.Max(0, Math.Min(max, line.Off));
        }

        private static int Off(int full, int off) => off <= 0 ? full : Pricing.Round5(full * (100 - off) / 100.0);

        /// <summary>The band whose recipe pack prices One short's fee: the first band (circuit order) whose era is at or after the card's first printing year; the last band for an unknown year.</summary>
        public static string EraBand(int year, Circuits? circuits)
        {
            var bands = circuits?.All.Where(c => c.Band.Length > 0).ToList() ?? new List<Circuit>();
            if (bands.Count == 0) return "";
            if (year > 0)
                foreach (var c in bands)
                    if (c.Era >= year) return c.Band;
            return bands[bands.Count - 1].Band;
        }

        /// <summary>A One short card's parts: (its copy price by its commonest printing, the service fee for one copy at its era band).</summary>
        public static (int copy, int fee) OneShortParts(uint code, LastCallShop shop)
        {
            var info = shop.Cards.Get(code);
            int copy = RecipeShop.CopyPrice(shop.Printings.Commonest(code, info?.Alias ?? 0));
            int fee = RecipeShop.ServiceFee(1, RecipeShop.PackPrice(EraBand(shop.Printings.FirstYear(code, info?.Alias ?? 0), shop.Circuits)));
            return (copy, fee);
        }

        private static bool TryRarity(string text, out Rarity rarity)
        {
            rarity = default;
            return text.Length > 0 && char.IsLetter(text[0]) && Enum.TryParse(text, false, out rarity) && Enum.IsDefined(typeof(Rarity), rarity);
        }

        /// <summary>A binder payload's year and copies, or null when malformed (1-12 copies of known cards).</summary>
        public static (int year, List<(uint code, Rarity rarity)> copies)? ParseBinder(string payload, ICardDataProvider cards)
        {
            var parts = (payload ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var year) || year < 1 || year > 9999) return null;
            var list = new List<(uint, Rarity)>();
            foreach (var entry in parts[1].Split(','))
            {
                var colon = entry.IndexOf(':');
                if (colon <= 0 || !uint.TryParse(entry.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                    || !TryRarity(entry.Substring(colon + 1), out var r) || cards.Get(code) == null) return null;
                list.Add((code, r));
            }
            if (list.Count < 1 || list.Count > 12) return null;
            return (year, list);
        }

        /// <summary>The sets of a pack kind's payload (Box end: the lastcall-packs count of one set; bag: its sets; Last TP: one), or null when one is gone.</summary>
        private static List<PackSet>? PackSets(LastCallOffer offer, LastCallShop shop, DaytimeSchedule daytime)
        {
            switch (offer.Kind)
            {
                case BoxEnd:
                {
                    var set = shop.Shelves.OnSale.FirstOrDefault(s => s.Info.Code == offer.Payload && Real(s) && !IsPick(s, shop.Pick));
                    int n = daytime.LastCallPacks;
                    return set == null || set.Price <= 0 || n < 1 || n > 5 ? null : Enumerable.Repeat(set, n).ToList();
                }
                case Bag:
                {
                    var codes = offer.Payload.Split(',');
                    if (codes.Length < 1 || codes.Length > 5) return null;
                    var sets = new List<PackSet>();
                    foreach (var code in codes)
                    {
                        var set = shop.Shelves.OnSale.FirstOrDefault(s => s.Info.Code == code && Real(s) && !PackCatalog.IsRaritySet(s) && !IsPick(s, shop.Pick));
                        if (set == null || set.Price <= 0 || YearOf(set) <= 0) return null;
                        sets.Add(set);
                    }
                    return sets.Select(s => BracketOf(YearOf(s))).Distinct().Count() == 1 ? sets : null;
                }
                case LastTp:
                {
                    var set = shop.Tournament?.Sets.FirstOrDefault(s => s.Info.Code == offer.Payload);
                    return set == null || set.Price <= 0 ? null : new List<PackSet> { set };
                }
                default:
                    return null;
            }
        }

        /// <summary>
        /// Today's price of an offer by 5.1 (0 when it can't be priced: an unknown kind, a missing lastcall: line, a set or card
        /// gone, a malformed payload). One short: max(CopyPrice, Round5((100-off)% x (CopyPrice + ServiceFee(1, era band's pack)))).
        /// Box end: Round5(packs x P x (100-off)%). Bag: Round5(packs x bracket price x (100-off)%). Binder: Round5(sum of the
        /// copies' Raw Near Mint values x (100-off)%). Last TP: the counter's price. Reads <see cref="LastCallShop.Daytime"/>.
        /// </summary>
        public static int Quote(LastCallOffer offer, Profile profile, LastCallShop shop) => Quote(offer, profile, shop, null);

        /// <summary><see cref="Quote(LastCallOffer, Profile, LastCallShop)"/> with the calendar's rules when the shop has none.</summary>
        public static int Quote(LastCallOffer offer, Profile profile, LastCallShop shop, GameCalendar? calendar)
        {
            if (offer == null || profile == null || shop == null || !Known(offer.Kind) || shop.Shelves == null || shop.Cards == null || shop.Printings == null) return 0;
            try
            {
                var daytime = Rules(shop, calendar);
                int off = OffOf(offer.Kind, daytime);
                if (off < 0) return 0;
                switch (offer.Kind)
                {
                    case OneShort:
                    {
                        if (!uint.TryParse(offer.Payload, NumberStyles.None, CultureInfo.InvariantCulture, out var code)) return 0;
                        var info = shop.Cards.Get(code);
                        if (info == null || info.Alias != 0 || !RecipeShop.InEra(code, profile, shop.ShopYear, shop.Printings, shop.Cards)) return 0;
                        var (copy, fee) = OneShortParts(code, shop);
                        return Math.Max(copy, Off(copy + fee, off));
                    }
                    case Binder:
                    {
                        var page = ParseBinder(offer.Payload, shop.Cards);
                        if (page == null) return 0;
                        int sum = page.Value.copies.Sum(c => Value(c.code, c.rarity, shop));
                        if (sum <= 0) return 0;
                        // Never under the rail: the smallest multiple of 5 at or above sum x (100 - binder's max off)%.
                        long rail = ((long)sum * (100 - DaytimeSchedule.LastCallMaxOff[Binder]) + 499) / 500 * 5;
                        return (int)Math.Max(Off(sum, off), rail);
                    }
                    case BoxEnd:
                    case Bag:
                    case LastTp:
                    {
                        var sets = PackSets(offer, shop, daytime);
                        if (sets == null || sets.Count == 0) return 0;
                        // A bag's packs are its bracket's price (the max guards a hand-priced set); a box end's, its set's.
                        long full = offer.Kind == Bag ? (long)sets.Count * sets.Max(s => s.Price) : sets.Sum(s => (long)s.Price);
                        if (full <= 0 || full > LastCallOffer.MaxPrice) return 0;
                        return Off((int)full, off);
                    }
                    default:
                        return 0;
                }
            }
            catch (Exception)
            {
                return 0;   // hostile data never throws out of a price
            }
        }

        /// <summary>A copy's Raw Near Mint value (its rarity against the card's commonest printing): the binder's values.</summary>
        private static int Value(uint code, Rarity rarity, LastCallShop shop) =>
            Pricing.Basis(rarity, shop.Printings.Commonest(code, shop.Cards.Get(code)?.Alias ?? 0));

        // ---- Buying ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// Null when <paramref name="offer"/> can be bought now, else why: not today's or not shown now, bought today, not today's
        /// weekday for its kind, "Gone for today" (it can't be priced now, or prices differently from the saved price), or "Last call is &lt;price&gt; DP".
        /// </summary>
        public static string? BuyBlocked(Profile profile, GameCalendar calendar, LastCallOffer offer, LastCallShop shop)
        {
            if (profile == null || calendar == null || offer == null || shop == null) return "No last call today";
            var shown = Shown(calendar);
            if (shown == null || offer.Day != calendar.Day || shown.Kind != offer.Kind || shown.Payload != offer.Payload)
                return calendar.Daytime.Slot(calendar.Daytime.LastCallSlot) is DaySlot late ? $"Last call is a {late.Name} thing" : "No last call today";
            if (shown.Bought || offer.Bought || MarkedToday(calendar)) return "Bought today";
            var line = calendar.Daytime.LastCallKinds.FirstOrDefault(k => k.Kind == offer.Kind);
            if (line != null && line.Days.Count > 0 && !line.Days.Contains(calendar.Weekday)) return "Not today";
            if (offer.Kind == LastTp && LastTpSet(calendar, shop) == null) return "Not today";
            int quote = Quote(offer, profile, shop, calendar);
            // The saved price never changes today: a deal that can't be priced, or prices differently now, is gone for the day.
            if (quote <= 0 || quote != offer.Price || quote != shown.Price) return "Gone for today";
            if (profile.Dp < quote) return $"Last call is {quote.ToString("N0", CultureInfo.InvariantCulture)} DP";
            return null;
        }

        /// <summary>
        /// Buys today's deal at its saved price (refused, nothing paid, when <see cref="BuyBlocked"/>: a stale quote included):
        /// spends once under its kind's sink (8.2), adds the copies or opens the packs, marks it bought. Null when refused.
        /// The caller saves.
        /// </summary>
        public static LastCallPurchase? Buy(Profile profile, GameCalendar calendar, LastCallShop shop) =>
            calendar?.State.LastCall is LastCallOffer offer ? Buy(profile, calendar, shop, offer.Price) : null;

        /// <summary><see cref="Buy(Profile, GameCalendar, LastCallShop)"/> at the price the screen showed: refused when it isn't today's quote.</summary>
        public static LastCallPurchase? Buy(Profile profile, GameCalendar calendar, LastCallShop shop, int shownPrice)
        {
            var offer = calendar?.State.LastCall;
            if (offer == null || profile == null || shop == null || BuyBlocked(profile, calendar!, offer, shop) != null || shownPrice != offer.Price) return null;
            int price = offer.Price;
            var daytime = Rules(shop, calendar);
            // Everything resolved before any DP moves.
            List<PackSet>? sets = null;
            (int year, List<(uint code, Rarity rarity)> copies)? page = null;
            uint card = 0;
            switch (offer.Kind)
            {
                case OneShort:
                    if (!uint.TryParse(offer.Payload, NumberStyles.None, CultureInfo.InvariantCulture, out card)) return null;
                    break;
                case Binder:
                    page = ParseBinder(offer.Payload, shop.Cards);
                    if (page == null) return null;
                    break;
                default:
                    sets = PackSets(offer, shop, daytime);
                    if (sets == null || sets.Count == 0) return null;
                    break;
            }
            if (!profile.Spend(SinkOf(offer.Kind), price)) return null;
            offer.Bought = true;
            var state = calendar!.State;
            if (!state.Bought.TryGetValue(Thing, out var mark) || mark.Day != state.Day) state.Bought[Thing] = mark = new CalendarBought { Day = state.Day };
            mark.Count++;
            // The last Tournament Pack is a pack of today's set like the counter's ("tpack"); the other kinds don't count.
            if (offer.Kind == LastTp && sets != null)
                foreach (var set in sets) TournamentShelf.MarkFresh(state, set);
            var bought = new LastCallPurchase { Offer = offer };
            if (sets != null)
            {
                uint seed = calendar!.Seed(Salt);
                for (int k = 0; k < sets.Count; k++)
                {
                    // Each pack's share of the price, the first taking the rounding: the shares sum to the price.
                    int share = price / sets.Count + (k == 0 ? price % sets.Count : 0);
                    var rng = new Random(unchecked((int)Hash.Mix(seed, PackMix, (uint)k)));
                    bought.Packs.Add(profile.OpenPack(sets[k], rng, share, out var refund));
                    bought.Sets.Add(sets[k]);
                    bought.Refund += refund;
                }
                return bought;
            }
            var items = offer.Kind == OneShort
                ? new List<(uint code, Rarity rarity, int year)> { (card, shop.Printings.Commonest(card, shop.Cards.Get(card)?.Alias ?? 0), shop.ShopYear) }
                : page!.Value.copies.Select(c => (c.code, c.rarity, page.Value.year)).ToList();
            var shares = items.Count == 1 ? new[] { price } : Pricing.Shares(price, items.Select(i => Value(i.code, i.rarity, shop)).ToList());
            int sold = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var (code, rarity, year) = items[i];
                var print = CopyPrints.Shop(code, rarity, year, shop.Printings, shop.Cards);
                var added = profile.Collection.AddPulled(code, rarity, CopySource.Shop, shares[i], print?.SetCode ?? "", print is Printing p ? shop.Printings.DateOf(p) : "");
                if (added.Copy != null) bought.Copies.Add(added.Copy);
                sold += added.Dp;
            }
            // A 4th Raw copy identical to three you own sells on arrival (as a pack's), at most half the price in all.
            bought.Refund = Math.Min(sold, price / 2);
            profile.Earn(Ledger.PackRefund, bought.Refund);
            return bought;
        }

        /// <summary>The row's title: "One short · &lt;card&gt;", "Box end · &lt;set&gt;", "Unmarked bag", "Binder page · &lt;year&gt;", "Last Tournament Pack · &lt;set&gt;".</summary>
        public static string Title(LastCallOffer offer, LastCallShop shop)
        {
            if (offer == null) return "Last call";
            try
            {
                switch (offer.Kind)
                {
                    case OneShort:
                        return uint.TryParse(offer.Payload, NumberStyles.None, CultureInfo.InvariantCulture, out var code) && shop?.Cards?.Get(code) is CardInfo info
                            ? $"One short · {info.Name}" : "One short";
                    case BoxEnd:
                    {
                        var set = shop?.Shelves?.OnSale.FirstOrDefault(s => s.Info.Code == offer.Payload);
                        return set != null ? $"Box end · {set.Info.Name}" : "Box end";
                    }
                    case Bag:
                        return "Unmarked bag";
                    case Binder:
                    {
                        var year = offer.Payload.Split(' ')[0];
                        return year.Length == 4 && year.All(char.IsDigit) ? $"Binder page · {year}" : "Binder page";
                    }
                    case LastTp:
                    {
                        var set = shop?.Tournament?.Sets.FirstOrDefault(s => s.Info.Code == offer.Payload);
                        return set != null ? $"Last Tournament Pack · {set.Info.Name}" : "Last Tournament Pack";
                    }
                    default:
                        return "Last call";
                }
            }
            catch (Exception)
            {
                return "Last call";
            }
        }
    }
}
