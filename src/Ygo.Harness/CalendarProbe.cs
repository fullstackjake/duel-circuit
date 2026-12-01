using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--calendar-probe`: a throwaway probe for JAK-59 Stage 1 (docs/dev/CALENDAR-SPEC-2026-12-01.md 5.2). Loads the card data
/// the game loads (StreamingAssets cards.bin through CardPack, printings.bin through PrintingIndex) and prints every set
/// PrizePacks.IsTournamentSet accepts, its pool under PackCatalog's pool rule (majority name, known cards with Alias 0, by
/// printing rarity), kept or dropped (at least 5 Commons/Short Prints and a card above Common), the layout LayoutOf gives
/// it, and the set and price For(shopYear) would pick for every shop year the campaign can have. Read only.
/// <see cref="PrintShelf"/> is what `--calendar-test --tournament` prints: the engine's own <see cref="TournamentShelf"/>.
/// </summary>
public static class CalendarProbe
{
    private static readonly Rarity[] RareTier = { Rarity.Rare, Rarity.SuperRare, Rarity.RareParallelRare, Rarity.NormalParallelRare };

    public static int Run(string root, string[] args)
    {
        var stream = Path.Combine(root, "unity", "Assets", "StreamingAssets");
        var cards = CardPack.Load(Path.Combine(stream, "cards.bin"));
        var printings = PrintingIndex.Load(Path.Combine(stream, "printings.bin"));
        Console.WriteLine($"Card data: {Path.Combine(stream, "cards.bin")} ({cards.Count} cards, the game's CardPack); printings.bin: {printings.Sets.Count} sets in printings.Sets");

        // PackCatalog's pool rule, copied (Packs.cs:101-124): printings grouped by prefix, the majority name, known cards with Alias 0.
        var byPrefix = new Dictionary<string, List<(uint code, Printing p)>>();
        foreach (var pair in printings.All)
            foreach (var p in pair.Value)
            {
                var prefix = PrintingIndex.SetPrefix(p.SetCode);
                if (!byPrefix.TryGetValue(prefix, out var list)) byPrefix[prefix] = list = new List<(uint, Printing)>();
                list.Add((pair.Key, p));
            }

        var catalog = new PackCatalog(printings, cards);
        var catalogCodes = new HashSet<string>(catalog.Sets.Select(s => s.Info.Code));
        var accepted = printings.Sets.Values.Where(PrizePacks.IsTournamentSet)
            .OrderBy(s => s.Date, StringComparer.Ordinal).ThenBy(s => s.Code, StringComparer.Ordinal).ToList();
        Console.WriteLine($"IsTournamentSet accepts {accepted.Count} sets in printings.Sets.");
        Console.WriteLine();
        Console.WriteLine($"{"code",-6} {"date",-10} {"name",-40} {"pool",4} {"C+SP",4} {"Rare",4} {"foil",4} {"rarity?",7}  {"verdict",-34} layout (base / rare slot / foil rarities)");
        var kept = new List<PackSet>();
        foreach (var info in accepted)
        {
            var set = new PackSet { Info = new SetInfo { Code = info.Code, Name = info.Name, Date = info.Date, CardCount = info.CardCount } };
            string nameNote = "";
            if (byPrefix.TryGetValue(info.Code, out var all) && all.Count > 0)
            {
                var name = all.GroupBy(x => x.p.SetName).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
                if (name != info.Name)
                {
                    var tableKnown = all.Where(x => x.p.SetName == info.Name && cards.Get(x.code) is { Alias: 0 }).Select(x => x.code).Distinct().Count();
                    var names = string.Join("; ", all.GroupBy(x => x.p.SetName).OrderByDescending(g => g.Count()).Select(g => $"\"{g.Key}\" {g.Count()} printings"));
                    nameNote = $" [majority name \"{name}\"; under the table name \"{info.Name}\": {tableKnown} known cards; names: {names}]";
                }
                set.Info.Name = name;
                foreach (var (code, p) in all.Where(x => x.p.SetName == name))
                {
                    var ci = cards.Get(code);
                    if (ci == null || ci.Alias != 0) continue;
                    if (!set.Pool.TryGetValue(p.Rarity, out var list)) set.Pool[p.Rarity] = list = new List<uint>();
                    if (!list.Contains(code)) list.Add(code);
                }
            }
            int Count(params Rarity[] rs) => rs.SelectMany(r => set.Pool.TryGetValue(r, out var l) ? l : new List<uint>()).Distinct().Count();
            int commons = Count(Rarity.Common, Rarity.ShortPrint);
            int rare = Count(RareTier);
            var foilRarities = set.Pool.Keys.Where(r => PackCatalog.FoilWeight(r) is double w && w > 0).OrderBy(r => r).ToList();
            int foil = Count(foilRarities.ToArray());
            bool aboveCommon = set.Pool.Keys.Any(r => r > Rarity.ShortPrint);
            string verdict;
            if (set.CardCount == 0) verdict = "dropped: no card the game knows";
            else if (commons < PackCatalog.CommonFloor) verdict = $"dropped: {commons} Commons/SP (< {PackCatalog.CommonFloor})";
            else if (!aboveCommon) verdict = "dropped: nothing above Common";
            else { verdict = "KEPT"; kept.Add(set); }
            if (catalogCodes.Contains(info.Code)) verdict += " (ALSO IN PackCatalog!)";
            string layout = "";
            if (set.CardCount > 0)
            {
                var lo = PackCatalog.LayoutOf(set);
                bool rareFromCommons = lo.Rare != null && rare == 0;
                layout = $"base {lo.Base.Select(x => x.Code).Distinct().Count()} / "
                    + (lo.Rare == null ? "none" : rareFromCommons ? "Commons (no Rare tier)" : $"{lo.Rare.Select(x => x.Code).Distinct().Count()} cards")
                    + $" / {lo.FoilSlots} slot(s): " + (lo.Foils.Count == 0 ? "none (always the fallback)" : string.Join(",", lo.Foils.Select(f => Rarities.Name(f.rarity))));
            }
            Console.WriteLine($"{info.Code,-6} {info.Date,-10} {Cut(info.Name, 40),-40} {set.CardCount,4} {commons,4} {rare,4} {foil,4} {(PackCatalog.IsRaritySet(set) ? "yes" : "no"),7}  {verdict,-34} {layout}{nameNote}");
            if (set.Pool.Count > 0)
                Console.WriteLine($"{"",18}rarities: {string.Join(", ", set.Pool.OrderBy(p => p.Key).Select(p => $"{Rarities.Name(p.Key)} {p.Value.Count}"))}");
        }
        Console.WriteLine();
        Console.WriteLine($"Kept: {kept.Count} of {accepted.Count}. Rarity sets among kept: {kept.Count(PackCatalog.IsRaritySet)}. "
            + $"Kept with no Rare tier: {kept.Count(s => !RareTier.Any(s.Pool.ContainsKey))}. Kept with no foil (weight > 0): {kept.Count(s => !s.Pool.Keys.Any(r => PackCatalog.FoilWeight(r) is double w && w > 0))}.");
        Console.WriteLine($"Accepted sets also in PackCatalog.Sets: {accepted.Count(a => catalogCodes.Contains(a.Code))}.");

        // Sample openings: what a pack of each kept set gives (seeded), so the layout is seen filled.
        Console.WriteLine();
        Console.WriteLine("Sample: 2,000 packs per kept set (seed 1): cards a pack, share of packs with a Rare-tier card, with a foil (weight > 0 rarity).");
        foreach (var s in kept.OrderBy(s => s.Info.Date, StringComparer.Ordinal))
        {
            var rng = new Random(1);
            int n = 2000, sizeOk = 0, withRare = 0, withFoil = 0;
            for (int i = 0; i < n; i++)
            {
                var pulls = PackCatalog.Open(s, rng);
                if (pulls.Count == PackCatalog.PackSize) sizeOk++;
                if (pulls.Any(p => RareTier.Contains(p.Rarity))) withRare++;
                if (pulls.Any(p => PackCatalog.FoilWeight(p.Rarity) is double w && w > 0)) withFoil++;
            }
            Console.WriteLine($"  {s.Info.Code,-6} {s.Info.Date,-10} 9 cards {100.0 * sizeOk / n,5:F1}%  Rare-tier {100.0 * withRare / n,5:F1}%  foil {100.0 * withFoil / n,5:F1}%");
        }

        // Shop years: Circuits.ShopYear (Profile.cs) = min(NextEra, BandEra + levels since the band opened), BandEra from each
        // unlocked circuit's era: every year from the first era to the last can be a shop year.
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities"));
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var eras = circuits.All.Select(c => c.Era).Distinct().OrderBy(e => e).ToList();
        Console.WriteLine();
        Console.WriteLine($"Circuit eras (campaign/circuits.txt era: lines, Circuits.BandEra/NextEra/ShopYear in Profile.cs): {string.Join(", ", eras)}");
        Console.WriteLine($"Shop years used: {eras.First()}..{eras.Last()} (every year between: ShopYear steps a year a level from the band's era up to the next era).");
        Console.WriteLine("Price rule (spec 5.2): 50 * ceil(1.5 * ShopPrices.BoosterByYear(year) / 50); BoosterByYear is the table ShopPrices.BoosterByYear,");
        Console.WriteLine($"  read as ShopPrices.Booster does: First(b => year <= b.upTo).price. Table: {string.Join(" ", ShopPrices.BoosterByYear.Select(b => $"<={b.upTo}:{b.price}"))}");
        Console.WriteLine();
        Console.WriteLine($"{"year",-5} {"band",-5} {"For(year)",-8} {"set date",-10} {"set name",-40} {"price@shopYear",14} {"price@setYear",13}");
        var keptByDate = kept.OrderBy(s => s.Info.Date, StringComparer.Ordinal).ThenBy(s => s.Info.Code, StringComparer.Ordinal).ToList();
        int none = 0;
        for (int year = eras.First(); year <= eras.Last(); year++)
        {
            var pick = For(keptByDate, year);
            if (pick == null) none++;
            string band = eras.Contains(year) ? "era" : "";
            int setYear = pick != null && int.TryParse(pick.Year, out var y) ? y : year;
            Console.WriteLine($"{year,-5} {band,-5} {pick?.Info.Code ?? "-",-8} {pick?.Info.Date ?? "",-10} {Cut(pick?.Info.Name ?? "(none)", 40),-40} {Price(year),14} {Price(setYear),13}"
                + (pick != null && string.CompareOrdinal(pick.Info.Date.Length >= 7 ? pick.Info.Date.Substring(0, 7) : pick.Info.Date, $"{year}-12") > 0 ? "  (earliest: none dated by then)" : ""));
        }
        Console.WriteLine();
        Console.WriteLine($"Shop years without a set: {none}.");
        return 0;
    }

    /// <summary>
    /// `--calendar-test --tournament` (CALENDAR-SPEC 5.2, 9.4 step 12): every set the engine's <see cref="TournamentShelf"/> keeps (code,
    /// date, name, pool, Commons and Short Prints, price) and the set For(year) gives each shop year in <paramref name="years"/>.
    /// Returns the problems: a year with no set, a kept name with "(POR)".
    /// </summary>
    public static int PrintShelf(TournamentShelf shelf, ICardDataProvider cards, IReadOnlyList<int> years)
    {
        int problems = 0;
        Console.WriteLine($"  Tournament sets kept: {shelf.Sets.Count}");
        Console.WriteLine($"    {"code",-6} {"date",-10} {"name",-44} {"pool",4} {"C+SP",4} {"price",5}");
        foreach (var s in shelf.Sets)
        {
            int commons = new[] { Rarity.Common, Rarity.ShortPrint }.SelectMany(r => s.Pool.TryGetValue(r, out var l) ? l : new List<uint>()).Distinct().Count();
            bool por = s.Info.Name.Contains("(POR)");
            if (por) problems++;
            Console.WriteLine($"    {s.Info.Code,-6} {s.Info.Date,-10} {Cut(s.Info.Name, 44),-44} {s.CardCount,4} {commons,4} {s.Price,5}{(por ? "  (POR) NAME" : "")}");
        }
        Console.WriteLine($"    {"year",-5} {"set",-6} {"date",-10} {"price",5}");
        foreach (var y in years)
        {
            var s = shelf.For(y);
            if (s == null) problems++;
            Console.WriteLine($"    {y,-5} {s?.Info.Code ?? "NONE",-6} {s?.Info.Date ?? "",-10} {s?.Price ?? 0,5}");
        }
        return problems;
    }

    /// <summary>Spec 5.2's For(shopYear): the latest kept set dated at or before {year}-12, else the earliest kept.</summary>
    private static PackSet? For(List<PackSet> keptByDate, int year)
    {
        if (keptByDate.Count == 0) return null;
        var month = $"{year}-12";
        var dated = keptByDate.Where(s => s.Info.Date.Length >= 7 && string.CompareOrdinal(s.Info.Date.Substring(0, 7), month) <= 0).ToList();
        return dated.Count > 0 ? dated[^1] : keptByDate[0];
    }

    private static int Price(int year)
    {
        int booster = ShopPrices.BoosterByYear.First(b => year <= b.upTo).price;
        return 50 * (int)Math.Ceiling(1.5 * booster / 50.0);
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";
}
