using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

public static partial class Arbitrage
{
    /// <summary>The gem roll's sure tries by tier (RARITY-HUNT-SPEC 2.3), written down apart from the engine so a broken notebook fails a row.</summary>
    private static readonly int[] GradeSpecSure = { 30, 65, 100 };
    /// <summary>The try for a 9's sure try (RARITY-HUNT-SPEC 2.3).</summary>
    private const int GradeSpecNineSure = 20;
    /// <summary>A printing's tier by its DP per pull (RARITY-HUNT-SPEC 2.4), with the spec's thresholds written here: under 250,000 A, under 2,000,000 B, else (or in no booster) C.</summary>
    private static GemTier GradeSpecTier(double? dpPerPull) => dpPerPull is not { } d ? GemTier.C : d < 250_000 ? GemTier.A : d < 2_000_000 ? GemTier.B : GemTier.C;

    /// <summary>
    /// The Grading Desk's long shot (JAK-160, docs/dev/RARITY-HUNT-SPEC-2026-12-24.md section 5): every way to a Gem Mint 10 at the
    /// desk, then sold, on the engine's own calls (UsedMarket.Order, GradingDesk.Submit / Collect / Crack, SellDesk.Sell,
    /// Profile.Spend + OpenPack; a duel waited is NoteResult). Starlight orders at tier A, B and C (Effect Veiler, Blue-Eyes White
    /// Dragon, Mystical Space Typhoon) graded standard to a 10 (never stopped before the sure tries), the same all express, and the
    /// cheapest case (the first 10, however lucky) over many salts; pulled copies (packs of the booster that gives the printing
    /// cheapest, every pull at it graded to the sure try, everything sold) at A, B and C, and the luckiest pull over many seeds;
    /// non-Starlight printings (Ultra and Secret Rare orders, pulled Commons); an old save's slab 9 (Floor 0) resubmitted; and selling
    /// at every step (the slab 9 instead of the chase, after each miss). Each row fails when any trial gets more DP back than it
    /// spent, the DP on hand moved other than through the ledger, a copy that can make a 10 didn't by its sure tries, or (Starlight
    /// orders) a trial spent past the spec's worst case. Returns the rows that fail.
    /// </summary>
    private static int GradeLoops(ICardDataProvider cards, PrintingIndex printings, PackCatalog catalog, int seed)
    {
        Console.WriteLine("\nThe Grading Desk's long shot (JAK-160, RARITY-HUNT-SPEC 5): orders and pulls graded to a Gem Mint 10, then sold:");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int bad = 0;
        int none(uint _) => 0;
        const int Start = 50_000_000;
        Profile Fresh(uint salt)
        {
            var p = new Profile { Dp = Start, Exp = 50_000_000 };
            p.Collection.Salt = salt;
            p.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            p.Collection.Texts = VersionSetup.Texts;
            p.Collection.Printings = printings;
            p.LibraryOpen = true;
            return p;
        }
        uint Salt(int k) => unchecked((uint)(seed * 7919 + k) * 2654435761u + 160);
        int Spent(Profile p) => p.DpSpent.Values.Sum();
        int Back(Profile p) => p.DpEarned.Values.Sum();
        string Name(uint code) => cards.Get(code)?.Name ?? code.ToString();
        // The try limit comes from the tier the row expects (written here), never the engine's, and each row checks the engine's tier against it.
        int Sure(GemTier expected) => GradeSpecNineSure + GradeSpecSure[(int)expected];
        var dpp = GemTiers.DpPerPull(catalog);

        // One try at the desk: standard waits the copy's own turnaround (DuelsLeft) a duel at a time, express is back now.
        bool Try(Profile p, CardCopy c, bool express)
        {
            if (express) return GradingDesk.Submit(p, c, true, none) > 0;
            if (GradingDesk.Submit(p, c, false, none) != 0 || !c.AtDesk) return false;
            while (GradingDesk.DuelsLeft(p, c) > 0) p.NoteResult("arb", 0);
            return GradingDesk.Collect(p, c) > 0;
        }
        bool Ten(CardCopy c) => c.IsSlab && c.Slab >= 10;
        // Grades a copy until it slabs a 10 or has had `cap` tries (or `stopAfter`, when selling mid-chase); returns the tries.
        int Chase(Profile p, CardCopy c, bool express, int cap)
        {
            int tries = 0;
            while (!Ten(c) && tries < cap && Try(p, c, express)) tries++;
            return tries;
        }
        int SellAll(Profile p)
        {
            int got = 0;
            foreach (var c in p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk).ToList()) got += SellDesk.Sell(p, c, none);
            return got;
        }

