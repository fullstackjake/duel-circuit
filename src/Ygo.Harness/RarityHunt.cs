using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// JAK-157: the rarity hunter for `--campaign-sim` (docs/dev/ECONOMY-TARGETS-2026-12-23.md section 5). Off by default, so
/// old runs stay comparable. `YGO_SIM_HUNT=&lt;n&gt;` gives the pilot n favourite cards from its starting main deck (the cards
/// whose top printing is worth most; `YGO_SIM_HUNT_CARDS=code,code` names them instead). A share of every DP it earns
/// (`YGO_SIM_HUNT_SHARE`, 0.25) goes into a hunt fund that the shop leaves alone, and the fund chases each favourite's top
/// printing through the game's own code, breadth first:
/// 1. **order**: a Raw Near Mint copy at the top rarity (<see cref="UsedMarket.Order"/>);
/// 2. **slab 9**: grade it at the desk (<see cref="GradingDesk.Submit"/>, standard, cracked and sent again until a 9);
/// 3. **Gem Mint 10**: pull the top rarity from the booster with the best odds a DP until a copy reads Mint (true 9 or 10),
///    then grade it until it slabs a 10. The used market is watched every refresh for a cheaper way in.
/// Every DP moves through <see cref="Profile.Spend"/>/<see cref="Profile.Earn"/> inside those calls; the hunter keeps its own
/// tally (net of refunds) per card and goal. `YGO_SIM_HUNT_STUDY=&lt;trials&gt;` prices the same goals on fresh profiles instead
/// (no duels) and prints the used market's odds and the cost of cracking and regrading.
/// </summary>
internal sealed class RarityHunter
{
    public enum Goal { Order, Slab9, Gem10, Done }

    /// <summary>One favourite card and how far its hunt has got.</summary>
    private sealed class Hunt
    {
        public uint Code;
        public string Name = "";
        public Rarity Top;
        public Goal Goal = Goal.Order;
        /// <summary>DP spent net of refunds, by the goal it was spent on.</summary>
        public readonly Dictionary<Goal, int> Dp = new();
        /// <summary>The campaign duel each goal was reached at.</summary>
        public readonly Dictionary<Goal, int> ReachedAt = new();
        public int Packs, Submissions, UsedBought, Orders;
        /// <summary>Copies that read Mint (true 9 or 10) when they went in: the only ones worth grading for a 10.</summary>
        public readonly HashSet<int> MintIds = new();
        /// <summary>Why the Gem Mint 10 can't be chased by pulling ("": it can).</summary>
        public string NoPull = "";
    }

