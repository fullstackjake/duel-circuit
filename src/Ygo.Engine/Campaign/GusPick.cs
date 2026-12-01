using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Gus's Pick (docs/dev/CALENDAR-SPEC-2026-12-01.md 4.4 and 5.1): one set already on sale, chosen at the day's start and saved
    /// ("calendarpick"); its single packs cost <see cref="CalendarSchedule.PickOff"/>% less for the first
    /// <see cref="CalendarSchedule.PickPacks"/> a day. <see cref="PackSet.Price"/> is never written: the discount lives in
    /// <see cref="Quote"/> only. Imports and locked rows are never the Pick.
    /// </summary>
    public static class GusPick
    {
        public const string Thing = "pick";

        private static bool Real(PackSet s) => !SelectionPacks.IsHousePack(s) && !ImportShelf.IsImport(s);
        private static int YearOf(PackSet s) => int.TryParse(s.Year, out var y) ? y : 0;

        /// <summary>A pick rule's candidates on these shelves (4.4's table).</summary>
        public static List<PackSet> Candidates(string rule, ShopShelves shelves)
        {
            var real = shelves.OnSale.Where(Real).ToList();
            switch (rule)
            {
                case "newest":
                {
                    int newest = real.Select(YearOf).DefaultIfEmpty(0).Max();
                    return real.Where(s => YearOf(s) == newest).ToList();
                }
                case "back":
                {
                    var years = real.Select(YearOf).OrderBy(y => y).ToList();
                    if (years.Count == 0) return new List<PackSet>();
                    int median = years[(years.Count - 1) / 2];
                    return real.Where(s => YearOf(s) <= median).ToList();
                }
                case "rarity": return real.Where(PackCatalog.IsRaritySet).ToList();
                case "house": return shelves.OnSale.Where(SelectionPacks.IsHousePack).ToList();
                case "circuit": return shelves.Featured.Where(r => !r.Locked && r.Set != null && shelves.OnSale.Contains(r.Set)).Select(r => r.Set!).ToList();
                default: return real.Where(s => !PackCatalog.IsRaritySet(s)).ToList();
            }
        }

        /// <summary>
        /// Chooses today's Pick (4.4) and writes it ("calendarpick &lt;Day&gt; &lt;code or -&gt;"): the day's rule minus this week's
        /// earlier Picks, else "any" minus them, else "any"; sorted by set code (ordinal), indexed by Seed(PickSalt). Returns the
        /// code, or "-".
        /// </summary>
        public static string Choose(GameCalendar calendar, ShopShelves shelves)
        {
            var state = calendar.State;
            int week = calendar.Week;
            var earlier = new HashSet<string>(state.Picks.Where(p => p.Key != state.Day && state.WeekOf(p.Key) == week).Select(p => p.Value), StringComparer.Ordinal);
            var list = Candidates(calendar.Today.PickRule, shelves).Where(s => !earlier.Contains(s.Info.Code)).ToList();
            if (list.Count == 0) list = Candidates("any", shelves).Where(s => !earlier.Contains(s.Info.Code)).ToList();
            if (list.Count == 0) list = Candidates("any", shelves);
            list = list.GroupBy(s => s.Info.Code, StringComparer.Ordinal).Select(g => g.First()).OrderBy(s => s.Info.Code, StringComparer.Ordinal).ToList();
            var code = list.Count == 0 ? "-" : list[(int)(calendar.Seed(GameCalendar.PickSalt) % (uint)list.Count)].Info.Code;
            state.Picks[state.Day] = code;
            return code;
        }

        /// <summary>Chooses today's Pick when today has none saved (at load, at the start); true when it wrote one.</summary>
        public static bool EnsureToday(GameCalendar calendar, Func<ShopShelves?> shelves)
        {
            if (calendar.Schedule.IsEmpty || calendar.State.Picks.ContainsKey(calendar.State.Day)) return false;
            var built = shelves();
            if (built == null) return false;
            Choose(calendar, built);
            return true;
        }

        /// <summary>Today's Pick as shown: the saved code's set when it is on sale here and not an import; else null (no Pick row).</summary>
        public static PackSet? Today(GameCalendar? calendar, ShopShelves shelves)
        {
            if (calendar == null || calendar.Schedule.IsEmpty) return null;
            if (!calendar.State.Picks.TryGetValue(calendar.State.Day, out var code) || code == "-") return null;
            return shelves.OnSale.FirstOrDefault(s => s.Info.Code == code && !ImportShelf.IsImport(s));
        }

        private static bool IsPick(PackSet set, PackSet? pick) => pick != null && (ReferenceEquals(set, pick) || set.Info.Code == pick.Info.Code);

        /// <summary>Gus's packs bought today.</summary>
        public static int BoughtToday(GameCalendar? calendar) =>
            calendar != null && calendar.State.Bought.TryGetValue(Thing, out var b) && b.Day == calendar.State.Day ? b.Count : 0;

        /// <summary>Gus's-price packs left today (0 without a calendar).</summary>
        public static int LeftToday(GameCalendar? calendar) =>
            calendar == null || calendar.Schedule.IsEmpty ? 0 : Math.Max(0, calendar.Schedule.PickPacks - BoughtToday(calendar));

        /// <summary>The prices of the next <paramref name="n"/> single packs of <paramref name="set"/> today (5.1's Quote, k = 0..n-1).</summary>
        public static IReadOnlyList<int> Quote(GameCalendar? calendar, PackSet set, PackSet? pick, int n)
        {
            var prices = new int[Math.Max(0, n)];
            int full = set.Price;
            bool discount = calendar != null && !calendar.Schedule.IsEmpty && IsPick(set, pick);
            int bought = BoughtToday(calendar);
            int cheap = discount ? Pricing.Round5(full * (100 - calendar!.Schedule.PickOff) / 100.0) : full;
            for (int k = 0; k < prices.Length; k++)
                prices[k] = discount && bought + k < calendar!.Schedule.PickPacks ? cheap : full;
            return prices;
        }

        /// <summary>
        /// Pays for single packs at <paramref name="prices"/> (which must be today's <see cref="Quote"/>): one check of the sum,
        /// then Gus's-price packs under <see cref="Ledger.PickPacks"/> and the rest under the set's sink, and counts the Pick
        /// packs ("calendarbought &lt;day&gt; &lt;n&gt; pick"). False (nothing paid) when the quote moved or you can't afford it.
        /// The caller opens each pack at its own price and saves.
        /// </summary>
        public static bool Buy(Profile profile, GameCalendar? calendar, PackSet set, PackSet? pick, IReadOnlyList<int> prices)
        {
            if (prices.Count == 0) return false;
            var quote = Quote(calendar, set, pick, prices.Count);
            if (!quote.SequenceEqual(prices)) return false;
            int sum = prices.Sum();
            if (profile.Dp < sum) return false;
            bool discount = calendar != null && !calendar.Schedule.IsEmpty && IsPick(set, pick);
            int bought = BoughtToday(calendar), pickCount = 0, pickSum = 0;
            for (int k = 0; k < prices.Count; k++)
                if (discount && bought + k < calendar!.Schedule.PickPacks) { pickCount++; pickSum += prices[k]; }
            if (!profile.Spend(Ledger.PickPacks, pickSum)) return false;
            if (!profile.Spend(set.Sink, sum - pickSum)) return false;
            if (pickCount > 0)
            {
                var state = calendar!.State;
                if (!state.Bought.TryGetValue(Thing, out var b) || b.Day != state.Day) state.Bought[Thing] = b = new CalendarBought { Day = state.Day };
                b.Count += pickCount;
            }
            return true;
        }

        /// <summary>The day's reason with {year} {set} {circuit} filled.</summary>
        public static string Reason(CalendarDay day, PackSet set, string circuit) =>
            day.PickReason.Replace("{year}", set.Year).Replace("{set}", set.Info.Name).Replace("{circuit}", circuit);
    }
}