        // A trial: what it did, DP spent and back (from the ledger), whether it was meant to reach a 10 and did, its tries.
        // `tiers`: the printing's tier in the engine (gem-tiers.txt) and the one the row expects; the row fails when they differ.
        void Row(string loop, List<(string what, int spent, int back, bool ok, int tries)> trials, int worst = int.MaxValue, (GemTier engine, GemTier expected)? tiers = null)
        {
            if (tiers is { } tt) loop += $" [tier {tt.engine}{(tt.engine != tt.expected ? $", expected {tt.expected} -- WRONG TIER" : $" as expected")}]";
            if (trials.Count == 0) { Console.WriteLine($"  FAIL {loop}: nothing tried"); bad++; return; }
            var best = trials.OrderByDescending(t => t.back / (double)Math.Max(1, t.spent)).ThenBy(t => t.spent).First();
            int over = trials.Count(t => t.back > t.spent), missed = trials.Count(t => !t.ok), past = trials.Count(t => t.spent > worst);
            bool fail = over > 0 || missed > 0 || past > 0 || tiers is { } t2 && t2.engine != t2.expected;
            if (fail) bad++;
            Console.WriteLine($"  {(fail ? "FAIL" : "ok  ")} {loop}: best {best.what}: {best.back:N0} back for {best.spent:N0} = {best.back / (double)Math.Max(1, best.spent):P1} "
                              + $"({trials.Count} tried, mean {trials.Average(t => t.back / (double)Math.Max(1, t.spent)):P1}, spent {trials.Min(t => t.spent):N0}-{trials.Max(t => t.spent):N0}"
                              + $"{(worst < int.MaxValue ? $", worst allowed {worst:N0}" : "")}, tries up to {trials.Max(t => t.tries)})"
                              + (over > 0 ? $"; {over} DP-positive" : "") + (missed > 0 ? $"; {missed} never reached what they chased" : "") + (past > 0 ? $"; {past} past the worst case" : ""));
        }
        // Books a trial off a fresh profile: spent and back from its ledger; `ok` false too when the DP on hand moved off the ledger.
        (string, int, int, bool, int) Book(Profile p, string what, bool ok, int tries) =>
            (what, Spent(p), Back(p), ok && p.Dp - Start == Back(p) - Spent(p), tries);