    public static readonly int Favourites = int.TryParse(Environment.GetEnvironmentVariable("YGO_SIM_HUNT"), out var n) ? Math.Max(0, n) : 0;
    public static readonly double Share = double.TryParse(Environment.GetEnvironmentVariable("YGO_SIM_HUNT_SHARE"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var s) ? Math.Clamp(s, 0, 1) : 0.25;
    /// <summary>The last goal the hunter chases (YGO_SIM_HUNT_GOAL=order|slab9|gem10; default gem10).</summary>
    public static readonly Goal LastGoal = Environment.GetEnvironmentVariable("YGO_SIM_HUNT_GOAL") switch
    {
        "order" => Goal.Order,
        "slab9" => Goal.Slab9,
        _ => Goal.Gem10,
    };
    public static readonly int StudyTrials = int.TryParse(Environment.GetEnvironmentVariable("YGO_SIM_HUNT_STUDY"), out var t) ? Math.Max(0, t) : 0;
    /// <summary>Regrades a copy gets before the hunter stops sending it (a true 9 needs about 10 for a 10).</summary>
    private const int MaxSubmissions = 80;
    /// <summary>The study's packs a trial before it gives up on a Mint-word pull.</summary>
    private const int PackCap = 300_000;
    /// <summary>The study's DP a fresh profile starts with (enough for the pack cap at 1,500 DP a pack, after refunds).</summary>
    private const int Funding = 1_500_000_000;
    /// <summary>The bands' DP an hour (ECONOMY-TARGETS section 1): average floor, average ceiling, end-game ceiling.</summary>
    public static readonly int[] Bands = { 2000, 5000, 10000 };
    /// <summary>Section 5's bases, written down independently of the engine so a broken price shows: Starlight, Ghost, QCSR, other premium, Secret.</summary>
    private static int SpecBasis(Rarity r) => r switch
    {
        Rarity.StarlightRare => 2500,
        Rarity.GhostRare or Rarity.GhostGoldRare => 1500,
        Rarity.QuarterCenturySecretRare => 900,
        Rarity.SecretRare => 400,
        > Rarity.SecretRare => 600,
        _ => 0,
    };

    private readonly ICardDataProvider _cards;
    private readonly PrintingIndex _printings;
    private readonly PackCatalog _catalog;
    private readonly IReadOnlyList<uint> _pool;
    private readonly List<Hunt> _hunts = new();
    private int _fund, _earnedSeen, _marketEpoch = -1;
    private int _bandSpent, _bandCredited;
    /// <summary>Favourite listings at the top rarity the market showed (random slots and wish slots alike), and the refreshes looked at.</summary>
    private int _sightings, _refreshes;
    private readonly List<string> _log = new();
    /// <summary>The hunt's own packs, so they draw nothing from the shop's random stream (the reserve still changes what the shop buys).</summary>
    private readonly Random _rng;

    private RarityHunter(ICardDataProvider cards, PrintingIndex printings, PackCatalog catalog, IReadOnlyList<uint> pool, int seed)
    {
        _cards = cards;
        _printings = printings;
        _catalog = catalog;
        _pool = pool;
        _rng = new Random(seed * 31337 + 157);
    }

    /// <summary>The hunter <c>YGO_SIM_HUNT</c> asks for, its favourites from <paramref name="mainDeck"/>; null when it's off (the default).</summary>
    public static RarityHunter? FromEnvironment(ICardDataProvider cards, PrintingIndex printings, PackCatalog catalog, IReadOnlyList<uint> marketPool, Deck mainDeck, Profile profile, int seed)
    {
        if (Favourites == 0 && StudyTrials == 0) return null;
        var hunter = new RarityHunter(cards, printings, catalog, marketPool, seed);
        foreach (var code in PickFavourites(mainDeck, Math.Max(1, Favourites), cards, printings))
            hunter._hunts.Add(new Hunt { Code = code, Name = cards.Get(code)?.Name ?? code.ToString(), Top = TopRarity(code, printings, cards) });
        hunter._earnedSeen = Income(profile);
        Console.WriteLine($"Rarity hunter (JAK-157): {(StudyTrials > 0 ? $"study, {StudyTrials} trials a goal" : $"{Share:P0} of every DP earned goes to the hunt, up to {Name(LastGoal)}")}; favourites "
                          + string.Join(", ", hunter._hunts.Select(h => $"{h.Name} ({h.Code}) at {h.Top}, order {UsedMarket.OrderPrice(h.Code, h.Top, printings, cards):N0} DP")));
        return hunter;
    }

    /// <summary>
    /// The favourites: <c>YGO_SIM_HUNT_CARDS</c> if set, else the main deck's cards (base codes) that can be ordered at a rarer
    /// printing, the most valuable top printing first (section 5's table, then the engine's price), then the most copies in the deck, then the code.
    /// </summary>
    public static List<uint> PickFavourites(Deck main, int count, ICardDataProvider cards, PrintingIndex printings)
    {
        if (Environment.GetEnvironmentVariable("YGO_SIM_HUNT_CARDS") is { Length: > 0 } named)
            return named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => Banlist.BaseCode(uint.Parse(x), cards)).Where(c => UsedMarket.Orderable(c, printings, cards).Count > 0).Distinct().ToList();
        return main.Main.Select(c => Banlist.BaseCode(c, cards)).GroupBy(c => c)
            .Where(g => UsedMarket.Orderable(g.Key, printings, cards).Count > 0)
            .OrderByDescending(g => SpecBasis(TopRarity(g.Key, printings, cards))).ThenByDescending(g => Pricing.Unit(TopRarity(g.Key, printings, cards)))
            .ThenByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => g.Key).Take(count).ToList();
    }

    /// <summary>
    /// A card's top printing: the rarity it can be ordered at that section 5 ranks highest, then the engine's price, then the
    /// rarer enum. Ranked by the spec's own table first, so a broken engine price shows as OFF SPEC instead of moving the target.
    /// </summary>
    public static Rarity TopRarity(uint code, PrintingIndex printings, ICardDataProvider cards) =>
        UsedMarket.Orderable(code, printings, cards).OrderBy(SpecBasis).ThenBy(Pricing.Unit).ThenBy(r => r).Last();

    /// <summary>DP the shop must leave alone: the hunt fund (never more than the DP on hand).</summary>
    public int Reserve(Profile profile) => Math.Max(0, Math.Min(_fund, profile.Dp));

    private static int Cost(Profile p) => p.DpSpent.Values.Sum() - p.DpEarned.Values.Sum();

    /// <summary>DP earned by playing (wins, losses, prizes, levels...): every source but refunds and sales, which only hand back DP spent.</summary>
    private static int Income(Profile p) => p.DpEarned.Where(e => !e.Key.StartsWith("refund", StringComparison.Ordinal) && e.Key != Ledger.Sell).Sum(e => e.Value);

    /// <summary>Runs one hunt action and books its net DP (spent less refunds) to the card's current goal and the fund.</summary>
    private T Book<T>(Profile profile, Hunt hunt, Func<T> action)
    {
        int before = Cost(profile);
        var result = action();
        int net = Cost(profile) - before;
        hunt.Dp[hunt.Goal] = hunt.Dp.GetValueOrDefault(hunt.Goal) + net;
        _fund -= net;
        _bandSpent += net;
        return result;
    }

    private IEnumerable<CardCopy> TopCopies(Profile profile, Hunt hunt) =>
        profile.Collection.CopiesOf(hunt.Code).Where(c => c.Rarity == hunt.Top && !c.IsKeepsake);

    /// <summary>
    /// After a campaign duel and its rewards, before the shop: credit the fund with its share of what was earned since the
    /// last call (the hunt's own refunds aside), collect graded copies, look at the used market on a new refresh, then spend
    /// the fund on the cheapest goal still open.
    /// </summary>
    public void AfterDuel(Profile profile, int shopYear, Func<uint, int> neededByDecks, int duel)
    {
        int earned = Income(profile);
        // Nothing left to chase (every card done, or past YGO_SIM_HUNT_GOAL): the fund goes back to the shop.
        bool chasing = _hunts.Any(h => h.Goal != Goal.Done && h.Goal <= LastGoal);
        if (!chasing) _fund = 0;
        int credit = chasing ? (int)Math.Round(Math.Max(0, earned - _earnedSeen) * Share) : 0;
        _fund = Math.Min(profile.Dp, _fund + credit);
        _bandCredited += credit;
        foreach (var hunt in _hunts)
            foreach (var copy in TopCopies(profile, hunt).Where(c => GradingDesk.IsReady(profile, c)).ToList())
            {
                int slab = GradingDesk.Collect(profile, copy);
                _log.Add($"    hunt: {hunt.Name} {hunt.Top} back from the desk at slab {slab} (try {copy.Submissions}){(hunt.MintIds.Contains(copy.Id) ? " [Mint-word copy]" : "")}");
            }
        Advance(profile, duel);
        Market(profile, shopYear, duel);
        Spend(profile, shopYear, neededByDecks, duel);
        Advance(profile, duel);
        _fund = Math.Max(0, Math.Min(_fund, profile.Dp));
        _earnedSeen = Income(profile);
        foreach (var line in _log) Console.WriteLine(line);
        _log.Clear();
    }

    /// <summary>Moves each card past the goals its copies already meet.</summary>
    private void Advance(Profile profile, int duel)
    {
        foreach (var hunt in _hunts)
            while (hunt.Goal != Goal.Done && Met(profile, hunt, hunt.Goal))
            {
                hunt.ReachedAt[hunt.Goal] = duel;
                var by = TopCopies(profile, hunt).Where(c => hunt.Goal == Goal.Order || c.IsSlab).OrderByDescending(c => c.Slab).First();
                _log.Add($"    hunt: {hunt.Name} {hunt.Top}: {Name(hunt.Goal)} reached at duel {duel} ({hunt.Dp.GetValueOrDefault(hunt.Goal):N0} DP on it; the copy came {by.Source})");
                hunt.Goal++;
            }
    }

    private bool Met(Profile profile, Hunt hunt, Goal goal) => goal switch
    {
        Goal.Order => TopCopies(profile, hunt).Any(),
        Goal.Slab9 => TopCopies(profile, hunt).Any(c => c.IsSlab && c.Slab >= 9),
        Goal.Gem10 => TopCopies(profile, hunt).Any(c => c.IsSlab && c.Slab >= 10),
        _ => true,
    };

    public static string Name(Goal goal) => goal switch { Goal.Order => "own one (order, or a pull, gift or used copy)", Goal.Slab9 => "slab 9", Goal.Gem10 => "Gem Mint 10", _ => "done" };

    /// <summary>
    /// Every duel (a listing it couldn't afford may be affordable before the refresh): buy any favourite listing at its top
    /// rarity that meets a goal the card hasn't met yet, up to <see cref="LastGoal"/>, more cheaply than the hunt's own
    /// route: a slab 9 or 10 outright; a Raw Mint copy (true 9 or 10) to grade; at the order goal, any copy dearer than none
    /// but cheaper than the order.
    /// </summary>
    private void Market(Profile profile, int shopYear, int duel)
    {
        if (_pool.Count == 0 || !_hunts.Any(h => h.Goal != Goal.Done && h.Goal <= LastGoal)) return;
        int epoch = UsedMarket.Epoch(profile);
        bool fresh = epoch != _marketEpoch;
        if (fresh) { _marketEpoch = epoch; _refreshes++; }
        var listings = UsedMarket.Listings(profile, _pool, shopYear, _printings, _cards);
        foreach (var hunt in _hunts.Where(h => h.Goal != Goal.Done && h.Goal <= LastGoal))
            foreach (var l in listings.Where(l => l.Copy.Code == hunt.Code && l.Copy.Rarity == hunt.Top && !l.Sold))
            {
                if (fresh) _sightings++;
                var c = l.Copy;
                bool useful = (c.IsSlab && c.Slab >= 10 && LastGoal >= Goal.Gem10)
                              || (c.IsSlab && c.Slab == 9 && hunt.Goal <= Goal.Slab9 && LastGoal >= Goal.Slab9)
                              || (!c.IsSlab && c.Shown >= 9 && LastGoal >= Goal.Slab9)
                              || (hunt.Goal == Goal.Order && l.Price < UsedMarket.OrderPrice(hunt.Code, hunt.Top, _printings, _cards));
                string what = c.IsSlab ? $"slab {c.Slab}" : $"Raw {Grades.Word(c.Shown)}";
                if (!useful || _fund < l.Price || UsedMarket.Blocked(profile, l) != null)
                {
                    if (fresh) _log.Add($"    hunt: the used market lists {hunt.Name} {hunt.Top} {what} at {l.Price:N0} DP{(l.Wanted ? " (wish slot)" : "")}: {(useful ? "can't afford it yet" : "not needed")}");
                    continue;
                }
                int ids = profile.Collection.NextId;
                if (Book(profile, hunt, () => UsedMarket.Buy(profile, l)) < 0) continue;
                hunt.UsedBought++;
                var mine = profile.Collection.CopiesOf(hunt.Code).FirstOrDefault(c => c.Id >= ids);
                if (mine != null && !mine.IsSlab && mine.Shown >= 9) hunt.MintIds.Add(mine.Id);
                _log.Add($"    hunt: bought {hunt.Name} {hunt.Top} {what} on the used market for {l.Price:N0} DP{(l.Wanted ? " (wish slot)" : "")}");
            }
        Advance(profile, duel);
    }

    /// <summary>Spends the fund, breadth first: every card's order before any slab, every slab 9 before any pull for a 10.</summary>
    private void Spend(Profile profile, int shopYear, Func<uint, int> neededByDecks, int duel)
    {
        for (int guard = 0; guard < 10000; guard++)
        {
            var open = _hunts.Where(h => h.Goal != Goal.Done && h.Goal <= LastGoal).ToList();
            if (open.Count == 0) return;
            var tier = open.Min(h => h.Goal);
            bool acted = false;
            foreach (var hunt in open.Where(h => h.Goal == tier))
            {
                if (Step(profile, hunt, shopYear, neededByDecks)) { acted = true; break; }
            }
            Advance(profile, duel);
            if (!acted) return;
        }
    }

    /// <summary>One step toward a card's goal if the fund covers it; false when nothing can be done now.</summary>
    private bool Step(Profile profile, Hunt hunt, int shopYear, Func<uint, int> neededByDecks)
    {
        var mine = TopCopies(profile, hunt).ToList();
        if (mine.Any(c => c.AtDesk)) return false; // waiting on the desk
        switch (hunt.Goal)
        {
            case Goal.Order:
            {
                int price = UsedMarket.OrderPrice(hunt.Code, hunt.Top, _printings, _cards);
                if (_fund < price || UsedMarket.OrderBlocked(profile, hunt.Code, hunt.Top, shopYear, _printings, _cards) != null) return false;
                var copy = Book(profile, hunt, () => UsedMarket.Order(profile, hunt.Code, hunt.Top, shopYear, _printings, _cards));
                if (copy == null) return false;
                hunt.Orders++;
                _log.Add($"    hunt: ordered {hunt.Name} {hunt.Top} Raw {Grades.Word(copy.Shown)} for {price:N0} DP (fund {_fund:N0} left)");
                return true;
            }
            case Goal.Slab9:
            {
                // What the player can see: a Raw copy's word (Mint = 9-10, Near Mint = 7-8) or its slab. Only copies known to
                // reach a 9 are sent: a Mint-word copy (true 9 or 10), or one the shop sold (always Near Mint 8; a +1 comes 10%
                // of the time). A pulled or used Near Mint copy may be a true 7, which never slabs above 8, so it isn't graded.
                foreach (var c in mine.Where(c => !c.IsSlab && c.Shown >= 9)) hunt.MintIds.Add(c.Id);
                var copy = mine.Where(c => c.Submissions < MaxSubmissions && (hunt.MintIds.Contains(c.Id) || c.Source == CopySource.Shop))
                    .OrderByDescending(c => hunt.MintIds.Contains(c.Id)).ThenByDescending(c => c.IsSlab ? c.Slab : 0).ThenBy(c => c.Id).FirstOrDefault();
                if (copy != null) return Submit(profile, hunt, copy, neededByDecks);
                // Nothing worth grading (a worn pull or a gift met the order goal): order one now.
                int price = UsedMarket.OrderPrice(hunt.Code, hunt.Top, _printings, _cards);
                if (_fund < price || UsedMarket.OrderBlocked(profile, hunt.Code, hunt.Top, shopYear, _printings, _cards) != null) return false;
                if (Book(profile, hunt, () => UsedMarket.Order(profile, hunt.Code, hunt.Top, shopYear, _printings, _cards)) == null) return false;
                hunt.Orders++;
                _log.Add($"    hunt: ordered {hunt.Name} {hunt.Top} Raw Near Mint for {price:N0} DP to grade (fund {_fund:N0} left)");
                return true;
            }
            case Goal.Gem10:
            {
                // A Mint-word copy (true 9 or 10, whoever pulled it) is graded until it slabs a 10; without one, pull for one.
                foreach (var c in mine.Where(c => !c.IsSlab && c.Shown >= 9)) hunt.MintIds.Add(c.Id);
                var copy = mine.Where(c => hunt.MintIds.Contains(c.Id) && c.Submissions < MaxSubmissions)
                    .OrderByDescending(c => c.IsSlab ? c.Slab : 0).ThenBy(c => c.Id).FirstOrDefault();
                if (copy != null) return Submit(profile, hunt, copy, neededByDecks);
                return Pull(profile, hunt, shopYear);
            }
        }
        return false;
    }

    private bool Submit(Profile profile, Hunt hunt, CardCopy copy, Func<uint, int> neededByDecks)
    {
        // Standard (3 duels away) unless a saved deck needs the copy meanwhile: then express, at twice the fee.
        bool express = GradingDesk.Blocked(profile, copy, false, neededByDecks) != null;
        int fee = GradingDesk.FeeFor(profile.Collection, copy, express);
        if (_fund < fee || GradingDesk.Blocked(profile, copy, express, neededByDecks) != null) return false;
        string was = copy.IsSlab ? $"slab {copy.Slab}" : $"Raw {Grades.Word(copy.Shown)}";
        int slab = Book(profile, hunt, () => GradingDesk.Submit(profile, copy, express, neededByDecks));
        hunt.Submissions++;
        _log.Add($"    hunt: sent {hunt.Name} {hunt.Top} ({was}) to the Grading Desk {(express ? "express" : "standard")} for {fee:N0} DP{(express ? $": slab {slab}" : "")}");
        return true;
    }

    /// <summary>The booster that gives the card at its top rarity for the least DP (price over per-pack odds), by the shop's year.</summary>
    public static (PackSet set, double perPack)? BestSet(PackCatalog catalog, uint code, Rarity top, int shopYear)
    {
        var best = catalog.Sets.Where(s => s.Info.Date.Length >= 4 && int.Parse(s.Info.Date.Substring(0, 4)) <= shopYear
                                           && s.Pool.TryGetValue(top, out var cards) && cards.Contains(code))
            .Select(s => (set: s, perPack: PackOdds.ForCard(s, code).Where(o => o.Rarity == top).Sum(o => o.PerPack)))
            .Where(x => x.perPack > 0).OrderBy(x => x.set.Price / x.perPack).ThenBy(x => x.set.Info.Code).ToList();
        return best.Count == 0 ? null : best[0];
    }

    /// <summary>Opens packs of the best set while the fund lasts, until a pull at the top rarity reads Mint.</summary>
    private bool Pull(Profile profile, Hunt hunt, int shopYear)
    {
        if (BestSet(_catalog, hunt.Code, hunt.Top, shopYear) is not { } best)
        {
            if (hunt.NoPull.Length == 0) _log.Add($"    hunt: {hunt.Name} {hunt.Top} isn't in any booster the shop sells by {shopYear}: the used market only");
            hunt.NoPull = $"not in a booster by {shopYear}";
            return false;
        }
        hunt.NoPull = "";
        var set = best.set;
        int packs = 0, hits = 0;
        bool mint = false;
        while (_fund >= set.Price && !mint)
        {
            var opened = Book(profile, hunt, () => profile.Spend(set.Sink, set.Price) ? profile.OpenPack(set, _rng, out _) : null);
            if (opened == null) break;
            packs++;
            hunt.Packs++;
            foreach (var (pull, _, added) in opened)
                if (pull.Code == hunt.Code && pull.Rarity == hunt.Top)
                {
                    hits++;
                    if (added.Copy is { IsSlab: false } copy && copy.Shown >= 9) { hunt.MintIds.Add(copy.Id); mint = true; }
                }
        }
        if (packs > 0)
            _log.Add($"    hunt: {packs} {set.Info.Code} pack{(packs == 1 ? "" : "s")} for {hunt.Name} {hunt.Top} (1 in {1 / best.perPack:N0} at {set.Price} DP): "
                     + $"{hits} pulled{(mint ? ", one reads Mint" : "")} (fund {_fund:N0} left)");
        return packs > 0 && mint;
    }

    /// <summary>The band's line under its ledger.</summary>
    public void PrintBand(string band, Profile profile)
    {
        Console.WriteLine($"    rarity hunt ({band}): {_bandCredited:N0} DP into the fund, {_bandSpent:N0} spent net; fund {Reserve(profile):N0}; "
                          + string.Join("; ", _hunts.Select(h => $"{h.Name} {h.Top} at {Name(h.Goal)}")));
        _bandCredited = _bandSpent = 0;
    }

    /// <summary>The run's hunt: what each favourite reached, the DP each goal took, and the bank left.</summary>
    public void PrintSummary(Profile profile)
    {
        Console.WriteLine($"Rarity hunt: fund {Reserve(profile):N0} DP unspent of {profile.Dp:N0} DP banked; the used market showed a favourite at its top rarity {_sightings} times in {_refreshes} refreshes");
        foreach (var h in _hunts)
        {
            // Each goal's DP counts everything spent on the card up to it (the order is in the slab 9's), in hours at the bands.
            int sum = 0;
            string Goals() => string.Join(", ", new[] { Goal.Order, Goal.Slab9, Goal.Gem10 }.Where(g => h.Dp.ContainsKey(g) || h.ReachedAt.ContainsKey(g))
                .Select(g => { sum += h.Dp.GetValueOrDefault(g); return $"{(g == Goal.Order ? "own one" : Name(g))} {sum:N0} DP so far = {Hours(sum)} h"
                                                                      + (h.ReachedAt.TryGetValue(g, out var d) ? $" (reached at duel {d})" : " (not reached)"); }));
            var best = TopCopies(profile, h).OrderByDescending(c => c.IsSlab ? c.Slab : 0).ThenByDescending(c => c.Shown).FirstOrDefault();
            Console.WriteLine($"  {h.Name} {h.Top}: at {Name(h.Goal)}; {Goals()}; {h.Orders} orders, {h.Submissions} gradings, {h.Packs} packs, {h.UsedBought} used; "
                              + $"best copy {(best == null ? "none" : best.IsSlab ? $"slab {best.Slab}" : $"Raw {Grades.Word(best.Shown)}")}{(h.NoPull.Length > 0 ? $"; {h.NoPull}" : "")}");
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The study (YGO_SIM_HUNT_STUDY=<trials>): each goal priced on fresh profiles with the game's code, no duels.

    private static string Hours(double dp) => string.Join(" / ", Bands.Select(b => $"{dp / b:0.0}"));

    private static string Stats(IReadOnlyList<int> xs)
    {
        if (xs.Count == 0) return "no trials";
        var sorted = xs.OrderBy(x => x).ToList();
        int P(double q) => sorted[Math.Min(sorted.Count - 1, (int)Math.Floor(q * sorted.Count))];
        return $"mean {xs.Average():N0}, median {P(0.5):N0}, p10 {P(0.1):N0}, p90 {P(0.9):N0}";
    }

    /// <summary>Prices every favourite's goals, and the market's and the desk's unknowns; returns 0.</summary>
    public int Study(Deck starter, int seed)
    {
        int trials = Math.Max(1, StudyTrials);
        Profile Fresh(int trial)
        {
            var p = Profile.New(starter, _cards, _printings);
            p.Collection.Salt = unchecked((uint)(seed * 7919 + trial) * 2654435761u + 17);
            p.Earn(Ledger.Debug, Funding);
            return p;
        }
        int Net(Profile p) => Cost(p) + Funding;
        void Wait(Profile p, int duels) { for (int d = 0; d < duels; d++) p.NoteResult("hunt-study", 0); }
        int GradeUntil(Profile p, CardCopy copy, int target, out int tries)
        {
            tries = 0;
            while ((!copy.IsSlab || copy.Slab < target) && tries < MaxSubmissions)
            {
                if (GradingDesk.Submit(p, copy, false, _ => 0) != 0 || !copy.AtDesk) break;
                tries++;
                Wait(p, GradingDesk.Turnaround);
                GradingDesk.Collect(p, copy);
            }
            return copy.Slab;
        }
        Console.WriteLine($"Rarity hunt study: {trials} trials a goal, post-game shop (every booster, no era), standard grading ({GradingDesk.Turnaround} duels away); "
                          + $"hours are DP at {string.Join(" / ", Bands.Select(b => $"{b:N0}"))} DP an hour");
        foreach (var h in _hunts)
        {
            var commonest = _printings.Commonest(h.Code, _cards.Get(h.Code)?.Alias ?? 0);
            int basis = Pricing.Basis(h.Top, commonest), spec = SpecBasis(h.Top);
            int fee = GradingDesk.Fee(basis);
            Console.WriteLine();
            Console.WriteLine($"== {h.Name} ({h.Code}) at {h.Top}: basis {basis:N0} DP (section 5: {(spec > 0 ? $"{spec:N0}" : "no figure")}{(spec > 0 && spec != basis ? " -- OFF SPEC" : "")}), "
                              + $"commonest {commonest}, grading fee {fee:N0} standard / {fee * 2:N0} express");

            // 1. The order.
            var p0 = Fresh(0);
            var ordered = UsedMarket.Order(p0, h.Code, h.Top, 9999, _printings, _cards);
            int orderDp = Net(p0);
            int specOrder = spec > 0 ? Pricing.Round5(spec * 1.5) : 0;
            Console.WriteLine($"  order Raw Near Mint: {orderDp:N0} DP{(ordered == null ? " (REFUSED)" : $", arrives Raw {Grades.Word(ordered.Shown)} (true {ordered.Grade})")}; "
                              + $"section 5: {(specOrder > 0 ? $"{specOrder:N0}" : "1.5 x basis")}{(specOrder > 0 && Math.Abs(orderDp - specOrder) > specOrder / 10 ? " -- OFF SPEC" : "")}; hours {Hours(orderDp)}");
            Console.WriteLine($"  three ordered copies for a deck: {3 * orderDp:N0} DP; hours {Hours(3 * orderDp)}");

            // 2. Slab 9 from an order, and the regrade/crack costs.
            var slab9Dp = new List<int>();
            var slab9Tries = new List<int>();
            int best = 0, reached = 0;
            int crackDp = 0, slabValue = 0, crackedValue = 0;
            for (int i = 0; i < trials; i++)
            {
                var p = Fresh(i);
                var copy = UsedMarket.Order(p, h.Code, h.Top, 9999, _printings, _cards);
                if (copy == null) continue;
                int slab = GradeUntil(p, copy, 9, out int tries);
                if (slab >= 9) { reached++; slab9Dp.Add(Net(p)); slab9Tries.Add(tries); }
                if (i == 0 && copy.IsSlab)
                {
                    slabValue = p.Collection.Value(copy);
                    int before = Net(p);
                    GradingDesk.Crack(p, copy);
                    crackDp = Net(p) - before;
                    crackedValue = p.Collection.Value(copy);
                }
            }
            {
                // An ordered copy's ceiling: 200 regrades of one copy.
                var p = Fresh(trials + 1);
                var copy = UsedMarket.Order(p, h.Code, h.Top, 9999, _printings, _cards);
                for (int k = 0; copy != null && k < 200; k++)
                {
                    GradingDesk.Submit(p, copy, true, _ => 0);
                    best = Math.Max(best, copy.Slab);
                }
            }
            Console.WriteLine($"  slab 9 from an order (standard): {reached}/{trials} reached; DP {Stats(slab9Dp)}{(h.Top == Rarity.StarlightRare ? "; section 5: about 29,000" + (slab9Dp.Count > 0 && Math.Abs(slab9Dp.Average() - 29000) > 29000 * 0.5 ? " -- OFF SPEC" : "") : "")}");
            if (slab9Dp.Count > 0)
                Console.WriteLine($"    tries {Stats(slab9Tries)}; hours {Hours(slab9Dp.Average())}; waiting {slab9Tries.Average() * GradingDesk.Turnaround:0} duels at the desk "
                                  + $"({slab9Tries.Average() * GradingDesk.Turnaround / 6:0.0} h at 6 duels an hour); express instead: about {orderDp + slab9Tries.Average() * fee * 2:N0} DP, no wait");
            Console.WriteLine($"    an ordered copy never slabs above {best} in 200 regrades (true {Grades.Fresh}: a Gem Mint 10 can't come from an order)");
            int SlabV(int grade) => Pricing.V(new CardCopy { Code = h.Code, Rarity = h.Top, Grade = grade, Slab = grade }, commonest);
            Console.WriteLine($"  crack a slab: {crackDp:N0} DP; its value {slabValue:N0} -> {crackedValue:N0} Raw; each regrade costs the full fee ({fee:N0}) and {GradingDesk.Turnaround} duels; "
                              + $"slab 9 worth {SlabV(9):N0}, slab 10 {SlabV(10):N0} (Pricing.V; section 5: 2x and 6x basis = {2 * basis:N0} and {6 * basis:N0})"
                              + (SlabV(9) != 2 * basis || SlabV(10) != 6 * basis ? " -- OFF SPEC" : ""));

            // 3. Gem Mint 10 by pulling, then grading.
            if (BestSet(_catalog, h.Code, h.Top, 9999) is not { } bestSet)
                Console.WriteLine($"  Gem Mint 10 by pulling: {h.Top} isn't in any booster the shop sells: the used market only");
            else
            {
                var set = bestSet.set;
                var total = new List<int>();
                var packsList = new List<int>();
                var gradeDp = new List<int>();
                var refunds = new List<int>();
                var gradeTries = new List<int>();
                var censored = new List<int>();
                int fails = 0;
                // A pull at a foil rarity reads Mint (true 9 or 10) this often (Grades' foil odds).
                var foil = Grades.OddsFor(CopySource.Foil);
                double mintShare = (foil[0] + foil[1]) / 1000.0;
                double expectPacks = 1 / (bestSet.perPack * mintShare);
                for (int i = 0; i < trials; i++)
                {
                    var p = Fresh(i);
                    var rng = new Random(seed * 104729 + i);
                    int packs = 0;
                    CardCopy? mint = null;
                    int refund0 = p.DpEarned.GetValueOrDefault(Ledger.PackRefund);
                    while (mint == null && packs < PackCap)
                    {
                        if (!p.Spend(set.Sink, set.Price)) break;
                        packs++;
                        foreach (var (pull, _, _) in p.OpenPack(set, rng, out _))
                            if (pull.Code == h.Code && pull.Rarity == h.Top)
                                mint ??= p.Collection.CopiesOf(h.Code).Where(c => c.Rarity == h.Top && !c.IsSlab && c.Shown >= 9).OrderByDescending(c => c.Id).FirstOrDefault();
                    }
                    if (mint == null) { fails++; censored.Add(Net(p)); continue; }
                    int afterPacks = Net(p);
                    int slab = GradeUntil(p, mint, 10, out int tries);
                    if (slab < 10) { fails++; censored.Add(Net(p)); continue; }
                    total.Add(Net(p));
                    packsList.Add(packs);
                    gradeDp.Add(Net(p) - afterPacks);
                    gradeTries.Add(tries);
                    refunds.Add(p.DpEarned.GetValueOrDefault(Ledger.PackRefund) - refund0);
                }
                Console.WriteLine($"  Gem Mint 10 by pulling {set.Info.Code} ({set.Info.Name}, {set.Year}, {set.Price} DP a pack; {h.Top} 1 in {1 / bestSet.perPack:N0} packs; "
                                  + $"a foil pull reads Mint {mintShare:P0} of the time): {total.Count}/{trials} reached{(fails > 0 ? $", {fails} not (cap {PackCap:N0} packs or {MaxSubmissions} gradings)" : "")}");
                // Section 5's method (packs to a Mint-word pull, then about 9 tries at the fee; no refunds), at this set's odds.
                double specMethod = expectPacks * set.Price + 9 * fee;
                Console.WriteLine($"    expected from the odds: {expectPacks:N0} packs to a Mint-word pull = {expectPacks * set.Price:N0} DP; section 5's method at these odds "
                                  + $"(that plus 9 tries at {fee:N0}, before refunds): {specMethod:N0} DP = {Hours(specMethod)} h");
                if (fails > 0)
                    Console.WriteLine($"    {fails} trials stopped unfinished; counting them at what they had spent, the mean is at least {total.Concat(censored).Average():N0} DP net");
                if (total.Count > 0)
                {
                    string specGem = h.Top switch { Rarity.StarlightRare => "; section 5 (ETCO-era odds, 1 in 320 at 450): about 310,000-380,000", Rarity.QuarterCenturySecretRare => "; section 5 (LEDE QCSR, 1 in 550 at 600): about 670,000-830,000", _ => "" };
                    Console.WriteLine($"    DP net (4th-copy refunds taken off) {Stats(total)}; hours {Hours(total.Average())}");
                    Console.WriteLine($"    DP before refunds: mean {packsList.Average() * set.Price + gradeDp.Average():N0} = {Hours(packsList.Average() * set.Price + gradeDp.Average())} h (section 5 counts this){specGem}");
                    Console.WriteLine($"    packs {Stats(packsList)}; pack refunds back {Stats(refunds)}; grading {Stats(gradeDp)} DP in {Stats(gradeTries)} tries "
                                      + $"({gradeTries.Average() * GradingDesk.Turnaround:0} duels at the desk)");
                    double boxed = total.Average() - packsList.Average() * set.Price * ShopPrices.BoxDiscount;
                    Console.WriteLine($"    in boxes instead (only when the set is on the featured shelf; {ShopPrices.BoxDiscount:P0} off, computed): about {boxed:N0} DP; hours {Hours(boxed)}");
                }
            }

            // 4. The used market's odds for this card at its top rarity, a refresh at a time.
            int epochs = Math.Max(5000, trials * 50);
            var pm = Fresh(trials + 2);
            int any = 0, slab10 = 0, slab9 = 0, rawMint = 0, wishAny = 0, wishMint = 0;
            long sumPrice = 0;
            for (int e = 0; e < epochs; e++)
            {
                pm.DuelsPlayed = e * UsedMarket.Every;
                foreach (var l in UsedMarket.Listings(pm, _pool, 9999, _printings, _cards).Where(l => l.Copy.Code == h.Code && l.Copy.Rarity == h.Top))
                {
                    any++;
                    sumPrice += l.Price;
                    if (l.Copy.IsSlab && l.Copy.Slab >= 10) slab10++;
                    else if (l.Copy.IsSlab && l.Copy.Slab == 9) slab9++;
                    else if (!l.Copy.IsSlab && l.Copy.Shown >= 9) rawMint++;
                }
            }
            // Wishlisted (only possible while you own fewer copies than you want: 3 owned can't be wished for).
            var pw = Fresh(trials + 3);
            foreach (var c in pw.Collection.CopiesOf(h.Code).ToList()) pw.Collection.Remove(c);
            pw.Wishlist.Clear();
            pw.Wishlist[h.Code] = 1;
            for (int e = 0; e < epochs; e++)
            {
                pw.DuelsPlayed = e * UsedMarket.Every;
                foreach (var l in UsedMarket.Listings(pw, _pool, 9999, _printings, _cards).Where(l => l.Wanted && l.Copy.Code == h.Code && l.Copy.Rarity == h.Top))
                {
                    wishAny++;
                    if (!l.Copy.IsSlab && l.Copy.Shown >= 9) wishMint++;
                }
            }
            string Per(int hits) => hits == 0 ? $"never in {epochs:N0} refreshes" : $"1 in {epochs / (double)hits:N0} refreshes ({epochs / (double)hits * UsedMarket.Every:N0} duels, {epochs / (double)hits * UsedMarket.Every / 6:N0} h at 6 a hour)";
            // The same odds from the real Listings with a one-card pool (every random slot shows this card, so the rarity and
            // grade draws are the game's own), scaled by the one-in-the-pool pick a random slot makes in the real pool.
            bool inPool = _pool.Contains(h.Code);
            int inEraCount = _pool.Count(c => _printings.Of(c, _cards.Get(c)?.Alias ?? 0).Length > 0);
            var po = Fresh(trials + 4);
            int oneAny = 0, oneRawMint = 0, oneSlab10 = 0, oneEpochs = Math.Max(20000, trials * 100);
            for (int e = 0; e < oneEpochs; e++)
            {
                po.DuelsPlayed = e * UsedMarket.Every;
                foreach (var l in UsedMarket.Listings(po, new[] { h.Code }, 9999, _printings, _cards).Where(l => l.Copy.Rarity == h.Top))
                {
                    oneAny++;
                    if (l.Copy.IsSlab && l.Copy.Slab >= 10) oneSlab10++;
                    else if (!l.Copy.IsSlab && l.Copy.Shown >= 9) oneRawMint++;
                }
            }
            double scale = inPool ? 1.0 / Math.Max(1, inEraCount) / oneEpochs : 0;
            double share = oneAny / (double)(oneEpochs * UsedMarket.Size);
            string Every(double perRefresh) => perRefresh <= 0 ? "never" : $"1 in {1 / perRefresh:N0} refreshes ({UsedMarket.Every / perRefresh / 6:N0} h at 6 duels an hour)";
            Console.WriteLine($"  used market at {h.Top} ({_pool.Count:N0} cards in its pool{(inPool ? "" : ", NOT this one: no Recipe Book deck plays it, so the market never lists it")}, "
                              + $"{UsedMarket.Size} listings every {UsedMarket.Every} duels), over {epochs:N0} refreshes:");
            Console.WriteLine($"    random slots: any {Per(any)}{(any > 0 ? $", at {sumPrice / any:N0} DP on average" : "")}; Raw Mint {Per(rawMint)}; slab 9 {Per(slab9)}; slab 10 {Per(slab10)}");
            Console.WriteLine($"    one-card pool x 1/{inEraCount:N0} ({oneEpochs:N0} refreshes of the real Listings): any {Every(oneAny * scale)}; Raw Mint {Every(oneRawMint * scale)}; "
                              + $"slab 10 {Every(oneSlab10 * scale)} (the top rarity takes {share:P1} of a slot that shows this card)");
            Console.WriteLine($"    wishlisted (fewer than 3 owned): a wish slot shows it {Per(wishAny)}; Raw Mint {Per(wishMint)}");
        }
        return 0;
    }
}
