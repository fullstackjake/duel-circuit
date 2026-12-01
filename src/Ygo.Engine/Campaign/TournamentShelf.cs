using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Saturday's Tournament Pack (docs/dev/CALENDAR-SPEC-2026-12-01.md 5.2): a <see cref="PackSet"/> for every set in
    /// printings.Sets that <see cref="PrizePacks.IsTournamentSet"/> accepts, named by its own set-table name, its pool by
    /// <see cref="PackCatalog"/>'s rule (cards the game knows with Alias 0, by printing rarity) over its printings whose name
    /// IsTournamentSet accepts (no "(POR)" printings), kept only with at least
    /// <see cref="PackCatalog.CommonFloor"/> Commons or Short Prints (so it opens 7 Commons, 1 Rare-tier, 1 foil) and a card above
    /// Common. These sets never enter <see cref="PackCatalog.Sets"/>. Sold at the counter only on the product's days, its limit a
    /// day, at <see cref="Price"/>, under <see cref="Ledger.TournamentPacks"/>.
    /// </summary>
    public sealed class TournamentShelf
    {
        private readonly List<PackSet> _sets = new List<PackSet>();

        /// <param name="percent">The schedule's tournament-price (percent of a booster of the set's year).</param>
        public TournamentShelf(PrintingIndex printings, ICardDataProvider cards, int percent = 150)
        {
            var byPrefix = new Dictionary<string, List<(uint code, Printing printing)>>();
            foreach (var pair in printings.All)
                foreach (var p in pair.Value)
                {
                    var prefix = PrintingIndex.SetPrefix(p.SetCode);
                    if (!byPrefix.TryGetValue(prefix, out var list)) byPrefix[prefix] = list = new List<(uint, Printing)>();
                    list.Add((pair.Key, p));
                }
            foreach (var table in printings.Sets.Values.Where(PrizePacks.IsTournamentSet))
            {
                if (table.Date.Length < 7 || !byPrefix.TryGetValue(table.Code, out var all) || all.Count == 0) continue;
                // The set's own name, and only printings under a name IsTournamentSet accepts: the majority name of OP07-OP19 is
                // the Portuguese "(POR)" printing's, which would pull those printings in and show that name.
                var set = new PackSet
                {
                    Info = new SetInfo { Code = table.Code, Name = table.Name, Date = table.Date, CardCount = table.CardCount },
                    Sink = Ledger.TournamentPacks,
                };
                var accepted = new Dictionary<string, bool>(StringComparer.Ordinal);
                bool Accepts(string name)
                {
                    if (!accepted.TryGetValue(name, out var ok)) accepted[name] = ok = PrizePacks.IsTournamentSet(new SetInfo { Name = name });
                    return ok;
                }
                foreach (var (code, p) in all.Where(x => Accepts(x.printing.SetName)))
                {
                    var info = cards.Get(code);
                    if (info == null || info.Alias != 0) continue;
                    if (!set.Pool.TryGetValue(p.Rarity, out var list)) set.Pool[p.Rarity] = list = new List<uint>();
                    if (!list.Contains(code)) list.Add(code);
                }
                if (!Keeps(set)) continue;
                set.Price = Price(set, percent);
                _sets.Add(set);
            }
            _sets.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(a.Info.Date, b.Info.Date);
                return c != 0 ? c : string.CompareOrdinal(a.Info.Code, b.Info.Code);
            });
        }

        /// <summary>The keep rule: 5+ Commons or Short Prints (not a rarity set) and a card above Common.</summary>
        public static bool Keeps(PackSet set) =>
            !PackCatalog.IsRaritySet(set) && set.Pool.Any(p => p.Key > Rarity.ShortPrint && p.Value.Count > 0);

        /// <summary>The kept sets, oldest first (then by code).</summary>
        public IReadOnlyList<PackSet> Sets => _sets;

        /// <summary>Today's set: the latest kept set dated by {shopYear}-12, else the earliest; null when none is kept.</summary>
        public PackSet? For(int shopYear)
        {
            if (_sets.Count == 0) return null;
            var by = $"{shopYear:D4}-12";
            var dated = _sets.LastOrDefault(s => string.CompareOrdinal(s.Info.Date.Substring(0, 7), by) <= 0);
            return dated ?? _sets[0];
        }

        /// <summary>50 x ceil(percent/100 x a booster of the set's year / 50): at 150, to 2008 250, to 2013 300, to 2018 450, to 2022 700, later 900.</summary>
        public static int Price(PackSet set, int percent)
        {
            int booster = PackCatalog.DefaultPrice;
            if (ShopPrices.BoosterYearPricing && int.TryParse(set.Year, out var year))
                booster = ShopPrices.BoosterByYear.First(b => year <= b.upTo).price;
            long raw = (long)percent * booster;
            return (int)((raw + 4999) / 5000) * 50;
        }

        private static string Thing(CalendarProduct product) => "product:" + product.Id;

        /// <summary>How many the counter still sells today: the product's limit less today's, 0 on other days or without a calendar.</summary>
        public int Left(GameCalendar? calendar, CalendarProduct product)
        {
            if (calendar == null || calendar.Schedule.IsEmpty || !product.Days.Contains(calendar.Weekday)) return 0;
            int bought = calendar.State.Bought.TryGetValue(Thing(product), out var b) && b.Day == calendar.State.Day ? b.Count : 0;
            return Math.Max(0, product.Limit - bought);
        }

        /// <summary>
        /// Buys one pack: one left today and the DP for <paramref name="set"/>.Price, spent under <see cref="Ledger.TournamentPacks"/>,
        /// counted ("calendarbought &lt;day&gt; &lt;n&gt; product:&lt;id&gt;"). The caller opens it with OpenPack(set, rng, set.Price, ...) and saves.
        /// </summary>
        public bool Buy(Profile profile, GameCalendar calendar, CalendarProduct product, PackSet set)
        {
            if (Left(calendar, product) <= 0) return false;
            if (!profile.Spend(Ledger.TournamentPacks, set.Price)) return false;
            var state = calendar.State;
            var thing = Thing(product);
            if (!state.Bought.TryGetValue(thing, out var b) || b.Day != state.Day) state.Bought[thing] = b = new CalendarBought { Day = state.Day };
            b.Count++;
            return true;
        }
    }
}