        // ---- Orders of Starlight printings at tier A, B and C (the spec's reference cards).
        var orders = new (uint code, GemTier tier)[] { (97268402, GemTier.A), (89631139, GemTier.B), (5318639, GemTier.C) };
        foreach (var (code, want) in orders)
        {
            var probe = new CardCopy { Code = code, Rarity = Rarity.StarlightRare };
            var tier = GradingDesk.Tier(probe);
            int sure = Sure(want);
            // The spec's worst case: the 3,750 order, then every try to the sure ones at 1,000 (2,000 express).
            int worstStd = 3750 + sure * 1000, worstExp = 3750 + sure * 2000;
            string label = $"{Name(code)} Starlight";
            foreach (var express in new[] { false, true })
            {
                var trials = new List<(string, int, int, bool, int)>();
                for (int k = 0; k < 200; k++)
                {
                    var p = Fresh(Salt(k));
                    var c = UsedMarket.Order(p, code, Rarity.StarlightRare, 9999, printings, cards);
                    if (c == null) { trials.Add(("order refused", 0, 0, false, 0)); continue; }
                    int tries = Chase(p, c, express, sure);
                    bool ten = Ten(c);
                    SellAll(p);
                    trials.Add(Book(p, $"salt {k}, a 10 after {tries} tries", ten, tries));
                }
                Row($"order {label} -> {(express ? "express" : "standard")} to a 10 (up to try {sure}) -> sell", trials, express ? worstExp : worstStd, (tier, want));
            }
            {
                // The cheapest case: the first 10, however lucky, over many salts (the luckiest is a 9 on the first try and a 10 on the next).
                var trials = new List<(string, int, int, bool, int)>();
                for (int k = 0; k < 4000; k++)
                {
                    var p = Fresh(Salt(10_000 + k));
                    var c = UsedMarket.Order(p, code, Rarity.StarlightRare, 9999, printings, cards);
                    if (c == null) continue;
                    int tries = Chase(p, c, false, sure);
                    SellAll(p);
                    trials.Add(Book(p, $"a 10 after {tries} tries", Ten(c), tries));
                }
                Row($"order {label} -> the first 10, however lucky ({trials.Count} salts) -> sell", trials, worstStd, (tier, want));
            }
            {
                // An old save's slab 9 (Floor 0, no notebook): ordered and graded to a 9 earlier, then resubmitted standard to a 10.
                var trials = new List<(string, int, int, bool, int)>();
                for (int k = 0; k < 200; k++)
                {
                    var p = Fresh(Salt(20_000 + k));
                    var c = UsedMarket.Order(p, code, Rarity.StarlightRare, 9999, printings, cards);
                    if (c == null) continue;
                    int nine = 0;
                    while (!(c.IsSlab && c.Slab >= 9) && nine < GradeSpecNineSure && Try(p, c, false)) nine++;
                    if (c.Slab == 9) c.Floor = 0; // as an old save's slab reads (no DP moves)
                    bool gem = GradingDesk.GemTry(c);
                    int tries = Chase(p, c, false, GradeSpecSure[(int)want]);
                    SellAll(p);
                    trials.Add(Book(p, $"a 9 in {nine}, a 10 {tries} tries later", gem && Ten(c), nine + tries));
                }
                Row($"old save's slab 9 (Floor 0) of {label} -> standard to a 10 -> sell", trials, worstStd, (tier, want));
            }
            {
                // Selling at every step: the same chase, stopped and sold after each try (the slab 9 instead of chasing, after each miss).
                var trials = new List<(string, int, int, bool, int)>();
                for (int k = 0; k < 12; k++)
                {
                    var p0 = Fresh(Salt(30_000 + k));
                    var c0 = UsedMarket.Order(p0, code, Rarity.StarlightRare, 9999, printings, cards);
                    if (c0 == null) continue;
                    int total = Chase(p0, c0, false, sure);
                    for (int stop = 0; stop <= total; stop++)
                    {
                        var p = Fresh(Salt(30_000 + k));
                        var c = UsedMarket.Order(p, code, Rarity.StarlightRare, 9999, printings, cards)!;
                        Chase(p, c, false, stop);
                        string at = c.IsSlab ? $"slab {c.Slab}" : "Raw";
                        SellAll(p);
                        trials.Add(Book(p, $"sold at {at} after {stop} tries", true, stop));
                    }
                }
                Row($"order {label} -> sold after every try (the slab 9 instead of the chase, after each miss)", trials, worstStd, (tier, want));
            }
        }

        // ---- Non-Starlight orders: an Ultra Rare (tier A) and a Secret Rare (tier B) of Mystical Space Typhoon (the tiers expected, written here).
        foreach (var (r, want) in new[] { (Rarity.UltraRare, GemTier.A), (Rarity.SecretRare, GemTier.B) })
        {
            uint code = 5318639;
            var probe = new CardCopy { Code = code, Rarity = r };
            var trials = new List<(string, int, int, bool, int)>();
            for (int k = 0; k < 200; k++)
            {
                var p = Fresh(Salt(40_000 + k));
                var c = UsedMarket.Order(p, code, r, 9999, printings, cards);
                if (c == null) { trials.Add(("order refused", 0, 0, false, 0)); continue; }
                int tries = Chase(p, c, false, Sure(want));
                SellAll(p);
                trials.Add(Book(p, $"a 10 after {tries} tries", Ten(c), tries));
            }
            Row($"order {Name(code)} {r} (fee {GradingDesk.Fee(Pricing.Basis(r, printings.Commonest(code, 0))):N0}) -> standard to a 10 (up to try {Sure(want)}) -> sell", trials,
                tiers: (GradingDesk.Tier(probe), want));
        }

