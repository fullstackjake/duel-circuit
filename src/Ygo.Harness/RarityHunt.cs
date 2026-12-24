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
/// 3. **Gem Mint 10** (JAK-160, docs/dev/RARITY-HUNT-SPEC-2026-12-24.md, the Loupe's long shot): at the desk, not from packs. A
///    copy at the top rarity that has slabbed a 9 (a slab 9, or Raw with Floor 9) is cracked and resubmitted until it slabs a
///    10: every try is a gem try (1 in 20 / 40 / 65 by the printing's tier, and Odile's notebook makes try 30 / 65 / 100 sure).
///    A Mint-word copy never graded goes first (it may be a true 10). The used market is watched every refresh for a cheaper way in.
/// Every DP moves through <see cref="Profile.Spend"/>/<see cref="Profile.Earn"/> inside those calls; the hunter keeps its own
/// tally (net of refunds) per card and goal. `YGO_SIM_HUNT_STUDY=&lt;trials&gt;` prices the same goals on fresh profiles instead
/// (no duels) against the spec's section 6 table (OFF SPEC past it), and prints the used market's odds, the cost of cracking
/// and regrading, and a Gem Mint 10 by pulling for comparison.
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
        public int Submissions, UsedBought, Orders;
        /// <summary>Copies that read Mint (true 9 or 10) when they went in: sure to be worth grading.</summary>
        public readonly HashSet<int> MintIds = new();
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
    /// <summary>
    /// A guard only, never reached by a chase: the notebook ends every one by try 20 for a 9 (a copy of true grade 8 or better)
    /// plus 100 for a 10 (tier C), so no copy the hunter sends needs more than 120 tries.
    /// </summary>
    private const int MaxSubmissions = 400;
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

    // RARITY-HUNT-SPEC-2026-12-24 section 6 (the doc's model, Shape A), written down apart from the engine (as SpecBasis is) so a
    // broken fee, notebook, gem roll or tier shows as OFF SPEC instead of moving the target.
    /// <summary>The desk's fee by basis (spec 2.1): under 300, 100; under 900, 300; 900 and up, 1,000.</summary>
    private static int SpecFee(int basis) => basis < 300 ? 100 : basis < 900 ? 300 : 1000;
    /// <summary>Owning one: a Starlight order, exactly.</summary>
    private const int SpecStarlightOrder = 3750;
    /// <summary>A slab 9 from a Starlight order: mean, p90, worst.</summary>
    private static readonly (int mean, int p90, int worst) SpecSlab9 = (12_454, 23_750, 23_750);
    /// <summary>A Gem Mint 10 from a Starlight order by the printing's tier: mean, p90, worst.</summary>
    private static (int mean, int p90, int worst) SpecGem10(GemTier tier) => tier switch
    {
        GemTier.A => (28_186, 44_750, 53_750),
        GemTier.B => (45_027, 77_750, 88_750),
        _ => (63_732, 112_750, 123_750),
    };
    /// <summary>How far a mean may sit from the table's before the study says OFF SPEC.</summary>
    private const double SpecMeanTolerance = 0.15;
    /// <summary>The tier by DP per pull (spec 2.4): under 250,000 A, under 2,000,000 B, else (or in no booster) C.</summary>
    private static GemTier SpecTier(double? dpPerPull) => dpPerPull is not { } d ? GemTier.C : d < 250_000 ? GemTier.A : d < 2_000_000 ? GemTier.B : GemTier.C;
    /// <summary>
    /// The table's figure for a printing that isn't a Starlight: the same tries at its own fee and order (the table counts a
    /// Starlight's 3,750 order and 1,000 fee).
    /// </summary>
    private static int SpecScaled(int starlight, int order, int fee) => order + (int)Math.Round((starlight - SpecStarlightOrder) * fee / 1000.0);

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

    private RarityHunter(ICardDataProvider cards, PrintingIndex printings, PackCatalog catalog, IReadOnlyList<uint> pool, int seed)
    {
        _cards = cards;
        _printings = printings;
        _catalog = catalog;
        _pool = pool;
    }

    /// <summary>The hunter <c>YGO_SIM_HUNT</c> asks for, its favourites from <paramref name="mainDeck"/>; null when it's off (the default).</summary>
    public static RarityHunter? FromEnvironment(ICardDataProvider cards, PrintingIndex printings, PackCatalog catalog, IReadOnlyList<uint> marketPool, Deck mainDeck, Profile profile, int seed)
    {
        if (Favourites == 0 && StudyTrials == 0) return null;
        var hunter = new RarityHunter(cards, printings, catalog, marketPool, seed);
        foreach (var code in PickFavourites(mainDeck, Math.Max(1, Favourites), cards, printings))
            hunter._hunts.Add(new Hunt { Code = code, Name = cards.Get(code)?.Name ?? code.ToString(), Top = TopRarity(code, printings, cards) });
        hunter._earnedSeen = Income(profile);
        Console.WriteLine($"Rarity hunter (JAK-157, JAK-160): {(StudyTrials > 0 ? $"study, {StudyTrials} trials a goal" : $"{Share:P0} of every DP earned goes to the hunt, up to {Name(LastGoal)}")}; favourites "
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
                return StepToNine(profile, hunt, mine, shopYear, neededByDecks);
            case Goal.Gem10:
            {
                // JAK-160: the 10 comes from the desk, not from packs. A Mint-word copy never graded goes first (it may be a true 10:
                // one try can slab it a 10 on its own chance); then a copy that has slabbed a 9 (a slab 9, or Raw with Floor 9), whose
                // every try is a gem try until it slabs a 10.
                foreach (var c in mine.Where(c => !c.IsSlab && c.Shown >= 9)) hunt.MintIds.Add(c.Id);
                var copy = mine.Where(c => c.Submissions < MaxSubmissions && (GradingDesk.GemTry(c) || hunt.MintIds.Contains(c.Id) && !c.IsSlab && c.Floor == 0))
                    .OrderByDescending(c => !GradingDesk.GemTry(c)).ThenBy(c => c.Id).FirstOrDefault();
                if (copy != null) return Submit(profile, hunt, copy, neededByDecks);
                // No copy has slabbed a 9 (the slab 9 goal comes first, so only if that copy is gone): get one to a 9 first.
                return StepToNine(profile, hunt, mine, shopYear, neededByDecks);
            }
        }
        return false;
    }

    /// <summary>
    /// The slab 9 goal's step: grade a copy known to reach a 9, else order one. What the player can see: a Raw copy's word (Mint =
    /// 9-10, Near Mint = 7-8), its slab, and where it came from. Odile's notebook lifts any copy that hasn't slabbed a 9 to a 9 on try
    /// 20, but only a true 8 or better also makes it on the way (a +1 comes 1 try in 10 for a Near Mint 8). So the copies sent are the
    /// ones known to be 8 or better: a Mint-word copy (true 9 or 10), or one from a source whose copies are never below 8 (the shop, an
    /// order, a reward: always Near Mint 8). A pulled or used Near Mint copy may be a true 7, which needs all 20 tries (about 14,400 DP
    /// on average for an unknown Near Mint pull, against 12,500 for an order and its tries), so an order is placed instead.
    /// </summary>
    private bool StepToNine(Profile profile, Hunt hunt, List<CardCopy> mine, int shopYear, Func<uint, int> neededByDecks)
    {
        foreach (var c in mine.Where(c => !c.IsSlab && c.Shown >= 9)) hunt.MintIds.Add(c.Id);
        var copy = mine.Where(c => c.Submissions < MaxSubmissions && (hunt.MintIds.Contains(c.Id) || Grades.OddsFor(c.Source).Take(3).Sum() == 1000))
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

    private bool Submit(Profile profile, Hunt hunt, CardCopy copy, Func<uint, int> neededByDecks)
    {
        // Standard (away GradingDesk.TurnaroundFor duels: 3 for a first submission, 1 for a copy that has been in a slab) unless a
        // saved deck needs the copy meanwhile: then express, at twice the fee.
        bool express = GradingDesk.Blocked(profile, copy, false, neededByDecks) != null;
        int fee = GradingDesk.FeeFor(profile.Collection, copy, express);
        if (_fund < fee || GradingDesk.Blocked(profile, copy, express, neededByDecks) != null) return false;
        string was = copy.IsSlab ? $"slab {copy.Slab}" : $"Raw {Grades.Word(copy.Shown)}{(copy.Floor > 0 ? $", floor {copy.Floor}" : "")}";
        string gem = GradingDesk.GemTry(copy) ? $", gem try {GradingDesk.NextGemTry(profile, copy)} of {GradingDesk.GemOdds(copy).sureBy} (tier {GradingDesk.Tier(copy)})" : "";
        int slab = Book(profile, hunt, () => GradingDesk.Submit(profile, copy, express, neededByDecks));
        hunt.Submissions++;
        _log.Add($"    hunt: sent {hunt.Name} {hunt.Top} ({was}{gem}) to the Grading Desk {(express ? "express" : "standard")} for {fee:N0} DP"
                 + (express ? $": slab {slab}" : $", back in {GradingDesk.DuelsLeft(profile, copy)} duel{(GradingDesk.DuelsLeft(profile, copy) == 1 ? "" : "s")}"));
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
            Console.WriteLine($"  {h.Name} {h.Top}: at {Name(h.Goal)}; {Goals()}; {h.Orders} orders, {h.Submissions} gradings, {h.UsedBought} used; "
                              + $"best copy {(best == null ? "none" : best.IsSlab ? $"slab {best.Slab}" : $"Raw {Grades.Word(best.Shown)}")}");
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
        // Standard tries until the copy slabs `target`, each waiting the copy's own turnaround (GradingDesk.DuelsLeft: 3 duels for a
        // first submission, 1 for a regrade); `duels` counts the duels it was away.
        int GradeUntil(Profile p, CardCopy copy, int target, out int tries, out int duels)
        {
            tries = duels = 0;
            while ((!copy.IsSlab || copy.Slab < target) && tries < MaxSubmissions)
            {
                if (GradingDesk.Submit(p, copy, false, _ => 0) != 0 || !copy.AtDesk) break;
                tries++;
                int away = GradingDesk.DuelsLeft(p, copy);
                duels += away;
                Wait(p, away);
                GradingDesk.Collect(p, copy);
            }
            return copy.Slab;
        }
        var dpPerPull = GemTiers.DpPerPull(_catalog);
        Console.WriteLine($"Rarity hunt study: {trials} trials a goal, post-game shop (every booster, no era), standard grading ({GradingDesk.Turnaround} duels away for a first "
                          + $"submission, {GradingDesk.RegradeTurnaround} for a regrade); hours are DP at {string.Join(" / ", Bands.Select(b => $"{b:N0}"))} DP an hour; "
                          + $"lines are flagged against RARITY-HUNT-SPEC section 6 (a mean {SpecMeanTolerance:P0} off, or a trial past the worst)");
        foreach (var h in _hunts)
        {
            var commonest = _printings.Commonest(h.Code, _cards.Get(h.Code)?.Alias ?? 0);
            int basis = Pricing.Basis(h.Top, commonest), spec = SpecBasis(h.Top);
            int fee = GradingDesk.Fee(basis), specFee = spec > 0 ? SpecFee(spec) : 0;
            Console.WriteLine();
            Console.WriteLine($"== {h.Name} ({h.Code}) at {h.Top}: basis {basis:N0} DP (section 5: {(spec > 0 ? $"{spec:N0}" : "no figure")}{(spec > 0 && spec != basis ? " -- OFF SPEC" : "")}), "
                              + $"commonest {commonest}, grading fee {fee:N0} standard / {fee * 2:N0} express"
                              + (specFee > 0 ? $" (spec 2.1: {specFee:N0}{(specFee != fee ? " -- OFF SPEC" : "")})" : ""));

            // 1. The order.
            var p0 = Fresh(0);
            var ordered = UsedMarket.Order(p0, h.Code, h.Top, 9999, _printings, _cards);
            int orderDp = Net(p0);
            // A Starlight's order is the spec's 3,750 exactly (section 6); another rarity's is 1.5 x section 5's basis, within 10%.
            bool starlight = h.Top == Rarity.StarlightRare;
            int specOrder = starlight ? SpecStarlightOrder : spec > 0 ? Pricing.Round5(spec * 1.5) : 0;
            bool orderOff = specOrder > 0 && (starlight ? orderDp != specOrder : Math.Abs(orderDp - specOrder) > specOrder / 10);
            Console.WriteLine($"  order Raw Near Mint: {orderDp:N0} DP{(ordered == null ? " (REFUSED)" : $", arrives Raw {Grades.Word(ordered.Shown)} (true {ordered.Grade})")}; "
                              + $"{(starlight ? "section 6" : "section 5")}: {(specOrder > 0 ? $"{specOrder:N0}{(starlight ? " exact" : "")}" : "1.5 x basis")}{(orderOff || ordered == null ? " -- OFF SPEC" : "")}; hours {Hours(orderDp)}");
            Console.WriteLine($"  three ordered copies for a deck: {3 * orderDp:N0} DP; hours {Hours(3 * orderDp)}");

            // 2. Slab 9 from an order, then Gem Mint 10 from it (gem tries), and the regrade/crack costs, on the same trials.
            var slab9Dp = new List<int>();
            var slab9Tries = new List<int>();
            var slab9Duels = new List<int>();
            var gemDp = new List<int>();
            var gemTries = new List<int>();
            var gemDuels = new List<int>();
            int reached = 0, gems = 0;
            int crackDp = 0, slabValue = 0, crackedValue = 0, crackedTurnaround = 0;
            for (int i = 0; i < trials; i++)
            {
                var p = Fresh(i);
                var copy = UsedMarket.Order(p, h.Code, h.Top, 9999, _printings, _cards);
                if (copy == null) continue;
                int slab = GradeUntil(p, copy, 9, out int tries, out int duels);
                if (slab < 9) continue;
                reached++;
                slab9Dp.Add(Net(p));
                slab9Tries.Add(tries);
                slab9Duels.Add(duels);
                if (i == 0 && copy.IsSlab)
                {
                    slabValue = p.Collection.Value(copy);
                    int before = Net(p);
                    GradingDesk.Crack(p, copy);
                    crackDp = Net(p) - before;
                    crackedValue = p.Collection.Value(copy);
                    crackedTurnaround = GradingDesk.TurnaroundFor(copy);
                }
                // Gem tries: the slab 9 (or the Raw copy cracked out of it, Floor 9) is sent again until it slabs a 10.
                if (GradeUntil(p, copy, 10, out int tries10, out int duels10) < 10) continue;
                gems++;
                gemDp.Add(Net(p));
                gemTries.Add(tries10);
                gemDuels.Add(duels + duels10);
            }
            static string Line(IReadOnlyList<int> xs)
            {
                if (xs.Count == 0) return "no trials";
                var sorted = xs.OrderBy(x => x).ToList();
                int P(double q) => sorted[Math.Min(sorted.Count - 1, (int)Math.Floor(q * sorted.Count))];
                return $"mean {xs.Average():N0} / median {P(0.5):N0} / p90 {P(0.9):N0} / worst {sorted[^1]:N0}";
            }
            // The table's figures for this printing: a Starlight's as written, another premium rarity's scaled to its own fee and
            // order (section 5's basis), none for a rarity section 5 doesn't price.
            (int mean, int p90, int worst)? Expect((int mean, int p90, int worst) t) =>
                starlight ? t : spec > 0 ? (SpecScaled(t.mean, specOrder, specFee), SpecScaled(t.p90, specOrder, specFee), SpecScaled(t.worst, specOrder, specFee)) : null;
            string Against(IReadOnlyList<int> xs, int count, (int mean, int p90, int worst)? want)
            {
                if (want is not { } w) return "; section 6: no figure for this rarity";
                var why = new List<string>();
                if (count < trials) why.Add($"{trials - count} trials never got there");
                if (xs.Count > 0 && Math.Abs(xs.Average() - w.mean) > w.mean * SpecMeanTolerance) why.Add($"mean {xs.Average() / w.mean - 1:+0%;-0%} off");
                if (xs.Count > 0 && xs.Max() > w.worst) why.Add($"{xs.Count(x => x > w.worst)} trials past the worst");
                return $"; section 6{(starlight ? "" : $" (scaled to a {specOrder:N0} order and {specFee:N0} fee)")}: mean {w.mean:N0} / p90 {w.p90:N0} / worst {w.worst:N0}"
                       + (why.Count > 0 ? $" -- OFF SPEC ({string.Join(", ", why)})" : "");
            }
            Console.WriteLine($"  slab 9 from an order (standard): {reached}/{trials} reached; DP {Line(slab9Dp)}{Against(slab9Dp, reached, Expect(SpecSlab9))}");
            if (slab9Dp.Count > 0)
                Console.WriteLine($"    tries {Stats(slab9Tries)}; hours {Hours(slab9Dp.Average())}; waiting {slab9Duels.Average():0.0} duels at the desk "
                                  + $"({slab9Duels.Average() / 6:0.0} h at 6 duels an hour); express instead: about {orderDp + slab9Tries.Average() * fee * 2:N0} DP, no wait");
            // 2b. Gem Mint 10 from an order: the printing's tier (the file's, and spec 2.4's from its DP per pull), its gem odds. The
            // target is the spec's tier's row (SpecTier, thresholds written here), so a wrong tier in gem-tiers.txt shows as OFF SPEC.
            var probe = new CardCopy { Code = h.Code, Rarity = h.Top };
            var tier = GemTiers.Current.Of(h.Code, h.Top);
            double? dpp = dpPerPull.TryGetValue((h.Code, h.Top), out var d0) ? d0 : null;
            var specTier = SpecTier(dpp);
            var (oneIn, sureBy) = GradingDesk.GemOdds(probe);
            Console.WriteLine($"  Gem Mint 10 from an order (standard to a 9, then gem tries to a 10): tier {tier} in {GemTiers.FileName} ({(dpp is { } dv ? $"{dv:N0} DP a pull" : "in no booster")}; "
                              + $"spec 2.4: {specTier}{(specTier != tier ? " -- OFF SPEC (wrong tier)" : "")}), a 10 one try in {oneIn}, sure by try {sureBy}; {gems}/{trials} reached; "
                              + $"DP {Line(gemDp)}{Against(gemDp, gems, Expect(SpecGem10(specTier)))}");
            if (gemDp.Count > 0)
                Console.WriteLine($"    tries for the 9 {Stats(slab9Tries)}; for the 10 {Stats(gemTries)}; duels at the desk {Stats(gemDuels)} "
                                  + $"({GradingDesk.Turnaround} for the first submission, {GradingDesk.RegradeTurnaround} a regrade; {gemDuels.Average() / 6:0.0} h at 6 duels an hour); "
                                  + $"hours {Hours(gemDp.Average())}");
            int SlabV(int grade) => Pricing.V(new CardCopy { Code = h.Code, Rarity = h.Top, Grade = grade, Slab = grade }, commonest);
            Console.WriteLine($"  crack a slab: {crackDp:N0} DP; its value {slabValue:N0} -> {crackedValue:N0} Raw; each regrade costs the full fee ({fee:N0}) and is back in "
                              + $"{crackedTurnaround} duel{(crackedTurnaround == 1 ? "" : "s")} (a first submission {GradingDesk.Turnaround}); "
                              + $"slab 9 worth {SlabV(9):N0}, slab 10 {SlabV(10):N0} (Pricing.V; section 5: 2x and 6x basis = {2 * basis:N0} and {6 * basis:N0})"
                              + (SlabV(9) != 2 * basis || SlabV(10) != 6 * basis || slabValue > 0 && crackedTurnaround != 1 ? " -- OFF SPEC" : ""));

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
                var gradeDuels = new List<int>();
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
                    int slab = GradeUntil(p, mint, 10, out int tries, out int duels);
                    if (slab < 10) { fails++; censored.Add(Net(p)); continue; }
                    total.Add(Net(p));
                    packsList.Add(packs);
                    gradeDp.Add(Net(p) - afterPacks);
                    gradeTries.Add(tries);
                    gradeDuels.Add(duels);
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
                                      + $"({gradeDuels.Average():0} duels at the desk)");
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
