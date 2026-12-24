using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// JAK-160 (docs/dev/RARITY-HUNT-SPEC-2026-12-24.md section 5): `--grading-test`, the Grading Desk's Shape A rules. The fee, the
/// turnarounds, the two notebook tracks (odds, sure tries, sharing, reset), the save line, old saves, a true 7, a cracked 10, a
/// keepsake, the tier table, determinism, the sell cap, and the fix round (the gem salt, one sure try at a time, huge counts). Each row fails without the rule it names. Must come first.
/// </summary>
public static class GradingTest
{
    private const uint Veiler = 97268402, BlueEyes = 89631139, Mst = 5318639;

    public static int Run(string root, string[] args)
    {
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var tiersBefore = GemTiers.Current;
        GemTiers.Use(GemTiers.Load(Path.Combine(root, "campaign", GemTiers.FileName)));
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        int none(uint _) => 0;
        int salt = 0;
        Profile Fresh()
        {
            var p = new Profile();
            p.Collection.Salt = unchecked((uint)(++salt) * 2654435761u + 160);
            p.Collection.CommonestOf = Commonest;
            p.Collection.Printings = printings;
            p.Earn(Ledger.Debug, 100_000_000);
            return p;
        }
        CardCopy Order(Profile p, uint code, Rarity r = Rarity.StarlightRare) =>
            UsedMarket.Order(p, code, r, 9999, printings, cards) ?? throw new InvalidOperationException($"{code} {r} can't be ordered");
        void Wait(Profile p, int duels) { for (int d = 0; d < duels; d++) p.NoteResult("grading-test", 0); }
        // One standard try: submit, wait its turnaround, collect. Returns the slab.
        int Try(Profile p, CardCopy c)
        {
            GradingDesk.Submit(p, c, false, none);
            Wait(p, GradingDesk.DuelsLeft(p, c));
            return GradingDesk.Collect(p, c);
        }
        var temp = Path.Combine(Path.GetTempPath(), $"ygo-grading-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            // ---- 1. The fee ----
            Console.WriteLine("1. The fee (spec 2.1):");
            var f = Fresh();
            var star = Order(f, BlueEyes);
            Check($"a Starlight's fee is 1,000 standard, 2,000 express (was 2,500 / 5,000): {GradingDesk.FeeFor(f.Collection, star, false):N0} / {GradingDesk.FeeFor(f.Collection, star, true):N0}",
                GradingDesk.FeeFor(f.Collection, star, false) == 1000 && GradingDesk.FeeFor(f.Collection, star, true) == 2000);
            Check("the steps: 100 under 300, 300 under 900, 1,000 from 900 up (no step above)",
                GradingDesk.Fee(299) == 100 && GradingDesk.Fee(300) == 300 && GradingDesk.Fee(899) == 300 && GradingDesk.Fee(900) == 1000
                && GradingDesk.Fee(1999) == 1000 && GradingDesk.Fee(2000) == 1000 && GradingDesk.Fee(2500) == 1000 && GradingDesk.Fee(100000) == 1000);

            // ---- 2. Turnaround ----
            Console.WriteLine("2. Turnaround (spec 2.2):");
            var t = Fresh();
            var tc = Order(t, BlueEyes);
            int d0 = t.DuelsPlayed;
            GradingDesk.Submit(t, tc, false, none);
            bool first3 = tc.ReadyAt == d0 + 3 && GradingDesk.DuelsLeft(t, tc) == 3;
            Wait(t, 2);
            bool notYet = !GradingDesk.IsReady(t, tc);
            Wait(t, 1);
            GradingDesk.Collect(t, tc);
            Check($"a first submission is away 3 duels ({GradingDesk.Turnaround})", first3 && notYet && tc.IsSlab);
            int d1 = t.DuelsPlayed;
            bool before1 = GradingDesk.TurnaroundFor(tc) == 1;
            GradingDesk.Submit(t, tc, false, none);
            Check($"a cracked slab sent back standard is away 1 duel (ReadyAt {tc.ReadyAt}, duels {d1}); the speed card said so before the submit",
                before1 && tc.ReadyAt == d1 + 1 && GradingDesk.DuelsLeft(t, tc) == 1 && tc.Floor > 0);
            Wait(t, 1);
            GradingDesk.Collect(t, tc);
            GradingDesk.Crack(t, tc);
            int d2 = t.DuelsPlayed;
            GradingDesk.Submit(t, tc, false, none);
            Check("a copy cracked earlier (Raw, Floor above 0) is a regrade too: 1 duel", tc.ReadyAt == d2 + 1);
            var raw = Order(t, Veiler);
            Check("a Raw copy never slabbed: 3", GradingDesk.TurnaroundFor(raw) == 3);

            // ---- 3. Tries for a 9 ----
            Console.WriteLine("3. Tries for a 9 (spec 2.3; 1 in 10 for a Near Mint 8, sure by try 20):");
            const int trials = 3000;
            var nineTries = new List<int>();
            var slab9s = new List<(Profile p, CardCopy c)>();
            for (int i = 0; i < trials; i++)
            {
                var p = Fresh();
                var c = Order(p, BlueEyes);
                int n = 0;
                while (c.Slab < 9 && n < 200) { GradingDesk.Submit(p, c, true, none); n++; }
                nineTries.Add(n);
                slab9s.Add((p, c));
            }
            double firstNine = nineTries.Count(n => n == 1) / (double)trials, atSure = nineTries.Count(n => n == 20) / (double)trials;
            Check($"an ordered copy's first try is a 9 {firstNine:P1} of the time (1 in 10)", Math.Abs(firstNine - 0.10) < 0.02);
            Check($"no copy needs more than 20 tries (max {nineTries.Max()}); {atSure:P1} reach the sure try 20 ((9/10)^19 = 13.5%)",
                nineTries.Max() == 20 && Math.Abs(atSure - Math.Pow(0.9, 19)) < 0.025);
            Check($"mean tries to a 9 {nineTries.Average():0.00} (expected (1 - 0.9^20) / 0.1 = {(1 - Math.Pow(0.9, 20)) / 0.1:0.00})",
                Math.Abs(nineTries.Average() - (1 - Math.Pow(0.9, 20)) / 0.1) < 0.35);
            Check("every slab 9 left the notebook's nine count at 0", slab9s.All(s => s.p.Notebook.Of(BlueEyes, Rarity.StarlightRare).Nines == 0 && s.c.Slab == 9));

            // ---- 4. Gem tries, by tier ----
            Console.WriteLine("4. Gem tries from a slab 9 (spec 2.3, 2.4):");
            foreach (var (code, tier) in new[] { (Veiler, GemTier.A), (BlueEyes, GemTier.B), (Mst, GemTier.C) })
            {
                var (oneIn, sureBy) = GemTiers.Odds(tier);
                var gemTries = new List<int>();
                for (int i = 0; i < trials; i++)
                {
                    var p = Fresh();
                    var c = Order(p, code);
                    while (c.Slab < 9) GradingDesk.Submit(p, c, true, none);
                    int n = 0;
                    while (c.Slab < 10 && n < 500)
                    {
                        if (!GradingDesk.GemTry(c)) break;
                        GradingDesk.Submit(p, c, true, none);
                        n++;
                    }
                    gemTries.Add(c.Slab == 10 ? n : -1);
                }
                double first = gemTries.Count(n => n == 1) / (double)trials, sure = gemTries.Count(n => n == sureBy) / (double)trials;
                double expectSure = Math.Pow(1 - 1.0 / oneIn, sureBy - 1);
                Check($"{cards.Get(code)?.Name} Starlight is tier {GradingDesk.Tier(new CardCopy { Code = code, Rarity = Rarity.StarlightRare })} (want {tier}); every ordered copy reaches a 10 "
                      + $"({gemTries.Count(n => n > 0)}/{trials}; the old desk: never)", GemTiers.Current.Of(code, Rarity.StarlightRare) == tier && gemTries.All(n => n > 0));
                Check($"  tier {tier}: first gem try lands {first:P2} (1 in {oneIn} = {1.0 / oneIn:P2}); max {gemTries.Max()} tries (sure by {sureBy}); {sure:P1} reach the sure try ({expectSure:P1})",
                    Math.Abs(first - 1.0 / oneIn) < 1.0 / oneIn * 0.45 + 0.004 && gemTries.Max() == sureBy && Math.Abs(sure - expectSure) < 0.03);
            }

            // ---- 5. The notebook: shared by copies, per rarity, reset on a landing ----
            Console.WriteLine("5. Odile's notebook (spec 2.3):");
            {
                var p = Fresh();
                var a = Order(p, Mst);
                while (a.Slab < 9) GradingDesk.Submit(p, a, true, none);
                var b = Order(p, Mst);
                int misses = 0;
                while (misses < 3)
                {
                    GradingDesk.Submit(p, a, true, none);
                    if (a.Slab == 10) { GradingDesk.Crack(p, a); a.Floor = 9; a.Slab = 0; continue; } // keep it a gem chase (a hand-made floor 9)
                    misses++;
                }
                var page = p.Notebook.Of(Mst, Rarity.StarlightRare);
                Check($"three missed gem tries on one copy show on the other copy of that printing: next gem try {GradingDesk.NextGemTry(p, b)} (page {page.Gems})",
                    page.Gems >= 3 && GradingDesk.NextGemTry(p, b) == page.Gems + 1);
                Check("another rarity of the same card has its own page (0)", p.Notebook.Of(Mst, Rarity.UltraRare).Gems == 0 && p.Notebook.Of(Mst, Rarity.UltraRare).Nines == 0);
                p.Notebook.Set(Mst, Rarity.StarlightRare, new GradeNotebook.Page { Gems = 99 });
                bool sureNext = GradingDesk.SureNext(p, a);
                GradingDesk.Submit(p, a, true, none);
                Check($"the sure try (try 100 for tier C) lands a 10 and resets the count: {a.Slab}, count {p.Notebook.Of(Mst, Rarity.StarlightRare).Gems}",
                    sureNext && a.Slab == 10 && p.Notebook.Of(Mst, Rarity.StarlightRare).Gems == 0);
                var n9 = Order(p, Veiler);
                p.Notebook.Set(Veiler, Rarity.StarlightRare, new GradeNotebook.Page { Nines = 19 });
                bool sure9 = GradingDesk.SureNext(p, n9);
                GradingDesk.Submit(p, n9, true, none);
                Check($"try 20 for a 9 is sure: an ordered 8 comes back {n9.Slab}; the nine count 0", sure9 && n9.Slab == 9 && p.Notebook.Of(Veiler, Rarity.StarlightRare).Nines == 0);
            }

            // ---- 6. The save line ----
            Console.WriteLine("6. The save line (spec 2.5):");
            {
                var p = Fresh();
                var c = Order(p, BlueEyes);
                p.Notebook.Set(BlueEyes, Rarity.StarlightRare, new GradeNotebook.Page { Nines = 7, Gems = 12 });
                p.Notebook.Set(Mst, Rarity.UltraRare, new GradeNotebook.Page { Nines = 2 });
                var path = Path.Combine(temp, "nb.txt");
                p.Save(path, backup: false);
                var lines = File.ReadAllLines(path);
                var back = Profile.Load(path)!;
                Check($"written as \"{lines.FirstOrDefault(l => l.StartsWith("notebook "))}\" and read back",
                    lines.Contains($"notebook {BlueEyes} StarlightRare 7 12") && lines.Contains($"notebook {Mst} UltraRare 2 0")
                    && back.Notebook.Of(BlueEyes, Rarity.StarlightRare).Gems == 12 && back.Notebook.Of(BlueEyes, Rarity.StarlightRare).Nines == 7 && back.Notebook.Pages.Count == 2);
                var old = Path.Combine(temp, "old.txt");
                File.WriteAllLines(old, lines.Where(l => !l.StartsWith("notebook ")));
                var oldBack = Profile.Load(old)!;
                Check("an old save (no notebook line) loads with every count 0 and its copies", oldBack.Notebook.Pages.Count == 0 && oldBack.Collection.All.Count() == back.Collection.All.Count());
                var odd = Path.Combine(temp, "odd.txt");
                File.WriteAllLines(odd, lines.Where(l => !l.StartsWith("notebook ")).Concat(new[]
                {
                    "notebook", "notebook 12 StarlightRare", "notebook x StarlightRare 1 1", "notebook 12 Bogus 1 1", "notebook 0 StarlightRare 4 4",
                    $"notebook {Mst} StarlightRare -5 3", $"notebook {Veiler} StarlightRare 4 1", $"notebook {Veiler} StarlightRare 2 9",
                }));
                var oddBack = Profile.Load(odd)!;
                Check("malformed lines are skipped, a negative count reads 0, a printing on two lines keeps the larger of each",
                    oddBack.Notebook.Pages.Count == 2 && oddBack.Notebook.Of(Mst, Rarity.StarlightRare).Nines == 0 && oddBack.Notebook.Of(Mst, Rarity.StarlightRare).Gems == 3
                    && oddBack.Notebook.Of(Veiler, Rarity.StarlightRare).Nines == 4 && oddBack.Notebook.Of(Veiler, Rarity.StarlightRare).Gems == 9);
                var table = CardRenumbers.Parse($"777 {BlueEyes}\n");
                var mapped = table.SaveLines(new[] { "notebook 777 StarlightRare 3 4", "notebook 777 UltraRare 777 777" });
                Check($"a renumbered card's line maps its code only: \"{mapped[0]}\", \"{mapped[1]}\"",
                    mapped[0] == $"notebook {BlueEyes} StarlightRare 3 4" && mapped[1] == $"notebook {BlueEyes} UltraRare 777 777"
                    && CardRenumbers.KeysWithIds.Contains(GradeNotebook.Key) && !CardRenumbers.KeysWithoutIds.Contains(GradeNotebook.Key));
                var empty = Fresh();
                var emptyPath = Path.Combine(temp, "empty.txt");
                empty.Save(emptyPath, backup: false);
                Check("a profile with no counts writes no notebook line", !File.ReadAllLines(emptyPath).Any(l => l.StartsWith("notebook")));
            }

            // ---- 7. Old saves' slabs, true 7s, cracked 10s, keepsakes ----
            Console.WriteLine("7. Old slabs, a true 7, a cracked 10, a keepsake:");
            {
                var p = Fresh();
                var oldSlab = new CardCopy { Code = Mst, Rarity = Rarity.StarlightRare, Grade = 8, Slab = 9, Floor = 0, Submissions = 4, Paid = 20000, Seed = 4242, Id = p.Collection.NextId++, Source = CopySource.Shop };
                p.Collection.Insert(oldSlab);
                bool gemFirst = GradingDesk.GemTry(oldSlab) && !GradingDesk.NineTry(oldSlab);
                GradingDesk.Submit(p, oldSlab, true, none);
                var page = p.Notebook.Of(Mst, Rarity.StarlightRare);
                Check($"an old save's slab 9 (Floor 0) starts gem tries at once: floor {oldSlab.Floor}, slab {oldSlab.Slab}, gem count {page.Gems}",
                    gemFirst && oldSlab.Floor == 9 && (oldSlab.Slab == 10 ? page.Gems == 0 : page.Gems == 1));
                var seven = new CardCopy { Code = Veiler, Rarity = Rarity.StarlightRare, Grade = 7, Paid = 1000, Seed = 777, Id = p.Collection.NextId++, Source = CopySource.Pack };
                p.Collection.Insert(seven);
                // A true 7 counts like any copy (the notebook can't tell it from an 8): its count moves on each try, it never makes
                // a 9 by its own roll, and the sure try 20 lifts it to a 9.
                bool counts = GradingDesk.NineTry(seven);
                var sevenCounts = new List<int>();
                int beforeSure = 0;
                for (int i = 0; i < 19; i++)
                {
                    GradingDesk.Submit(p, seven, true, none);
                    beforeSure = Math.Max(beforeSure, seven.Slab);
                    sevenCounts.Add(p.Notebook.Of(Veiler, Rarity.StarlightRare).Nines);
                }
                bool sure7 = GradingDesk.SureNext(p, seven);
                GradingDesk.Submit(p, seven, true, none);
                Check($"a true 7 counts in the notebook like an 8 (counts {string.Join(",", sevenCounts.Take(5))}...{sevenCounts.Last()}), never slabs above 8 by its own roll "
                      + $"(best {beforeSure} in 19 tries), and the sure try 20 lifts it to {seven.Slab} (count {p.Notebook.Of(Veiler, Rarity.StarlightRare).Nines})",
                    counts && sevenCounts.SequenceEqual(Enumerable.Range(1, 19)) && beforeSure <= 8 && sure7 && seven.Slab == 9 && p.Notebook.Of(Veiler, Rarity.StarlightRare).Nines == 0);
                var worn = new CardCopy { Code = Veiler, Rarity = Rarity.SecretRare, Grade = 2, Paid = 300, Seed = 21, Id = p.Collection.NextId++, Source = CopySource.Used };
                var near = new CardCopy { Code = Veiler, Rarity = Rarity.SecretRare, Grade = 8, Paid = 300, Seed = 22, Id = p.Collection.NextId++, Source = CopySource.Used };
                Check("a worn copy's and a Near Mint 8's next try look the same to the screen (NineTry, SureNext, NextNineTry)",
                    GradingDesk.NineTry(worn) == GradingDesk.NineTry(near) && GradingDesk.SureNext(p, worn) == GradingDesk.SureNext(p, near)
                    && GradingDesk.NextNineTry(p, worn) == GradingDesk.NextNineTry(p, near));
                var ten = new CardCopy { Code = BlueEyes, Rarity = Rarity.StarlightRare, Grade = 8, Slab = 10, Floor = 10, Paid = 1000, Seed = 1010, Id = p.Collection.NextId++, Source = CopySource.Shop };
                p.Collection.Insert(ten);
                p.Notebook.Set(BlueEyes, Rarity.StarlightRare, new GradeNotebook.Page { Nines = 3, Gems = 5 });
                for (int i = 0; i < 10; i++) GradingDesk.Submit(p, ten, true, none);
                var bp = p.Notebook.Of(BlueEyes, Rarity.StarlightRare);
                Check("a cracked 10 always comes back 10 and leaves the notebook alone", ten.Slab == 10 && bp.Nines == 3 && bp.Gems == 5 && !GradingDesk.GemTry(ten) && !GradingDesk.NineTry(ten));
                var keep = new CardCopy { Code = BlueEyes, Rarity = Rarity.StarlightRare, Grade = 8, Slab = 9, Paid = 0, Seed = 99, Id = p.Collection.NextId++, Source = CopySource.Starter, Keepsake = Keepsakes.GusAlbum };
                p.Collection.Insert(keep);
                int dp = p.Dp;
                Check("a keepsake slab 9 can't go in: no DP, no try, no count", GradingDesk.Submit(p, keep, true, none) == 0 && p.Dp == dp && keep.Slab == 9 && keep.Submissions == 0
                      && !GradingDesk.GemTry(keep) && p.Notebook.Of(BlueEyes, Rarity.StarlightRare).Gems == 5);
                var away = new CardCopy { Code = Veiler, Rarity = Rarity.StarlightRare, Grade = 8, Floor = 9, ReadyAt = p.DuelsPlayed + 3, Paid = 5000, Seed = 31, Id = p.Collection.NextId++, Source = CopySource.Shop };
                p.Collection.Insert(away);
                var awayPath = Path.Combine(temp, "away.txt");
                p.Save(awayPath, backup: false);
                var awayBack = Profile.Load(awayPath)!;
                var awayCopy = awayBack.Collection.All.First(c => c.Id == away.Id);
                Check("a copy at the desk in a save keeps its saved return duel (3 left, though a regrade now takes 1)", GradingDesk.DuelsLeft(awayBack, awayCopy) == 3);
            }

            // ---- 8. Determinism ----
            Console.WriteLine("8. Reloading never rerolls:");
            {
                // Mid-chase: a slab 9 with gem tries in the notebook (near its sure try), sent standard and saved while away. The
                // run that never reloads and three reloads of that save must give the same slabs and notebook to the end.
                var p = Fresh();
                var c = Order(p, BlueEyes);
                while (c.Slab < 9) GradingDesk.Submit(p, c, true, none);
                p.Notebook.Set(BlueEyes, Rarity.StarlightRare, new GradeNotebook.Page { Nines = 4, Gems = 55 });
                GradingDesk.Submit(p, c, false, none);
                var path = Path.Combine(temp, "det.txt");
                p.Save(path, backup: false);
                string Run(Profile q)
                {
                    var qc = q.Collection.All.First(x => x.Id == c.Id);
                    var seq = new List<int>();
                    Wait(q, 1);
                    seq.Add(GradingDesk.Collect(q, qc));
                    for (int i = 0; i < 12 && qc.Slab < 10; i++) seq.Add(Try(q, qc));
                    var pg = q.Notebook.Of(BlueEyes, Rarity.StarlightRare);
                    return string.Join(",", seq) + $"|{pg.Nines}/{pg.Gems}|{qc.Submissions}";
                }
                var results = Enumerable.Range(0, 3).Select(_ => Run(Profile.Load(path)!)).ToList();
                string straight = Run(p);
                Check($"a save taken mid-chase (gem count 55) reloads to the same tries as the run that never reloaded ({straight}), three times over",
                    results.All(r => r == straight) && File.ReadAllLines(path).Contains($"notebook {BlueEyes} StarlightRare 4 55"));
            }

            // ---- 9. Tiers ----
            Console.WriteLine("9. The tier table (spec 2.4):");
            {
                var catalog = new PackCatalog(printings, cards);
                var dp = GemTiers.DpPerPull(catalog);
                double D(uint code) => dp.TryGetValue((code, Rarity.StarlightRare), out var v) ? v : double.PositiveInfinity;
                Check($"DP per pull: Effect Veiler {D(Veiler):N0} (doc 144,000), Blue-Eyes {D(BlueEyes):N0} (960,000), Mystical Space Typhoon {D(Mst):N0} (about 8,400,000)",
                    Math.Abs(D(Veiler) - 144_000) < 3000 && Math.Abs(D(BlueEyes) - 960_000) < 20000 && Math.Abs(D(Mst) - 8_400_000) < 200_000);
                Check($"campaign/{GemTiers.FileName} is loaded ({GemTiers.Current.Count:N0} A and B printings) and matches the computed table on every one",
                    GemTiers.Current.Count > 20000 && dp.All(x => GemTiers.Current.Of(x.Key.code, x.Key.rarity) == GemTiers.ForDpPerPull(x.Value))
                    && GemTiers.Current.Listed.All(x => dp.ContainsKey(x.Key)));
                Check("a printing in no booster is C (Blue-Eyes Ultimate Rare; an unknown card)",
                    !dp.ContainsKey((BlueEyes, Rarity.UltimateRare)) && GemTiers.Current.Of(BlueEyes, Rarity.UltimateRare) == GemTier.C && GemTiers.Current.Of(1, Rarity.Common) == GemTier.C);
                Check("the thresholds: under 250,000 A, under 2,000,000 B, else C",
                    GemTiers.ForDpPerPull(249_999) == GemTier.A && GemTiers.ForDpPerPull(250_000) == GemTier.B && GemTiers.ForDpPerPull(1_999_999) == GemTier.B
                    && GemTiers.ForDpPerPull(2_000_000) == GemTier.C && GemTiers.ForDpPerPull(double.PositiveInfinity) == GemTier.C);
                var parsed = GemTiers.Parse("# comment\n5 StarlightRare A 10\n5 StarlightRare B 10\n6 SecretRare C\n6 SecretRare A\n7 Bogus A\n8 UltraRare Z\n9 UltraRare B # trailing\r\nx Common A\n");
                Check("the file's grammar: the first line for a printing stands (a C line too), bad rarities and tiers skipped, comments and CR ignored",
                    parsed.Of(5, Rarity.StarlightRare) == GemTier.A && parsed.Of(6, Rarity.SecretRare) == GemTier.C && parsed.Of(9, Rarity.UltraRare) == GemTier.B
                    && parsed.Count == 2 && GemTiers.Load(Path.Combine(temp, "nope.txt")).Count == 0);
                Check("with no table every printing is C (1 in 65, sure by 100)", GemTiers.Empty.Of(Veiler, Rarity.StarlightRare) == GemTier.C && GemTiers.Odds(GemTier.C) == (65, 100)
                      && GemTiers.Odds(GemTier.A) == (20, 30) && GemTiers.Odds(GemTier.B) == (40, 65));
            }

            // ---- 10. Selling a chased 10 ----
            Console.WriteLine("10. A Gem Mint 10 from an order still sells at a loss:");
            {
                int worst = int.MinValue;
                for (int i = 0; i < 300; i++)
                {
                    var p = Fresh();
                    int dpStart = p.Dp;
                    var c = Order(p, Veiler);
                    while (c.Slab < 10) Try(p, c);
                    int price = p.Collection.SellPrice(c);
                    int got = SellDesk.Sell(p, c, none);
                    worst = Math.Max(worst, p.Dp - dpStart);
                    if (got != price || price > c.Paid / 2 || price > 3750) { worst = int.MaxValue; break; }
                }
                Check($"300 ordered Veilers graded to a 10 and sold: the best ends {worst:N0} DP (never above 0; a 10 sells for at most 3,750, half its Paid)", worst < 0);
            }

            // ---- 11. The fix round (JAK-160 evidence pass) ----
            Console.WriteLine("11. The fix round: the gem roll's own salt, one sure try at a time, huge counts:");
            {
                // The gem roll is its own hash, not the grade roll's: on a true 8 cracked from a slab 9 (tier A, 1 in 20) the
                // grade roll can't show (the floor is 9), so a 10 is the gem roll alone. With the grade roll's salt the gem
                // roll would be the grade roll's own number: a 10 exactly when that number is a multiple of 20.
                var p = Fresh();
                int inA = 0, landA = 0, inB = 0, landB = 0;
                var landed = new List<int>();
                for (int i = 0; i < 4000; i++)
                {
                    var c = new CardCopy { Code = Veiler, Rarity = Rarity.StarlightRare, Grade = 8, Floor = 9, Seed = Hash.Mix(160, (uint)i), Paid = 1000, Id = p.Collection.NextId++, Source = CopySource.Shop };
                    p.Collection.Insert(c);
                    p.Notebook.Set(Veiler, Rarity.StarlightRare, default);
                    uint gradeRoll = Hash.Mix(c.Seed, 0x9E3779B9u, 0) % 100;
                    GradingDesk.Submit(p, c, true, none);
                    bool ten = c.Slab == 10;
                    if (ten && landed.Count < 5) landed.Add(i);
                    if (gradeRoll % 20 == 0) { inA++; if (ten) landA++; } else { inB++; if (ten) landB++; }
                }
                double rateA = landA / (double)inA, rateB = landB / (double)inB;
                Check($"the gem roll is apart from the grade roll: a 10 lands {rateA:P1} of the {inA} tries whose grade roll is a multiple of 20 and {rateB:P1} of the other {inB} (both 1 in 20; one salt for both: 100% and 0%)",
                    Math.Abs(rateA - 0.05) < 0.05 && Math.Abs(rateB - 0.05) < 0.015);
                Check($"the gem roll pinned: seeds Hash.Mix(160, i) land a 10 on their first gem try first at i = {string.Join(", ", landed)}",
                    landed.SequenceEqual(new[] { 1, 9, 26, 33, 54 }));

                // One sure try at a time: a slab 9 sent standard on the sure try keeps it; a second copy of that printing can't
                // go in (or show "sure") until it is back. (The probe: X and Y both showed "10: sure"; X went standard, Y express
                // took the 10, and X came back "try 1".)
                var q = Fresh();
                CardCopy Nine9(uint seed) { var c = new CardCopy { Code = Mst, Rarity = Rarity.StarlightRare, Grade = 8, Slab = 9, Floor = 9, Seed = seed, Paid = 5000, Id = q.Collection.NextId++, Source = CopySource.Shop }; q.Collection.Insert(c); return c; }
                var x = Nine9(5001);
                var y = Nine9(5002);
                q.Notebook.Set(Mst, Rarity.StarlightRare, new GradeNotebook.Page { Gems = 99 });
                bool bothSure = GradingDesk.SureNext(q, x) && GradingDesk.SureNext(q, y);
                GradingDesk.Submit(q, x, false, none);
                int dpY = q.Dp;
                string refusal = GradingDesk.Blocked(q, y, true, none) ?? "none";
                bool yRefused = !GradingDesk.SureNext(q, y) && GradingDesk.Blocked(q, y, true, none) == GradingDesk.SureAtDeskRefusal
                    && GradingDesk.Blocked(q, y, false, none) == GradingDesk.SureAtDeskRefusal && GradingDesk.Submit(q, y, true, none) == 0 && q.Dp == dpY && y.Slab == 9 && y.Submissions == 0;
                bool xStillSure = GradingDesk.SureNext(q, x) && GradingDesk.SureAtDesk(q, y) == x;
                Wait(q, GradingDesk.DuelsLeft(q, x));
                int xBack = GradingDesk.Collect(q, x);
                bool yFree = GradingDesk.Blocked(q, y, true, none) == null && !GradingDesk.SureNext(q, y) && GradingDesk.NextGemTry(q, y) == 1;
                Check($"two slab 9s on the sure gem try: X sent standard keeps it (comes back {xBack}), Y meanwhile shows no \"sure\" and is refused (\"{refusal}\"), no DP taken; once X is back Y goes in on try 1",
                    bothSure && yRefused && xStillSure && xBack == 10 && yFree);
                // Not the sure try: a second copy goes in as before (both standard: tries 51 and 52 in the order they come back).
                q.Notebook.Set(Mst, Rarity.StarlightRare, new GradeNotebook.Page { Gems = 50 });
                var z = Nine9(5003);
                GradingDesk.Submit(q, z, false, none);
                bool zFree = GradingDesk.Blocked(q, y, false, none) == null && GradingDesk.Submit(q, y, false, none) == 0 && y.AtDesk;
                Check("off the sure try, a second copy of the printing goes in beside the first", zFree && z.AtDesk);
                // The tracks are apart: a Raw copy on its sure try for a 9 at the desk refuses another Raw copy, not a slab 9.
                var r = Fresh();
                var raw1 = Order(r, BlueEyes);
                var raw2 = Order(r, BlueEyes);
                var slab9 = new CardCopy { Code = BlueEyes, Rarity = Rarity.StarlightRare, Grade = 8, Slab = 9, Floor = 9, Seed = 77, Paid = 5000, Id = r.Collection.NextId++, Source = CopySource.Shop };
                r.Collection.Insert(slab9);
                r.Notebook.Set(BlueEyes, Rarity.StarlightRare, new GradeNotebook.Page { Nines = 19, Gems = 1 });
                GradingDesk.Submit(r, raw1, false, none);
                Check("the sure try for a 9 at the desk refuses a second Raw copy of the printing, not its slab 9 (the gem count is its own)",
                    GradingDesk.Blocked(r, raw2, true, none) == GradingDesk.SureAtDeskRefusal && !GradingDesk.SureNext(r, raw2) && GradingDesk.Blocked(r, slab9, true, none) == null);

                // Huge counts: a hand-edited 2,147,483,647 reads as the cap, so "try n" never overflows and the sure try lands.
                var big = Path.Combine(temp, "big.txt");
                var h = Fresh();
                var hc = new CardCopy { Code = Veiler, Rarity = Rarity.StarlightRare, Grade = 8, Slab = 9, Floor = 9, Seed = 9, Paid = 5000, Id = h.Collection.NextId++, Source = CopySource.Shop };
                h.Collection.Insert(hc);
                h.Save(big, backup: false);
                File.AppendAllLines(big, new[] { $"notebook {Veiler} StarlightRare 2147483647 2147483647" });
                var hb = Profile.Load(big)!;
                var hbc = hb.Collection.All.First(c => c.Id == hc.Id);
                hb.Earn(Ledger.Debug, 100_000);
                int nextGem = GradingDesk.NextGemTry(hb, hbc), nextNine = GradingDesk.NextNineTry(hb, hbc);
                bool sureBig = GradingDesk.SureNext(hb, hbc);
                GradingDesk.Submit(hb, hbc, true, none);
                var set = new GradeNotebook();
                set.Set(1, Rarity.Common, new GradeNotebook.Page { Nines = int.MaxValue, Gems = int.MaxValue });
                Check($"a count of 2,147,483,647 in a save reads {hb.Notebook.Of(Veiler, Rarity.StarlightRare).Nines:N0}: the next tries are {nextNine:N0} and {nextGem:N0} (not negative), the sure gem try lands a {hbc.Slab}",
                    nextGem == GradeNotebook.MaxCount + 1 && nextNine == GradeNotebook.MaxCount + 1 && sureBig && hbc.Slab == 10
                    && hb.Notebook.Of(Veiler, Rarity.StarlightRare).Gems == 0 && set.Of(1, Rarity.Common).Nines == GradeNotebook.MaxCount && set.Of(1, Rarity.Common).Gems == GradeNotebook.MaxCount);
            }
        }
        finally
        {
            GemTiers.Use(tiersBefore);
            try { Directory.Delete(temp, true); } catch (IOException) { }
        }
        Console.WriteLine($"\nGrading test: {passed} passed, {failures} failed.");
        return failures == 0 ? 0 : 1;
    }
}