        // ---- Pulled copies: packs of the booster that gives a printing cheapest; every pull at it graded to the sure try; all sold.
        // The printing is picked, and its tier expected, by the spec's thresholds written here (GradeSpecTier), not the engine's.
        (uint code, Rarity r, double dp, PackSet set, double perPack)? Pick(Func<KeyValuePair<(uint code, Rarity rarity), double>, bool> where)
        {
            foreach (var kv in dpp.Where(where).OrderBy(kv => kv.Value).ThenBy(kv => kv.Key.code).ThenBy(kv => kv.Key.rarity))
                if (RarityHunter.BestSet(catalog, kv.Key.code, kv.Key.rarity, 9999) is { } b) return (kv.Key.code, kv.Key.rarity, kv.Value, b.set, b.perPack);
            return null;
        }
        var pulls = new List<(string why, GemTier tier, int want, int seeds, (uint code, Rarity r, double dp, PackSet set, double perPack)? pick)>
        {
            ("tier A Starlight", GemTier.A, 3, 10, Pick(kv => kv.Key.rarity == Rarity.StarlightRare && GradeSpecTier(kv.Value) == GemTier.A)),
            ("tier B", GemTier.B, 1, 3, Pick(kv => GradeSpecTier(kv.Value) == GemTier.B && kv.Key.rarity >= Rarity.SuperRare)),
            ("tier C", GemTier.C, 1, 2, Pick(kv => GradeSpecTier(kv.Value) == GemTier.C && kv.Key.rarity >= Rarity.SuperRare)),
            ("a Common (tier A)", GemTier.A, 3, 10, Pick(kv => kv.Key.code == 5318639 && kv.Key.rarity == Rarity.Common)),
        };
        foreach (var (why, tierWant, want, seeds, pick) in pulls)
        {
            if (pick is not { } x) { Console.WriteLine($"  FAIL pulled {why}: no printing found in a booster"); bad++; continue; }
            var trials = new List<(string, int, int, bool, int)>();
            int packCap = (int)Math.Min(40_000, Math.Ceiling(want * 8 / x.perPack));
            for (int k = 0; k < seeds; k++)
            {
                var p = Fresh(Salt(50_000 + k));
                var rng = new Random(seed * 104729 + k);
                int packs = 0;
                List<CardCopy> Mine() => p.Collection.CopiesOf(x.code).Where(c => c.Rarity == x.r && !c.IsKeepsake).ToList();
                while (Mine().Count < want && packs < packCap && p.Spend(x.set.Sink, x.set.Price)) { p.OpenPack(x.set, rng, out _); packs++; }
                bool ok = Mine().Count > 0;
                int tries = 0;
                foreach (var c in Mine())
                {
                    tries = Math.Max(tries, Chase(p, c, false, Sure(tierWant)));
                    if (!Ten(c)) ok = false; // every copy makes a 9 by the notebook's try 20, then a 10 by the tier's sure try
                }
                string got = string.Join(", ", Mine().Select(c => $"true {c.Grade} -> {(c.IsSlab ? $"slab {c.Slab}" : "Raw")}"));
                SellAll(p);
                trials.Add(Book(p, $"{packs:N0} packs, {got}", ok, tries));
            }
            Row($"pulled {why}: {Name(x.code)} {x.r} ({x.dp:N0} DP a pull) from {x.set.Info.Code} at {x.set.Price} DP, "
                + $"{want} pull{(want == 1 ? "" : "s")}, each graded to the sure try (try {Sure(tierWant)}) -> sell everything", trials,
                tiers: (GemTiers.Current.Of(x.code, x.r), tierWant));
        }
        if (pulls[0].pick is { } a)
        {
            // The luckiest pull: many seeds, each opening packs to its first pull at the tier A Starlight, graded to its first 10, all sold.
            var trials = new List<(string, int, int, bool, int)>();
            int cap = (int)Math.Min(5000, Math.Ceiling(6 / a.perPack));
            for (int k = 0; k < 3000; k++)
            {
                var p = Fresh(Salt(60_000 + k));
                var rng = new Random(seed * 7907 + k);
                int packs = 0;
                CardCopy? First() => p.Collection.CopiesOf(a.code).FirstOrDefault(c => c.Rarity == a.r && !c.IsKeepsake);
                while (First() == null && packs < cap && p.Spend(a.set.Sink, a.set.Price)) { p.OpenPack(a.set, rng, out _); packs++; }
                var c = First();
                if (c == null) continue;
                int tries = Chase(p, c, false, Sure(pulls[0].tier));
                SellAll(p);
                trials.Add(Book(p, $"pulled in pack {packs} (true {c.Grade}), a 10 after {tries} tries", Ten(c), tries));
            }
            Row($"pulled {Name(a.code)} {a.r}: the first pull, graded to its first 10, however lucky ({trials.Count} seeds) -> sell everything", trials,
                tiers: (GemTiers.Current.Of(a.code, a.r), pulls[0].tier));
        }
        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:0.0} s)");
        return bad;
    }
}
