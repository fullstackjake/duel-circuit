using System.Diagnostics;
using System.Reflection;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// `--album-test [save file]`: the Album's engine (JAK-39, docs/dev/ALBUM-SPEC-2026-11-29.md Part E, <see cref="AlbumIndex"/>).
/// Parity with the shop's set count for every shop set (<see cref="CardUnlocks.Progress"/>, <see cref="CardUnlocks.CheckSets"/>),
/// Every rarity (only copies printed in that set), sealed sets by year and by level, theme checklists and their sealed
/// pockets, ghosts carry no text, every sort order and filter, Every-copy counts, Themes, Related, the `album` save line,
/// and Build's time on a 20,000-copy collection; the front page, the Champion's shelf and the slab case (JAK-40,
/// <see cref="AlbumFront"/>: save lines, pruning and its notes, plates, Odile's picks, stands, the case, and the protections
/// in Ante, Sell spares and the bond trade). A save file given after the flag is read (never written) and checked for
/// parity too.
/// </summary>
public static class AlbumTest
{
    /// <summary>Build's budget at 20,000 copies (docs/dev/BINDER-DESIGN-2026-11-29.md section 7: 300 ms [placeholder]).</summary>
    public const int BudgetMs = 300;

    public static int Run(ICardDataProvider cards, string root, string? savePath)
    {
        int failures = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) failures++;
        }

        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, cards);
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var featured = FeaturedShelves.Load(Path.Combine(root, "campaign", FeaturedShelves.FileName));
        var archetypes = Archetypes.Load(Path.Combine(root, "vendor", "CardScripts", "archetype_setcode_constants.lua"));
        var texts = VersionSetup.Load(cards, root);
        var unlocks = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), _ => null, catalog);
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        Console.WriteLine($"Album: {catalog.Sets.Count} shop sets, {archetypes.Count} archetype names, {texts.Rows.Count()} text rows.");

        Profile Fresh(uint salt)
        {
            var p = new Profile { Dp = 5000 };
            p.Collection.Salt = salt;
            p.Collection.CommonestOf = Commonest;
            p.Collection.Texts = texts;
            p.Collection.Printings = printings;
            return p;
        }
        // A copy made by hand: its rarity, true grade, slab, printing (set code, "" for none) and source.
        CardCopy Put(Profile p, uint code, Rarity rarity, int grade = 8, int slab = 0, string set = "", string printed = "", CopySource source = CopySource.Shop, int paid = 40)
        {
            var c = p.Collection.NewCopy(code, rarity, source);
            c.Grade = grade;
            c.Slab = slab;
            c.Paid = paid;
            if (set.Length > 0) p.Collection.Stamp(c, set, printed.Length > 0 ? printed : "2002-01");
            p.Collection.Insert(c);
            return c;
        }
        var empty = new HashSet<int>();
        int None(uint _) => 0;
        AlbumIndex Index(Profile p, int year = 9999, ShopShelves? shelves = null, ISet<int>? pins = null, Func<uint, int>? needed = null) =>
            AlbumIndex.Build(p, cards, printings, catalog, shelves, year, pins ?? empty, needed ?? None, archetypes);
        uint Code(string name) => cards.All.First(c => c.Name == name && c.Alias == 0).Code;
        string Name(uint code) => cards.Get(code)?.Name ?? code.ToString();
        // A card's first printing date by set name, worked out apart from the album (PrintingIndex.DateOf, the earliest).
        string FirstByName(uint code) => printings.Of(code, cards.Get(code)?.Alias ?? 0).Select(printings.DateOf).Where(d => d.Length > 0).DefaultIfEmpty("").Min(StringComparer.Ordinal)!;

        var coldTimer = Stopwatch.StartNew();
        Index(Fresh(1));
        Console.WriteLine($"First Build in this process (an empty collection; it includes the one-time set numbering table): {coldTimer.ElapsedMilliseconds} ms.");

        // ---- 1. Parity with the shop's count, every shop set ------------------------------------------------------------
        Console.WriteLine("\nParity with CardUnlocks.Progress (the shop row's 41/144), every shop set:");
        var parity = Fresh(0xA1B0);
        {
            var given = new HashSet<uint>();
            for (int i = 0; i < catalog.Sets.Count; i++)
            {
                var set = catalog.Sets[i];
                foreach (var pair in set.Pool)
                    foreach (var code in pair.Value)
                        if ((i % 9 == 0 || Hash.Mix(code, (uint)i) % 3 == 0) && given.Add(code))
                            Put(parity, code, pair.Key, set: printings.Of(code).Where(p => PrintingIndex.SetPrefix(p.SetCode) == set.Info.Code).Select(p => p.SetCode).FirstOrDefault() ?? "");
            }
        }
        int ParityFailures(Profile p, AlbumIndex index, string label)
        {
            int bad = 0, full = 0;
            var codes = catalog.Sets.Select(s => s.Info.Code).Distinct().ToList();
            foreach (var list in index.Sets)
            {
                var (owned, total) = unlocks.Progress(p, list.Set.Info.Code);
                bool ok = list.Owned == owned && list.Total == total && list.Slots.Count == total && list.Slots.Count(s => s.Owned) == owned
                          && list.Slots.Where(s => s.Owned).All(s => p.Collection.Owns(s.Code)) && list.Complete == (total > 0 && owned == total);
                if (list.Complete) full++;
                if (!ok)
                {
                    if (bad < 5) Console.WriteLine($"    {label} {list.Set.Info.Code}: album {list.Owned}/{list.Total} ({list.Slots.Count} pockets), shop {owned}/{total}");
                    bad++;
                }
            }
            Check($"{label}: {index.Sets.Count} checklists, one per shop set ({codes.Count}); each one's owned pockets == Progress and pockets == its total ({bad} differ; {full} full)",
                bad == 0 && index.Sets.Count == codes.Count && index.Sets.Select(s => s.Set.Info.Code).Distinct().Count() == codes.Count);
            return bad;
        }
        var parityIndex = Index(parity);
        ParityFailures(parity, parityIndex, "a collection over every set");
        var paidBefore = parity.Collection.Total;
        var completed = unlocks.CheckSets(parity);
        var afterSets = Index(parity);
        var fullSets = afterSets.Sets.Where(s => unlocks.Progress(parity, s.Set.Info.Code) is var pr && pr.total > 0 && pr.owned == pr.total).ToList();
        Check($"after CheckSets ({completed.Count} sets paid), every set whose Progress is full is Complete and in SetsDone ({fullSets.Count}), and no other set is Complete",
            completed.Count > 0 && fullSets.All(s => s.Complete && parity.SetsDone.ContainsKey(s.Set.Info.Code))
            && afterSets.Sets.Where(s => s.Complete).All(s => fullSets.Contains(s)) && afterSets.Stats.SetsComplete == fullSets.Count);
        ParityFailures(parity, afterSets, "after CheckSets' framed copies");

        // ---- 2. Every rarity: only copies printed in that set ------------------------------------------------------------
        Console.WriteLine("\nEvery rarity counts only copies printed in that set (owner decision 5):");
        {
            // A card in two shop sets' pools at the same rarity, each with a real printing.
            (uint code, Rarity rarity, PackSet a, PackSet b, string setA, string setB)? pick = null;
            foreach (var a in catalog.Sets)
            {
                foreach (var pair in a.Pool)
                {
                    foreach (var code in pair.Value)
                    {
                        var b = catalog.Sets.FirstOrDefault(s => s != a && s.Info.Code != a.Info.Code && s.Pool.TryGetValue(pair.Key, out var l) && l.Contains(code));
                        if (b == null) continue;
                        var pa = printings.Of(code).Where(p => PrintingIndex.SetPrefix(p.SetCode) == a.Info.Code && p.Rarity == pair.Key).Select(p => p.SetCode).FirstOrDefault();
                        var pb = printings.Of(code).Where(p => PrintingIndex.SetPrefix(p.SetCode) == b.Info.Code && p.Rarity == pair.Key).Select(p => p.SetCode).FirstOrDefault();
                        if (pa == null || pb == null || !pa.Contains("-EN")) continue;
                        pick = (code, pair.Key, a, b, pa, pb);
                        break;
                    }
                    if (pick != null) break;
                }
                if (pick != null) break;
            }
            Check($"found a card in two shop sets at one rarity ({(pick is { } k ? $"{Name(k.code)} {k.rarity} in {k.setA} and {k.setB}" : "none")})", pick != null);
            if (pick is { } x)
            {
                SetChecklist Of(AlbumIndex i, PackSet s) => i.Sets.First(l => l.Set.Info.Code == s.Info.Code);
                ChecklistSlot SlotOf(SetChecklist l) => l.Slots.First(s => s.Code == x.code);
                var own = Fresh(1); Put(own, x.code, x.rarity, set: x.setA);
                var other = Fresh(2); Put(other, x.code, x.rarity, set: x.setB);
                var none = Fresh(3); Put(none, x.code, x.rarity);
                var wrongRarity = Fresh(4); Put(wrongRarity, x.code, x.rarity == Rarity.Common ? Rarity.UltraRare : Rarity.Common, set: x.setA);
                var region = Fresh(5); Put(region, x.code, x.rarity, set: x.setA.Replace("-EN", "-"));
                var iOwn = Index(own); var iOther = Index(other); var iNone = Index(none); var iWrong = Index(wrongRarity); var iRegion = Index(region);
                Check($"a copy printed in {x.a.Info.Code} ({x.setA}) counts for {x.a.Info.Code}'s Every rarity ({Of(iOwn, x.a).EveryRarityOwned} of {Of(iOwn, x.a).EveryRarityTotal}) "
                      + $"and not {x.b.Info.Code}'s ({Of(iOwn, x.b).EveryRarityOwned})",
                    Of(iOwn, x.a).EveryRarityOwned == 1 && SlotOf(Of(iOwn, x.a)).OwnedRarities.SequenceEqual(new[] { x.rarity }) && Of(iOwn, x.b).EveryRarityOwned == 0);
                Check($"another set's printing ({x.setB}) counts for {x.b.Info.Code} only ({Of(iOther, x.b).EveryRarityOwned}), not {x.a.Info.Code} ({Of(iOther, x.a).EveryRarityOwned}); "
                      + "the main number counts both",
                    Of(iOther, x.a).EveryRarityOwned == 0 && Of(iOther, x.b).EveryRarityOwned == 1 && Of(iOther, x.a).Owned == 1 && Of(iOther, x.b).Owned == 1);
                Check($"a copy with no recorded printing (Set \"\") counts for no set's Every rarity ({iNone.Sets.Sum(s => s.EveryRarityOwned)}) but for the main number ({Of(iNone, x.a).Owned})",
                    iNone.Sets.Sum(s => s.EveryRarityOwned) == 0 && Of(iNone, x.a).Owned == 1 && SlotOf(Of(iNone, x.a)).Owned);
                Check($"a {x.a.Info.Code} copy at another rarity doesn't fill the {x.rarity} pair ({SlotOf(Of(iWrong, x.a)).OwnedRarities.Count} pairs)",
                    !SlotOf(Of(iWrong, x.a)).OwnedRarities.Contains(x.rarity));
                Check($"the region is normalized: a copy stamped {x.setA.Replace("-EN", "-")} counts like {x.setA} ({Of(iRegion, x.a).EveryRarityOwned})",
                    Of(iRegion, x.a).EveryRarityOwned == 1);
                Check($"{x.a.Info.Code}'s Every rarity total is its pool's (card, rarity) pairs ({Of(iOwn, x.a).EveryRarityTotal})",
                    Of(iOwn, x.a).EveryRarityTotal == x.a.Pool.Sum(p => p.Value.Distinct().Count()));
            }
        }

        // ---- 3. Sealed sets: by year and by level ------------------------------------------------------------------------
        Console.WriteLine("\nSealed sets, by the shop year and by level (featured rows that open at a level):");
        {
            int Year(PackSet s) => int.TryParse(s.Year, out var y) ? y : 0;
            const int shopYear = 2003;
            var later = catalog.Sets.Where(s => Year(s) > shopYear).OrderBy(s => s.Info.Date, StringComparer.Ordinal).ToList();
            var levelSet = later.First();
            var yearSet = later.First(s => Year(s) >= 2008);
            var openSet = catalog.Sets.First(s => Year(s) > 0 && Year(s) <= shopYear);
            var shelves = new ShopShelves
            {
                OnSale = catalog.Sets.Where(s => Year(s) > 0 && Year(s) <= shopYear).ToList(),
                Featured = new List<ShelfRow> { new ShelfRow { Section = ShelfSection.Featured, Set = levelSet, Locked = true, OpensAtLevel = 14 } },
            };
            var p = Fresh(7);
            var yearCard = yearSet.Pool.First().Value.First();
            Put(p, yearCard, yearSet.Pool.First().Key); // owned from a sealed set (a trade): its pocket shows
            var index = Index(p, shopYear, shelves);
            var lv = index.Sets.First(s => s.Set == levelSet);
            var yr = index.Sets.First(s => s.Set == yearSet);
            var op = index.Sets.First(s => s.Set == openSet);
            Check($"{levelSet.Info.Code} ({levelSet.Year}, a locked featured row) is sealed: \"{lv.SealedNote}\"", lv.Sealed && lv.SealedNote == "ARRIVES AT LEVEL 14");
            Check($"{yearSet.Info.Code} ({yearSet.Year}) is sealed by the year: \"{yr.SealedNote}\"", yr.Sealed && yr.SealedNote == $"SEALED · {yearSet.Year}");
            Check($"{openSet.Info.Code} ({openSet.Year}) is open", !op.Sealed && op.SealedNote == "");
            var noShelves = Index(p, shopYear);
            Check($"without shelves the shop year alone seals: {yearSet.Info.Code} \"{noShelves.Sets.First(s => s.Set == yearSet).SealedNote}\", {levelSet.Info.Code} \"{noShelves.Sets.First(s => s.Set == levelSet).SealedNote}\" "
                  + $"({noShelves.Stats.SetsOpen} open: every set up to {shopYear})",
                noShelves.Sets.First(s => s.Set == yearSet).SealedNote == $"SEALED · {yearSet.Year}" && noShelves.Sets.First(s => s.Set == levelSet).SealedNote == $"SEALED · {levelSet.Year}"
                && noShelves.Stats.SetsOpen == catalog.Sets.Count(s => Year(s) > 0 && Year(s) <= shopYear) && !noShelves.Sets.First(s => s.Set == openSet).Sealed);
            var ghosts = index.Sets.Where(s => s.Sealed).SelectMany(s => s.Slots).Where(s => !s.Owned).ToList();
            Check($"a sealed set's missing pockets show only a number ({ghosts.Count} pockets: no code, no rarities); an open set's ghosts name their card",
                ghosts.Count > 0 && ghosts.All(s => s.Sealed && s.Code == 0 && s.Rarities.Count == 0 && s.Number.Length > 0)
                && op.Slots.Where(s => !s.Owned).All(s => !s.Sealed && s.Code != 0 && s.Rarities.Count > 0));
            var mine = yr.Slots.Where(s => s.Owned).ToList();
            Check($"a sealed set opens with your own card in place ({string.Join(", ", mine.Select(s => Name(s.Code)))}) and still counts like the shop ({yr.Owned} of {yr.Total})",
                mine.Count == 1 && mine[0].Code == yearCard && !mine[0].Sealed && yr.Owned == unlocks.Progress(p, yearSet.Info.Code).owned);
            int firstSealed = index.Sets.ToList().FindIndex(s => s.Sealed);
            Check($"open sets come first ({index.Stats.SetsOpen}), then sealed ones ({index.Sets.Count - index.Stats.SetsOpen})",
                firstSealed == index.Stats.SetsOpen && index.Sets.Skip(firstSealed).All(s => s.Sealed) && index.Stats.SetsOpen == shelves.OnSale.Count);

            // The real shelves of a fresh campaign (the Beginner Circuit's soon: rows).
            var fresh = Fresh(8);
            var real = ShopShelves.Build(fresh, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());
            int year = circuits.ShopYear(fresh);
            var realIndex = Index(fresh, year, real);
            var lockedRows = real.Featured.Where(r => r.Locked).ToList();
            Check($"a fresh campaign (shop year {year}): the open sets are exactly the shop's real sets on sale ({realIndex.Stats.SetsOpen}); "
                  + $"its locked featured rows are sealed by level ({string.Join(", ", lockedRows.Select(r => $"{r.Set!.Info.Code} \"{realIndex.Sets.First(s => s.Set == r.Set).SealedNote}\""))})",
                lockedRows.Count > 0
                && realIndex.Sets.Where(s => !s.Sealed).Select(s => s.Set).ToHashSet().SetEquals(real.OnSale.Where(s => catalog.Sets.Contains(s)))
                && lockedRows.All(r => realIndex.Sets.First(s => s.Set == r.Set).SealedNote == $"ARRIVES AT LEVEL {r.OpensAtLevel}"));
        }

        // ---- 4. Theme checklists -----------------------------------------------------------------------------------------
        Console.WriteLine("\nTheme checklists (owner decision 17):");
        var darkMagician = Code("Dark Magician");
        var dmg = Code("Dark Magician Girl");
        var dma = Code("Dark Magic Attack");
        ushort dmArch = archetypes.All.First(a => a.name == "Dark Magician").code;
        {
            const int year = 2002;
            var p = Fresh(9);
            Put(p, darkMagician, Rarity.UltraRare, set: "LOB-EN005");
            var later = cards.All.Where(c => c.Alias == 0 && Archetypes.IsIn(c, dmArch) && printings.FirstYear(c.Code) > year).Select(c => c.Code).OrderBy(c => c).ToList();
            var tradedLater = later.First();
            Put(p, tradedLater, Commonest(tradedLater)); // a card from after the shop year, owned (a gift or a trade)
            var index = Index(p, year);
            var theme = index.ThemeChecklists.FirstOrDefault(t => t.Archetype == dmArch);
            Check($"a Dark Magician theme checklist exists ({theme?.Set.Info.Name}: {theme?.Owned} of {theme?.Total})", theme != null && theme.Set.Info.Name == "Dark Magician");
            if (theme != null)
            {
                var sealedSlots = theme.Slots.Where(s => s.Sealed).ToList();
                int expectSealed = cards.All.Count(c => (c.Alias == 0 || cards.Get(c.Alias) == null) && (c.Type & CardType.Token) == 0 && c.Name.Length > 0 && Archetypes.IsIn(c, dmArch)
                                                         && printings.Of(c.Code, c.Alias).Length > 0 && !p.Collection.Owns(c.Code) && !index.OnSale(c.Code));
                Check($"at shop year {year}, its missing cards no pack on sale holds are sealed pockets ({sealedSlots.Count}, expected {expectSealed}): no code, no number, no rarities",
                    sealedSlots.Count == expectSealed && sealedSlots.Count > 0 && sealedSlots.All(s => s.Code == 0 && s.Number == "" && s.Rarities.Count == 0 && !s.Owned));
                Check($"the owned later card ({Name(tradedLater)}) shows, and so does every in-era ghost with its name and number",
                    theme.Slots.Any(s => s.Code == tradedLater && s.Owned && !s.Sealed)
                    && theme.Slots.Where(s => !s.Sealed && !s.Owned).All(s => s.Code != 0 && s.Number.Length > 0 && index.OnSale(s.Code)));
                Check($"owned pockets == owned cards of the theme ({theme.Owned}); sealed pockets come last",
                    theme.Owned == theme.Slots.Count(s => s.Owned) && theme.Owned == 2 && theme.Slots.SkipWhile(s => !s.Sealed).All(s => s.Sealed));
                var all = Index(p);
                var at9999 = all.ThemeChecklists.First(t => t.Archetype == dmArch);
                var inNoPack = theme.Slots.Count - at9999.Slots.Count(s => !s.Sealed);
                var noBooster = cards.All.Where(c => c.Alias == 0 && Archetypes.IsIn(c, dmArch) && printings.Of(c.Code).Length > 0 && !p.Collection.Owns(c.Code)
                                                     && !catalog.Sets.Any(set => set.Pool.Values.Any(v => v.Contains(c.Code)))).Select(c => c.Name).ToList();
                Check($"with every year open only the cards no booster holds stay sealed ({at9999.Slots.Count(s => s.Sealed)}: {string.Join(", ", noBooster)}) and the total is the same ({at9999.Total})",
                    at9999.Slots.Count(s => s.Sealed) == noBooster.Count && at9999.Total == theme.Total);
            }
            ushort blackwing = archetypes.All.First(a => a.name == "Blackwing").code;
            Check("a theme whose every card is still to come is hidden, name and all (Blackwing at 2002), and listed when its year opens",
                index.ThemeChecklists.All(t => t.Archetype != blackwing) && Index(p).ThemeChecklists.Any(t => t.Archetype == blackwing));
        }

        // ---- 4b. One numbering region per set -----------------------------------------------------------------------------
        Console.WriteLine("\nSet numbers: one numbering region per set (LOB-E### numbers its cards differently):");
        {
            var idx = Index(Fresh(15));
            var lobList = idx.Sets.First(s => s.Set.Info.Code == "LOB");
            var skull = Code("Skull Servant");
            Check($"LOB: Dark Magician is {idx.NumberIn("LOB", darkMagician)}, Skull Servant {idx.NumberIn("LOB", skull)} (European LOB-E003 / LOB-E002 not mixed in); its checklist agrees",
                idx.NumberIn("LOB", darkMagician) == "005" && idx.NumberIn("LOB", skull) == "004"
                && lobList.Slots.First(s => s.Code == darkMagician).Number == "005" && lobList.Slots.First(s => s.Code == skull).Number == "004");
            int unique = 0;
            var notUnique = new List<string>();
            int unexplained = 0;
            foreach (var list in idx.Sets)
            {
                var dups = list.Slots.Where(s => s.Number.Length > 0).GroupBy(s => s.Number).Where(g => g.Count() > 1).ToList();
                if (dups.Count == 0) { unique++; continue; }
                // Why: which region each duplicated card's numbers come from.
                string Why(uint code) => string.Join("/", printings.Of(code).Where(p => PrintingIndex.SetPrefix(p.SetCode) == list.Set.Info.Code).Select(p => p.SetCode).Distinct());
                notUnique.Add($"{list.Set.Info.Code}: " + string.Join("; ", dups.Take(3).Select(g => g.Key + " = " + string.Join(" & ", g.Select(x => $"{Name(x.Code)} ({Why(x.Code)})")))));
                // The data's own fault only: every card sharing the number is printed in the set under that number and no other.
                foreach (var g in dups)
                    if (!g.All(x => printings.Of(x.Code).Where(p => PrintingIndex.SetPrefix(p.SetCode) == list.Set.Info.Code).Select(p => PackCatalog.NumberOf(p.SetCode)).Distinct().SequenceEqual(new[] { g.Key })))
                        unexplained++;
            }
            foreach (var n in notUnique) Console.WriteLine($"    not unique: {n}");
            Check($"numbers are unique within {unique} of {idx.Sets.Count} shop sets; the others ({notUnique.Count}) share a number only where the data prints two cards under that one number and no other (listed above; {unexplained} unexplained)",
                unexplained == 0 && notUnique.Count <= 2);
            var blcr = idx.Sets.FirstOrDefault(l => l.Set.Info.Code == "BLCR");
            Check("a card the data lists under two numbers takes one no other card has (BLCR's Crystal Beasts: 012 and 013 each once)",
                blcr == null || blcr.Slots.Where(sl => sl.Number.Length > 0).GroupBy(sl => sl.Number).All(g => g.Count() == 1));
            Check("every shop set's pockets are in number order, and no ghost is unnumbered",
                idx.Sets.All(l => l.Slots.Zip(l.Slots.Skip(1)).All(z => !(int.TryParse(z.First.Number, out var a) && int.TryParse(z.Second.Number, out var b)) || a <= b))
                && idx.Sets.All(l => l.Slots.All(sl => sl.Number.Length > 0)));
        }

        // ---- 4c. On sale: themes and Related tiles ---------------------------------------------------------------------
        Console.WriteLine("\nOn sale (a card is open only with a pack on sale that holds it):");
        {
            int Year(PackSet s) => int.TryParse(s.Year, out var y) ? y : 0;
            var poolYear = new Dictionary<uint, int>();
            foreach (var set in catalog.Sets)
                foreach (var c in set.Pool.Values.SelectMany(v => v))
                    if (Year(set) > 0) poolYear[c] = poolYear.TryGetValue(c, out var y0) ? Math.Min(y0, Year(set)) : Year(set);
            // A theme card printed early in a promo or tin, its first booster years later.
            var candidates = cards.All.Where(c => c.Alias == 0 && c.Setcodes.Any(x => x != 0) && poolYear.ContainsKey(c.Code)
                    && printings.FirstYear(c.Code) is var fy && fy > 0 && fy < poolYear[c.Code])
                .OrderBy(c => c.Code).ToList();
            var probe = Fresh(16);
            (CardInfo card, SetChecklist theme, int early, int booster)? found = null;
            foreach (var c in candidates)
            {
                int early = printings.FirstYear(c.Code), booster = poolYear[c.Code];
                var theme = Index(probe, early).ThemeChecklists.FirstOrDefault(t => Archetypes.IsIn(c, t.Archetype));
                if (theme == null) continue;
                found = (c, theme, early, booster);
                break;
            }
            Check($"found a theme card first printed before its boosters ({(found is { } f0 ? $"{f0.card.Name}: first printed {f0.early}, first booster {f0.booster}, theme {f0.theme.Set.Info.Name}" : "none")})", found != null);
            if (found is { } f)
            {
                var early = Index(probe, f.early);
                var theme = early.ThemeChecklists.First(t => t.Archetype == f.theme.Archetype);
                var later = Index(probe, f.booster);
                var laterTheme = later.ThemeChecklists.First(t => t.Archetype == f.theme.Archetype);
                Check($"at {f.early} it is not on sale and its theme pocket is sealed (no code), though printed that year; at {f.booster} it is on sale and a ghost with its name",
                    !early.OnSale(f.card.Code) && !theme.Slots.Any(s => s.Code == f.card.Code) && theme.Slots.Count(s => s.Sealed) > 0
                    && later.OnSale(f.card.Code) && laterTheme.Slots.Any(s => s.Code == f.card.Code && !s.Sealed && s.Rarities.Count > 0));
                Check("a ghost's rarities are the ones it is on sale at",
                    laterTheme.Slots.Where(s => s.Code != 0 && !s.Owned).All(s => s.Rarities.All(r => catalog.Sets.Any(set => Year(set) > 0 && Year(set) <= f.booster && set.Pool.TryGetValue(r, out var l) && l.Contains(s.Code)))));
            }
            // A fresh campaign's real shelves: on sale == in a pool of a set on sale (shop sets open by year and level, house packs, imports).
            var fresh = Fresh(17);
            var shelves = ShopShelves.Build(fresh, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());
            var real = Index(fresh, circuits.ShopYear(fresh), shelves);
            var inPools = shelves.OnSale.SelectMany(s => s.Pool.Values.SelectMany(v => v)).ToHashSet();
            var lockedOnly = shelves.Featured.Where(r => r.Locked).SelectMany(r => r.Set!.Pool.Values.SelectMany(v => v)).Where(c => !inPools.Contains(c)).Distinct().ToList();
            Check($"OnSale is the shelves' pools ({inPools.Count} cards); a card only in a level-locked featured set is not on sale ({lockedOnly.Count} such, e.g. {(lockedOnly.Count > 0 ? Name(lockedOnly[0]) : "-")})",
                inPools.All(real.OnSale) && lockedOnly.Count > 0 && lockedOnly.All(c => !real.OnSale(c)) && !real.OnSale(1));

            // The hidden themes, counted independently with the editor's archetype chips.
            var editor = new CardSearch(cards);
            editor.SetArchetypes(archetypes);
            var membersOf = new Dictionary<ushort, List<uint>>();
            foreach (var c in cards.All)
            {
                if (c.Code == 0 || (c.Alias != 0 && cards.Get(c.Alias) != null) || (c.Type & CardType.Token) != 0 || c.Name.Length == 0) continue;
                if (printings.Of(c.Code, c.Alias).Length == 0 && !fresh.Collection.Owns(c.Code)) continue;
                foreach (var (a, _) in editor.ArchetypesOf(c))
                {
                    if (!membersOf.TryGetValue(a, out var l)) membersOf[a] = l = new List<uint>();
                    l.Add(c.Code);
                }
            }
            var eligible = membersOf.Where(m => m.Value.Count >= 2).ToList();
            int hidden = eligible.Count(m => m.Value.All(c => !fresh.Collection.Owns(c) && !real.OnSale(c)));
            Check($"HiddenThemeCount counts the themes left out ({real.HiddenThemeCount}; counted apart {hidden}) and listed + hidden = every theme ({real.ThemeChecklists.Count} + {real.HiddenThemeCount} = {eligible.Count})",
                real.HiddenThemeCount == hidden && real.ThemeChecklists.Count + real.HiddenThemeCount == eligible.Count && hidden > 0);
        }

        // ---- 4d. First printing: dated and named by its set name -----------------------------------------------------------
        Console.WriteLine("\nFirst printing (by the printing's set name, never a prefix's promo or sneak peek name):");
        {
            var idx = Index(Fresh(18));
            var dm = idx.FirstPrinting(darkMagician);
            Check($"Dark Magician: {dm?.setName} ({dm?.year})", dm is { } d0 && d0.setName == "Legend of Blue Eyes White Dragon" && d0.year == "2002");
            // A card first printed in Starter Deck: Yugi (the SDY prefix's table entry is a 2001 promo card's).
            var sdyCard = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code).Any(p => p.SetCode.StartsWith("SDY-"))
                && printings.Of(c.Code).OrderBy(p => printings.DateOf(p), StringComparer.Ordinal).First().SetCode.StartsWith("SDY-")).Select(c => c.Code).OrderBy(c => c).First();
            var sdy = idx.FirstPrinting(sdyCard);
            var sdyTable = printings.Sets["SDY"];
            Check($"an SDY card ({Name(sdyCard)}): {sdy?.setName} ({sdy?.year}); the old rule (the prefix's table) would say \"{sdyTable.Name}\" ({sdyTable.Date.Substring(0, 4)})",
                sdy is { } d1 && d1.setName == "Starter Deck: Yugi" && d1.year == "2002" && sdyTable.Name != "Starter Deck: Yugi" && !sdyTable.Date.StartsWith("2002"));
            var storCard = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code).Length > 0 && printings.Of(c.Code).All(p => p.SetCode.StartsWith("STOR-EN0"))).Select(c => c.Code).OrderBy(c => c).First();
            var stor = idx.FirstPrinting(storCard);
            Check($"a STOR card ({Name(storCard)}): {stor?.setName} ({stor?.year}), not the prefix's \"{printings.Sets["STOR"].Name}\"",
                stor is { } d2 && !d2.setName.Contains("Sneak Peek") && d2.setName == printings.Of(storCard)[0].SetName);
            var allFirst = idx.Sets.SelectMany(l => l.Slots).Where(sl => sl.Code != 0).Select(sl => sl.Code).Distinct().ToList();
            Check($"every shop card's first printing names one of its own printings and is its earliest by set name ({allFirst.Count} cards)",
                allFirst.All(c => idx.FirstPrinting(c) is { } f && printings.Of(c).Any(p => p.SetName == f.setName) && f.year == FirstByName(c).Substring(0, 4))
                && idx.FirstPrinting(1) == null);
            var dmTheme = idx.ThemeChecklists.First(t => t.Archetype == dmArch);
            var themeDates = dmTheme.Slots.Where(sl => sl.Code != 0).Select(sl => FirstByName(sl.Code)).ToList();
            Check($"a theme checklist's pockets are in first-printing order by set name ({string.Join(", ", dmTheme.Slots.Where(sl => sl.Code != 0).Take(3).Select(sl => $"{Name(sl.Code)} {idx.FirstPrinting(sl.Code)?.year}"))}...)",
                themeDates.Zip(themeDates.Skip(1)).All(z => string.CompareOrdinal(z.First, z.Second) <= 0) && dmTheme.Slots.First(sl => sl.Code != 0).Code == darkMagician);
        }

        // ---- 5. Ghosts carry no text -------------------------------------------------------------------------------------
        Console.WriteLine("\nGhost pockets carry no card text (by construction):");
        {
            var fields = typeof(ChecklistSlot).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var props = typeof(ChecklistSlot).GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var strings = fields.Where(f => f.FieldType == typeof(string)).Select(f => f.Name).ToList();
            Check($"ChecklistSlot's only text is its number (fields: {string.Join(", ", fields.Select(f => f.Name))}); no properties, no card data",
                strings.SequenceEqual(new[] { "Number" }) && props.Length == 0 && fields.All(f => f.FieldType != typeof(CardInfo)));
            var ghosts = parityIndex.Sets.SelectMany(s => s.Slots).Where(s => !s.Owned).ToList();
            Check($"every ghost's number is a card number, never text ({ghosts.Count} ghosts, longest \"{ghosts.Select(g => g.Number).OrderByDescending(n => n.Length).FirstOrDefault()}\")",
                ghosts.Count > 0 && ghosts.All(g => g.Number.Length <= 6 && !g.Number.Contains(' ')));
        }

        // ---- 6. Sort orders ----------------------------------------------------------------------------------------------
        Console.WriteLine("\nSort orders:");
        var sorts = Fresh(0x50F7);
        // Condition: a Gem Mint slab, a 9 slab, Raw 9 and Raw 10 (both read Mint: they tie), a Raw 8.
        var lob = printings.Of(darkMagician).First(p => p.SetCode.StartsWith("LOB")).SetCode; // LOB-EN005 or LOB-005
        var numbering = Index(Fresh(99));
        var conditionCards = catalog.Sets.Where(s => s.Info.Code == "LOB").SelectMany(s => s.Pool[Rarity.Common]).Distinct().OrderBy(c => int.Parse(numbering.NumberIn("LOB", c))).Take(5).ToList();
        // In set-number order: raw9 (earliest), raw10, raw8, slab9, gem10.
        var raw9 = Put(sorts, conditionCards[0], Rarity.Common, grade: 9);
        var raw10 = Put(sorts, conditionCards[1], Rarity.Common, grade: 10);
        var raw8 = Put(sorts, conditionCards[2], Rarity.Common, grade: 8);
        var slab9 = Put(sorts, conditionCards[3], Rarity.Common, grade: 9, slab: 9);
        var gem = Put(sorts, conditionCards[4], Rarity.Common, grade: 10, slab: 10);
        var dmCopy = Put(sorts, darkMagician, Rarity.UltraRare, grade: 7, set: lob);
        var dmCopy2 = Put(sorts, darkMagician, Rarity.SecretRare, grade: 6, set: "", source: CopySource.Pack);
        Put(sorts, dmg, Rarity.SecretRare, grade: 9);
        Put(sorts, dma, Rarity.Common, grade: 5);
        var sangan = Code("Sangan");
        var sanganOld = Put(sorts, sangan, Rarity.Common, grade: 8, set: "MRD-069", printed: "2002-06");
        Put(sorts, Code("Pot of Greed"), Rarity.Rare, grade: 8);
        Put(sorts, Code("Mirror Force"), Rarity.UltraRare, grade: 9, slab: 8);
        var si = Index(sorts);
        List<AlbumEntry> P(AlbumQuery q) => si.Pockets(q).ToList();
        string Names(IEnumerable<AlbumEntry> es) => string.Join(", ", es.Select(e => Name(e.Code)));
        {
            var cond = P(new AlbumQuery { Sort = AlbumSort.Condition }).Where(e => conditionCards.Contains(e.Code)).Select(e => e.Face).ToList();
            Check($"Condition: by Shown, slabs first at equal; Raw 9 and Raw 10 tie (set number decides: {Name(raw9.Code)} before {Name(raw10.Code)}): {string.Join(", ", cond.Select(c => $"{Name(c.Code)} {(c.IsSlab ? "slab " + c.Slab : "raw " + c.Grade)}"))}",
                cond.SequenceEqual(new[] { gem, slab9, raw9, raw10, raw8 }));
            var condRev = P(new AlbumQuery { Sort = AlbumSort.Condition, Descending = true }).Where(e => conditionCards.Contains(e.Code)).Select(e => e.Face).ToList();
            Check("Condition reversed: worst first, the Raw 9 / 10 tie keeps its set-number order", condRev.SequenceEqual(new[] { raw8, raw9, raw10, slab9, gem }));
            var dmPocket = P(new AlbumQuery { Sort = AlbumSort.Condition }).First(e => e.Code == darkMagician);
            var dmValue = P(new AlbumQuery { Sort = AlbumSort.Value }).First(e => e.Code == darkMagician);
            Check($"a pocket's face is its top copy for the sort: Condition shows the grade-7 copy ({dmPocket.Face.Grade}), Value the most valuable ({dmValue.Face.Rarity}, {dmValue.Value} DP)",
                dmPocket.Face == dmCopy && dmValue.Face == sorts.Collection.CopiesOf(darkMagician)[0] && dmValue.Value == sorts.Collection.Value(dmValue.Face)
                && dmPocket.Copies == 2 && dmPocket.Versions == 2);

            var value = P(new AlbumQuery { Sort = AlbumSort.Value, EveryCopy = true });
            var valueCards = P(new AlbumQuery { Sort = AlbumSort.Value });
            Check($"Value: highest first, by copy ({string.Join(", ", value.Take(4).Select(e => e.Value))}...) and by card",
                value.Zip(value.Skip(1)).All(z => z.First.Value >= z.Second.Value) && valueCards.Zip(valueCards.Skip(1)).All(z => z.First.Value >= z.Second.Value)
                && value.All(e => e.Value == sorts.Collection.Value(e.Face)) && value[0].Value > value[^1].Value);
            var valueRev = P(new AlbumQuery { Sort = AlbumSort.Value, EveryCopy = true, Descending = true });
            Check("Value reversed: lowest first", valueRev.Zip(valueRev.Skip(1)).All(z => z.First.Value <= z.Second.Value));

            var byName = P(new AlbumQuery { Sort = AlbumSort.Name });
            Check($"Name: A to Z ({Names(byName.Take(3))}...)", byName.Zip(byName.Skip(1)).All(z => string.Compare(Name(z.First.Code), Name(z.Second.Code), StringComparison.OrdinalIgnoreCase) <= 0));
            var byNameRev = P(new AlbumQuery { Sort = AlbumSort.Name, Descending = true });
            Check("Name reversed: Z to A", byNameRev.Select(e => e.Code).SequenceEqual(byName.Select(e => e.Code).Reverse()));

            var rarity = P(new AlbumQuery { Sort = AlbumSort.Rarity, EveryCopy = true });
            Check($"Rarity: by price, rarest first ({string.Join(", ", rarity.Take(3).Select(e => e.Face.Rarity))}...)",
                rarity.Zip(rarity.Skip(1)).All(z => Pricing.Unit(z.First.Face.Rarity) >= Pricing.Unit(z.Second.Face.Rarity)) && rarity[0].Face.Rarity == Rarity.SecretRare);

            var newest = P(new AlbumQuery { Sort = AlbumSort.Newest, EveryCopy = true });
            Check($"Newest: by copy id, newest first ({string.Join(", ", newest.Take(4).Select(e => e.Face.Id))}...)",
                newest.Zip(newest.Skip(1)).All(z => z.First.Face.Id > z.Second.Face.Id) && newest.Count == sorts.Collection.Total);
            var newestCards = P(new AlbumQuery { Sort = AlbumSort.Newest });
            Check("Newest by card: the card's newest copy is its face and its key",
                newestCards.All(e => e.Face.Id == sorts.Collection.CopiesOf(e.Code).Max(c => c.Id)) && newestCards.Zip(newestCards.Skip(1)).All(z => z.First.Face.Id > z.Second.Face.Id));

            var bySet = P(new AlbumQuery { Sort = AlbumSort.SetNumber, EveryCopy = true });
            var lobCopies = bySet.Where(e => e.SetNumber.StartsWith("LOB-")).Select(e => e.SetNumber).ToList();
            var dm2 = bySet.First(e => e.Face == dmCopy2).SetNumber;
            Check($"Set number: oldest set first, region stripped (\"{dmCopy.Set}\" shows as {bySet.First(e => e.Face == dmCopy).SetNumber}; "
                  + $"MRD's Sangan as {bySet.First(e => e.Face == sanganOld).SetNumber}; a copy with no printing as its card's first printing by set name, {dm2})",
                bySet.First(e => e.Face == dmCopy).SetNumber == "LOB-005" && bySet.First(e => e.Face == sanganOld).SetNumber == "MRD-069" && dm2 == "LOB-005"
                && bySet.FindIndex(e => e.Face == dmCopy) < bySet.FindIndex(e => e.Face == sanganOld));
            var bySetCards = P(new AlbumQuery { Sort = AlbumSort.SetNumber });
            bool numbersInOrder = bySetCards.Zip(bySetCards.Skip(1)).All(z => PrintingIndex.SetPrefix(z.First.SetNumber) != PrintingIndex.SetPrefix(z.Second.SetNumber)
                || int.Parse(PackCatalog.NumberOf(z.First.SetNumber)) <= int.Parse(PackCatalog.NumberOf(z.Second.SetNumber)));
            var cardDates = bySetCards.Select(e => FirstByName(e.Code)).ToList();
            Check($"Set number by card: each card at its first printing by set name ({string.Join(", ", bySetCards.Take(4).Select(e => e.SetNumber))}...), oldest first, numbers in order within a set",
                bySetCards.All(e => si.FirstPrinting(e.Code) is { } fp && fp.year == FirstByName(e.Code).Substring(0, 4))
                && cardDates.Zip(cardDates.Skip(1)).All(z => string.CompareOrdinal(z.First, z.Second) <= 0) && numbersInOrder);
            // A stamp from another region reads the set's one numbering: European LOB-E003 is Dark Magician's LOB-005, LOB-E002 Skull Servant's LOB-004.
            var regions = Fresh(11);
            var skullServant = Code("Skull Servant");
            var eDm = Put(regions, darkMagician, Rarity.UltraRare, set: "LOB-E003");
            var eSkull = Put(regions, skullServant, Rarity.Common, set: "LOB-E002");
            var naGaia = Put(regions, Code("Gaia The Fierce Knight"), Rarity.UltraRare, set: "LOB-006");
            var regionPockets = Index(regions).Pockets(new AlbumQuery { Sort = AlbumSort.SetNumber, EveryCopy = true }).ToList();
            var regionOrder = regionPockets.Select(e => e.Face).ToList();
            Check($"copies stamped in another region show and sort by the set's numbering: {string.Join(", ", regionPockets.Select(e => $"{e.Face.Set} -> {e.SetNumber}"))}",
                regionOrder.SequenceEqual(new[] { eSkull, eDm, naGaia }) && regionPockets.Select(e => e.SetNumber).SequenceEqual(new[] { "LOB-004", "LOB-005", "LOB-006" }));

            // Theme: a two-archetype card under both; no archetype last.
            var themes = si.Themes(new AlbumQuery { Sort = AlbumSort.Theme });
            var dmgArchetypes = new CardSearchArchetypes(cards, archetypes).Of(dmg);
            var withDmg = themes.Where(t => t.pockets.Any(e => e.Code == dmg)).Select(t => t.theme).ToList();
            Check($"Themes: {Name(dmg)} is under each of its archetypes ({string.Join(", ", withDmg)}; the editor's chips: {string.Join(", ", dmgArchetypes)})",
                withDmg.Count >= 2 && withDmg.SequenceEqual(dmgArchetypes.OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));
            Check($"Themes: \"{AlbumIndex.NoArchetype}\" is last and holds the cards with none ({Names(themes[^1].pockets)}); groups A to Z ({string.Join(", ", themes.Select(t => t.theme))})",
                themes[^1].theme == AlbumIndex.NoArchetype && themes[^1].pockets.Any(e => e.Code == Code("Pot of Greed"))
                && themes.Take(themes.Count - 1).Zip(themes.Skip(1).Take(themes.Count - 2)).All(z => string.Compare(z.First.theme, z.Second.theme, StringComparison.OrdinalIgnoreCase) <= 0)
                && themes.Take(themes.Count - 1).All(t => t.theme != AlbumIndex.NoArchetype));
            var themesDesc = si.Themes(new AlbumQuery { Sort = AlbumSort.Theme, Descending = true });
            var named = themes.Take(themes.Count - 1).ToList();
            Check($"Themes reversed: the themes in reverse ({string.Join(", ", themesDesc.Select(t => t.theme))}), \"{AlbumIndex.NoArchetype}\" still last, each theme's cards in the same set-number order",
                themesDesc.Take(themesDesc.Count - 1).Select(t => t.theme).SequenceEqual(named.Select(t => t.theme).Reverse()) && themesDesc[^1].theme == AlbumIndex.NoArchetype
                && themesDesc.All(d => d.pockets.Select(e => e.Code).SequenceEqual(themes.First(t => t.theme == d.theme).pockets.Select(e => e.Code)))
                && themes.Any(t => t.pockets.Count >= 2));
            var themePockets = P(new AlbumQuery { Sort = AlbumSort.Theme });
            Check($"Pockets with the Theme sort are the groups in order ({themePockets.Count} pockets for {si.Stats.Cards} cards: a card per archetype)",
                themePockets.Select(e => e.Code).SequenceEqual(themes.SelectMany(t => t.pockets).Select(e => e.Code)) && themePockets.Count > si.Stats.Cards);
        }

        // ---- 7. Filters --------------------------------------------------------------------------------------------------
        Console.WriteLine("\nFilters:");
        {
            var f = Fresh(0xF117);
            var a1 = Put(f, darkMagician, Rarity.UltraRare, grade: 9, slab: 9, set: lob);
            var a2 = Put(f, darkMagician, Rarity.Common, grade: 7, set: "", paid: 40);
            var a3 = Put(f, darkMagician, Rarity.Common, grade: 7, set: "", paid: 40);
            var a4 = Put(f, darkMagician, Rarity.Common, grade: 7, set: "", paid: 40);
            var a5 = Put(f, darkMagician, Rarity.Common, grade: 5, set: "", paid: 40);
            var b1 = Put(f, dmg, Rarity.SecretRare, grade: 8);
            b1.ReadyAt = 99;
            var c1 = Put(f, sangan, Rarity.Common, grade: 8, set: "MRD-069", printed: "2002-06");
            var c2 = Put(f, sangan, Rarity.Common, grade: 8, set: "MRD-EN069", printed: "2023-04");
            var d1 = Put(f, dma, Rarity.Common, grade: 8);
            var pot = Put(f, Code("Pot of Greed"), Rarity.Rare, grade: 8);
            var mirror = Put(f, Code("Mirror Force"), Rarity.UltraRare, grade: 8);
            var fusion = Put(f, Code("Polymerization"), Rarity.Common, grade: 8);
            var bfusion = Put(f, Code("Blue-Eyes Ultimate Dragon"), Rarity.UltraRare, grade: 8);
            f.AlbumLastSeen = d1.Id; // pot, mirror, fusion and the Ultimate Dragon arrived since
            f.Wishlist[dmg] = 3;
            var pins = new HashSet<int> { a2.Id, c2.Id };
            var fi = AlbumIndex.Build(f, cards, printings, catalog, null, 9999, pins, None, archetypes);
            List<AlbumEntry> Q(AlbumQuery q) => fi.Pockets(q).ToList();
            HashSet<uint> Codes(IEnumerable<AlbumEntry> es) => es.Select(e => e.Code).ToHashSet();
            var spares = f.Collection.Spares(None, pins).ToHashSet();
            Check($"Every copy: one pocket per copy ({Q(new AlbumQuery { EveryCopy = true }).Count}) == Collection.Total ({f.Collection.Total}); cards: one per card ({Q(new AlbumQuery()).Count}) == Distinct",
                Q(new AlbumQuery { EveryCopy = true }).Count == f.Collection.Total && Q(new AlbumQuery()).Count == f.Collection.Distinct);
            Check("Rarity Secret Rare: only Dark Magician Girl", Codes(Q(new AlbumQuery { Rarities = new HashSet<Rarity> { Rarity.SecretRare } })).SetEquals(new[] { dmg }));
            var commons = Q(new AlbumQuery { Rarities = new HashSet<Rarity> { Rarity.Common }, EveryCopy = true });
            Check($"Rarity Common, every copy: {commons.Count} copies, all Common", commons.Count == f.Collection.All.Count(c => c.Rarity == Rarity.Common) && commons.All(e => e.Face.Rarity == Rarity.Common));
            var slabs = Q(new AlbumQuery { SlabsOnly = true });
            Check("Slabs: Dark Magician, its face the slab", slabs.Count == 1 && slabs[0].Face == a1 && slabs[0].AnySlab);
            var desk = Q(new AlbumQuery { AtDeskOnly = true });
            Check("At desk: Dark Magician Girl (every copy at the desk: AllDesk)", desk.Count == 1 && desk[0].Code == dmg && desk[0].AnyDesk && desk[0].AllDesk);
            var spareRows = Q(new AlbumQuery { SparesOnly = true, EveryCopy = true });
            Check($"Spares: exactly Collection.Spares' copies ({spareRows.Count}: {string.Join(", ", spareRows.Select(e => $"{Name(e.Code)} #{e.Face.Id}"))})",
                spareRows.Count == spares.Count && spareRows.All(e => spares.Contains(e.Face)) && spares.Count > 0);
            var picked = Q(new AlbumQuery { PickedOnly = true, EveryCopy = true });
            Check("Picked: the pinned copies only", picked.Select(e => e.Face.Id).ToHashSet().SetEquals(pins) && Q(new AlbumQuery()).First(e => e.Code == darkMagician).AnyPicked);
            var original = Q(new AlbumQuery { OriginalOnly = true, EveryCopy = true });
            Check($"Original text: the 2002 Sangan only (text {c1.Text}; the 2023 reprint's {c2.Text})", original.Count == 1 && original[0].Face == c1 && c1.Text != 0 && c2.Text == 0);
            var fresh = Q(new AlbumQuery { NewOnly = true });
            Check($"New: copies above the last seen id ({Names(fresh)})", Codes(fresh).SetEquals(new[] { pot.Code, mirror.Code, fusion.Code, bfusion.Code }) && fresh.All(e => e.IsNew)
                && Q(new AlbumQuery()).Where(e => !Codes(fresh).Contains(e.Code)).All(e => !e.IsNew));
            Check("Wanted: wishlist cards (Dark Magician Girl)", Codes(Q(new AlbumQuery { WantedOnly = true })).SetEquals(new[] { dmg }) && Q(new AlbumQuery()).First(e => e.Code == dmg).Wanted);
            Check($"Card type spell ({Names(Q(new AlbumQuery { CardType = "spell" }))}), trap, fusion, effect",
                Codes(Q(new AlbumQuery { CardType = "spell" })).SetEquals(new[] { pot.Code, fusion.Code, dma })
                && Codes(Q(new AlbumQuery { CardType = "Trap" })).SetEquals(new[] { mirror.Code })
                && Codes(Q(new AlbumQuery { CardType = "fusion" })).SetEquals(new[] { bfusion.Code })
                && Codes(Q(new AlbumQuery { CardType = "effect" })).SetEquals(new[] { dmg, sangan })
                && Q(new AlbumQuery { CardType = "nonsense" }).Count == 0);
            var arch = Q(new AlbumQuery { Archetype = dmArch });
            Check($"Archetype Dark Magician: {Names(arch)} (the editor's membership rule)", Codes(arch).SetEquals(cards.All.Where(c => f.Collection.Owns(c.Code) && Archetypes.IsIn(c, dmArch)).Select(c => c.Code))
                && Codes(arch).Contains(darkMagician) && Codes(arch).Contains(dmg) && !Codes(arch).Contains(sangan));
            Check($"Set filter MRD: cards with an MRD printing ({Names(Q(new AlbumQuery { SetPrefix = "MRD" }))})",
                Q(new AlbumQuery { SetPrefix = "MRD" }).All(e => printings.Of(e.Code).Any(p => p.SetCode.StartsWith("MRD-")) || f.Collection.CopiesOf(e.Code).Any(c => c.Set.StartsWith("MRD-")))
                && Codes(Q(new AlbumQuery { SetPrefix = "MRD" })).Contains(sangan) && !Codes(Q(new AlbumQuery { SetPrefix = "MRD" })).Contains(darkMagician));
            Check($"Search: a name part (\"magician\": {Names(Q(new AlbumQuery { Search = "magician" }))}), a set code (\"LOB-005\", \"lob-en005\", \"MRD-EN069\")",
                Codes(Q(new AlbumQuery { Search = "magician" })).SetEquals(new[] { darkMagician, dmg })
                && Codes(Q(new AlbumQuery { Search = "LOB-005" })).SetEquals(new[] { darkMagician })
                && Codes(Q(new AlbumQuery { Search = "lob-en005" })).SetEquals(new[] { darkMagician })
                && Codes(Q(new AlbumQuery { Search = "MRD-EN069" })).Contains(sangan));
            Check("filters AND together (Common + every copy + spares)", Q(new AlbumQuery { Rarities = new HashSet<Rarity> { Rarity.Common }, SparesOnly = true, EveryCopy = true })
                .All(e => e.Face.Rarity == Rarity.Common && spares.Contains(e.Face)));

            // Stats and Top.
            var st = fi.Stats;
            Check($"Stats: {st.Copies} copies, {st.Cards} cards, {st.Versions} versions, worth {st.Worth}, sells for {st.SellsFor}; rarest {Name(st.Rarest!.Code)} {st.Rarest.Rarity}, newest #{st.Newest!.Id}",
                st.Copies == f.Collection.Total && st.Cards == f.Collection.Distinct && st.Versions == f.Collection.Codes.Sum(c => f.Collection.Versions(c).Count)
                && st.Worth == f.Collection.All.Sum(f.Collection.Value) && st.SellsFor == f.Collection.All.Sum(f.Collection.SellPrice)
                && st.Newest == f.Collection.All.OrderByDescending(c => c.Id).First() && st.Rarest.Rarity == Rarity.SecretRare);
            var top = fi.Top(36);
            Check($"Top: copies by value, highest first ({string.Join(", ", top.Take(3).Select(e => $"{Name(e.Code)} {e.Value}"))}), slabs included, at most n",
                top.Count == Math.Min(36, f.Collection.Total) && top.Zip(top.Skip(1)).All(z => z.First.Value >= z.Second.Value)
                && top[0].Value == f.Collection.All.Max(f.Collection.Value) && top.Any(e => e.Face.IsSlab) && fi.Top(2).Count == 2);

            // The Album changes nothing: building and querying leave the save as it was.
            var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tmp);
            f.Save(Path.Combine(tmp, "before.txt"));
            var again = Index(f);
            again.Pockets(new AlbumQuery { Sort = AlbumSort.Value, EveryCopy = true });
            _ = again.ThemeChecklists; again.Top(36); again.Related(darkMagician); _ = again.Themes(new AlbumQuery());
            f.Save(Path.Combine(tmp, "after.txt"));
            Check("building and reading the album writes nothing: the save is byte-identical (no DP, no ledger, no copies)",
                File.ReadAllBytes(Path.Combine(tmp, "before.txt")).SequenceEqual(File.ReadAllBytes(Path.Combine(tmp, "after.txt"))));
            Directory.Delete(tmp, true);
        }

        // ---- 8. Related --------------------------------------------------------------------------------------------------
        Console.WriteLine("\nRelated cards (the editor's Related button):");
        {
            var related = Index(Fresh(12)).Related(darkMagician);
            var editor = new CardSearch(cards).Related(cards.Get(darkMagician)!).Select(c => c.Code).ToList();
            Check($"Dark Magician: {related.Count} cards ({string.Join(", ", related.Take(4).Select(Name))}...), Dark Magician Girl and Dark Magic Attack among them, itself not; the editor's list exactly",
                related.Contains(dmg) && related.Contains(dma) && !related.Contains(darkMagician) && related.SequenceEqual(editor));
            Check("an unknown card has none", Index(Fresh(12)).Related(1).Count == 0);
            var cached = Index(Fresh(12));
            var first = cached.Related(darkMagician);
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) cached.Related(darkMagician);
            sw.Stop();
            Check($"Related is worked out once per card per index (the same list back; 1,000 more calls {sw.Elapsed.TotalMilliseconds:F1} ms)",
                ReferenceEquals(first, cached.Related(darkMagician)) && sw.Elapsed.TotalMilliseconds < 50);
        }

        // ---- 9. The save line --------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe album save line:");
        {
            var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tmp);
            var path = Path.Combine(tmp, "profile.txt");
            var p = Fresh(13);
            Put(p, darkMagician, Rarity.UltraRare);
            p.AlbumLastSeen = 123;
            p.AlbumOpened = true;
            p.Save(path);
            var lines = File.ReadAllLines(path);
            var back = Profile.Load(path)!;
            Check($"\"{lines.FirstOrDefault(l => l.StartsWith("album "))}\" round-trips (last seen {back.AlbumLastSeen}, opened {back.AlbumOpened})",
                lines.Count(l => l.StartsWith("album ")) == 1 && lines.Contains("album 123 1") && back.AlbumLastSeen == 123 && back.AlbumOpened);
            File.WriteAllLines(path, lines.Where(l => !l.StartsWith("album ")));
            var old = Profile.Load(path)!;
            Check($"an old save without it loads (last seen {old.AlbumLastSeen}, opened {old.AlbumOpened}; {old.Collection.Total} copy, {old.Dp} DP)",
                old.AlbumLastSeen == 0 && !old.AlbumOpened && old.Collection.Total == 1 && old.Dp == p.Dp);
            var unopened = Fresh(14);
            unopened.Save(path);
            Check("a save that never opened the album has no album line", !File.ReadAllLines(path).Any(l => l.StartsWith("album")));
            File.WriteAllLines(path, lines.Select(l => l.StartsWith("album ") ? "album 77" : l).Append("album x y"));
            var partial = Profile.Load(path)!;
            Check($"a short line reads its last seen id (\"album 77\": {partial.AlbumLastSeen}, opened {partial.AlbumOpened}); a broken one is ignored",
                partial.AlbumLastSeen == 77 && !partial.AlbumOpened);
            Directory.Delete(tmp, true);
        }

        // ---- 10. Build time on 20,000 copies ----------------------------------------------------------------------------
        Console.WriteLine($"\nBuild time on a 20,000-copy collection (budget {BudgetMs} ms):");
        {
            var big = Fresh(0xB16);
            var rng = new Random(20261129);
            var pool = catalog.Sets.SelectMany(s => s.Pool.SelectMany(p => p.Value.Select(c => (c, p.Key, s.Info.Code)))).ToList();
            var copies = new List<CardCopy>();
            for (int i = 0; i < 20000; i++)
            {
                var (code, rarity, set) = pool[rng.Next(pool.Count)];
                var c = big.Collection.NewCopy(code, rarity, CopySource.Pack);
                var printing = printings.Of(code).Where(p => PrintingIndex.SetPrefix(p.SetCode) == set && p.Rarity == rarity).Select(p => (Printing?)p).FirstOrDefault();
                if (printing is Printing pr && rng.Next(10) > 0) big.Collection.Stamp(c, pr.SetCode, printings.DateOf(pr));
                if (rng.Next(20) == 0) c.Slab = Math.Max(1, c.Grade - rng.Next(2));
                if (rng.Next(50) == 0) c.ReadyAt = 99;
                c.Paid = 10 + rng.Next(100);
                copies.Add(c);
            }
            big.Collection.InsertAll(copies);
            var pins = copies.Where((_, i) => i % 200 == 0).Select(c => c.Id).ToHashSet();
            int Needed(uint code) => (int)(code % 3);
            var real = ShopShelves.Build(big, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());
            var times = new List<double>();
            double cold = 0;
            AlbumIndex? built = null;
            for (int run = 0; run < 6; run++)
            {
                var sw = Stopwatch.StartNew();
                built = AlbumIndex.Build(big, cards, printings, catalog, real, 2010, pins, Needed, archetypes);
                sw.Stop();
                if (run > 0) times.Add(sw.Elapsed.TotalMilliseconds); // the first run warms the JIT
                else cold = sw.Elapsed.TotalMilliseconds;
            }
            times.Sort();
            double median = times[times.Count / 2];
            var q = Stopwatch.StartNew();
            var everyCopy = built!.Pockets(new AlbumQuery { Sort = AlbumSort.Value, EveryCopy = true });
            double pocketsMs = q.Elapsed.TotalMilliseconds;
            q.Restart();
            var byCard = built.Pockets(new AlbumQuery { Sort = AlbumSort.SetNumber });
            double cardMs = q.Elapsed.TotalMilliseconds;
            q.Restart();
            var themes = built.ThemeChecklists;
            double themeMs = q.Elapsed.TotalMilliseconds;
            q.Restart();
            var related = built.Related(darkMagician);
            double relatedMs = q.Elapsed.TotalMilliseconds;
            Console.WriteLine($"    {big.Collection.Total} copies, {big.Collection.Distinct} cards: Build min {times[0]:F0} ms, median {median:F0} ms, max {times[^1]:F0} ms "
                              + $"(first, cold JIT: {cold:F0} ms); Pockets every copy by value {pocketsMs:F0} ms ({everyCopy.Count}), by card by set number {cardMs:F0} ms ({byCard.Count}); "
                              + $"ThemeChecklists on first use {themeMs:F0} ms ({themes.Count} themes); Related on first use {relatedMs:F0} ms");
            Check($"Build on {big.Collection.Total} copies: median {median:F0} ms, within {BudgetMs} ms", median <= BudgetMs && big.Collection.Total == 20000);
            Check($"a query on the built index stays quick (every copy by value {pocketsMs:F0} ms, under 100 ms)", pocketsMs < 100 && everyCopy.Count == 20000);
            // JAK-43: a tag search is a keystroke's work (the box re-reads on every key): the median of 5 runs, by copy and by card.
            const string tagBox = "#secret #ultra #slab -#new #monster #spell -dragon -magician";
            const string tagBox2 = "#rare #common -#gift -#desk -#front -#picked -#wish -#new e";
            double TagMs(string box, bool every)
            {
                built.Pockets(new AlbumQuery { Search = box, EveryCopy = every });
                var runs = new List<double>();
                for (int i = 0; i < 5; i++)
                {
                    var t = Stopwatch.StartNew();
                    built.Pockets(new AlbumQuery { Search = box, EveryCopy = every, Sort = AlbumSort.Value });
                    runs.Add(t.Elapsed.TotalMilliseconds);
                }
                runs.Sort();
                return runs[2];
            }
            double t1 = TagMs(tagBox, true), t2 = TagMs(tagBox, false), t3 = TagMs(tagBox2, true), t4 = TagMs(tagBox2, false);
            Console.WriteLine($"    tag search on {big.Collection.Total} copies (median of 5): \"{tagBox}\" every copy {t1:F1} ms, by card {t2:F1} ms; \"{tagBox2}\" every copy {t3:F1} ms, by card {t4:F1} ms");
            Check($"a tag search stays quick on 20,000 copies (slowest {Math.Max(Math.Max(t1, t2), Math.Max(t3, t4)):F1} ms, under 60 ms)", Math.Max(Math.Max(t1, t2), Math.Max(t3, t4)) < 60);
        }

        // ---- 12. The front page, the Champion's shelf and the slab case (JAK-40) -----------------------------------------
        Console.WriteLine("\nThe front page, the shelf and the slab case (JAK-40, AlbumFront):");
        {
            var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-front-{Guid.NewGuid():N}");
            Directory.CreateDirectory(tmp);
            var path = Path.Combine(tmp, "profile.txt");
            var today = new DateTime(2026, 11, 29);
            var orvelCtx = new AlleyContext { Cards = cards, Printings = printings };
            string Lines(IEnumerable<string> notes) => string.Join(" | ", notes);
            var potCode = Code("Pot of Greed");
            var mirrorCode = Code("Mirror Force");

            // 12.1 The three save lines round-trip; nothing set writes none; bad lines are skipped.
            {
                var p = Fresh(40);
                var a = Put(p, darkMagician, Rarity.UltraRare, grade: 9, slab: 9);
                var b = Put(p, sangan, Rarity.Common, grade: 8, slab: 8, set: "MRD-EN069", printed: "2002-06");
                var c = Put(p, potCode, Rarity.Rare);
                p.Save(path);
                var plain = File.ReadAllBytes(path);
                Check("a save with nothing placed has no front, shelf or plate line",
                    !File.ReadAllLines(path).Any(l => l.StartsWith("front ") || l.StartsWith("shelf ") || l.StartsWith("plate ")));
                var old = Profile.Load(path)!;
                old.Save(path);
                Check($"an old save with none loads (no slot set, no plate) and re-saves byte-identical ({plain.Length} bytes)",
                    old.Front.All(s => s == null) && old.Shelf.All(s => s == null) && old.Plates.Count == 0 && old.Front.Length == AlbumFront.Slots
                    && old.Shelf.Length == AlbumFront.Stands && File.ReadAllBytes(path).SequenceEqual(plain));
                AlbumFront.PlaceFront(p, 0, a);
                AlbumFront.PlaceFront(p, 3, c);
                AlbumFront.PlaceStand(p, 0, b);
                AlbumFront.PlaceStand(p, 9, a);
                AlbumFront.SetPlate(p, b.Id, PlateKind.Grade, today);
                AlbumFront.SetPlate(p, a.Id, PlateKind.Date, today);
                p.Save(path);
                var lines = File.ReadAllLines(path);
                var expect = new[]
                {
                    $"front 0 {a.Id} {darkMagician}", $"front 3 {c.Id} {potCode}", $"shelf 0 {b.Id} {sangan}", $"shelf 9 {a.Id} {darkMagician}",
                    $"plate {Math.Min(a.Id, b.Id)} {(a.Id < b.Id ? "date" : "grade")} 2026-11-29", $"plate {Math.Max(a.Id, b.Id)} {(a.Id < b.Id ? "grade" : "date")} 2026-11-29",
                };
                var written = lines.Where(l => l.StartsWith("front ") || l.StartsWith("shelf ") || l.StartsWith("plate ")).ToArray();
                var back = Profile.Load(path)!;
                var first = File.ReadAllBytes(path);
                back.Save(path);
                Check($"front/shelf/plate lines round-trip ({string.Join(" | ", written)}), and re-save byte-identical",
                    written.SequenceEqual(expect) && back.Front[0]?.CopyId == a.Id && back.Front[0]?.Code == darkMagician && back.Front[3]?.CopyId == c.Id
                    && back.Shelf[0]?.CopyId == b.Id && back.Shelf[9]?.CopyId == a.Id && back.Front.Count(s => s != null) == 2 && back.Shelf.Count(s => s != null) == 2
                    && back.Plates[b.Id].Kind == PlateKind.Grade && back.Plates[a.Id].Kind == PlateKind.Date && back.Plates[a.Id].Date == "2026-11-29"
                    && File.ReadAllBytes(path).SequenceEqual(first));
                File.WriteAllLines(path, File.ReadAllLines(path).Where(l => !l.StartsWith("front ") && !l.StartsWith("shelf ") && !l.StartsWith("plate "))
                    .Concat(new[] { "front 10 5 5", "front -1 5 5", "front x 5 5", "front 2 5", "shelf 12 1 1", "shelf 1 a 7", "plate 5 bogus 2026-11-29",
                                    "plate 5 grade 2026-13-45", "plate 5 0 2026-11-29", "plate 5 grade", "plate x name 2026-11-29", "plate 5 Name,Grade 2026-11-29" }));
                var bad = Profile.Load(path)!;
                bad.Save(path);
                Check("bad front/shelf/plate lines are skipped on load (and gone on the next save)",
                    bad.Front.All(s => s == null) && bad.Shelf.All(s => s == null) && bad.Plates.Count == 0 && File.ReadAllBytes(path).SequenceEqual(plain));
            }

            // 12.2 Prune: sold, staked and lost (scripted), cracked, at the desk, card missing from the card data.
            {
                var p = Fresh(41);
                p.Dp = 100000;
                var sold = Put(p, darkMagician, Rarity.UltraRare, grade: 8, paid: 400);                // front 1, sold
                var soldSlab = Put(p, dmg, Rarity.SecretRare, grade: 9, slab: 9, paid: 900);            // shelf 2 + plate, sold
                var staked = Put(p, mirrorCode, Rarity.UltraRare, grade: 8, slab: 8, paid: 500);       // shelf 3, staked and lost
                var cracked = Put(p, sangan, Rarity.Common, grade: 8, slab: 8, set: "MRD-EN069", printed: "2002-06"); // front 2 + shelf 0 + plate, cracked
                var desk = Put(p, potCode, Rarity.Rare, grade: 9, slab: 9, paid: 300);                // front 4 + shelf 1, sent to the desk
                var ghost = Put(p, 1, Rarity.Common, grade: 8, slab: 7);                              // a card the data doesn't have: front 5 + shelf 4 + plate
                var keep = Put(p, dma, Rarity.Common, grade: 8);                                      // front 6, untouched
                Check("placing them all: front 1, 2, 4, 5, 6; stands 0-4",
                    new[] { (1, sold), (2, cracked), (4, desk), (5, ghost), (6, keep) }.All(x => AlbumFront.PlaceFront(p, x.Item1, x.Item2) == null)
                    && new[] { (0, cracked), (1, desk), (2, soldSlab), (3, staked), (4, ghost) }.All(x => AlbumFront.PlaceStand(p, x.Item1, x.Item2) == null));
                AlbumFront.SetPlate(p, soldSlab.Id, PlateKind.Name, today);
                AlbumFront.SetPlate(p, cracked.Id, PlateKind.Printing, today);
                AlbumFront.SetPlate(p, ghost.Id, PlateKind.Grade, today);
                Check("the first prune clears only the card the data doesn't have (front 5, stand 4), with no note",
                    AlbumFront.Prune(p, cards, out var ghostCleared).Count == 0 && ghostCleared && p.Front[5] == null && p.Shelf[4] == null
                    && p.Front.Count(x => x != null) == 4 && p.Shelf.Count(x => x != null) == 4 && p.Plates.ContainsKey(ghost.Id));
                Check("then nothing to prune: no notes, nothing changed", AlbumFront.Prune(p, cards, out var noChange).Count == 0 && !noChange);
                int sale1 = SellDesk.Sell(p, sold, None), sale2 = SellDesk.Sell(p, soldSlab, None);
                // Staked and lost, as Ante.Hold and the loss settle it: the copy leaves the collection for Moth's rail.
                p.Collection.Remove(staked);
                p.Rail.Add(new RailEntry { Copy = staked, Price = 999, ExpiresAt = p.DuelsPlayed + 5 });
                GradingDesk.Crack(p, cracked);
                int deskGrade = GradingDesk.Submit(p, desk, express: false, None);
                var notes = AlbumFront.Prune(p, cards, out var changed);
                var want = new[]
                {
                    $"{Name(darkMagician)} left your front page.",
                    $"{Name(sangan)} left the shelf.",
                    $"{Name(dmg)} left the shelf.", $"The plate for {Name(dmg)} went with it.",
                    $"{Name(mirrorCode)} left the shelf.",
                };
                Check($"prune notes: {Lines(notes)}", notes.SequenceEqual(want) && changed && sale1 > 0 && sale2 > 0 && deskGrade == 0 && desk.AtDesk && !cracked.IsSlab);
                Check("sold: front 1 cleared; staked and lost: stand 3 cleared; cracked: stand 0 cleared, front 2 kept (the showcase takes Raw)",
                    p.Front[1] == null && p.Shelf[3] == null && p.Shelf[0] == null && p.Front[2]?.CopyId == cracked.Id && p.Shelf[2] == null);
                Check("at the desk: front 4 and stand 1 stay, drawn at the desk",
                    p.Front[4]?.CopyId == desk.Id && p.Shelf[1]?.CopyId == desk.Id
                    && AlbumFront.Showcase(p, Index(p))[4] is var s4 && s4.Copy == desk && s4.AtDesk && !s4.Pick
                    && AlbumFront.StandsView(p, Index(p))[1] is var st1 && st1.Copy == desk && st1.AtDesk && !st1.Pick);
                Check("card missing from the card data: front 5 and stand 4 cleared with no note; its plate stays while the copy does",
                    p.Front[5] == null && p.Shelf[4] == null && p.Plates.ContainsKey(ghost.Id) && notes.All(n => !n.Contains(" 1 ")));
                Check("the plate survives the crack; the sold slab's plate went with it",
                    p.Plates.ContainsKey(cracked.Id) && !p.Plates.ContainsKey(soldSlab.Id) && p.Front[6]?.CopyId == keep.Id);
                Check("a second prune finds nothing", AlbumFront.Prune(p, cards, out var again).Count == 0 && !again);
                // The cracked copy comes back a slab (express): back on a stand, its plate shows again.
                int regraded = GradingDesk.Submit(p, cracked, express: true, None);
                var placedBack = AlbumFront.PlaceStand(p, 0, cracked);
                Check($"the cracked copy regraded ({regraded}) goes back on a stand with its plate (\"{AlbumFront.PlateText(p, cracked, Name(sangan))}\"; plate line \"{AlbumFront.PlateLine(p, cracked)}\")",
                    regraded > 0 && placedBack == null && AlbumFront.PlateText(p, cracked, Name(sangan)) == $"{Name(sangan)} · MRD-EN069 · 2002"
                    && AlbumFront.PlateLine(p, cracked) == "MRD-EN069 · 2002");
                // The ghost copy goes (sold away by hand): its plate dies silently (the card data can't name it).
                p.Collection.Remove(ghost);
                var ghostNotes = AlbumFront.Prune(p, cards, out var ghostChanged);
                Check($"a gone copy whose card the data doesn't have: its plate is dropped with no note ({ghostNotes.Count} notes)",
                    ghostNotes.Count == 0 && ghostChanged && !p.Plates.ContainsKey(ghost.Id));
                // A vanished front-page copy with a plate (not on a stand): named by the code saved with its slot.
                var lone = Put(p, dmg, Rarity.UltraRare, grade: 8, paid: 300);
                AlbumFront.PlaceFront(p, 7, lone);
                AlbumFront.SetPlate(p, lone.Id, PlateKind.Name, today);
                SellDesk.Sell(p, lone, None);
                var loneNotes = AlbumFront.Prune(p, cards);
                Check($"a sold front-page copy with a plate: {Lines(loneNotes)}",
                    loneNotes.SequenceEqual(new[] { $"{Name(dmg)} left your front page.", $"The plate for {Name(dmg)} went with it." }));
            }

            // 12.3 Plates: the fixed texts.
            {
                var p = Fresh(42);
                var slab = Put(p, sangan, Rarity.Common, grade: 9, slab: 9, set: "MRD-EN069", printed: "2002-06");
                var bare = Put(p, darkMagician, Rarity.UltraRare, grade: 9, slab: 10);
                string Text(PlateKind? k, CardCopy c) { AlbumFront.SetPlate(p, c.Id, k, new DateTime(2026, 9, 3)); return $"{AlbumFront.PlateText(p, c, Name(c.Code))} / {AlbumFront.PlateLine(p, c)}"; }
                var plateTexts = new[] { Text(PlateKind.Name, slab), Text(PlateKind.Grade, slab), Text(PlateKind.Printing, slab), Text(PlateKind.Date, slab), Text(null, slab) };
                Check($"plate texts: {string.Join(" | ", plateTexts)}",
                    plateTexts.SequenceEqual(new[] { "Sangan / ", "Sangan · Grade 9 · Mint / Grade 9 · Mint", "Sangan · MRD-EN069 · 2002 / MRD-EN069 · 2002",
                                                "Sangan · Placed September 2026 / Placed Sep 2026", " / " }) && !p.Plates.ContainsKey(slab.Id));
                Check($"menu rows: Printing only with a printing ({string.Join(", ", AlbumFront.PlateKinds(bare))}); \"{AlbumFront.PlateMenuText(PlateKind.Grade, bare, Name(darkMagician), today)}\", \"{AlbumFront.PlateMenuText(null, bare, "", today)}\"",
                    !AlbumFront.PlateKinds(bare).Contains(PlateKind.Printing) && AlbumFront.PlateKinds(slab).Contains(PlateKind.Printing)
                    && AlbumFront.PlateMenuText(PlateKind.Grade, bare, Name(darkMagician), today) == $"{Name(darkMagician)} · Grade 10 · Gem Mint"
                    && AlbumFront.PlateMenuText(null, bare, "", today) == "No plate"
                    && AlbumFront.PlateMenuText(PlateKind.Date, bare, "X", today) == "X · Placed November 2026");
                AlbumFront.SetPlate(p, 999999, PlateKind.Name, today);
                Check("a plate for a copy you don't own isn't set", !p.Plates.ContainsKey(999999));
            }

            // 12.4 Odile's picks: distinct cards, never a placed copy or card, in Top order.
            {
                var p = Fresh(43);
                var rng = new Random(43);
                var pool = catalog.Sets.SelectMany(s => s.Pool.SelectMany(pr => pr.Value.Select(c => (c, pr.Key)))).Distinct().Take(400).ToList();
                foreach (var (code, rarity) in pool.Take(40)) Put(p, code, rarity, grade: 5 + rng.Next(5), slab: rng.Next(4) == 0 ? 8 : 0);
                var index0 = Index(p);
                var top = index0.Top(int.MaxValue).Select(e => e.Face).ToList();
                // Three more copies of the two most valuable cards, so distinctness matters.
                foreach (var c in top.Take(2).ToList()) for (int i = 0; i < 3; i++) Put(p, c.Code, c.Rarity, grade: c.Grade, slab: c.Slab);
                var index = Index(p);
                top = index.Top(int.MaxValue).Select(e => e.Face).ToList();
                var placedCopy = top[0];                         // the best copy, placed in slot 4
                var placedCard = top.First(c => c.Code != placedCopy.Code && top.IndexOf(c) > 3); // a mid card, placed in slot 7
                AlbumFront.PlaceFront(p, 4, placedCopy);
                AlbumFront.PlaceFront(p, 7, placedCard);
                var shown = AlbumFront.Showcase(p, index);
                var expectPicks = new List<CardCopy>();
                var usedCodes = new HashSet<uint> { placedCopy.Code, placedCard.Code };
                foreach (var c in top)
                    if (expectPicks.Count < 8 && c.Id != placedCopy.Id && c.Id != placedCard.Id && usedCodes.Add(c.Code)) expectPicks.Add(c);
                var picks = shown.Where(s => s.Pick).Select(s => s.Copy!).ToList();
                Check($"showcase: 10 slots, placed 4 and 7 as placed, 8 picks ({string.Join(", ", picks.Take(4).Select(c => Name(c.Code)))}...) in Top order, distinct cards, no placed copy or card",
                    shown.Count == 10 && shown[4].Copy == placedCopy && !shown[4].Pick && shown[7].Copy == placedCard && !shown[7].Pick
                    && picks.SequenceEqual(expectPicks) && shown.Select(s => s.Copy!.Code).Distinct().Count() == 10
                    && shown.Select((s, i) => (s, i)).All(x => x.s.Slot == x.i));
                var none = Fresh(44);
                Put(none, darkMagician, Rarity.UltraRare);
                Put(none, darkMagician, Rarity.Common);
                Put(none, dmg, Rarity.SecretRare);
                var few = AlbumFront.Showcase(none, Index(none));
                Check("with 2 cards: 2 picks (one per card), 8 empty sleeves", few.Count(s => s.Pick) == 2 && few.Skip(2).All(s => s.Copy == null && !s.Pick));
                Check("picks are display only: not shown, not protected", picks.All(c => !AlbumFront.IsShown(p, c.Id)) && AlbumFront.IsShown(p, placedCopy.Id));
            }

            // 12.5 Stands drawn, StandsView and the case.
            {
                IEnumerable<uint> Commons() => catalog.Sets.SelectMany(s => s.Pool.Where(kv => kv.Key == Rarity.Common).SelectMany(kv => kv.Value)).Distinct();
                Profile WithSlabs(int n, uint salt)
                {
                    var p = Fresh(salt);
                    var codes = Commons().Where(c => c != darkMagician).Take(n).ToList();
                    for (int i = 0; i < n; i++) Put(p, codes[i], Rarity.Common, grade: 9, slab: 5 + i % 5);
                    Put(p, darkMagician, Rarity.UltraRare);  // a Raw copy: never on a stand
                    return p;
                }
                var drawn = new[] { 0, 3, 6, 12 }.Select(n => AlbumFront.StandsDrawn(WithSlabs(n, (uint)(50 + n)))).ToList();
                Check($"stands drawn for 0, 3, 6, 12 slabs: {string.Join(", ", drawn)} (max(5, min(10, slabs)))", drawn.SequenceEqual(new[] { 5, 5, 6, 10 }));
                var three = WithSlabs(3, 53);
                var view3 = AlbumFront.StandsView(three, Index(three));
                Check("3 slabs: 3 stands hold Odile's picks, 7 are dust; the case is empty",
                    view3.Count == 10 && view3.Take(3).All(s => s.Pick && s.Copy!.IsSlab) && view3.Skip(3).All(s => s.Copy == null) && AlbumFront.Case(three, Index(three)).Count == 0);
                var raw = three.Collection.CopiesOf(darkMagician)[0];
                var before = three.Shelf.ToArray();
                Check($"PlaceStand refuses a Raw copy (\"{AlbumFront.PlaceStand(three, 0, raw)}\") and changes nothing",
                    AlbumFront.PlaceStand(three, 0, raw) == "Only slabs go on a stand." && three.Shelf.SequenceEqual(before));
                Check("PlaceStand takes a copy at the desk; refuses a bad stand and a copy you don't own",
                    AlbumFront.PlaceStand(three, 5, new CardCopy { Id = 999999, Slab = 9 }) == AlbumFront.RefuseNoCopy
                    && AlbumFront.PlaceStand(three, 10, view3[0].Copy!) == AlbumFront.RefuseNoSlot
                    && (raw.ReadyAt = 99) > 0 && AlbumFront.PlaceStand(three, 4, raw) == null && three.Shelf[4]?.CopyId == raw.Id);
                raw.ReadyAt = 0;
                AlbumFront.TakeOffStand(three, 4);

                // 14 slabs with ties: the case holds the 4 the stands leave, grade then value then set number.
                var p = WithSlabs(10, 60);
                // A card printed in two sets of different years, two Common slabs at grade 4 (lower than all 10 above), one per printing.
                uint twin = 0; string early = "", late = "", earlyYm = "", lateYm = "";
                foreach (var code in Commons())
                {
                    var dated = printings.Of(code).Where(pr => pr.Rarity == Rarity.Common && pr.SetCode.Contains("-EN")).Select(pr => (pr.SetCode, date: printings.DateOf(pr)))
                        .Where(x => x.date.Length >= 7).GroupBy(x => x.date.Substring(0, 4)).Select(g => g.First()).OrderBy(x => x.date, StringComparer.Ordinal).ToList();
                    if (dated.Count < 2 || p.Collection.Owns(code)) continue;
                    twin = code; early = dated[0].SetCode; earlyYm = dated[0].date.Substring(0, 7); late = dated[^1].SetCode; lateYm = dated[^1].date.Substring(0, 7);
                    break;
                }
                var lateSlab = Put(p, twin, Rarity.Common, grade: 9, slab: 3, set: late, printed: lateYm);
                var earlySlab = Put(p, twin, Rarity.Common, grade: 9, slab: 3, set: early, printed: earlyYm);
                var cheap4 = Put(p, Code("Sangan"), Rarity.Common, grade: 9, slab: 4);
                var dear4 = Put(p, Code("Mirror Force"), Rarity.UltraRare, grade: 9, slab: 4);
                var idx = Index(p);
                var stands = AlbumFront.StandsView(p, idx);
                var caseList = AlbumFront.Case(p, idx);
                var slabsAll = p.Collection.All.Where(c => c.IsSlab).ToList();
                Check($"14 slabs: 10 on stands (picks), the case holds 4: {string.Join(", ", caseList.Select(c => $"{Name(c.Code)} {c.Slab} {c.Set}"))}",
                    stands.All(s => s.Pick && s.Copy != null) && caseList.Count == 4
                    && stands.Select(s => s.Copy!).Concat(caseList).ToHashSet().SetEquals(slabsAll) && AlbumFront.StandsDrawn(p) == 10);
                var dmVal = idx.Top(int.MaxValue).ToDictionary(e => e.Face.Id, e => e.Value);
                Check($"case order: grade high-low, then value ({Name(dear4.Code)} {dmVal[dear4.Id]} before {Name(cheap4.Code)} {dmVal[cheap4.Id]}), then set number ({early} before {late})",
                    twin != 0 && dmVal[dear4.Id] > dmVal[cheap4.Id] && dmVal[earlySlab.Id] == dmVal[lateSlab.Id]
                    && caseList.SequenceEqual(new[] { dear4, cheap4, earlySlab, lateSlab }));
                Check("stand picks run in the same order (grade high-low)", stands.Zip(stands.Skip(1)).All(z => z.First.Copy!.Slab >= z.Second.Copy!.Slab));
                // Placing a case slab on stand 2 puts it there; the pick it replaced drops to the case's head.
                var bumped = stands[2].Copy!;
                AlbumFront.PlaceStand(p, 2, lateSlab);
                var stands2 = AlbumFront.StandsView(p, idx);
                var case2 = AlbumFront.Case(p, idx);
                Check("a placed slab takes its stand, the picks shift past it, and the case never repeats a stand's slab",
                    stands2[2].Copy == lateSlab && !stands2[2].Pick && stands2.Count(s => s.Copy == lateSlab) == 1 && !case2.Contains(lateSlab)
                    && case2.Count == 4 && stands2.Select(s => s.Copy!).Concat(case2).ToHashSet().SetEquals(slabsAll) && stands2.Any(s => s.Copy == bumped) | case2.Contains(bumped));
                // Moving: placing the same slab on stand 5 swaps with stand 5's (unfilled: stand 2 is Odile's again).
                AlbumFront.PlaceStand(p, 5, lateSlab);
                Check("placing a stand's slab on another stand moves it (a copy is on at most one stand)", p.Shelf[5]?.CopyId == lateSlab.Id && p.Shelf[2] == null);
                AlbumFront.SwapStand(p, 5, 0);
                Check("SwapStand swaps two stands", p.Shelf[0]?.CopyId == lateSlab.Id && p.Shelf[5] == null);
            }

            // 12.6 Place, move, make hero, take off on the front page.
            {
                var p = Fresh(45);
                var x = Put(p, darkMagician, Rarity.UltraRare);
                var y = Put(p, dmg, Rarity.SecretRare);
                var z = Put(p, sangan, Rarity.Common);
                AlbumFront.PlaceFront(p, 1, x);
                AlbumFront.PlaceFront(p, 3, y);
                AlbumFront.PlaceFront(p, 3, x);   // x moves to 3, y goes to 1 (a swap)
                bool swapped = p.Front[3]?.CopyId == x.Id && p.Front[1]?.CopyId == y.Id && p.Front.Count(s => s?.CopyId == x.Id) == 1;
                AlbumFront.SwapFront(p, 1, 0);    // make hero
                bool hero = p.Front[0]?.CopyId == y.Id && p.Front[1] == null;
                AlbumFront.PlaceFront(p, 3, z);   // replaces x
                bool replaced = p.Front[3]?.CopyId == z.Id && !AlbumFront.IsShown(p, x.Id);
                AlbumFront.TakeOffFront(p, 0);
                Check("place, move (swap), make hero, replace, take off", swapped && hero && replaced && p.Front[0] == null && !AlbumFront.IsShown(p, y.Id)
                    && AlbumFront.PlaceFront(p, 10, x) == AlbumFront.RefuseNoSlot && AlbumFront.PlaceFront(p, 2, new CardCopy { Id = 99999 }) == AlbumFront.RefuseNoCopy);
                // A copy may be on the front page and a stand at once.
                var s = Put(p, mirrorCode, Rarity.UltraRare, slab: 9);
                AlbumFront.PlaceFront(p, 5, s);
                AlbumFront.PlaceStand(p, 0, s);
                var w1 = AlbumFront.ShownWarning(p, s.Id);
                AlbumFront.SetPlate(p, s.Id, PlateKind.Name, today);
                var w2 = AlbumFront.ShownWarning(p, s.Id);
                AlbumFront.TakeOffFront(p, 5);
                var w3 = AlbumFront.ShownWarning(p, s.Id);
                AlbumFront.SetPlate(p, s.Id, null, today);
                var w4 = AlbumFront.ShownWarning(p, s.Id);
                Check($"sale warnings: \"{AlbumFront.ShownWarning(p, z.Id)}\" | \"{w1}\" | \"{w2}\" | \"{w3}\" | \"{w4}\" | none for an unshown copy",
                    AlbumFront.ShownWarning(p, z.Id) == "It's on your front page." && w1 == "It's on your front page and the shelf."
                    && w2 == "It's on your front page and the shelf, with a plate. The plate goes with it." && w3 == "It's on the shelf, with a plate. The plate goes with it."
                    && w4 == "It's on the shelf." && AlbumFront.ShownWarning(p, x.Id) == null);
            }

            // 12.7 Protections: Orvel's table, Sell spares, the bond trade.
            {
                var p = Fresh(46);
                var dear = Put(p, mirrorCode, Rarity.UltraRare, grade: 9, slab: 9, paid: 900);
                var dear2 = Put(p, dmg, Rarity.SecretRare, grade: 9, paid: 900);
                var other = Put(p, darkMagician, Rarity.UltraRare, grade: 9, paid: 900);
                var spares = Enumerable.Range(0, 6).Select(_ => Put(p, potCode, Rarity.Rare, grade: 8, paid: 40)).ToList();
                var stake0 = Ante.Stakeable(p, None, 0);
                AlbumFront.PlaceFront(p, 0, dear2);
                AlbumFront.PlaceStand(p, 0, dear);
                var stake1 = Ante.Stakeable(p, None, 0);
                string? orvelFront = Ante.Blocked(p, AlleyTier.Orvel, null, dear2, None, orvelCtx);
                string? orvelShelf = Ante.Blocked(p, AlleyTier.Orvel, null, dear, None, orvelCtx);
                string? orvelOther = Ante.Blocked(p, AlleyTier.Orvel, null, other, None, orvelCtx);
                Check($"Orvel: Stakeable leaves out shown copies ({stake0.Count} -> {stake1.Count}); Blocked: {orvelFront} / {orvelShelf}; an unshown copy isn't refused for it (\"{orvelOther}\")",
                    stake0.Contains(dear) && stake0.Contains(dear2) && !stake1.Contains(dear) && !stake1.Contains(dear2) && stake1.Contains(other)
                    && orvelFront == "\"That one's on your front page. Take it down first, if you mean it.\""
                    && orvelShelf == "\"That one's on your shelf. Take it down first, if you mean it.\"" && orvelOther != orvelFront && orvelOther != orvelShelf);
                var pins = new HashSet<int>();
                var sp0 = p.Collection.Spares(None, pins);
                var worst = sp0.First(c => c.Code == potCode);
                AlbumFront.PlaceFront(p, 3, worst);
                var sp1 = p.Collection.Spares(None, pins);
                int dpBefore = p.Dp;
                int got = SellDesk.SellSpares(p, sp0, None);   // the old list, shown copy and all
                Check($"Sell spares: Collection.Spares skips a shown copy ({sp0.Count} -> {sp1.Count}); SellSpares given it anyway keeps it (sold {got} DP, it's still yours)",
                    sp0.Contains(worst) && !sp1.Contains(worst) && sp1.Count == sp0.Count - 1 && p.Collection.CopiesOf(potCode).Contains(worst) && got > 0 && p.Dp == dpBefore + got);
                // The bond trade's give list and the trade itself (an unlocks table that reads the decks, as the game's does).
                var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
                    .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
                var bonds = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), n => deckFiles.TryGetValue(n, out var f) ? Deck.LoadYdk(f) : null, catalog);
                p.Unlocks.Add("bondtrade:vera");
                var offers = bonds.TradeOffers(p, "vera");
                Put(p, Code("Blue-Eyes Ultimate Dragon"), Rarity.UltraRare, grade: 9, paid: 900);
                uint take = offers.LastOrDefault();
                var gives0 = take == 0 ? new List<CardCopy>() : bonds.TradeGives(p, take, None);
                var giveShown = gives0.FirstOrDefault(c => !AlbumFront.IsShown(p, c.Id));
                if (giveShown != null) AlbumFront.PlaceFront(p, 8, giveShown);
                var gives1 = take == 0 ? new List<CardCopy>() : bonds.TradeGives(p, take, None);
                string? refused = null;
                var traded = giveShown == null ? null : bonds.Trade(p, "vera", take, giveShown, None, out refused);
                Check($"bond trade ({offers.Count} offers; take {Name(take)}): TradeGives leaves out shown copies ({gives0.Count} -> {gives1.Count}; the stand slab and hero never offered); Trade refuses one (\"{refused}\")",
                    giveShown != null && !gives1.Contains(giveShown) && gives1.Count == gives0.Count - 1 && !gives0.Contains(dear) && !gives0.Contains(dear2)
                    && traded == null && refused == AlbumFront.TradeRefusal && p.Collection.CopiesOf(giveShown.Code).Contains(giveShown));
            }

            // 12.8 Opening the album and placing cards writes no ledger line and moves no DP.
            {
                var p = Fresh(47);
                p.Dp = 7777;
                p.Spend(Ledger.Grading, 100);
                p.Earn(Ledger.Sell, 50);
                var a = Put(p, darkMagician, Rarity.UltraRare, grade: 9, slab: 9);
                var b = Put(p, dmg, Rarity.SecretRare);
                Put(p, sangan, Rarity.Common);
                p.Save(path);
                string Ledgers() => string.Join("\n", File.ReadAllLines(path).Where(l => l.StartsWith("spent ") || l.StartsWith("earned ") || l.StartsWith("dp ")));
                var ledger0 = Ledgers();
                int dp0 = p.Dp;
                var spent0 = p.DpSpent.ToDictionary(k => k.Key, k => k.Value);
                var earned0 = p.DpEarned.ToDictionary(k => k.Key, k => k.Value);
                var idx = Index(p);
                AlbumFront.Prune(p, cards);
                AlbumFront.Showcase(p, idx); AlbumFront.StandsView(p, idx); AlbumFront.Case(p, idx); AlbumFront.StandsDrawn(p);
                AlbumFront.PlaceFront(p, 0, b); AlbumFront.PlaceFront(p, 1, a); AlbumFront.SwapFront(p, 0, 1); AlbumFront.PlaceStand(p, 0, a);
                AlbumFront.SetPlate(p, a.Id, PlateKind.Grade, today); AlbumFront.SetPlate(p, a.Id, PlateKind.Date, today);
                AlbumFront.TakeOffFront(p, 1); AlbumFront.Prune(p, cards);
                p.Save(path);
                Check($"opening the album and placing cards writes no ledger line ({ledger0.Replace("\n", "; ")}) and moves no DP",
                    Ledgers() == ledger0 && p.Dp == dp0 && p.DpSpent.Count == spent0.Count && p.DpSpent.All(k => spent0[k.Key] == k.Value)
                    && p.DpEarned.Count == earned0.Count && p.DpEarned.All(k => earned0[k.Key] == k.Value));
            }
            Directory.Delete(tmp, true);
        }

        // ---- 13. Stamps, covers and Gus's keepsake (JAK-41, JAK-42) --------------------------------------------------------
        StampsCoversKeepsakes(Check, cards, root, printings, catalog, unlocks, circuits, roster, Fresh, p => Index(p));

        // ---- 14. Themed spreads (JAK-44) ----------------------------------------------------------------------------------
        ThemedSpreads(Check, cards, root, printings, catalog, unlocks, circuits, roster, Fresh, (p, year) => Index(p, year));

        // ---- 16. The Road page (JAK-45) -----------------------------------------------------------------------------------
        RoadPage(Check, cards, root, printings, catalog, unlocks, Fresh, (p, year) => Index(p, year));

        // ---- 15. Search tags and view memory (JAK-43) ---------------------------------------------------------------------
        SearchTags(Check, cards, Fresh, Put, Index, Code, Name, darkMagician, dmg, sangan, lob);
        ViewMemory(Check, Fresh, Put, darkMagician);

        // ---- 11. A real save (read only) ---------------------------------------------------------------------------------
        if (savePath != null)
        {
            Console.WriteLine($"\nA real save, read only ({Path.GetFileName(savePath)}):");
            var real = Profile.Load(savePath);
            if (real == null) Check($"the save loads ({savePath})", false);
            else
            {
                real.Collection.CommonestOf = Commonest;
                real.Collection.Texts = texts;
                int shopYear = circuits.ShopYear(real);
                var shelves = ShopShelves.Build(real, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());
                var sw = Stopwatch.StartNew();
                var index = AlbumIndex.Build(real, cards, printings, catalog, shelves, shopYear, new HashSet<int>(), None, archetypes);
                sw.Stop();
                Console.WriteLine($"    {real.Collection.Total} copies, {real.Collection.Distinct} cards, shop year {shopYear}, level {real.Level}: Build {sw.ElapsedMilliseconds} ms; "
                                  + $"{index.Stats.SetsOpen} sets open, {index.Stats.SetsComplete} complete, worth {index.Stats.Worth}, {index.ThemeChecklists.Count} themes");
                ParityFailures(real, index, "the real save");
                Check($"every card is in the album ({index.Pockets(new AlbumQuery()).Count} pockets == {real.Collection.Distinct}; every copy {index.Pockets(new AlbumQuery { EveryCopy = true }).Count} == {real.Collection.Total})",
                    index.Pockets(new AlbumQuery()).Count == real.Collection.Distinct && index.Pockets(new AlbumQuery { EveryCopy = true }).Count == real.Collection.Total);
                Check($"the complete sets are the ones in SetsDone that are still full ({index.Sets.Count(s => s.Complete)})",
                    index.Sets.Where(s => s.Complete).All(s => real.SetsDone.ContainsKey(s.Set.Info.Code)));

                // JAK-43 on the real save: #slab against the Slabs chip, by card and by copy (read only, in memory).
                {
                    var tagCards = index.Pockets(new AlbumQuery { Search = "#slab" });
                    var chipCards = index.Pockets(new AlbumQuery { SlabsOnly = true });
                    var tagCopies = index.Pockets(new AlbumQuery { Search = "#slab", EveryCopy = true });
                    var chipCopies = index.Pockets(new AlbumQuery { SlabsOnly = true, EveryCopy = true });
                    Console.WriteLine($"    #slab: {tagCards.Count} pockets ({tagCopies.Count} copies); the Slabs chip: {chipCards.Count} pockets ({chipCopies.Count} copies); slab copies in the save: {real.Collection.All.Count(c => c.IsSlab)}");
                    Check($"the real save's #slab equals the Slabs chip ({tagCards.Count} == {chipCards.Count} pockets, {tagCopies.Count} == {chipCopies.Count} copies, faces alike)",
                        tagCards.Select(e => (e.Code, e.Face.Id)).SequenceEqual(chipCards.Select(e => (e.Code, e.Face.Id)))
                        && tagCopies.Select(e => e.Face.Id).SequenceEqual(chipCopies.Select(e => e.Face.Id)) && tagCopies.Count == real.Collection.All.Count(c => c.IsSlab));
                    var view = real.AlbumView;
                    Console.WriteLine($"    its album view: {(view.IsDefault ? "v1's defaults (no albumview line)" : view.Line())}");
                }

                // JAK-41 on the real save (in memory only): its stamp steps against its real counts, and what a first check back-dates.
                PrintStampSteps(real, index, catalog, "the real save");
                var realStamps0 = real.Stamps.Count;
                var realLedger = (real.Dp, real.DpSpent.Values.Sum(), real.DpEarned.Values.Sum());
                var firstCheck = AlbumStamps.Check(real, index, catalog, new DateTime(2026, 11, 29));
                Console.WriteLine($"    its first check records {firstCheck.Count} stamps at once (back-dated: recorded now, 2026-11-29): {(firstCheck.Count > 0 ? string.Join(", ", firstCheck) : "none")}");
                Check($"the real save's first check records exactly the stamps its counts meet ({firstCheck.Count}; {realStamps0} before), moves no DP and writes no ledger line, and a second check records none",
                    firstCheck.All(id => AlbumStamps.Progress(real, index, catalog, id) is var pr && pr.have >= pr.need)
                    && AlbumStamps.All.Where(d => !real.Stamps.ContainsKey(d.Id)).All(d => d.Measure == StampMeasure.Spreads || AlbumStamps.Progress(real, index, catalog, d.Id) is var q && q.have < q.need)
                    && (real.Dp, real.DpSpent.Values.Sum(), real.DpEarned.Values.Sum()) == realLedger && AlbumStamps.Check(real, index, catalog, new DateTime(2026, 12, 1)).Count == 0);

                // JAK-40 on the real save: nothing placed yet, so Odile's picks fill the front page and the stands. Saves go to a
                // temporary folder only (the file given is never written).
                int slabCount = real.Collection.All.Count(c => c.IsSlab);
                var notes = AlbumFront.Prune(real, cards, out var pruned);
                var showcase = AlbumFront.Showcase(real, index);
                var stands = AlbumFront.StandsView(real, index);
                var caseList = AlbumFront.Case(real, index);
                Console.WriteLine($"    front page: {string.Join(", ", showcase.Select(s => s.Copy == null ? "-" : $"{cards.Get(s.Copy.Code)?.Name ?? s.Copy.Code.ToString()}{(s.Pick ? "" : " (placed)")}"))}");
                Console.WriteLine($"    {slabCount} slabs: {AlbumFront.StandsDrawn(real)} stands drawn ({string.Join(", ", stands.Where(s => s.Copy != null).Select(s => $"{cards.Get(s.Copy!.Code)?.Name} {s.Copy!.Slab}{(s.AtDesk ? " at desk" : "")}"))}); case {caseList.Count}");
                Check($"the real save prunes cleanly ({notes.Count} notes{(notes.Count > 0 ? ": " + string.Join(" | ", notes) : "")}) and its front page shows {Math.Min(10, real.Collection.Distinct)} distinct cards",
                    showcase.Count == 10 && showcase.Where(s => s.Copy != null).Select(s => s.Copy!.Code).Distinct().Count() == showcase.Count(s => s.Copy != null)
                    && showcase.Count(s => s.Copy != null) == Math.Min(10, real.Collection.Distinct));
                // Placed stands (a save that has some): each live one holds a slab or a copy at the desk, worked out here apart from AlbumFront.
                var liveIds = real.Collection.All.ToDictionary(c => c.Id);
                var placedStands = real.Shelf.Select((s, i) => (s, i)).Where(x => x.s != null && liveIds.TryGetValue(x.s.CopyId, out var c) && (c.IsSlab || c.AtDesk))
                    .GroupBy(x => x.s!.CopyId).Select(g => (copy: liveIds[g.Key], at: g.First().i)).ToList();
                int placedAway = placedStands.Count(x => !x.copy.IsSlab);
                int furthest = placedStands.Count == 0 ? 0 : placedStands.Max(x => x.at) + 1;
                int expectDrawn = Math.Max(5, Math.Min(10, Math.Max(slabCount + placedAway, furthest)));
                var onStands = stands.Where(s => s.Copy != null).Select(s => s.Copy!).ToList();
                Check($"every slab is on a stand or in the case, once ({onStands.Count} on stands, {placedStands.Count} placed, {caseList.Count} in the case, {slabCount} slabs)",
                    onStands.Where(c => c.IsSlab).Concat(caseList).ToHashSet().SetEquals(real.Collection.All.Where(c => c.IsSlab))
                    && onStands.Count + caseList.Count == slabCount + placedAway && onStands.Distinct().Count() == onStands.Count
                    && !caseList.Intersect(onStands).Any() && caseList.Distinct().Count() == caseList.Count
                    && placedStands.All(x => stands[x.at].Copy == x.copy && !stands[x.at].Pick));
                Check($"stands drawn: {AlbumFront.StandsDrawn(real)} (expected {expectDrawn}: max(5, min(10, slabs{(placedStands.Count > 0 ? ", furthest placed stand" : "")})))",
                    AlbumFront.StandsDrawn(real) == expectDrawn);
                var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-real-{Guid.NewGuid():N}");
                Directory.CreateDirectory(tmp);
                var copyPath = Path.Combine(tmp, "profile.txt");
                // The stamps the check above recorded round-trip on their own copy; the byte checks below are the save as loaded.
                {
                    var stamped = Path.Combine(tmp, "stamped.txt");
                    real.Save(stamped, backup: false);
                    var once1 = File.ReadAllBytes(stamped);
                    var back1 = Profile.Load(stamped)!;
                    back1.Save(stamped, backup: false);
                    var stampLines = File.ReadAllLines(stamped).Where(l => l.StartsWith("albumstamp ")).ToList();
                    Check($"the real save with its stamps re-saves byte-identical harness to harness ({stampLines.Count} albumstamp lines: {string.Join(" | ", stampLines.Take(5))}{(stampLines.Count > 5 ? " ..." : "")})",
                        File.ReadAllBytes(stamped).SequenceEqual(once1) && stampLines.Count == real.Stamps.Count && back1.Stamps.Count == real.Stamps.Count);
                    foreach (var id in firstCheck) real.Stamps.Remove(id);
                }
                real.Save(copyPath, backup: false);
                var once = File.ReadAllBytes(copyPath);
                Profile.Load(copyPath)!.Save(copyPath, backup: false);
                bool sameAsGiven = once.SequenceEqual(File.ReadAllBytes(savePath));
                Console.WriteLine($"    re-saved to a temporary copy: {(sameAsGiven ? "byte-identical to the file given" : $"differs from the file given ({once.Length} vs {new FileInfo(savePath).Length} bytes; lines only in the given file: {File.ReadAllLines(savePath).Except(File.ReadAllLines(copyPath)).Count()}, only in the re-save: {File.ReadAllLines(copyPath).Except(File.ReadAllLines(savePath)).Count()}; first difference at line {FirstDiff(File.ReadAllLines(savePath), File.ReadAllLines(copyPath))})")}");
                Check($"the real save re-saves {(real.Front.Concat(real.Shelf).Any(x => x != null) || real.Plates.Count > 0 ? "with its front, shelf and plate lines" : "with no front, shelf or plate line (none placed)")}, and a second load+save is byte-identical",
                    File.ReadAllBytes(copyPath).SequenceEqual(once) && (pruned || real.Front.Any(s => s != null) || real.Shelf.Any(s => s != null) || real.Plates.Count > 0
                        || !File.ReadAllLines(copyPath).Any(l => l.StartsWith("front ") || l.StartsWith("shelf ") || l.StartsWith("plate "))));
                Directory.Delete(tmp, true);

                // JAK-44 on the real save: a fresh in-memory load (nothing above changes), its spreads open and how full.
                var mine = Profile.Load(savePath)!;
                mine.Collection.CommonestOf = Commonest;
                mine.Collection.Texts = texts;
                var mineIndex = AlbumIndex.Build(mine, cards, printings, catalog, ShopShelves.Build(mine, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>()),
                    circuits.ShopYear(mine), new HashSet<int>(), None, archetypes);
                SpreadsOnSave(Check, mine, mineIndex, cards, root, unlocks, circuits, roster, catalog);
            }
        }

        Console.WriteLine($"\n{(failures == 0 ? "All album checks passed." : $"{failures} album checks failed.")}");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>
    /// Prints each stamp's step against a save's real counts (ALBUM-NEXT-DESIGN 2.2: "the build agent prints Collection.Distinct at
    /// each band's clear ... and from the owner's save copy"): cards, sets, master sets (by the index), slabs, Gem Mint slabs, Gus's ten.
    /// </summary>
    private static void PrintStampSteps(Profile p, AlbumIndex? index, PackCatalog catalog, string label)
    {
        int slabs = p.Collection.All.Count(c => c.IsSlab && !c.IsKeepsake), gems = p.Collection.All.Count(c => c.Slab >= 10 && !c.IsKeepsake);
        var (gusDone, gusOf) = Keepsakes.GusProgress(p, catalog);
        Console.WriteLine($"    {label}: {p.Collection.Distinct} cards (Collection.Distinct), {p.Collection.Total} copies, {p.SetsDone.Count} sets complete, "
                          + $"{(index != null ? AlbumStamps.MasterSets(index).ToString() : "?")} master sets, {slabs} slabs, {gems} Gem Mint, Gus's ten {gusDone} of {gusOf}, level {p.Level}");
        Console.WriteLine("      " + string.Join(", ", AlbumStamps.All.Select(d =>
        {
            var (have, need) = AlbumStamps.Progress(p, index, catalog, d.Id);
            string mark = p.Stamps.ContainsKey(d.Id) ? "recorded" : d.Measure == StampMeasure.Spreads ? "JAK-44" : have >= need ? "MET" : $"{have}/{need}";
            return $"{d.Id} {mark}";
        })));
    }

    /// <summary>
    /// `--album-stamps &lt;save or folder&gt;`: each save's stamp steps against its real counts (read only), for the owner's save and a
    /// `--campaign-sim` run's band snapshots (YGO_SIM_SNAPSHOTS). A folder's *.txt saves are read in name order.
    /// </summary>
    public static int Stamps(ICardDataProvider cards, string root, string path)
    {
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, cards);
        var texts = VersionSetup.Load(cards, root);
        var files = Directory.Exists(path) ? Directory.GetFiles(path, "*.txt").OrderBy(f => File.GetLastWriteTimeUtc(f)).ThenBy(f => f, StringComparer.Ordinal).ToArray()
            : File.Exists(path) ? new[] { path } : Array.Empty<string>();
        if (files.Length == 0) { Console.WriteLine($"No saves at {path}."); return 1; }
        Console.WriteLine($"Album stamp steps (ALBUM-NEXT-DESIGN 2.2), {files.Length} save{(files.Length == 1 ? "" : "s")}, read only:");
        foreach (var f in files)
        {
            var p = Profile.Load(f);
            if (p == null) { Console.WriteLine($"  {Path.GetFileName(f)}: doesn't load"); continue; }
            p.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            p.Collection.Texts = texts;
            var index = AlbumIndex.Build(p, cards, printings, catalog, null, 9999, new HashSet<int>(), _ => 0);
            PrintStampSteps(p, index, catalog, Path.GetFileName(f));
            var met = AlbumStamps.Check(p, index, catalog, DateTime.Today);
            Console.WriteLine($"      a first check here would record: {(met.Count > 0 ? string.Join(", ", met) : "none")}");
        }
        return 0;
    }

    /// <summary>A card data provider without one card (a mod that removed it): Gus's keepsake waits for it.</summary>
    private sealed class Without : ICardDataProvider
    {
        private readonly ICardDataProvider _inner;
        private readonly uint _hide;
        public Without(ICardDataProvider inner, uint hide) { _inner = inner; _hide = hide; }
        public CardInfo? Get(uint code) => code == _hide ? null : _inner.Get(code);
        public IEnumerable<CardInfo> All => _inner.All.Where(c => c.Code != _hide);
    }

    /// <summary>
    /// Section 13 (JAK-41, JAK-42; ALBUM-NEXT-DESIGN 2.7 and 3.6, ALBUM-NEXT-SPEC "JAK-41 + JAK-42 build interfaces"): covers.txt,
    /// the cover drawer's rules, the stamps, Gus's first ten and his card, the keepsake given once per save, the save lines, and
    /// the Album's story events. The keepsake's refusal paths and the ledger are `--campaign-test`'s (LedgerCheck).
    /// </summary>
    private static void StampsCoversKeepsakes(Action<string, bool> Check, ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        CardUnlocks unlocks, Circuits circuits, List<Personality> roster, Func<uint, Profile> Fresh, Func<Profile, AlbumIndex> Index)
    {
        var today = new DateTime(2026, 11, 29);
        var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-jak41-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        var path = Path.Combine(tmp, "profile.txt");
        string Name(uint code) => cards.Get(code)?.Name ?? code.ToString();
        var codes = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Length > 0).Select(c => c.Code).OrderBy(c => c).ToList();
        CardCopy Put(Profile p, uint code, Rarity rarity, int slab = 0, int paid = 40, string set = "")
        {
            var c = p.Collection.NewCopy(code, rarity, CopySource.Shop);
            c.Grade = Math.Max(slab, 8);
            c.Slab = slab;
            c.Paid = paid;
            if (set.Length > 0) p.Collection.Stamp(c, set, "2002-03");
            p.Collection.Insert(c);
            return c;
        }
        (int, int, int) LedgerOf(Profile p) => (p.Dp, p.DpSpent.Values.Sum(), p.DpEarned.Values.Sum());
        // A stamp's record, or a blank one (a broken Check that drops a stamp then fails its line instead of throwing).
        StampRecord St(Profile p, string id) => p.Stamps.TryGetValue(id, out var r) ? r : new StampRecord { Id = id, Date = "(not recorded)" };

        // ---- 13.1 covers.txt ----------------------------------------------------------------------------------------------
        Console.WriteLine("\nCovers (JAK-41, campaign/covers.txt):");
        var cat = CoverCatalog.Load(Path.Combine(root, "campaign", CoverCatalog.FileName));
        Check($"covers.txt parses every block with no problems ({cat.All.Count} covers){(cat.Problems.Count > 0 ? ": " + string.Join(" | ", cat.Problems) : "")}",
            cat.Problems.Count == 0 && cat.All.Count == 14 && cat.All.All(c => c.Look.Length > 0 && c.Name.Length > 0 && c.Drawer.Length > 0));
        var premium = cat.All.Where(c => c.Tier == CoverTier.Premium).ToList();
        var earned = cat.All.Where(c => c.Tier == CoverTier.Earned).ToList();
        Console.WriteLine($"    default {cat.Default.Name}; earned {string.Join(", ", earned.Select(c => $"{c.Name} ({c.Unlock})"))}; premium {string.Join(", ", premium.Select(c => $"{c.Name} {c.Price:N0}"))}");
        // The five LINES premium covers need nothing; the sixth, Gus's Back Room (Gus's Time Capsule, CAPSULE-BUILD-SPEC 3.4), needs capsule level 4 open.
        var openPremium = premium.Where(c => c.NeedsCapsuleLevel == 0).ToList();
        var capsulePremium = premium.Where(c => c.NeedsCapsuleLevel > 0).ToList();
        Check("the default is Gus's Old Album; 7 earned covers with the LINES names; 5 premium covers in LINES' price order at 2,500 / 4,000 / 5,500 / 7,500 / 10,000, "
              + $"and a sixth after them: {string.Join(", ", capsulePremium.Select(c => $"{c.Name} {c.Price:N0} needs capsule level {c.NeedsCapsuleLevel}"))}",
            cat.Default.Id == CoverCatalog.DefaultId && cat.Default.Name == "Gus's Old Album"
            && earned.Select(c => c.Name).SequenceEqual(new[] { "Green Baize", "Waxed Canvas", "Gilt Edge", "Archive Board", "Frosted Acrylic", "Patchwork", "Library Buckram" })
            && openPremium.Select(c => c.Name).SequenceEqual(new[] { "Zip Folio", "Brass-Cornered Ledger", "Tooled Leather", "Night Lacquer", "Gold Leaf" })
            && openPremium.Select(c => c.Price).SequenceEqual(new[] { 2500, 4000, 5500, 7500, 10000 })
            && premium.Take(5).SequenceEqual(openPremium) && premium.Count == 6
            && capsulePremium.Count == 1 && capsulePremium[0].Id == "gus-back-room" && capsulePremium[0].Name == "Gus's Back Room" && capsulePremium[0].Price == 5000
            && capsulePremium[0].NeedsCapsuleLevel == 4);
        var stampCovers = AlbumStamps.All.Where(d => d.CoverId.Length > 0).ToList();
        Check($"every stamp that pays a cover names an earned cover unlocked by it ({string.Join(", ", stampCovers.Select(d => $"{d.Id} -> {d.CoverId}"))}), "
              + "and every earned cover's unlock is such a stamp or Hollis's spread (JAK-44)",
            stampCovers.All(d => cat.Get(d.CoverId) is Cover c && c.Tier == CoverTier.Earned && c.Unlock == d.Id)
            && earned.All(c => c.Unlock == "spread:lecture" || AlbumStamps.Get(c.Unlock)?.CoverId == c.Id) && stampCovers.Count == 6);
        var good = "cover: a\nname: A\ntier: default\nlook: cloth #112233\n";
        var unknownLook = CoverCatalog.Parse(good + "cover: b\nname: B\nlook: cloth #112233 | sparkle on\n");
        var unknownKind = CoverCatalog.Parse(good + "cover: b\nname: B\nlook: velour #112233\n");
        var badWords = CoverCatalog.Parse(good + "cover: b\nname: B\nlook: cloth #11223 | metal tin | ornament rule rays stars | thread #FFFFFF@2 | extras ribbon\n");
        var dup = CoverCatalog.Parse(good + "cover: a\nname: Again\ntier: premium\nprice: 10\nlook: cloth #112233\n");
        var noDefault = CoverCatalog.Parse("cover: b\nname: B\nlook: cloth #112233\nunlock: cards-100\n");
        var ignored = CoverCatalog.Parse(good + "artist: someone\n# a comment\n");
        var needsOk = CoverCatalog.Parse(good + "cover: b\nname: B\ntier: premium\nprice: 10\nneeds: capsule-level 4\nlook: cloth #112233\n");
        var needsBad = CoverCatalog.Parse(good + "cover: b\nname: B\ntier: premium\nprice: 10\nneeds: capsule-level four\nlook: cloth #112233\n"
                                          + "cover: c\nname: C\ntier: premium\nprice: 10\nneeds: road-rank 4\nlook: cloth #112233\n"
                                          + "cover: d\nname: D\nunlock: cards-100\nneeds: capsule-level 2\nlook: cloth #112233\n");
        Check($"a needs: line: \"capsule-level 4\" reads as level {needsOk.Get("b")?.NeedsCapsuleLevel} ({needsOk.Problems.Count} problems); a bad level, another word and a needs: on an "
              + $"earned cover are problems ({string.Join(" | ", needsBad.Problems)})",
            needsOk.Problems.Count == 0 && needsOk.Get("b")?.NeedsCapsuleLevel == 4 && needsBad.Problems.Count == 3
            && needsBad.Problems.Count(x => x.StartsWith("b:")) == 1 && needsBad.Problems.Count(x => x.StartsWith("c:")) == 1 && needsBad.Problems.Count(x => x.StartsWith("d:")) == 1);
        Check($"covers.txt's parser rejects an unknown look word ({unknownLook.Problems.FirstOrDefault()}), an unknown board kind ({unknownKind.Problems.FirstOrDefault()}), "
              + $"bad words ({badWords.Problems.Count}: a short hex, an unknown metal, three ornaments, an alpha over 1, a ribbon without its colour), "
              + $"a duplicate id ({dup.Problems.FirstOrDefault()}; the first kept), a file with no default ({noDefault.Problems.LastOrDefault()}: a built-in one stands in); unknown keys are ignored",
            unknownLook.Problems.Any(x => x.Contains("sparkle")) && unknownKind.Problems.Any(x => x.Contains("velour")) && badWords.Problems.Count >= 5
            && dup.Problems.Any(x => x.Contains("duplicate")) && dup.All.Count == 1 && dup.Get("a")!.Name == "A"
            && noDefault.Problems.Any(x => x.Contains("default")) && noDefault.Default.Id == CoverCatalog.DefaultId
            && ignored.Problems.Count == 0 && CoverCatalog.Empty.Default.Id == CoverCatalog.DefaultId && CoverCatalog.Load(Path.Combine(tmp, "none.txt")).All.Count == 1);

        // ---- 13.2 The drawer: Owns, Listed, CoverBlocked, BuyCover, WearCover ---------------------------------------------
        {
            var p = Fresh(0x41C0);
            p.Dp = 50000;
            var zip = premium[0];
            var l0 = LedgerOf(p);
            Check($"before the Library opens: premium covers aren't listed ({AlbumCovers.Listed(p, cat).Count} listed), buying one is refused (\"{AlbumCovers.CoverBlocked(p, cat, zip.Id)}\") and nothing moves",
                AlbumCovers.Listed(p, cat).Count == 8 && AlbumCovers.Listed(p, cat).All(c => c.Tier != CoverTier.Premium)
                && AlbumCovers.CoverBlocked(p, cat, zip.Id) == AlbumCovers.RefuseNotListed && !AlbumCovers.BuyCover(p, cat, zip.Id) && LedgerOf(p) == l0 && p.CoversBought.Count == 0 && p.CoverWorn == "");
            p.LibraryOpen = true;
            p.Dp = 1000;
            var l1 = LedgerOf(p);
            var shortSays = AlbumCovers.CoverBlocked(p, cat, zip.Id);
            Check($"with too little DP: \"{shortSays}\", and buying moves nothing",
                shortSays == "It costs 2,500 DP; you have 1,000." && !AlbumCovers.BuyCover(p, cat, zip.Id) && LedgerOf(p) == l1 && !AlbumCovers.Owns(p, cat, zip.Id));
            p.Dp = 50000;
            bool bought = AlbumCovers.BuyCover(p, cat, zip.Id);
            Check($"after the Library opens: all 13 listed (not the capsule's sixth premium at capsule level {p.Capsule.LevelOpen}); Zip Folio pays 2,500 once to {Ledger.AlbumCover} ({p.DpSpent.GetValueOrDefault(Ledger.AlbumCover):N0}), is owned and worn at once",
                AlbumCovers.Listed(p, cat).Count == 13 && bought && p.Dp == 47500 && p.DpSpent.GetValueOrDefault(Ledger.AlbumCover) == 2500 && p.DpSpent.Count == 1 && p.DpEarned.Count == 0
                && AlbumCovers.Owns(p, cat, zip.Id) && AlbumCovers.Worn(p, cat) == zip && p.CoverWorn == zip.Id);
            var l2 = LedgerOf(p);
            Check($"buying it again is refused (\"{AlbumCovers.CoverBlocked(p, cat, zip.Id)}\"), an earned cover isn't sold (\"{AlbumCovers.CoverBlocked(p, cat, earned[0].Id)}\"), the default is owned; nothing moves",
                !AlbumCovers.BuyCover(p, cat, zip.Id) && AlbumCovers.CoverBlocked(p, cat, zip.Id) == AlbumCovers.RefuseOwned && !AlbumCovers.BuyCover(p, cat, earned[0].Id)
                && AlbumCovers.CoverBlocked(p, cat, earned[0].Id) == AlbumCovers.RefuseNotForSale && AlbumCovers.CoverBlocked(p, cat, cat.Default.Id) == AlbumCovers.RefuseOwned
                && AlbumCovers.CoverBlocked(p, cat, "nope") == AlbumCovers.RefuseNoCover && LedgerOf(p) == l2);
            var wearDefault = AlbumCovers.WearCover(p, cat, cat.Default.Id);
            var wearUnowned = AlbumCovers.WearCover(p, cat, premium[4].Id);
            var wearEarned0 = AlbumCovers.WearCover(p, cat, "green-baize");
            p.Stamps["cards-500"] = new StampRecord { Id = "cards-500", Date = "2026-11-29" };
            var wearEarned1 = AlbumCovers.WearCover(p, cat, "green-baize");
            Check($"wearing is free and only what you own: the default (\"\" worn), Gold Leaf refused (\"{wearUnowned}\"), Green Baize refused before cards-500 (\"{wearEarned0}\") and worn after; switching back to Zip Folio; no DP or ledger line moves",
                wearDefault == null && wearUnowned == AlbumCovers.RefuseNotOwned && wearEarned0 == AlbumCovers.RefuseNotOwned && wearEarned1 == null
                && AlbumCovers.Worn(p, cat).Id == "green-baize" && AlbumCovers.WearCover(p, cat, zip.Id) == null && AlbumCovers.Worn(p, cat) == zip && LedgerOf(p) == l2);
            {
                // Gus's Back Room (CAPSULE-BUILD-SPEC 3.4 "The cover"): hidden and refused below capsule level 4, listed and sold at 4 for exactly 5,000 at
                // album.cover; once bought it stays owned, listed and wearable even if LevelOpen reads lower. A save line for it loads at any level.
                var back = cat.Get("gus-back-room")!;
                var rows = new List<string>();
                bool hiddenBelow = true;
                for (int level = 0; level <= 3; level++)
                {
                    p.Capsule.LevelOpen = level;
                    var l = LedgerOf(p);
                    var why = AlbumCovers.CoverBlocked(p, cat, back.Id);
                    bool listed = AlbumCovers.Listed(p, cat).Contains(back);
                    bool boughtBelow = AlbumCovers.BuyCover(p, cat, back.Id);
                    rows.Add($"level {level}: listed {listed}, \"{why}\"");
                    hiddenBelow &= !listed && why == AlbumCovers.RefuseNotListed && !boughtBelow && LedgerOf(p) == l && !AlbumCovers.Owns(p, cat, back.Id)
                                   && AlbumCovers.Listed(p, cat).Count == 13 && AlbumCovers.WearCover(p, cat, back.Id) == AlbumCovers.RefuseNotOwned;
                }
                p.Capsule.LevelOpen = 4;
                int dp4 = p.Dp, spent4 = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover);
                bool listed4 = AlbumCovers.Listed(p, cat).Contains(back) && AlbumCovers.Listed(p, cat).Count == 14;
                var why4 = AlbumCovers.CoverBlocked(p, cat, back.Id);
                bool bought4 = AlbumCovers.BuyCover(p, cat, back.Id);
                int paid4 = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover) - spent4;
                p.Capsule.LevelOpen = 0;
                bool keptLow = AlbumCovers.Owns(p, cat, back.Id) && AlbumCovers.Listed(p, cat).Contains(back) && AlbumCovers.WearCover(p, cat, back.Id) == null
                               && AlbumCovers.Worn(p, cat) == back && AlbumCovers.CoverBlocked(p, cat, back.Id) == AlbumCovers.RefuseOwned;
                var saveAt = Path.Combine(tmp, "back-room.profile");
                p.Save(saveAt);
                var reloaded = Profile.Load(saveAt)!;
                reloaded.Capsule.LevelOpen = 0;
                bool loads = reloaded.CoversBought.Contains(back.Id) && AlbumCovers.Owns(reloaded, cat, back.Id) && AlbumCovers.Worn(reloaded, cat).Id == back.Id;
                AlbumCovers.WearCover(p, cat, zip.Id);
                Check($"Gus's Back Room below capsule level 4 ({string.Join("; ", rows)}); at 4 listed ({listed4}, \"{why4 ?? "for sale"}\"), bought ({bought4}) for {paid4:N0} at "
                      + $"{Ledger.AlbumCover} (DP {dp4:N0} -> {p.Dp:N0}); at level 0 again it stays owned, listed and worn ({keptLow}); the save reloads it owned ({loads})",
                    hiddenBelow && listed4 && why4 == null && bought4 && paid4 == 5000 && dp4 - p.Dp == 5000 && p.DpEarned.Count == 0 && keptLow && loads);
            }
            p.CoverWorn = "a-cover-from-a-later-build";
            Check("a worn cover the file doesn't have falls back to the default; library-buckram (Hollis's spread, JAK-44) can't be owned yet; nothing earns album.*",
                AlbumCovers.Worn(p, cat) == cat.Default && !AlbumCovers.Owns(p, cat, "library-buckram") && !p.DpEarned.Keys.Any(k => k.StartsWith("album")));
        }

        // ---- 13.3 Stamps -----------------------------------------------------------------------------------------------------
        Console.WriteLine("\nStamps (JAK-41, AlbumStamps):");
        Check($"15 stamps in bookplate order, spreads-6 (not spreads-8): {string.Join(" ", AlbumStamps.All.Select(d => d.Id))}",
            AlbumStamps.All.Select(d => d.Id).SequenceEqual(new[] { "cards-100", "cards-250", "cards-500", "cards-1000", "cards-2000", "cards-4000", "sets-1", "sets-3", "sets-10",
                "master-1", "slab-1", "gem-1", "spread-1", "spreads-6", "gus-last-page" })
            && AlbumStamps.All.All(d => d.Face.Length > 0 && d.Line.Length > 0 && d.Done.Contains("{date}") && (d.Requirement.Length > 0 || d.Id == AlbumStamps.GusLastPage)
                                        && (d.Voice == "old-gus" || d.Voice == "odile") && roster.Any(r => r.Id == d.Voice)));
        {
            var p = Fresh(0x5747);
            var given = codes.Take(99).Select(c => Put(p, c, Rarity.Common)).ToList();
            var l0 = LedgerOf(p);
            var none = AlbumStamps.Check(p, null, catalog, today);
            Put(p, codes[99], Rarity.Common);
            var first = AlbumStamps.Check(p, null, catalog, today);
            var again = AlbumStamps.Check(p, null, catalog, today.AddDays(3));
            Check($"99 cards record nothing ({none.Count}); the 100th records cards-100 once, dated {p.Stamps.GetValueOrDefault("cards-100")?.Date}, not landed; a later check records nothing new",
                none.Count == 0 && first.SequenceEqual(new[] { "cards-100" }) && St(p, "cards-100").Date == "2026-11-29" && !St(p, "cards-100").Landed && again.Count == 0 && p.Stamps.Count == 1);
            foreach (var c in given.Take(30)) p.Collection.Remove(c);
            var afterSale = AlbumStamps.Check(p, null, catalog, today.AddDays(5));
            Check($"selling down to {p.Collection.Distinct} cards keeps cards-100 (and its date); its progress still reads earned ({AlbumStamps.Progress(p, null, catalog, "cards-100")})",
                afterSale.Count == 0 && St(p, "cards-100").Date == "2026-11-29" && AlbumStamps.Progress(p, null, catalog, "cards-100") == (100, 100)
                && AlbumStamps.Progress(p, null, catalog, "cards-250") == (p.Collection.Distinct, 250));
            p.SetsDone[catalog.Sets[0].Info.Code] = 0;
            Put(p, codes[200], Rarity.Rare, slab: 7);
            var day2 = AlbumStamps.Check(p, null, catalog, today.AddDays(1));
            Put(p, codes[201], Rarity.Rare, slab: 10);
            var day3 = AlbumStamps.Check(p, null, catalog, today.AddDays(2));
            Check($"a set complete records sets-1 and a slab slab-1 ({string.Join(", ", day2)}); a Gem Mint slab gem-1 ({string.Join(", ", day3)}); each dated its own day",
                day2.SequenceEqual(new[] { "sets-1", "slab-1" }) && day3.SequenceEqual(new[] { "gem-1" }) && St(p, "sets-1").Date == "2026-11-30" && St(p, "gem-1").Date == "2026-12-01");
            var waiting = AlbumStamps.Waiting(p).Select(w => w.Id).ToList();
            AlbumStamps.Land(p, "sets-1");
            AlbumStamps.Land(p, "not-a-stamp");
            Check($"Waiting is oldest first ({string.Join(", ", waiting)}); Land flips one ({string.Join(", ", AlbumStamps.Waiting(p).Select(w => w.Id))} left) and ignores an unknown id",
                waiting.SequenceEqual(new[] { "cards-100", "sets-1", "slab-1", "gem-1" }) && St(p, "sets-1").Landed
                && AlbumStamps.Waiting(p).Select(w => w.Id).SequenceEqual(new[] { "cards-100", "slab-1", "gem-1" }) && p.Stamps.Count == 4);
            Check($"no check writes a ledger line or moves DP; the outline line fills its count (\"{AlbumStamps.RequirementText(AlbumStamps.Get("cards-500")!, 431)}\") and the dated line its date (\"{AlbumStamps.DoneText(AlbumStamps.Get("cards-100")!, St(p, "cards-100"))}\")",
                LedgerOf(p) == l0 && AlbumStamps.RequirementText(AlbumStamps.Get("cards-500")!, 431) == "500 cards · 431 of 500" && AlbumStamps.DoneText(AlbumStamps.Get("cards-100")!, St(p, "cards-100")) == "100 cards · 2026-11-29");
            p.NewGamePlus();
            Check("New Game+ keeps the stamps", p.Stamps.Count == 4 && St(p, "cards-100").Date == "2026-11-29");
        }
        {
            // Master sets need the Album's index: the smallest shop set's every rarity, each copy printed in it.
            var empty = Index(Fresh(0x5748));
            var target = empty.Sets.Where(x => x.Archetype == 0 && x.EveryRarityTotal > 0).OrderBy(x => x.EveryRarityTotal).ThenBy(x => x.Set.Info.Code).First();
            var p = Fresh(0x5749);
            foreach (var slot in target.Slots)
                foreach (var r in slot.Rarities)
                {
                    var printing = printings.Of(slot.Code, cards.Get(slot.Code)?.Alias ?? 0).Where(x => x.Rarity == r && PrintingIndex.SetPrefix(x.SetCode) == target.Set.Info.Code)
                        .OrderBy(x => PrintingIndex.SetPrefix(x.SetCode) == x.SetCode ? 1 : 0).ThenBy(x => x.SetCode, StringComparer.Ordinal).Select(x => x.SetCode).FirstOrDefault() ?? "";
                    Put(p, slot.Code, r, set: printing);
                }
            var idx = Index(p);
            var full = idx.Sets.First(x => x.Set.Info.Code == target.Set.Info.Code);
            var cheap = AlbumStamps.Check(p, null, catalog, today);
            var withIndex = AlbumStamps.Check(p, idx, catalog, today);
            Check($"master-1 ({target.Set.Info.Code}, every rarity {full.EveryRarityOwned} of {full.EveryRarityTotal}) records only with the index: {(cheap.Contains("master-1") ? "cheap check too (wrong)" : "not by the cheap check")}, then {string.Join(", ", withIndex)}",
                full.EveryRarityOwned == full.EveryRarityTotal && !cheap.Contains("master-1") && withIndex.Contains("master-1") && AlbumStamps.MasterSets(idx) >= 1);
            Check("spread-1 and spreads-6 aren't earned by a check without the spreads catalog (no check records them; their progress reads 0)",
                !p.Stamps.ContainsKey("spread-1") && !p.Stamps.ContainsKey("spreads-6") && AlbumStamps.Progress(p, idx, catalog, "spreads-6") == (0, 6));
        }
        {
            // An old save (no albumstamp line) at 631 cards: its first check records every met stamp at once, dated now.
            var p = Fresh(0x574A);
            foreach (var c in codes.Take(631)) Put(p, c, Rarity.Common);
            Put(p, codes[700], Rarity.Rare, slab: 8);
            p.Save(path);
            var plain = File.ReadAllBytes(path);
            var old = Profile.Load(path)!;
            var back = AlbumStamps.Check(old, null, catalog, today);
            Check($"an old save at 631 cards and a slab back-dates on its first check ({string.Join(", ", back)}, all dated 2026-11-29: recorded now) and had no albumstamp line",
                back.SequenceEqual(new[] { "cards-100", "cards-250", "cards-500", "slab-1" }) && old.Stamps.Values.All(s => s.Date == "2026-11-29" && !s.Landed)
                && !File.ReadAllLines(path).Any(l => l.StartsWith("albumstamp ") || l.StartsWith("albumcover ") || l.StartsWith("albumwear ")));
            var reloaded = Profile.Load(path)!;
            reloaded.Save(path);
            Check("an old save without the new lines loads (no stamps, the default cover) and re-saves byte-identical",
                reloaded.Stamps.Count == 0 && reloaded.CoversBought.Count == 0 && reloaded.CoverWorn == "" && File.ReadAllBytes(path).SequenceEqual(plain));
        }

        // ---- 13.4 Gus's first ten and his card -------------------------------------------------------------------------
        Console.WriteLine("\nGus's first ten and his keepsake (JAK-42, Keepsakes):");
        var ten = Keepsakes.GusTen(catalog);
        foreach (var x in ten) Console.WriteLine($"    {x.Info.Date}  {x.Info.Code,-5} {x.Info.Name} ({x.CardCount} cards)");
        Check($"Gus's first ten: the shop's first ten booster sets by release date ({string.Join(", ", ten.Select(x => x.Info.Code))}; {ten.Sum(x => x.CardCount)} cards)",
            ten.Count == 10 && ten.Select(x => x.Info.Date).SequenceEqual(ten.Select(x => x.Info.Date).OrderBy(d => d, StringComparer.Ordinal))
            && catalog.Sets.Where(x => !ten.Contains(x)).All(x => string.CompareOrdinal(x.Info.Date, ten[9].Info.Date) >= 0) && ten.Select(x => x.Info.Code).Distinct().Count() == 10);
        var gus = Keepsakes.GusCard;
        var gusInfo = cards.Get(gus);
        var firstPrint = CopyPrints.Earliest(gus, null, "", printings, cards);
        var gusRarity = Keepsakes.GusRarity(ten, gus);
        var lists = Banlist.LoadFolders(new[] { Path.Combine(root, "vendor", "LFLists"), Path.Combine(root, "lflists") });
        var limited = lists.Where(l => l.Limits.TryGetValue(gus, out var n) && n < 3).Select(l => $"{l.Name} {l.Limits[gus]}").ToList();
        var story = Story.Load(Path.Combine(root, "campaign", "story.txt"));
        var gusScene = story.Scenes.FirstOrDefault(sc => sc.Trigger == Story.AlbumStampEvent(AlbumStamps.GusLastPage));
        Console.WriteLine($"    Gus's card: {Name(gus)} ({gus}), first printed {firstPrint?.SetCode} ({(firstPrint is Printing fp ? printings.DateOf(fp) : "?")}), given at {gusRarity}; "
                          + $"{lists.Count} ban lists, limited on {limited.Count}; signature of {string.Join(", ", unlocks.Signatures.Where(x => x.Value == gus).Select(x => x.Key).DefaultIfEmpty("nobody"))}");
        Check($"Gus's card fits design 3.3: in the card data, first printed in one of Gus's ten ({firstPrint?.SetCode}), a real printing at {gusRarity} in them, on no ban list's "
              + $"Forbidden/Limited/Semi-Limited rows ({(limited.Count > 0 ? string.Join(", ", limited) : "none")}), not a staple, nobody's signature (Gus's is {Name(unlocks.SignatureOf("old-gus"))}), "
              + "and the keepsake scene names it",
            gusInfo != null && firstPrint is Printing f0 && ten.Any(x => x.Info.Code == PrintingIndex.SetPrefix(f0.SetCode)) && gusRarity is Rarity gr
            && ten.Any(x => CopyPrints.InSet(gus, gr, x.Info.Code, printings, cards) != null) && limited.Count == 0
            && !Loaners.Staples.Contains(gus) && !TagContext.Staples.Contains(gus) && !unlocks.Signatures.Values.Contains(gus)
            && gusScene != null && gusScene.Lines.Any(l => l.Text.Contains(Name(gus))));

        // ---- 13.5 The keepsake, given once per save ----------------------------------------------------------------------
        {
            var p = Fresh(0x6A5);
            foreach (var x in ten.Take(9)) p.SetsDone[x.Info.Code] = 0;
            var l0 = LedgerOf(p);
            var early = unlocks.GiveGusKeepsake(p);
            unlocks.CheckSets(p);
            var noStamp = AlbumStamps.Check(p, null, catalog, today);
            Check($"nine of Gus's ten: no keepsake (GiveGusKeepsake, CheckSets), no gus-last-page ({AlbumStamps.Progress(p, null, catalog, AlbumStamps.GusLastPage)})",
                early == null && !p.Collection.All.Any(c => c.IsKeepsake) && !noStamp.Contains(AlbumStamps.GusLastPage) && Keepsakes.GusProgress(p, catalog) == (9, 10));
            p.SetsDone[ten[9].Info.Code] = 0;
            unlocks.CheckSets(p);
            var stamped = AlbumStamps.Check(p, null, catalog, today);
            var k = p.Collection.All.FirstOrDefault(c => c.IsKeepsake);
            Check($"all ten: CheckSets gives the keepsake ({(k == null ? "none" : $"{Name(k.Code)} {k.Rarity} slab {k.Slab} floor {k.Floor}, {k.Set} {k.Printed}, {k.Source}, paid {k.Paid}, \"{k.Keepsake}\"")}) "
                  + $"and gus-last-page records ({string.Join(", ", stamped)}; the keepsake's slab is not slab-1); no ledger line, no DP",
                k != null && k.Code == gus && k.Keepsake == Keepsakes.GusAlbum && k.Slab == 9 && k.Floor == 9 && k.Grade == 9 && k.Paid == 0 && k.Source == CopySource.Reward
                && k.Rarity == gusRarity && k.Set.Length > 0 && p.Seen.Contains("keepsake:gus-album") && stamped.Contains(AlbumStamps.GusLastPage)
                && !stamped.Contains("slab-1") && LedgerOf(p) == l0);
            unlocks.CheckSets(p);
            var twice = unlocks.GiveGusKeepsake(p);
            var direct = unlocks.GiveKeepsake(p, gus, Rarity.UltraRare, 9, Keepsakes.GusAlbum);
            p.Save(path);
            var loaded = Profile.Load(path)!;
            var afterLoad = unlocks.GiveGusKeepsake(loaded);
            unlocks.CheckSets(loaded);
            Check("given once: again, through CheckSets or GiveKeepsake, and after a reload, nothing (1 keepsake copy each time)",
                twice == null && direct == null && p.Collection.All.Count(c => c.IsKeepsake) == 1 && afterLoad == null && loaded.Collection.All.Count(c => c.IsKeepsake) == 1
                && loaded.Collection.All.FirstOrDefault(c => c.IsKeepsake)?.Keepsake == Keepsakes.GusAlbum);
            // The Seen key alone stops a second copy (the copy gone: an older build's save, or a mod); the copy alone too (Seen edited away).
            var seenOnly = Profile.Load(path)!;
            if (seenOnly.Collection.All.FirstOrDefault(c => c.IsKeepsake) is CardCopy seenCopy) seenOnly.Collection.Remove(seenCopy);
            var copyOnly = Profile.Load(path)!;
            copyOnly.Seen.Remove(Keepsakes.SeenKey(Keepsakes.GusAlbum));
            var ngp = Profile.Load(path)!;
            ngp.NewGamePlus();
            Check("the Seen key alone and the copy alone each stop a second keepsake, and New Game+ gives none",
                unlocks.GiveGusKeepsake(seenOnly) == null && seenOnly.Collection.All.Count(c => c.IsKeepsake) == 0
                && unlocks.GiveGusKeepsake(copyOnly) == null && copyOnly.Collection.All.Count(c => c.IsKeepsake) == 1
                && unlocks.GiveGusKeepsake(ngp) == null && unlocks.CheckSets(ngp) is var _ && ngp.Collection.All.Count(c => c.IsKeepsake) == 1);
            // A mod that removed the card: the stamp records, the keepsake waits (no Seen key), the scene waits; the card back, it's given.
            var modded = new CardUnlocks(new Without(cards, gus), printings, circuits, roster, new HashSet<uint>(), _ => null, catalog);
            var m = Fresh(0x6A6);
            foreach (var x in ten) m.SetsDone[x.Info.Code] = 0;
            modded.CheckSets(m);
            AlbumStamps.Check(m, null, catalog, today);
            var waitingEvents = story.AlbumOpenEvents(m, cat);
            bool waited = m.Stamps.ContainsKey(AlbumStamps.GusLastPage) && !m.Collection.All.Any(c => c.IsKeepsake) && !m.Seen.Contains(Keepsakes.SeenKey(Keepsakes.GusAlbum))
                          && !waitingEvents.Contains(Story.AlbumStampEvent(AlbumStamps.GusLastPage));
            var later = unlocks.GiveGusKeepsake(m);
            Check($"with the card missing from the data: the stamp records, no keepsake and no Seen key, the scene waits; with the card back it's given ({(later == null ? "no" : "yes")}) and the scene is due",
                waited && later != null && story.AlbumOpenEvents(m, cat).Contains(Story.AlbumStampEvent(AlbumStamps.GusLastPage)));
            var bad = unlocks.GiveKeepsake(Fresh(0x6A7), gus, Rarity.Common, 0, "two words");
            var road = unlocks.GiveKeepsake(Fresh(0x6A7), gus, Rarity.Common, 0, "road:3");
            Check($"GiveKeepsake refuses an id with a space; a Raw keepsake (road:3) is Raw Near Mint (grade {road?.Grade}, slab {road?.Slab}), Paid 0, Reward",
                bad == null && road != null && road.Slab == 0 && road.Floor == 0 && road.Grade == Grades.Fresh && road.Paid == 0 && road.Source == CopySource.Reward && road.Keepsake == "road:3");
        }

        // ---- 13.6 Save lines: albumstamp, albumcover, albumwear, the 15th copy field ---------------------------------------
        {
            var p = Fresh(0x5A7E);
            p.LibraryOpen = true;
            p.Dp = 100000;
            Put(p, codes[0], Rarity.Common);
            p.Stamps["cards-100"] = new StampRecord { Id = "cards-100", Date = "2026-11-29", Landed = true };
            p.Stamps["gem-1"] = new StampRecord { Id = "gem-1", Date = "2026-12-01" };
            AlbumCovers.BuyCover(p, cat, "gold-leaf");
            AlbumCovers.BuyCover(p, cat, "zip-folio");
            p.Save(path);
            var lines = File.ReadAllLines(path).Where(l => l.StartsWith("albumstamp ") || l.StartsWith("albumcover ") || l.StartsWith("albumwear ")).ToArray();
            var back = Profile.Load(path)!;
            var once = File.ReadAllBytes(path);
            back.Save(path);
            Check($"albumstamp/albumcover/albumwear lines round-trip ({string.Join(" | ", lines)}) and re-save byte-identical",
                lines.SequenceEqual(new[] { "albumstamp cards-100 2026-11-29 1", "albumstamp gem-1 2026-12-01 0", "albumcover gold-leaf", "albumcover zip-folio", "albumwear zip-folio" })
                && back.Stamps.Count == 2 && St(back, "cards-100").Landed && !St(back, "gem-1").Landed && St(back, "gem-1").Date == "2026-12-01"
                && back.CoversBought.SetEquals(new[] { "gold-leaf", "zip-folio" }) && back.CoverWorn == "zip-folio" && File.ReadAllBytes(path).SequenceEqual(once));
            File.WriteAllLines(path, File.ReadAllLines(path).Where(l => !l.StartsWith("album"))
                .Concat(new[] { "albumstamp cards-100", "albumstamp x 2026-13-01 0", "albumcover a b", "albumcover", "albumwear two words" }));
            var junk = Profile.Load(path)!;
            Check("bad album lines are skipped", junk.Stamps.Count == 0 && junk.CoversBought.Count == 0 && junk.CoverWorn == "");

            // The 15th copy field.
            var q = new Profile();
            q.Collection.Salt = 7;
            var plain = q.Collection.NewCopy(codes[1], Rarity.Common, CopySource.Shop);
            plain.Paid = 10;
            q.Collection.Insert(plain);
            var printed = q.Collection.NewCopy(codes[2], Rarity.Rare, CopySource.Pack);
            printed.Text = 0; printed.Set = "LOB-EN001"; printed.Printed = "2002-03";
            q.Collection.Insert(printed);
            var keep = unlocks.GiveKeepsake(q, gus, Rarity.UltraRare, 9, Keepsakes.GusAlbum)!;
            var keepPrinted = q.Collection.NewCopy(codes[3], Rarity.Rare, CopySource.Reward);
            keepPrinted.Set = "MRD-EN001"; keepPrinted.Printed = "2002-06"; keepPrinted.Keepsake = "road:3";
            q.Collection.Insert(keepPrinted);
            var railCopy = q.Collection.NewCopy(codes[4], Rarity.Rare, CopySource.Reward);
            railCopy.Keepsake = "road:4";
            q.Rail.Add(new RailEntry { Copy = railCopy, Price = 100, ExpiresAt = 5 });
            q.Save(path);
            string LineOf(CardCopy c) => File.ReadAllLines(path).First(l => l.StartsWith("copy ") && l.Split(' ')[5] == c.Id.ToString());
            var qLines = (plain: LineOf(plain), printed: LineOf(printed), keep: LineOf(keep), keepPrinted: LineOf(keepPrinted));
            var rail = File.ReadAllLines(path).First(l => l.StartsWith("rail "));
            var qBack = Profile.Load(path)!;
            var qOnce = File.ReadAllBytes(path);
            qBack.Save(path);
            CardCopy ById(Profile x, int id) => x.Collection.All.First(c => c.Id == id);
            Check($"the 15th copy field: a keepsake with no printing writes \"0 - - gus-album\" ({qLines.keep.Substring(qLines.keep.IndexOf(" Reward") + 1)}), with one its printing then the id "
                  + $"({qLines.keepPrinted.Substring(qLines.keepPrinted.IndexOf(" Reward") + 1)}); ordinary lines keep 11 and 14 fields ({qLines.plain.Split(' ').Length - 1}, {qLines.printed.Split(' ').Length - 1}); "
                  + "a rail line carries it; all round-trip byte-identical",
                qLines.keep.Split(' ').Length - 1 == 15 && qLines.keep.EndsWith(" 0 - - gus-album") && qLines.keepPrinted.EndsWith(" 0 MRD-EN001 2002-06 road:3")
                && qLines.plain.Split(' ').Length - 1 == 11 && qLines.printed.Split(' ').Length - 1 == 14 && rail.EndsWith(" 0 - - road:4")
                && ById(qBack, keep.Id).Keepsake == Keepsakes.GusAlbum && ById(qBack, keepPrinted.Id).Keepsake == "road:3" && ById(qBack, keepPrinted.Id).Set == "MRD-EN001"
                && ById(qBack, plain.Id).Keepsake == "" && ById(qBack, printed.Id).Keepsake == "" && qBack.Rail.Count == 1 && qBack.Rail[0].Copy.Keepsake == "road:4"
                && File.ReadAllBytes(path).SequenceEqual(qOnce));
            var borrowed = Loaners.Borrowed(new Deck(), cards, qBack.Collection);
            Check("a loaner's borrowed collection keeps the keepsake flag (Loaners.Borrowed)",
                borrowed.All.First(c => c.Id == keep.Id).Keepsake == Keepsakes.GusAlbum && borrowed.All.First(c => c.Id == plain.Id).Keepsake == "");
        }

        // ---- 13.7 The Album's story events ------------------------------------------------------------------------------
        {
            var p = Fresh(0x5707);
            foreach (var id in new[] { "cards-500", "cards-2000", "sets-10", "gem-1" })
                p.Stamps[id] = new StampRecord { Id = id, Date = id == "gem-1" ? "2026-11-28" : "2026-11-29" };
            var firstOpen = story.AlbumOpenEvents(p, cat);
            var firstScenes = story.Pending(p, firstOpen).Select(sc => sc.Id).ToList();
            foreach (var sc in story.Pending(p, firstOpen)) Story.MarkSeen(p, sc);
            var secondOpen = story.AlbumOpenEvents(p, cat);
            var secondScenes = story.Pending(p, secondOpen).Select(sc => sc.Id).ToList();
            foreach (var sc in story.Pending(p, secondOpen)) Story.MarkSeen(p, sc);
            var thirdScenes = story.Pending(p, story.AlbumOpenEvents(p, cat)).Select(sc => sc.Id).ToList();
            Check($"an old save's first open with 4 cover stamps: the gift scene first, then the 2 oldest stamps' cover scenes, in story order ({string.Join(", ", firstScenes)}); the next open the other 2 "
                  + $"({string.Join(", ", secondScenes)}); then none ({thirdScenes.Count})",
                firstOpen[0] == Story.AlbumEvent && firstScenes.SequenceEqual(new[] { Story.AlbumGiftScene, "album-cover-green-baize", "album-cover-frosted-acrylic" })
                && secondScenes.SequenceEqual(new[] { "album-cover-waxed-canvas", "album-cover-gilt-edge" }) && thirdScenes.Count == 0
                && firstOpen.Count(e => e.StartsWith(Story.AlbumCoverPrefix)) == 2);
            p.LibraryOpen = true;
            var lib = story.Pending(p, story.AlbumOpenEvents(p, cat)).Select(sc => sc.Id).ToList();
            Check($"once the Library opens, the next open plays album-covers ({string.Join(", ", lib)}); the stamps' events are raised for every recorded stamp",
                lib.SequenceEqual(new[] { "album-covers" }) && story.AlbumOpenEvents(p, cat).Count(e => e.StartsWith(Story.AlbumStampPrefix)) == 4);
        }

        // ---- 13.8 Review fixes (JAK-41/42 fix round) ------------------------------------------------------------------
        Console.WriteLine("\nStamps and keepsakes, the review's cases:");
        {
            // 1. An albumstamp line with an id this build doesn't know never waits (the Album button's mark clears), and stays in the save.
            var p = Fresh(0x7E1);
            p.Stamps["cards-100"] = new StampRecord { Id = "cards-100", Date = "2026-11-29" };
            p.Save(path);
            File.AppendAllLines(path, new[] { "albumstamp spreads-8 2026-11-20 0", "albumstamp a-newer-stamp 2027-01-01 0" });
            var q = Profile.Load(path)!;
            var waiting = AlbumStamps.Waiting(q).Select(w => w.Id).ToList();
            AlbumStamps.Land(q, "cards-100");
            q.Save(path);
            var kept = File.ReadAllLines(path).Where(l => l.StartsWith("albumstamp ")).ToList();
            Check($"unknown albumstamp ids (spreads-8, a newer build's) load but never wait ({string.Join(", ", waiting)}); once the known one lands nothing waits; the lines stay in the save ({kept.Count})",
                waiting.SequenceEqual(new[] { "cards-100" }) && AlbumStamps.Waiting(q).Count == 0 && kept.Contains("albumstamp spreads-8 2026-11-20 0")
                && kept.Contains("albumstamp a-newer-stamp 2027-01-01 0") && kept.Contains("albumstamp cards-100 2026-11-29 1"));
        }
        {
            // 2. A stray space can't make a copy a keepsake: field 15 must be a keepsake id, and printing fields are stamped and saved as one token.
            Check("keepsake ids: gus-album and road:0..road:10 only (not road:11, road:01, road:x, 2002-03, LOB, -, two words)",
                new[] { "gus-album", "road:0", "road:3", "road:10" }.All(Keepsakes.ValidId)
                && !new[] { "road:11", "road:01", "road:x", "road:", "2002-03", "LOB", "-", "two words", "", "gus-album2" }.Any(Keepsakes.ValidId) && !Keepsakes.ValidId(null));
            var p = Fresh(0x7E2);
            var spaced = p.Collection.NewCopy(codes[5], Rarity.Rare, CopySource.Pack);
            spaced.Paid = 40;
            p.Collection.Stamp(spaced, "LOB EN 005", "2002 -03");
            p.Collection.Insert(spaced);
            var byHand = p.Collection.NewCopy(codes[6], Rarity.Rare, CopySource.Pack);
            byHand.Paid = 40;
            byHand.Set = "MRD EN001";
            byHand.Printed = "2002-06";
            p.Collection.Insert(byHand);
            p.Save(path);
            int nextId = p.Collection.NextId;
            // Crafted lines: a set with a space in it written by something else (15 fields, the date in field 15), and a junk 15th word.
            File.AppendAllLines(path, new[]
            {
                $"copy {codes[7]} Rare 8 12345 {nextId} Pack 40 0 0 0 0 0 LOB EN001 2002-03",
                $"copy {codes[8]} Rare 8 12346 {nextId + 1} Pack 40 0 0 0 0 0 - - not-a-keepsake",
                $"copy {codes[9]} Rare 8 12347 {nextId + 2} Reward 0 0 0 0 0 0 - - road:4",
            });
            string LineOf(string file, int id) => File.ReadAllLines(file).First(l => l.StartsWith("copy ") && l.Split(' ')[5] == id.ToString());
            var savedSpaced = LineOf(path, spaced.Id);
            var savedByHand = LineOf(path, byHand.Id);
            var q = Profile.Load(path)!;
            CardCopy? ById(int id) => q.Collection.All.FirstOrDefault(c => c.Id == id);
            Check($"Stamp takes whitespace out ({spaced.Set} {spaced.Printed}); a Set set by hand with a space saves as one token ({savedByHand.Substring(savedByHand.IndexOf(" Pack") + 1)}); "
                  + "crafted lines with a date or a junk word in field 15 load as ordinary copies (sellable), a real road:4 as a keepsake",
                spaced.Set == "LOBEN005" && spaced.Printed == "2002-03" && savedSpaced.Split(' ').Length - 1 == 14 && savedByHand.Split(' ').Length - 1 == 14
                && savedByHand.EndsWith(" 0 MRDEN001 2002-06") && ById(byHand.Id)?.Keepsake == "" && ById(spaced.Id)?.Keepsake == ""
                && ById(nextId) is CardCopy shifted && !shifted.IsKeepsake && SellDesk.Blocked(q, shifted, _ => 0) == null
                && ById(nextId + 1) is CardCopy junk && !junk.IsKeepsake && ById(nextId + 2)?.Keepsake == "road:4");
        }
        {
            // 4. A keepsake's slab is not "your first slab" nor a Gem Mint one: neither stamp records from it alone.
            var p = Fresh(0x7E4);
            unlocks.GiveKeepsake(p, gus, Rarity.UltraRare, 10, Keepsakes.GusAlbum);
            var alone = AlbumStamps.Check(p, null, catalog, today);
            Put(p, codes[10], Rarity.Rare, slab: 6);
            var withOwn = AlbumStamps.Check(p, null, catalog, today);
            Check($"a keepsake slab 10 alone records no slab stamp ({(alone.Count == 0 ? "none" : string.Join(", ", alone))}; progress {AlbumStamps.Progress(p, null, catalog, "gem-1")}); a slab of your own then records slab-1 ({string.Join(", ", withOwn)}), still no gem-1; slab-1 reads \"{AlbumStamps.Get("slab-1")!.Requirement}\"",
                !alone.Contains("slab-1") && !alone.Contains("gem-1") && withOwn.SequenceEqual(new[] { "slab-1" }) && !p.Stamps.ContainsKey("gem-1")
                && AlbumStamps.Progress(p, null, catalog, "gem-1") == (0, 1) && AlbumStamps.Get("slab-1")!.Requirement == "Own a slab");
        }
        {
            // 5. An old save with Gus's ten already complete: the Album open's Check (given the unlocks) records the stamp and gives the card in the same call.
            var p = Fresh(0x7E5);
            foreach (var x in ten) p.SetsDone[x.Info.Code] = 0;
            p.Save(path);
            var old = Profile.Load(path)!;
            var recorded = AlbumStamps.Check(old, null, catalog, today, unlocks);
            var given = Keepsakes.Find(old, Keepsakes.GusAlbum);
            var events = story.AlbumOpenEvents(old, cat);
            var again = AlbumStamps.Check(old, null, catalog, today.AddDays(1), unlocks);
            // Recorded earlier by a Check without the unlocks (the 4-argument one): the next Check with them gives it.
            var late = Profile.Load(path)!;
            AlbumStamps.Check(late, null, catalog, today);
            bool waited = Keepsakes.Find(late, Keepsakes.GusAlbum) == null;
            AlbumStamps.Check(late, null, catalog, today, unlocks);
            Check($"an old save with Gus's ten complete: one Check with the unlocks records gus-last-page ({string.Join(", ", recorded)}) and gives the keepsake ({(given == null ? "no" : Name(given.Code))}), "
                  + "so the scene is due on that open; again gives nothing; a stamp recorded without the unlocks gets its card on the next Check with them",
                recorded.Contains(AlbumStamps.GusLastPage) && given != null && given.Code == gus && events.Contains(Story.AlbumStampEvent(AlbumStamps.GusLastPage))
                && again.Count == 0 && old.Collection.All.Count(c => c.IsKeepsake) == 1
                && waited && late.Collection.All.Count(c => c.IsKeepsake) == 1);
        }
        {
            // 6. A pre-JAK-42 build dropped field 15 on re-save: the slab is an ordinary Paid-0 copy, the Seen key stays. Nothing crashes or re-grants.
            var p = Fresh(0x7E6);
            foreach (var x in ten) p.SetsDone[x.Info.Code] = 0;
            unlocks.CheckSets(p);
            AlbumStamps.Check(p, null, catalog, today);
            p.Save(path);
            File.WriteAllLines(path, File.ReadAllLines(path).Select(l => l.StartsWith("copy ") && l.EndsWith(" " + Keepsakes.GusAlbum) ? l.Substring(0, l.Length - Keepsakes.GusAlbum.Length - 1) : l));
            var down = Profile.Load(path)!;
            var plainSlab = down.Collection.CopiesOf(gus).FirstOrDefault(c => c.Slab == Keepsakes.GusSlab);
            var regrant = unlocks.GiveGusKeepsake(down);
            unlocks.CheckSets(down);
            AlbumStamps.Check(down, null, catalog, today, unlocks);
            var events = story.AlbumOpenEvents(down, cat);
            Check($"after an older build dropped field 15: Find is null, Given is true (the Seen key), nothing is given again, the scene's event is still raised ({events.Contains(Story.AlbumStampEvent(AlbumStamps.GusLastPage))}); "
                  + $"the slab is an ordinary Paid-0 gift ({(plainSlab == null ? "missing" : $"slab {plainSlab.Slab}, sell desk: \"{SellDesk.Blocked(down, plainSlab, _ => 0)}\"")})",
                Keepsakes.Find(down, Keepsakes.GusAlbum) == null && Keepsakes.Given(down, Keepsakes.GusAlbum) && regrant == null && !down.Collection.All.Any(c => c.IsKeepsake)
                && plainSlab != null && plainSlab.Paid == 0 && SellDesk.Blocked(down, plainSlab, _ => 0) == "A gift: not for sale.");
        }
        {
            // Odile's picks and the case leave keepsakes out (Gus's has its own page); placing one by hand still shows it.
            var p = Fresh(0x7E7);
            uint star = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any(x => x.Rarity == Rarity.StarlightRare)).Select(c => c.Code)
                .OrderByDescending(c => Pricing.Basis(Rarity.StarlightRare, printings.Commonest(c, 0))).ThenBy(c => c).First();
            var k = unlocks.GiveKeepsake(p, star, Rarity.StarlightRare, 10, "road:2")!;
            var own = Enumerable.Range(0, 6).Select(i => Put(p, codes[20 + i], Rarity.Rare, slab: 6 + (i % 3))).ToList();
            foreach (var c in codes.Skip(40).Take(12)) Put(p, c, Rarity.Common);
            var idx = Index(p);
            var stands = AlbumFront.StandsView(p, idx);
            var shelfCase = AlbumFront.Case(p, idx);
            var front = AlbumFront.Showcase(p, idx);
            int drawn = AlbumFront.StandsDrawn(p);
            bool topIsKeepsake = idx.Top(1).FirstOrDefault()?.Face == k;
            Check($"Odile's picks skip a keepsake (the most valuable copy, a Starlight slab 10: top of the index {topIsKeepsake}): not on a picked stand, not in the case, not a front-page pick; "
                  + $"stands drawn count your 6 slabs only ({drawn})",
                topIsKeepsake && !stands.Any(x => x.Copy == k) && stands.Count(x => x.Copy != null) == 6 && !shelfCase.Contains(k) && shelfCase.Count == 0
                && !front.Any(x => x.Copy == k) && front.Count(x => x.Copy != null) == 10 && drawn == 6);
            var placeStand = AlbumFront.PlaceStand(p, 0, k);
            var placeFront = AlbumFront.PlaceFront(p, 0, k);
            var stands2 = AlbumFront.StandsView(p, idx);
            var front2 = AlbumFront.Showcase(p, idx);
            Check($"placed by hand, it shows once: stand 0 ({(placeStand ?? "placed")}) and the hero slot ({(placeFront ?? "placed")}); the stands drawn count it ({AlbumFront.StandsDrawn(p)})",
                placeStand == null && placeFront == null && stands2[0].Copy == k && !stands2[0].Pick && stands2.Count(x => x.Copy == k) == 1
                && front2[0].Copy == k && !front2[0].Pick && front2.Count(x => x.Copy == k) == 1 && AlbumFront.StandsDrawn(p) == 7 && !AlbumFront.Case(p, idx).Contains(k));
            // A keepsake at the desk (a hand edit only: Submit refuses one) comes back unchanged, no new roll.
            p.DuelsPlayed = 5;
            k.ReadyAt = 5;
            var before = (k.Grade, k.Slab, k.Floor, k.Submissions, k.Paid);
            int collected = GradingDesk.Collect(p, k);
            Check($"GradingDesk.Collect returns a keepsake at the desk unchanged (slab {collected}, submissions {k.Submissions}), off the desk",
                collected == 10 && (k.Grade, k.Slab, k.Floor, k.Submissions, k.Paid) == before && !k.AtDesk);
        }
        Directory.Delete(tmp, true);
    }

    /// <summary>
    /// Section 14 (JAK-44; ALBUM-NEXT-DESIGN 2.4-2.7, ALBUM-NEXT-SPEC "JAK-44 build interfaces"): spreads.txt parses with no
    /// problems and bad files report theirs; every slot has a way to get it by the time its spread opens (worked out here from the
    /// shop's packs, the gifts and the Card Trader, apart from <see cref="AlbumSpreads"/>); no card: slot before its card is in the
    /// shop; matching on a hand-built collection; 12 slots over 20,000 copies; the spoiler rules; opening once and staying open;
    /// finished staying finished; First Pages; the spread stamps; Library Buckram; the first-spread scene; no DP or ledger line.
    /// </summary>
    private static void ThemedSpreads(Action<string, bool> Check, ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        CardUnlocks unlocks, Circuits circuits, List<Personality> roster, Func<uint, Profile> Fresh, Func<Profile, int, AlbumIndex> Index)
    {
        var today = new DateTime(2026, 11, 29);
        string Name(uint code) => cards.Get(code)?.Name ?? code.ToString();
        uint Code(string name) => cards.All.First(c => c.Name == name && c.Alias == 0).Code;
        (int, int, int) LedgerOf(Profile p) => (p.Dp, p.DpSpent.Values.Sum(), p.DpEarned.Values.Sum());
        CardCopy Put(Profile p, uint code, Rarity rarity, int slab = 0, string set = "", CopySource source = CopySource.Pack, int grade = 8)
        {
            var c = p.Collection.NewCopy(code, rarity, source);
            c.Grade = Math.Max(slab, grade);
            c.Slab = slab;
            c.Paid = 40;
            if (set.Length > 0) p.Collection.Stamp(c, set, "2002-03");
            p.Collection.Insert(c);
            return c;
        }
        var names = roster.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First().Name);
        SpreadContext Ctx(Profile p, int shopYear, bool withCards = true) => new SpreadContext
        {
            Level = p.Level, ShopYear = shopYear, LibraryOpen = p.LibraryOpen, ScenesSeen = p.Seen,
            SignatureOf = unlocks.SignatureOf, RivalMet = id => p.Seen.Contains("met:" + id) || p.HasBeaten(id), RivalBeaten = p.HasBeaten,
            NameOf = id => names.TryGetValue(id, out var n) ? n : id, Cards = withCards ? cards : null,
        };
        string Pockets(SpreadPage page) => string.Join(" ", page.Pockets.Select(x => x.Copy == null ? (x.Sealed ? "#" : "-") : x.Copy.Id.ToString()));

        // ---- 14.1 spreads.txt ---------------------------------------------------------------------------------------------
        Console.WriteLine("\nThemed spreads (JAK-44, campaign/spreads.txt):");
        var covers = CoverCatalog.Load(Path.Combine(root, "campaign", CoverCatalog.FileName));
        var cat = SpreadCatalog.Load(Path.Combine(root, "campaign", SpreadCatalog.FileName));
        var story = Story.Load(Path.Combine(root, "campaign", "story.txt"));
        var ids = roster.Select(r => r.Id).ToHashSet();
        Check($"spreads.txt parses with no problems ({cat.All.Count} spreads){(cat.Problems.Count > 0 ? ": " + string.Join(" | ", cat.Problems) : "")}",
            cat.Problems.Count == 0 && cat.All.Count == 11);
        Check($"the 8 launch spreads, Office Hours and The Shoebox (secrets', hidden) and the Road in shelf order ({string.Join(", ", cat.All.Select(s => s.Id))}), 8-12 slots each, a note and a done line each, every curator a character "
              + $"({string.Join(", ", cat.All.Select(s => s.Curator).Distinct())}), First Pages, Office Hours, The Shoebox and the Road the only ones that don't count, Office Hours and The Shoebox the only hidden ones",
            cat.All.Select(s => s.Id).SequenceEqual(new[] { "first-pages", "ryos-notebook", "first-box", "rivals", "lecture", "foil-case", "dragon-shelf", "gem-row", "office-hours", "the-shoebox", "the-road" })
            && cat.All.All(s => s.Slots.Count >= 8 && s.Slots.Count <= 12 && s.Note.Length > 0 && s.Note.Length <= 105 && s.Done.Length > 0 && ids.Contains(s.Curator))
            && cat.All.Where(s => !s.Counts).Select(s => s.Id).SequenceEqual(new[] { "first-pages", "office-hours", "the-shoebox", "the-road" })
            && cat.All.Where(s => s.Hidden).Select(s => s.Id).SequenceEqual(new[] { "office-hours", "the-shoebox" }) && cat.Get("the-road") != null && cat.Get("rivals")!.Title == "First Rivals");
        var paying = cat.All.Where(s => s.PaysCover.Length > 0).ToList();
        Check($"only Hollis's Lecture pays, and what it pays is an earned cover unlocked by its stamp ({string.Join(", ", paying.Select(s => $"{s.Id} -> {s.PaysCover}"))})",
            paying.Count == 1 && paying[0].Id == "lecture" && covers.Get(paying[0].PaysCover) is Cover lb && lb.Tier == CoverTier.Earned && lb.Unlock == AlbumSpreads.StampId("lecture")
            && lb.Name == "Library Buckram" && covers.All.Where(c => c.Unlock.StartsWith(AlbumSpreads.StampPrefix)).All(c => cat.Get(c.Unlock.Substring(AlbumSpreads.StampPrefix.Length))?.PaysCover == c.Id));
        Check("every spread line is ASCII (no new glyphs for the corpus)", File.ReadAllText(Path.Combine(root, "campaign", SpreadCatalog.FileName)).All(ch => ch < 128));
        foreach (var s in cat.All)
            Console.WriteLine($"    {s.Id,-13} {s.Title,-20} {s.Curator,-10} {s.Slots.Count,2} slots, opens {string.Join(" + ", s.Opens.DefaultIfEmpty("always"))}{(s.Counts ? "" : ", doesn't count")}"
                              + $"{(s.PaysCover.Length > 0 ? ", pays cover " + s.PaysCover : "")}: {string.Join(" | ", s.Slots.Select(x => x.Text).Distinct())}");

        // ---- 14.2 Bad files ----------------------------------------------------------------------------------------------
        string Spread(string id, int slots, string slot = "slot: rarity:rare", string extra = "") =>
            $"spread: {id} | Test | odile\nnote: n\ndone: d\n{extra}" + string.Concat(Enumerable.Repeat(slot + "\n", slots));
        var unknownWord = SpreadCatalog.Parse(Spread("a", 8, "slot: colour:red"), covers);
        var seven = SpreadCatalog.Parse(Spread("b", 7), covers);
        var badCover = SpreadCatalog.Parse(Spread("c", 8, extra: "pays: cover:nope\n"), covers);
        var wrongCover = SpreadCatalog.Parse(Spread("c2", 8, extra: "pays: cover:green-baize\n"), covers);
        var paysDp = SpreadCatalog.Parse(Spread("d", 8, extra: "pays: dp:500\n"), covers);
        var badKey = SpreadCatalog.Parse(Spread("e", 8, extra: "reward: cards\nopens: someday\n") + Spread("e", 13), covers);
        var badArgs = SpreadCatalog.Parse(Spread("f", 8, "slot: rarity:sparkly slab:11 printed:2010-2004 race:robot card:abc road:12 set:L-B"), covers);
        var good = SpreadCatalog.Parse(Spread("g", 12, "slot: race:winged-beast rarity:ultra+ attr:dark type:effect set:lob printed:2002-2004 slab:9+", "opens: era:2012\nopens: after:novice\nopens: level:3\nopens: library\ncount: no\n"), covers);
        Console.WriteLine($"    bad files: \"{unknownWord.Problems.FirstOrDefault()}\" | \"{seven.Problems.FirstOrDefault()}\" | \"{badCover.Problems.FirstOrDefault()}\" | \"{wrongCover.Problems.FirstOrDefault()}\" | \"{paysDp.Problems.FirstOrDefault()}\"");
        Check($"a bad file reports its problems: an unknown rule word, 7 slots, an unknown cover, a cover the spread doesn't unlock, pays: DP, an unknown key and opens: word, a duplicate id, 13 slots, "
              + $"bad rule arguments ({badArgs.Problems.Count} of 7 caught); a good one has none ({string.Join(" | ", good.Problems)}); a missing file is an empty catalog",
            unknownWord.Problems.Count == 8 && unknownWord.Problems.All(x => x.Contains("colour"))
            && seven.Problems.Count == 1 && seven.Problems[0].Contains("7 slots")
            && badCover.Problems.Count == 1 && badCover.Problems[0].Contains("unknown cover")
            && wrongCover.Problems.Count == 1 && wrongCover.Problems[0].Contains("green-baize")
            && paysDp.Problems.Count == 1 && paysDp.Problems[0].Contains("never pay DP")
            && badKey.Problems.Any(x => x.Contains("unknown key \"reward:\"")) && badKey.Problems.Any(x => x.Contains("someday")) && badKey.Problems.Any(x => x.Contains("used twice"))
            && badKey.Problems.Any(x => x.Contains("13 slots"))
            && badArgs.Problems.Count == 8 * 7 && good.Problems.Count == 0 && !good.All[0].Counts && good.All[0].Opens.Count == 4
            && SpreadCatalog.Load(Path.Combine(root, "campaign", "no-such-spreads.txt")).All.Count == 0);
        Check($"rarity words: rare is Rare only, ultra+ is Ultra Rare and every rarity priced at it or above ({AlbumSpreads.RaritiesOf("ultra", true)!.Count}), parallel the four Parallel Rares, "
              + $"starfoil,mosaic,shatterfoil those three",
            AlbumSpreads.RaritiesOf("rare", false)!.SetEquals(new[] { Rarity.Rare }) && AlbumSpreads.RaritiesOf("secret", false)!.SetEquals(new[] { Rarity.SecretRare })
            && AlbumSpreads.RaritiesOf("ghost/gold", false)!.SetEquals(new[] { Rarity.GhostGoldRare }) && AlbumSpreads.RaritiesOf("ghost", false)!.SetEquals(new[] { Rarity.GhostRare })
            && AlbumSpreads.RaritiesOf("ultra", true)!.SetEquals(Enum.GetValues<Rarity>().Where(r => Pricing.Unit(r) >= Pricing.Unit(Rarity.UltraRare)))
            && !AlbumSpreads.RaritiesOf("ultra", true)!.Contains(Rarity.SuperRare) && AlbumSpreads.RaritiesOf("ultra", true)!.Contains(Rarity.UltimateRare)
            && AlbumSpreads.RaritiesOf("parallel", false)!.SetEquals(new[] { Rarity.NormalParallelRare, Rarity.RareParallelRare, Rarity.SuperParallelRare, Rarity.UltraParallelRare })
            && AlbumSpreads.RaritiesOf("starfoil,mosaic,shatterfoil", false)!.SetEquals(new[] { Rarity.StarfoilRare, Rarity.MosaicRare, Rarity.ShatterfoilRare })
            && AlbumSpreads.RaritiesOf("sparkly", false) == null);

        // A file with a problem is treated as empty (the shelf hides): nothing opens, finishes, counts, waits or stamps, and the
        // slot with the bad word never fills (it doesn't become an any-card pocket).
        {
            string Text(string bad) => "spread: t | Test | odile\nnote: n\ndone: d\n" + bad + string.Concat(Enumerable.Repeat("slot: rarity:common\n", 7));
            var badCat = SpreadCatalog.Parse(Text("slot: colour:red\n"), covers);
            // A problem outside the slots (an unknown key): every slot could fill, and still nothing happens.
            var badKeyCat = SpreadCatalog.Parse(Text("reward: cards\nslot: rarity:common\n"), covers);
            var goodCat = SpreadCatalog.Parse(Text("slot: rarity:common\n"), covers);
            var p = Fresh(0x5921);
            foreach (var c in cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any()).Select(c => c.Code).OrderBy(c => c).Take(20)) Put(p, c, Rarity.Common);
            p.Seen.Add(Story.AlbumGiftScene);
            var idx = Index(p, 2026);
            var badSlot = badCat.All[0].Slots[0];
            var badPage = AlbumSpreads.Match(p, badCat.All[0], idx, Ctx(p, 2026));
            var ledgerBad = LedgerOf(p);
            var badDone = AlbumSpreads.Check(p, badCat, idx, Ctx(p, 2026), today).Concat(AlbumSpreads.Check(p, badKeyCat, idx, Ctx(p, 2026), today)).ToList();
            bool keyFills = AlbumSpreads.Match(p, badKeyCat.All[0], idx, Ctx(p, 2026)).Complete;
            var badOpened = AlbumSpreads.MarkOpen(p, badCat, Ctx(p, 2026)).Concat(AlbumSpreads.MarkOpen(p, badKeyCat, Ctx(p, 2026))).ToList();
            var badStamps = AlbumStamps.Check(p, idx, catalog, today, null, badKeyCat, Ctx(p, 2026), out var badFinished);
            bool nothing = badDone.Count == 0 && badOpened.Count == 0 && badFinished.Count == 0 && !p.Seen.Contains(AlbumSpreads.SeenKey("t"))
                           && !p.Stamps.ContainsKey(AlbumSpreads.StampId("t")) && !badStamps.Contains("spread-1") && AlbumSpreads.FirstFinished(p) == null;
            p.Stamps[AlbumSpreads.StampId("t")] = new StampRecord { Id = AlbumSpreads.StampId("t"), Date = "2026-11-29" };
            bool countsNone = AlbumSpreads.FinishedCount(p, badKeyCat) == 0 && AlbumSpreads.Waiting(p, badKeyCat).Count == 0 && AlbumSpreads.Waiting(p, goodCat).Count == 1
                              && !AlbumStamps.Check(p, idx, catalog, today, null, badKeyCat, Ctx(p, 2026)).Contains("spread-1");
            p.Stamps.Remove(AlbumSpreads.StampId("t"));
            var goodDone = AlbumSpreads.Check(p, goodCat, idx, Ctx(p, 2026), today);
            Check($"a spreads file with a problem is treated as empty: its bad slot is unreadable and never fills (\"{badPage.Pockets[0].Text}\", {badPage.Filled} of 8 filled, the other 7 do), "
                  + $"and Check, MarkOpen, FinishedCount, Waiting and the stamp check open, finish, count and stamp nothing; the same file without the bad word finishes ({string.Join(", ", goodDone)})",
                !badCat.Usable && goodCat.Usable && badSlot.Unreadable && badSlot.Rules.Count == 0 && badSlot.Text == AlbumSpreads.UnreadableWords
                && badPage.Pockets[0].Copy == null && badPage.Pockets[0].Text == AlbumSpreads.UnreadableWords && badPage.Filled == 7
                && keyFills && !badKeyCat.Usable && nothing && countsNone && goodDone.SequenceEqual(new[] { "t" }) && LedgerOf(p) == ledgerBad);
        }

        // ---- 14.3 Every slot has a path by its opens: ---------------------------------------------------------------------
        // Worked out here, apart from AlbumSpreads: the year each spread opens (the shop's floor then), and for each slot the
        // packs on sale by then (best per-pack chance of a fitting card), a gift still to earn (a rival's signature), or the
        // Card Trader (any TCG card at its least rare printing, Raw Near Mint: never a slab).
        Console.WriteLine("\n    Paths (packs on sale by the year a spread opens; G = a gift to earn, T = the Card Trader):");
        int firstEra = circuits.All[0].Era, lastEra = circuits.All.Max(c => c.Era);
        int? OpenYear(Spread s)
        {
            int year = firstEra;
            foreach (var cond in s.Opens)
            {
                if (cond == "always") continue;
                if (cond == "library") { year = Math.Max(year, lastEra); continue; }
                if (cond == "road") { year = Math.Max(year, lastEra); continue; } // JAK-45: the Road is post-game
                if (cond.StartsWith("era:")) { year = Math.Max(year, int.Parse(cond.Substring(4))); continue; }
                if (cond.StartsWith("after:"))
                {
                    var scene = story.Scenes.FirstOrDefault(sc => sc.Id == cond.Substring(6));
                    // A secret's scene (JAK-60: Office Hours) can play from the first circuit on: the first era.
                    if (scene != null && scene.Trigger.StartsWith("accomplish:")) continue;
                    if (scene == null || !scene.Trigger.StartsWith("clear:")) return null;
                    int i = circuits.All.ToList().FindIndex(c => c.Name == scene.Trigger.Substring(6));
                    if (i < 0) return null;
                    year = Math.Max(year, circuits.All[Math.Min(i + 1, circuits.All.Count - 1)].Era);
                    continue;
                }
                return null;
            }
            return year;
        }
        var starterNames = new[] { "classic", "warriors", "zombies", "gadgets", "stall-burn" };
        var starterCodes = starterNames.Select(n => Deck.LoadYdk(Path.Combine(root, "decks", n + ".ydk"))).Select(d => d.Main.Concat(d.Extra).Concat(d.Side).Select(c => Banlist.BaseCode(c, cards)).ToHashSet()).ToList();
        int FirstYearOf(uint code) => printings.Of(code, cards.Get(code)?.Alias ?? 0).Select(printings.DateOf).Where(d => d.Length >= 4).Select(d => int.Parse(d.Substring(0, 4))).DefaultIfEmpty(0).Min();
        var shopSets = catalog.Sets.GroupBy(x => x.Info.Code).Select(g => g.First()).ToList();
        int SetYear(string prefix) => shopSets.FirstOrDefault(x => x.Info.Code.Equals(prefix, StringComparison.OrdinalIgnoreCase)) is PackSet ps && int.TryParse(ps.Year, out var y) ? y : 9999;
        var gemOdds = Grades.OddsFor(CopySource.Pack);
        double GradeShare(SpreadRule slab) { int g = int.Parse(slab.Arg); return Enumerable.Range(0, 10).Where(i => slab.Plus ? 10 - i >= g : 10 - i == g).Sum(i => gemOdds[i]) / 1000.0; }
        bool CardOk(SpreadSlot slot, uint code)
        {
            var info = cards.Get(code);
            foreach (var r in slot.Rules)
                switch (r.Kind)
                {
                    case SpreadRuleKind.Card: if (!r.Arg.Split(',').Select(uint.Parse).Contains(code)) return false; break;
                    case SpreadRuleKind.Sig: if (unlocks.SignatureOf(r.Arg) != code) return false; break;
                    case SpreadRuleKind.Set: if (!printings.Of(code, info?.Alias ?? 0).Any(x => PrintingIndex.SetPrefix(x.SetCode).Equals(r.Arg, StringComparison.OrdinalIgnoreCase))) return false; break;
                    case SpreadRuleKind.Printed: { var y = FirstYearOf(code); var span = r.Arg.Split('-').Select(int.Parse).ToArray(); if (y < span[0] || y > span[1]) return false; break; }
                    case SpreadRuleKind.Race: if (info == null || (info.Type & 1) == 0 || (info.Race & AlbumSpreads.RaceBit(r.Arg)) == 0) return false; break;
                    case SpreadRuleKind.Attr: if (info == null || (info.Type & 1) == 0 || (info.Attribute & AlbumSpreads.AttrBit(r.Arg)) == 0) return false; break;
                    case SpreadRuleKind.Type:
                    {
                        // monster, spell, trap; normal and effect are monsters with that type bit (0x10, 0x20).
                        uint bits = r.Arg switch { "monster" => 1u, "spell" => 2u, "trap" => 4u, "normal" => 0x11u, "effect" => 0x21u, _ => 0u };
                        if (info == null || bits == 0 || (info.Type & bits) != bits) return false;
                        break;
                    }
                    case SpreadRuleKind.Starter: if (!starterCodes.Any(sc => sc.Contains(code))) return false; break;
                    case SpreadRuleKind.Road: return false;
                }
            return true;
        }
        bool RarityOk(SpreadSlot slot, Rarity r) => slot.Rules.Where(x => x.Kind == SpreadRuleKind.Rarity).All(x => AlbumSpreads.RaritiesOf(x.Arg, x.Plus)!.Contains(r));
        int pathFailures = 0;
        var pathLines = new List<string>();
        foreach (var s in cat.All)
        {
            var open = OpenYear(s);
            if (open == null) { pathFailures++; pathLines.Add($"{s.Id}: opens on a condition with no year ({string.Join(", ", s.Opens)})"); continue; }
            var obtainable = new List<HashSet<uint>>();
            var words = new List<string>();
            foreach (var slot in s.Slots)
            {
                int year = open.Value;
                foreach (var r in slot.Rules)
                {
                    if (r.Kind == SpreadRuleKind.Set) year = Math.Max(year, SetYear(r.Arg));
                    if (r.Kind == SpreadRuleKind.Printed) year = Math.Max(year, int.Parse(r.Arg.Substring(0, 4)));
                }
                var slab = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Slab);
                double factor = slab == null ? 1 : GradeShare(slab);
                var got = new HashSet<uint>();
                double best = 0;
                string bestSet = "";
                if (slot.Rules.Any(r => r.Kind == SpreadRuleKind.Starter))
                {
                    // The starter deck is the path: every starter has the cards.
                    foreach (var sc in starterCodes) got.UnionWith(sc);
                    words.Add($"starter ({starterCodes.Min(sc => sc.Count)}+ cards in each of {starterCodes.Count} starters)");
                    obtainable.Add(got);
                    continue;
                }
                // set: with rarity: needs one printing for both (fix round 5): only that set's own packs, and a Trader copy only when
                // the printing it's stamped with is that set's.
                var oneSet = slot.Rules.Any(r => r.Kind == SpreadRuleKind.Rarity) ? slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Set)?.Arg : null;
                foreach (var set in shopSets.Where(x => int.TryParse(x.Year, out var y) && y <= year && (oneSet == null || x.Info.Code.Equals(oneSet, StringComparison.OrdinalIgnoreCase))))
                {
                    double chance = 0;
                    foreach (var odds in PackOdds.For(set))
                    {
                        if (!RarityOk(slot, odds.Rarity)) continue;
                        var pool = set.Pool[odds.Rarity];
                        int fit = 0;
                        foreach (var code in pool.Distinct()) if (CardOk(slot, code)) { fit++; got.Add(code); }
                        chance += odds.PerPack * fit / Math.Max(1, pool.Distinct().Count());
                    }
                    chance *= factor;
                    if (chance > best) { best = chance; bestSet = set.Info.Code; }
                }
                bool gift = false, trader = false;
                var sig = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Sig);
                if (sig != null && unlocks.SignatureOf(sig.Arg) is uint sc0 && sc0 != 0 && unlocks.MeetCircuit(sig.Arg) >= 0) { gift = true; got.Add(sc0); }
                // JAK-45 (ROAD-PAGE-SPEC rule 6): a road: slot is a gift still to earn (its rank's first clear), its copy fixed by id, so
                // it takes no card from the other slots (a code of its own here, outside the card data's range).
                if (slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Road) is SpreadRule road0) { gift = true; got.Add(0xFFFF0000u + uint.Parse(road0.Arg)); }
                if (slab == null && !slot.Rules.Any(r => r.Kind == SpreadRuleKind.Road))
                {
                    IEnumerable<uint> pool = slot.Rules.FirstOrDefault(r => r.Kind == SpreadRuleKind.Card) is SpreadRule cr ? cr.Arg.Split(',').Select(uint.Parse)
                        : sig != null ? new[] { unlocks.SignatureOf(sig.Arg) } : cards.All.Where(c => c.Alias == 0).Select(c => c.Code);
                    foreach (var code in pool)
                    {
                        int fy = printings.FirstYear(code, cards.Get(code)?.Alias ?? 0);
                        var commonest = printings.Commonest(code, cards.Get(code)?.Alias ?? 0);
                        if (fy == 0 || fy > year || !CardOk(slot, code) || !RarityOk(slot, commonest)) continue;
                        if (oneSet != null && !(CopyPrints.Shop(code, commonest, year, printings, cards) is Printing tp && PrintingIndex.SetPrefix(tp.SetCode).Equals(oneSet, StringComparison.OrdinalIgnoreCase))) continue;
                        trader = true;
                        got.Add(code);
                    }
                }
                bool packOk = best >= 0.01;
                if (!packOk && !gift && !trader) pathFailures++;
                words.Add($"{(best > 0 ? $"{bestSet} 1 in {Math.Max(1, Math.Round(1 / best)):0}" : "no pack")}{(best > 0 && !packOk ? " (too rare)" : "")}{(gift ? " +G" : "")}{(trader ? " +T" : "")}{(year > open.Value ? $" from {year}" : "")}");
                obtainable.Add(got);
            }
            // All slots at once, with different cards (a matching over the cards each slot can get).
            var slotOf = new Dictionary<uint, int>();
            bool Aug(int i, HashSet<uint> seen)
            {
                foreach (var code in obtainable[i].OrderBy(c => c))
                {
                    if (!seen.Add(code)) continue;
                    if (!slotOf.TryGetValue(code, out var o) || Aug(o, seen)) { slotOf[code] = i; return true; }
                }
                return false;
            }
            int filled = Enumerable.Range(0, obtainable.Count).Count(i => Aug(i, new HashSet<uint>()));
            if (filled < s.Slots.Count) pathFailures++;
            var compact = words.GroupBy(w => w).Select(g => g.Count() > 1 ? $"{g.Count()}x {g.Key}" : g.Key);
            pathLines.Add($"{s.Id} (opens {open}): {string.Join("; ", compact)}; all {filled} of {s.Slots.Count} at once with different cards");
        }
        foreach (var l in pathLines) Console.WriteLine("      " + l);
        Check($"every slot of every spread has a way to get it by its opens: (a pack on sale then at 1 in 100 packs or better, a gift, or the Card Trader), all slots at once with different cards ({pathFailures} failures)",
            pathFailures == 0);
        var early = cat.All.SelectMany(s => s.Slots.SelectMany(x => x.Rules).Where(r => r.Kind == SpreadRuleKind.Card).SelectMany(r => r.Arg.Split(',').Select(uint.Parse))
            .Select(code => (s, code, first: printings.FirstYear(code, cards.Get(code)?.Alias ?? 0)))).Where(x => x.first == 0 || x.first > OpenYear(x.s)).ToList();
        var notBase = cat.All.SelectMany(s => s.Slots.SelectMany(x => x.Rules).Where(r => r.Kind == SpreadRuleKind.Card).SelectMany(r => r.Arg.Split(',').Select(uint.Parse)))
            .Where(code => cards.Get(code) is not CardInfo ci || ci.Alias != 0).ToList();
        Check($"every card: code is a base code in the card data, never an alternate artwork, which no copy can carry ({(notBase.Count == 0 ? "none bad" : string.Join(", ", notBase))})", notBase.Count == 0);
        Check($"no card: slot names a card before its first shop era ({(early.Count == 0 ? "none" : string.Join(", ", early.Select(x => $"{x.s.Id}: {Name(x.code)} {x.first}")))})", early.Count == 0);
        var lists = Banlist.LoadFolders(new[] { Path.Combine(root, "vendor", "LFLists"), Path.Combine(root, "lflists") }).Where(l => l.Name.Contains("TCG") || l.Name.Contains("GOAT") || l.Name.Contains("Traditional")).ToList();
        var box = cat.Get("first-box")!.Slots.SelectMany(x => x.Rules).Where(r => r.Kind == SpreadRuleKind.Card).Select(r => uint.Parse(r.Arg)).ToList();
        var lob = catalog.Find("LOB")!;
        var limited = box.Where(c => lists.Any(l => l.Limits.TryGetValue(c, out var n) && n < 3)).ToList();
        Check($"Gus's First Box: nine different cards, each in LOB's pool ({string.Join(", ", box.Select(c => $"{Name(c)} 1 in {Math.Round(1 / PackOdds.ForCard(lob, c).Sum(o => o.PerPack)):0}"))}), "
              + $"not Gus's keepsake or signature, none ever limited on {lists.Count} TCG lists ({string.Join(", ", limited.Select(Name).DefaultIfEmpty("none"))})",
            box.Distinct().Count() == 9 && box.All(c => PackOdds.ForCard(lob, c).Sum(o => o.PerPack) >= 0.01) && !box.Contains(Keepsakes.GusCard)
            && !box.Contains(unlocks.SignatureOf("old-gus")) && limited.Count == 0);
        var rivalIds = cat.Get("rivals")!.Slots.SelectMany(x => x.Rules).Where(r => r.Kind == SpreadRuleKind.Sig).Select(r => r.Arg).ToList();
        var bands = circuits.All.Where(c => c.Band is "Beginner" or "Novice").SelectMany(c => c.Matches.Select(m => m.Character.Id)).Distinct().Where(id => unlocks.SignatureOf(id) != 0).ToList();
        Check($"First Rivals: the Beginner and Novice bands' rivals with a signature card, in meeting order ({string.Join(", ", rivalIds)}; the bands have {bands.Count})",
            rivalIds.SequenceEqual(bands) && rivalIds.Select(unlocks.SignatureOf).Distinct().Count() == rivalIds.Count);
        var ryo = cat.Get("ryos-notebook")!.Slots.Select(x => x.Rules.First(r => r.Kind == SpreadRuleKind.Set).Arg).ToList();
        var first12 = shopSets.OrderBy(x => x.Info.Date, StringComparer.Ordinal).ThenBy(x => x.Info.Code, StringComparer.Ordinal).Take(12).Select(x => x.Info.Code).ToList();
        Check($"Ryo's Notebook: a Common from each of the shop's first 12 booster sets by release date ({string.Join(" ", ryo)})",
            ryo.SequenceEqual(first12) && cat.Get("ryos-notebook")!.Slots.All(x => x.Rules.Any(r => r.Kind == SpreadRuleKind.Rarity && r.Arg == "common")));
        foreach (var (sc, i) in starterCodes.Select((c, i) => (c, i)))
        {
            var sp = Profile.New(Deck.LoadYdk(Path.Combine(root, "decks", starterNames[i] + ".ydk")), cards, printings);
            var fp = AlbumSpreads.Match(sp, cat.Get("first-pages")!, Index(sp, 2005), Ctx(sp, 2005));
            var fallback = AlbumSpreads.Match(sp, cat.Get("first-pages")!, Index(sp, 2005), new SpreadContext { ShopYear = 2005 });
            var withCodes = Ctx(sp, 2005);
            withCodes.StarterCodes = sc;
            var viaCodes = AlbumSpreads.Match(sp, cat.Get("first-pages")!, Index(sp, 2005), withCodes);
            if (i == 0 || !(fp.Complete && fallback.Complete && viaCodes.Complete))
                Console.WriteLine($"    First Pages on a new {starterNames[i]} save ({sc.Count} cards in the deck): {fp.Filled} of 8 from its starter copies, {viaCodes.Filled} of 8 from the deck's codes");
            Check($"First Pages fills on a new {starterNames[i]} save, from the deck's codes and from the copies it came with",
                fp.Complete && fallback.Complete && viaCodes.Complete && sc.Count >= 8);
        }

        // ---- 14.4 Matching on a hand-built collection ----------------------------------------------------------------------
        Console.WriteLine("\n    Matching (a hand-built collection):");
        uint bewd = Code("Blue-Eyes White Dragon"), luster = Code("Luster Dragon"), redEyes = Code("Red-Eyes Black Dragon"), curse = Code("Curse of Dragon");
        uint dm = Code("Dark Magician"), elf = Code("Mystical Elf"), hole = Code("Trap Hole"), fang = Code("Silver Fang");
        var mt = SpreadCatalog.Parse("spread: m | Match | kit\nnote: n\ndone: d\n"
            + "slot: race:dragon\n"                 // 1: any dragon: tries Blue-Eyes first, gives it up to slot 2
            + "slot: race:dragon rarity:ultra+\n"   // 2: only Blue-Eyes (Ultra) fits
            + "slot: race:dragon\n"                 // 3: the next dragon
            + "slot: card:" + dm + "\n"             // 4: a named card
            + "slot: card:" + dm + "\n"             // 5: the same card again: one card fills one slot only
            + "slot: set:LOB rarity:common\n"       // 6: a LOB common (Silver Fang)
            + "slot: slab:9+\n"                     // 7: a slab 9 or 10 (Mystical Elf's)
            + "slot: printed:2002-2004 type:trap\n" // 8: an old trap (Trap Hole)
            , covers);
        Check($"the test spread parses ({string.Join(" | ", mt.Problems)})", mt.Problems.Count == 0);
        var ms = mt.All[0];
        var h = Fresh(0x44A1);
        var lusterC = Put(h, luster, Rarity.Common);
        var bewdC = Put(h, bewd, Rarity.UltraRare);
        var curseC = Put(h, curse, Rarity.SuperRare);
        var dmRaw = Put(h, dm, Rarity.UltraRare);
        var dmSlab = Put(h, dm, Rarity.UltraRare, slab: 9);
        var fangC = Put(h, fang, Rarity.Common, set: "LOB-EN000");
        var elfSlab = Put(h, elf, Rarity.SuperRare, slab: 9);
        var holeC = Put(h, hole, Rarity.SuperRare);
        holeC.ReadyAt = 99; // at the Grading Desk: still counts
        var l0 = LedgerOf(h);
        var hi = Index(h, 2005);
        var page = AlbumSpreads.Match(h, ms, hi, Ctx(h, 2005));
        var want = new CardCopy?[] { curseC, bewdC, lusterC, dmSlab, null, fangC, elfSlab, holeC };
        // Slot 1 ends with the lower of the two other dragons by the engine's order (Shown, then rarity price, then code): Curse
        // of Dragon (Super) before Luster Dragon (Common); slot 3 takes the other.
        Console.WriteLine($"      pockets: {string.Join(" | ", page.Pockets.Select(x => x.Copy == null ? $"({x.Text})" : $"{Name(x.Copy.Code)} #{x.Copy.Id}"))}");
        Check($"the expected pockets: slot 1 gives Blue-Eyes up to slot 2 (the only Ultra dragon), slots 1 and 3 the other dragons, the named card's slab (its best copy) "
              + $"in slot 4 and not again in 5, a LOB common, the 9 slab, the trap at the desk ({page.Filled} of 8 filled)",
            page.Pockets.Select(x => x.Copy).SequenceEqual(want) && page.Filled == 7 && !page.Complete && page.Pockets[4].Text == Name(dm) && page.Pockets[4].NamedCode == dm);
        var again = AlbumSpreads.Match(h, ms, Index(h, 2005), Ctx(h, 2005));
        var noCards = AlbumSpreads.Match(h, ms, hi, Ctx(h, 2005, withCards: false));
        Check($"deterministic: the same collection gives the same pockets twice, with a fresh index, and with no card data in the context (the index's own) ({Pockets(again)})",
            Pockets(again) == Pockets(page) && Pockets(noCards) == Pockets(page));
        // The same collection loaded back from a save (copies inserted in another order) matches the same cards.
        var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-jak44-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        var savePath = Path.Combine(tmp, "profile.txt");
        h.Save(savePath, backup: false);
        var hBack = Profile.Load(savePath)!;
        hBack.Collection.CommonestOf = h.Collection.CommonestOf;
        var pageBack = AlbumSpreads.Match(hBack, ms, Index(hBack, 2005), Ctx(hBack, 2005));
        Check($"a saved and reloaded copy of the collection fills the same pockets with the same copies ({Pockets(pageBack)})", Pockets(pageBack) == Pockets(page));
        var other = SpreadCatalog.Parse("spread: o | Other | kit\nnote: n\ndone: d\n" + string.Concat(Enumerable.Repeat("slot: race:dragon\n", 8)), covers).All[0];
        var otherPage = AlbumSpreads.Match(h, other, hi, Ctx(h, 2005));
        Check($"different cards per spread: eight any-dragon slots over three dragons fill three ({otherPage.Filled}); a copy counts in two spreads at once (Blue-Eyes #{bewdC.Id} in both)",
            otherPage.Filled == 3 && otherPage.Pockets.Where(x => x.Copy != null).Select(x => x.Copy!.Code).Distinct().Count() == 3
            && otherPage.Pockets.Any(x => x.Copy == bewdC) && page.Pockets.Any(x => x.Copy == bewdC));
        Check("matching writes nothing: no DP, no ledger line, no copy, no Seen key, no stamp", LedgerOf(h) == l0 && h.Collection.Total == 8 && h.Seen.Count == 0 && h.Stamps.Count == 0);

        // ---- 14.5 12 slots over 20,000 copies --------------------------------------------------------------------------------
        {
            var big = Fresh(0x44B16);
            var rng = new Random(44);
            var pool = shopSets.SelectMany(x => x.Pool.SelectMany(p => p.Value.Select(c => (c, p.Key, x.Info.Code)))).ToList();
            var copies = new List<CardCopy>();
            for (int i = 0; i < 20000; i++)
            {
                var (code, rarity, set) = pool[rng.Next(pool.Count)];
                var c = big.Collection.NewCopy(code, rarity, CopySource.Pack);
                var pr = printings.Of(code).Where(x => PrintingIndex.SetPrefix(x.SetCode) == set && x.Rarity == rarity).Select(x => (Printing?)x).FirstOrDefault();
                if (pr is Printing pp && rng.Next(10) > 0) big.Collection.Stamp(c, pp.SetCode, printings.DateOf(pp));
                if (rng.Next(20) == 0) c.Slab = Math.Max(1, c.Grade - rng.Next(2));
                copies.Add(c);
            }
            big.Collection.InsertAll(copies);
            var twelve = SpreadCatalog.Parse("spread: big | Big | kit\nnote: n\ndone: d\n"
                + "slot: race:dragon rarity:ultra+\nslot: race:dragon rarity:ultra+\nslot: set:LOB rarity:common\nslot: set:MRD rarity:common\nslot: printed:2002-2004\nslot: printed:2023-2026\n"
                + "slot: slab:10\nslot: slab:10\nslot: attr:dark type:effect\nslot: type:trap rarity:secret\nslot: card:" + dm + "," + bewd + "\nslot: starter\n", covers).All[0];
            var bigIndex = Index(big, 9999);
            var times = new List<double>();
            SpreadPage? bp = null;
            // Timed once the JIT has settled (the first 40 runs warm .NET's tiered JIT; Unity compiles optimized code up front).
            double coldMs = 0;
            for (int run = 0; run < 60; run++)
            {
                // A new context each run, so no page is reused: the matching itself is timed (the index's lists are kept, as in the Album).
                var ctx = Ctx(big, 9999, withCards: false);
                var sw = Stopwatch.StartNew();
                bp = AlbumSpreads.Match(big, twelve, bigIndex, ctx);
                sw.Stop();
                if (run == 0) coldMs = sw.Elapsed.TotalMilliseconds;
                if (run >= 40) times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            var all8 = Stopwatch.StartNew();
            foreach (var s in cat.All) AlbumSpreads.Match(big, s, bigIndex, Ctx(big, 9999));
            all8.Stop();
            Console.WriteLine($"    12 slots over {big.Collection.Total} copies ({big.Collection.Distinct} cards): median {times[times.Count / 2]:F2} ms, max {times[^1]:F2} ms (first call, cold JIT: {coldMs:F1} ms), {bp!.Filled} filled; all {cat.All.Count} spreads {all8.Elapsed.TotalMilliseconds:F1} ms");
            Check($"a 12-slot spread over 20,000 copies matches in under 5 ms (median {times[times.Count / 2]:F2} ms; {bp.Filled} of 12 filled)", times[times.Count / 2] < 5 && big.Collection.Total == 20000 && bp.Filled >= 9);
        }
        {
            // The evidence pass's shape: 20,000 copies of about 10,700 different cards, 8 rarities, grades 5-10, a slab in ten.
            var big = Fresh(0x44E);
            big.LibraryOpen = true;
            var rng = new Random(44);
            var pool = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any()).Select(c => c.Code).ToList();
            var rar = new[] { Rarity.Common, Rarity.Rare, Rarity.SuperRare, Rarity.UltraRare, Rarity.SecretRare, Rarity.UltimateRare, Rarity.GhostRare, Rarity.GoldRare };
            while (big.Collection.Total < 20000)
            {
                var c = big.Collection.NewCopy(pool[rng.Next(pool.Count)], rar[rng.Next(rar.Length)], CopySource.Shop);
                c.Grade = rng.Next(5, 11);
                if (rng.Next(10) == 0) c.Slab = c.Grade;
                big.Collection.Insert(c);
            }
            // A fresh index: all 8 matched once, the index's lists built on the way (what an Album open does), then each again.
            var fresh = Index(big, 2026);
            var sw = Stopwatch.StartNew();
            foreach (var s in cat.All) AlbumSpreads.Match(big, s, fresh, Ctx(big, 2026));
            double openMs = sw.Elapsed.TotalMilliseconds;
            for (int w = 0; w < 30; w++) foreach (var s in cat.All) AlbumSpreads.Match(big, s, fresh, Ctx(big, 2026)); // warm the JIT
            var each = new List<(string id, double median, int filled)>();
            foreach (var s in cat.All)
            {
                var ts = new List<double>();
                SpreadPage pg = null!;
                for (int i = 0; i < 15; i++) { var ctx = Ctx(big, 2026); sw.Restart(); pg = AlbumSpreads.Match(big, s, fresh, ctx); ts.Add(sw.Elapsed.TotalMilliseconds); }
                ts.Sort();
                each.Add((s.Id, ts[ts.Count / 2], pg.Filled));
            }
            var allTimes = new List<double>();
            for (int i = 0; i < 9; i++) { sw.Restart(); foreach (var s in cat.All) AlbumSpreads.Match(big, s, fresh, Ctx(big, 2026)); allTimes.Add(sw.Elapsed.TotalMilliseconds); }
            allTimes.Sort();
            // One context for the shelf and the stamp check: the check reuses the pages (no second matching).
            var shared = Ctx(big, 2026);
            foreach (var s in cat.All) AlbumSpreads.Match(big, s, fresh, shared);
            sw.Restart();
            var reuse = AlbumSpreads.Check(big, cat, fresh, shared, today);
            double checkMs = sw.Elapsed.TotalMilliseconds;
            var gem = cat.Get("gem-row")!;
            var page0 = AlbumSpreads.Match(big, gem, fresh, shared);
            bool samePage = ReferenceEquals(page0, AlbumSpreads.Match(big, gem, fresh, shared)) && !ReferenceEquals(page0, AlbumSpreads.Match(big, gem, fresh, Ctx(big, 2026)));
            // A change to the collection is seen: a copy sold from a filled pocket empties it.
            var pageC = AlbumSpreads.Match(big, gem, fresh, shared);
            var sold = pageC.Pockets[0].Copy!;
            big.Collection.Remove(sold);
            var pageD = AlbumSpreads.Match(big, gem, fresh, shared);
            bool changed = !ReferenceEquals(pageC, pageD) && pageD.Pockets.All(x => x.Copy != sold);
            big.Collection.Insert(sold);
            Console.WriteLine($"    {big.Collection.Total} copies, {big.Collection.Distinct} cards: first open (fresh index, its lists built) all {cat.All.Count} in {openMs:F1} ms; then all {cat.All.Count} median {allTimes[allTimes.Count / 2]:F1} ms; "
                              + $"each: {string.Join(", ", each.Select(e => $"{e.id} {e.median:F2} ms ({e.filled})"))}; the stamp check after the shelf {checkMs:F2} ms (finished {string.Join(",", reuse)})");
            Check($"on the evidence's shape every spread matches in under 5 ms (slowest {each.Max(e => e.median):F2} ms, {each.OrderByDescending(e => e.median).First().id}) "
                  + $"and all {cat.All.Count} in under 20 ms (median {allTimes[allTimes.Count / 2]:F1} ms; a first open with a fresh index, not asserted: {openMs:F1} ms)",
                big.Collection.Distinct > 10000 && each.All(e => e.median < 5) && allTimes[allTimes.Count / 2] < 20);
            Check($"one context for the shelf and the stamp check: the check reuses the pages ({checkMs:F2} ms), the same page comes back for the same context and a new one for a new "
                  + "context or a changed collection",
                samePage && changed && checkMs < 2);
        }

        // ---- 14.6 Spoiler rules ----------------------------------------------------------------------------------------------
        {
            // A card first printed in 2019 that a 2019 booster sells, and a met rival whose signature isn't on sale at shop year 2005.
            uint later = shopSets.Where(x => x.Year == "2019").SelectMany(x => x.Pool.Values.SelectMany(v => v)).Where(c => printings.FirstYear(c, cards.Get(c)?.Alias ?? 0) == 2019).OrderBy(c => c).First();
            var sp = SpreadCatalog.Parse("spread: s | Spoil | kit\nnote: n\ndone: d\nslot: card:" + later + "\nslot: sig:frog-ftk\nslot: sig:six-samurai\nslot: sig:vera\n"
                + "slot: set:BP01 rarity:starfoil\nslot: printed:2023-2026\nslot: printed:2002-2004\nslot: card:" + dm + "\n", covers).All[0];
            var p = Fresh(0x5901);
            p.Seen.Add("met:six-samurai");
            p.Wins["vera"] = 1;
            Put(p, unlocks.SignatureOf("vera"), Rarity.Common);
            var idx = Index(p, 2005);
            var pg = AlbumSpreads.Match(p, sp, idx, Ctx(p, 2005));
            Console.WriteLine($"    spoilers at shop year 2005: {string.Join(" | ", pg.Pockets.Select(x => $"{(x.Sealed ? "sealed " : "")}\"{x.Text}\"{(x.NamedCode != 0 ? " names " + Name(x.NamedCode) : "")}"))}");
            Check("a card: slot whose card isn't on sale or owned is sealed and names nothing (no code, \"Not in the shop yet\")",
                pg.Pockets[0].Sealed && pg.Pockets[0].NamedCode == 0 && pg.Pockets[0].Text == AlbumSpreads.SealedWords && !pg.Pockets[0].Text.Contains(Name(later)));
            Check("a sig: slot for a rival not met is sealed and names nothing (\"A rival you haven't met\"); met but not beaten names the rival, not the card "
                  + $"(\"{pg.Pockets[2].Text}\"); beaten, with the card owned, names it (\"{pg.Pockets[3].Text}\", {Name(pg.Pockets[3].NamedCode)})",
                pg.Pockets[1].Sealed && pg.Pockets[1].NamedCode == 0 && pg.Pockets[1].Text == AlbumSpreads.UnmetWords
                && !idx.OnSale(unlocks.SignatureOf("six-samurai")) && !pg.Pockets[2].Sealed && pg.Pockets[2].NamedCode == 0 && pg.Pockets[2].Text == $"{names["six-samurai"]}'s signature card"
                && pg.Pockets[3].Copy != null && pg.Pockets[3].NamedCode == unlocks.SignatureOf("vera") && pg.Pockets[3].Text == "Vera's signature card");
            Check($"a set: slot whose set isn't on sale and a printed: slot whose years haven't come are sealed and name nothing; an open rule slot reads its rule (\"{pg.Pockets[6].Text}\"); "
                  + $"a card: slot on sale names its card (\"{pg.Pockets[7].Text}\")",
                pg.Pockets[4].Sealed && pg.Pockets[4].Text == AlbumSpreads.SealedWords && !pg.Pockets[4].Text.Contains("BP01")
                && pg.Pockets[5].Sealed && pg.Pockets[5].Text == AlbumSpreads.SealedWords && !pg.Pockets[6].Sealed && pg.Pockets[6].Text == "Any card first printed 2002-2004"
                && !pg.Pockets[7].Sealed && pg.Pockets[7].NamedCode == dm && pg.Pockets[7].Text == Name(dm));
            var latePg = AlbumSpreads.Match(p, sp, Index(p, 2026), Ctx(p, 2026));
            Check("the same pockets unseal once the shop sells them (shop year 2026)", !latePg.Pockets[0].Sealed && latePg.Pockets[0].NamedCode == later && !latePg.Pockets[4].Sealed && !latePg.Pockets[5].Sealed);
            // A rival not met whose card you already own (a pull, a trade): the copy shows, the rival's name never does.
            var unmet = SpreadCatalog.Parse("spread: u | Unmet | kit\nnote: n\ndone: d\nslot: sig:hollis\n", covers).All[0];
            var up = Fresh(0x5911);
            var hollisCopy = Put(up, unlocks.SignatureOf("hollis"), Rarity.Common);
            var upg = AlbumSpreads.Match(up, unmet, Index(up, 2005), Ctx(up, 2005));
            Console.WriteLine($"    a filled pocket for a rival not met: \"{upg.Pockets[0].Text}\", copy #{upg.Pockets[0].Copy?.Id}, named {upg.Pockets[0].NamedCode}");
            Check($"a filled sig: pocket for a rival you haven't met shows the copy but never names the rival (\"{upg.Pockets[0].Text}\")",
                upg.Pockets[0].Copy == hollisCopy && upg.Pockets[0].Text == AlbumSpreads.UnmetWords && !upg.Pockets[0].Text.Contains(names["hollis"])
                && upg.Pockets[0].NamedCode == 0 && !upg.Pockets[0].Sealed);
            up.Seen.Add("met:hollis");
            var metPg = AlbumSpreads.Match(up, unmet, Index(up, 2005), Ctx(up, 2005));
            Check($"once met, the same pocket names the rival (\"{metPg.Pockets[0].Text}\")", metPg.Pockets[0].Text == $"{names["hollis"]}'s signature card");
            var launch = cat.All.SelectMany(s => s.Slots).Select(x => x.Text).Distinct().ToList();
            Check($"no launch slot's words name a card, set or rival ({string.Join(" | ", launch)})",
                launch.All(t => !cards.All.Any(c => c.Name.Length > 4 && t.Contains(c.Name)) && !shopSets.Any(x => t.Contains(x.Info.Name)) && !roster.Any(r => r.Name.Length > 2 && t.Contains(r.Name))));
        }

        // ---- 14.6b Every rule's words, and set: with rarity: as one printing -----------------------------------------------------
        {
            var cases = new (string slot, string words)[]
            {
                ("slab:10", "Any Gem Mint slab"), ("slab:9+", "Any slab graded 9 or better"), ("slab:7", "Any slab graded 7"),
                ("rarity:ultra slab:9+", "Any Ultra Rare card in a slab graded 9 or better"), ("rarity:secret slab:10", "Any Secret Rare card in a Gem Mint slab"),
                ("set:MRD rarity:common", "A Common from MRD"), ("rarity:ultimate set:SOD", "An Ultimate Rare from SOD"), ("set:LOB", "Any card from LOB"),
                ("set:LOB slab:10", "Any card in a Gem Mint slab from LOB"), ("starter", "A card from your starter deck"),
                ("starter rarity:rare", "Any Rare card from your starter deck"), ("starter slab:8+", "Any card in a slab graded 8 or better from your starter deck"),
                ("race:dragon rarity:ultra+", "Any Ultra Rare Dragon, or rarer"), ("attr:dark type:effect", "Any DARK Effect monster"),
                ("type:trap printed:2002-2004", "Any Trap card first printed 2002-2004"), ("printed:2005-2007", "Any card first printed 2005-2007"),
                ("rarity:starfoil,mosaic,shatterfoil", "Any Starfoil Rare, Mosaic Rare or Shatterfoil Rare card"), ("race:winged-beast attr:wind", "Any WIND Winged Beast"),
                ("type:monster", "Any Monster"), ("sig:vera", "A rival's signature card"), ("card:" + dm, "A named card"), ("road:3", "The road's card for that rank"),
            };
            var wrong = new List<string>();
            foreach (var (line, expect) in cases)
            {
                var one = SpreadCatalog.Parse("spread: w | Words | kit\nnote: n\ndone: d\nslot: " + line + "\n", covers).All[0].Slots[0];
                if (one.Text != expect) wrong.Add($"{line} -> \"{one.Text}\" (want \"{expect}\")");
            }
            Check($"every rule combination reads as words ({cases.Length} cases{(wrong.Count > 0 ? "; wrong: " + string.Join(" | ", wrong) : "")})", wrong.Count == 0);
            // card: with more rules on the line: the card's name, then the rest in brackets.
            var wp = Fresh(0x5912);
            Put(wp, dm, Rarity.UltraRare, slab: 10);
            Put(wp, dm, Rarity.UltraRare, source: CopySource.Starter);
            var withRest = SpreadCatalog.Parse($"spread: w | Words | kit\nnote: n\ndone: d\nslot: card:{dm} starter\nslot: card:{dm} rarity:ultra slab:10\nslot: card:{bewd} set:LOB rarity:ultra\n", covers).All[0];
            var wpg = AlbumSpreads.Match(wp, withRest, Index(wp, 2005), Ctx(wp, 2005));
            var cardWords = wpg.Pockets.Select(x => x.Text).ToList();
            Check($"a card: pocket with more rules reads its name and the rest in brackets ({string.Join(" | ", cardWords)})",
                cardWords.SequenceEqual(new[] { $"{Name(dm)} (from your starter deck)", $"{Name(dm)} (Ultra Rare, in a Gem Mint slab)", $"{Name(bewd)} (Ultra Rare, from Legend of Blue Eyes White Dragon)" }));
            // set: with rarity: one printing must meet both: the copy's own (its set and its rarity), or for a copy with no recorded
            // printing, the card's printing in that set at the copy's rarity.
            var one2 = SpreadCatalog.Parse("spread: r | Ryo | rookie-ryo\nnote: n\ndone: d\nslot: set:LOB rarity:common\n", covers).All[0];
            Rarity LobRarity(uint code) => catalog.Find("LOB")!.Pool.First(x => x.Value.Contains(code)).Key;
            bool Fills(CardCopy c, Profile q) => AlbumSpreads.Match(q, one2, Index(q, 2005), Ctx(q, 2005)).Pockets[0].Copy == c;
            var q1 = Fresh(0x5913); var fangElsewhere = Put(q1, fang, Rarity.Common, set: "DB1-EN000");
            var q2 = Fresh(0x5914); var fangUnstamped = Put(q2, fang, Rarity.Common);
            var q3 = Fresh(0x5915); var dmCommon = Put(q3, dm, Rarity.Common);
            var q4 = Fresh(0x5916); var fangLob = Put(q4, fang, Rarity.Common, set: "LOB-EN000");
            var q5 = Fresh(0x5917); var dmLobCommon = Put(q5, dm, Rarity.Common, set: "LOB-EN000");
            Check($"set:LOB rarity:common takes one printing for both: a LOB Common copy fills ({Fills(fangLob, q4)}); a Common copy printed in another set doesn't ({Fills(fangElsewhere, q1)}); "
                  + $"an unrecorded Common copy fills only if LOB printed the card at Common (Silver Fang {LobRarity(fang)}: {Fills(fangUnstamped, q2)}; Dark Magician {LobRarity(dm)}: {Fills(dmCommon, q3)})",
                LobRarity(fang) == Rarity.Common && LobRarity(dm) != Rarity.Common && Fills(fangLob, q4) && !Fills(fangElsewhere, q1) && Fills(fangUnstamped, q2) && !Fills(dmCommon, q3)
                && Fills(dmLobCommon, q5));
            var ryoWords = AlbumSpreads.Match(q4, cat.Get("ryos-notebook")!, Index(q4, 2005), Ctx(q4, 2005)).Pockets.Select(x => x.Text).Take(2).ToList();
            Check($"Ryo's pockets read \"A Common from <set name>\" ({string.Join(" | ", ryoWords)})",
                ryoWords[0] == "A Common from Legend of Blue Eyes White Dragon" && ryoWords[1] == "A Common from Metal Raiders");
        }

        // ---- 14.7 Opening, finishing and the stamps ---------------------------------------------------------------------------
        {
            var p = Fresh(0x5902);
            var l1 = LedgerOf(p);
            var foil = cat.Get("foil-case")!;
            var closed = AlbumSpreads.IsOpen(p, foil, Ctx(p, 2011));
            AlbumSpreads.Check(p, cat, Index(p, 2011), Ctx(p, 2011), today);
            bool seenAt2011 = p.Seen.Contains(AlbumSpreads.SeenKey("foil-case"));
            AlbumSpreads.Check(p, cat, Index(p, 2012), Ctx(p, 2012), today);
            bool seenAt2012 = p.Seen.Contains(AlbumSpreads.SeenKey("foil-case"));
            p.NewGamePlus();
            Check($"a spread opens once its opens: hold (the Foil Case at shop year 2012, not 2011) and stays open: its Seen key, through New Game+ at the first era ({AlbumSpreads.SeenKey("foil-case")})",
                !closed && !seenAt2011 && seenAt2012 && AlbumSpreads.IsOpen(p, foil, Ctx(p, 2005)) && p.Seen.Contains(AlbumSpreads.SeenKey("foil-case")));
            bool lectureShut = !AlbumSpreads.IsOpen(p, cat.Get("lecture")!, Ctx(p, 2011)), gemShut = !AlbumSpreads.IsOpen(p, cat.Get("gem-row")!, Ctx(p, 2026));
            p.Seen.Add("novice");
            bool lectureOpen = AlbumSpreads.IsOpen(p, cat.Get("lecture")!, Ctx(p, 2011));
            p.LibraryOpen = true;
            bool gemOpen = AlbumSpreads.IsOpen(p, cat.Get("gem-row")!, Ctx(p, 2026));
            Check("after:novice holds once the novice scene is seen; library once the Library opens; always at once",
                lectureShut && gemShut && lectureOpen && gemOpen && AlbumSpreads.IsOpen(p, cat.Get("first-box")!, Ctx(p, 2005)));
            Check("opening and checking moves no DP and writes no ledger line", LedgerOf(p) == l1 && p.Stamps.Count == 0);
            // The cheap path (no index: shop, trader, van, desk, duel results) marks spreads open too, so one that opened while
            // the Album stayed shut survives New Game+.
            var cheap = Fresh(0x5908);
            AlbumStamps.Check(cheap, null, catalog, today, null, cat, Ctx(cheap, 2011), out var none2011);
            bool shutAt2011 = !cheap.Seen.Contains(AlbumSpreads.SeenKey("foil-case"));
            AlbumStamps.Check(cheap, null, catalog, today);
            bool oldOverload = !cheap.Seen.Contains(AlbumSpreads.SeenKey("foil-case"));
            AlbumStamps.Check(cheap, null, catalog, today, null, cat, Ctx(cheap, 2012), out var none2012);
            cheap.NewGamePlus();
            Check($"the cheap stamp check with the spreads catalog marks a spread open without the Album (the Foil Case at 2012: {cheap.Seen.Contains(AlbumSpreads.SeenKey("foil-case"))}), "
                  + "it stays open after New Game+, and it finishes nothing without an index",
                shutAt2011 && oldOverload && cheap.Seen.Contains(AlbumSpreads.SeenKey("foil-case")) && AlbumSpreads.IsOpen(cheap, foil, Ctx(cheap, 2005))
                && none2011.Count == 0 && none2012.Count == 0 && cheap.Stamps.Count == 0 && AlbumSpreads.MarkOpen(cheap, cat, Ctx(cheap, 2012)).Count == 0);
        }
        {
            // Gus's First Box finished, then a card sold: the pocket empties, the stamp stays.
            var p = Fresh(0x5903);
            var copies = box.Select(c => Put(p, c, Rarity.UltraRare, set: "LOB-EN000")).ToList();
            var l2 = LedgerOf(p);
            int total = p.Collection.Total;
            var idx = Index(p, 2005);
            var done = AlbumSpreads.Check(p, cat, idx, Ctx(p, 2005), today);
            var rec = p.Stamps.GetValueOrDefault(AlbumSpreads.StampId("first-box"));
            var first = AlbumSpreads.FirstFinished(p);
            p.Collection.Remove(copies[3]);
            var idx2 = Index(p, 2005);
            var after = AlbumSpreads.Match(p, cat.Get("first-box")!, idx2, Ctx(p, 2005));
            var recheck = AlbumSpreads.Check(p, cat, idx2, Ctx(p, 2005), today.AddDays(2));
            Check($"Gus's First Box finishes at one check ({string.Join(", ", done)}): its stamp spread:first-box dated {rec?.Date}, not landed, and it's the save's first counted spread ({first})",
                done.SequenceEqual(new[] { "first-box" }) && rec != null && rec.Date == "2026-11-29" && !rec.Landed && first == "first-box");
            Check($"finished stays finished: a slot's card sold empties its pocket ({after.Filled} of 9, slot 4 reads \"{after.Pockets[3].Text}\") and the page keeps its date ({after.FinishedDate}); "
                  + "a later check records nothing",
                after.Filled == 8 && after.Pockets[3].Copy == null && after.Pockets[3].Text == Name(box[3]) && !after.Complete && after.FinishedDate == "2026-11-29" && recheck.Count == 0
                && p.Stamps.TryGetValue(AlbumSpreads.StampId("first-box"), out var kept) && kept.Date == "2026-11-29");
            Check("finishing pays no DP, no ledger line, no card", LedgerOf(p) == l2 && p.Collection.Total == total - 1);
            var waiting = AlbumSpreads.Waiting(p).Select(w => w.Id).ToList();
            Check($"AlbumSpreads.Waiting lists the spread stamp ({string.Join(", ", waiting)}); AlbumStamps.Waiting doesn't (the bookplate's 15 only)",
                waiting.SequenceEqual(new[] { "spread:first-box" }) && AlbumStamps.Waiting(p).All(w => !w.Id.StartsWith(AlbumSpreads.StampPrefix)));
            // Save lines round-trip: albumstamp spread:first-box and seen album-spread:/album-firstspread:.
            var path = Path.Combine(tmp, "spreads.txt");
            p.Save(path, backup: false);
            var lines = File.ReadAllLines(path);
            var back = Profile.Load(path)!;
            back.Save(path + "2", backup: false);
            Check($"the spread's save lines round-trip ({string.Join(" | ", lines.Where(l => l.Contains("spread")))}) and re-save byte-identical",
                lines.Contains("albumstamp spread:first-box 2026-11-29 0") && lines.Contains("seen album-spread:first-box") && lines.Contains("seen album-firstspread:first-box")
                && File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(path + "2")) && back.Stamps.ContainsKey("spread:first-box"));
        }
        {
            // First Pages on a starter save: finishes, doesn't count, no spread-1, no first-spread scene.
            var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
            starter.Name = "Starter";
            var p = Profile.New(starter, cards, printings);
            p.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            p.Seen.Add(Story.AlbumGiftScene);
            var idx = Index(p, 2005);
            var l3 = LedgerOf(p);
            var rec = AlbumStamps.Check(p, idx, catalog, today, null, cat, Ctx(p, 2005));
            Check($"First Pages finishes on a starter save's first Album check (spread:first-pages {p.Stamps.GetValueOrDefault("spread:first-pages")?.Date}) and doesn't count: "
                  + $"FinishedCount {AlbumSpreads.FinishedCount(p, cat)}, no spread-1 ({string.Join(", ", rec)}), no first-spread scene",
                p.Stamps.ContainsKey("spread:first-pages") && AlbumSpreads.FinishedCount(p, cat) == 0 && !p.Stamps.ContainsKey("spread-1") && AlbumSpreads.FirstFinished(p) == null
                && !story.AlbumOpenEvents(p, covers).Any(e => e.StartsWith(Story.FirstSpreadPrefix)) && LedgerOf(p) == l3);
        }
        {
            // spread-1 and spreads-6 from FinishedCount; only with the spreads catalog.
            var p = Fresh(0x5904);
            foreach (var c in box) Put(p, c, Rarity.UltraRare);
            var idx = Index(p, 2005);
            var oldWay = AlbumStamps.Check(p, idx, catalog, today);
            var newWay = AlbumStamps.Check(p, idx, catalog, today, null, cat, Ctx(p, 2005), out var finishedNow);
            Check($"the check reports the spreads it finished ({string.Join(", ", finishedNow)})", finishedNow.SequenceEqual(new[] { "first-box" }));
            Check($"spread-1 records from FinishedCount in the same check that finishes the spread ({string.Join(", ", newWay)}; the check without spreads records {(oldWay.Count == 0 ? "nothing" : string.Join(", ", oldWay))}), "
                  + $"progress {AlbumStamps.Progress(p, idx, catalog, "spreads-6", cat)}",
                oldWay.Count == 0 && newWay.Contains("spread-1") && !newWay.Contains("spreads-6") && AlbumSpreads.FinishedCount(p, cat) == 1
                && AlbumStamps.Progress(p, idx, catalog, "spreads-6", cat) == (1, 6) && AlbumStamps.Progress(p, idx, catalog, "spread-1", cat) == (1, 1));
            foreach (var id in new[] { "ryos-notebook", "rivals", "lecture", "foil-case" }) p.Stamps[AlbumSpreads.StampId(id)] = new StampRecord { Id = AlbumSpreads.StampId(id), Date = "2026-11-30" };
            p.Stamps[AlbumSpreads.StampId("first-pages")] = new StampRecord { Id = "spread:first-pages", Date = "2026-11-30" };
            var five = AlbumStamps.Check(p, idx, catalog, today, null, cat, Ctx(p, 2005));
            p.Stamps[AlbumSpreads.StampId("gem-row")] = new StampRecord { Id = "spread:gem-row", Date = "2026-11-30" };
            var six = AlbumStamps.Check(p, idx, catalog, today, null, cat, Ctx(p, 2005));
            Check($"spreads-6 waits at five counted spreads (First Pages recorded too: FinishedCount 5) and records at the sixth ({string.Join(", ", six)})",
                five.Count == 0 && six.SequenceEqual(new[] { "spreads-6" }) && AlbumSpreads.FinishedCount(p, cat) == 6);
        }
        {
            // Hollis's Lecture pays Library Buckram: one card from each span, opened by the novice scene.
            var p = Fresh(0x5905);
            p.Seen.Add("novice");
            p.Seen.Add(Story.AlbumGiftScene);
            var spans = new[] { (2002, 2004), (2005, 2007), (2008, 2010), (2011, 2013), (2014, 2016), (2017, 2019), (2020, 2022), (2023, 2026) };
            foreach (var (a, b) in spans)
                Put(p, cards.All.Where(c => c.Alias == 0 && FirstYearOf(c.Code) >= a && FirstYearOf(c.Code) <= b).Select(c => c.Code).OrderBy(c => c).First(), Rarity.Common);
            var before = AlbumCovers.Owns(p, covers, "library-buckram");
            var idx = Index(p, 2026);
            var done = AlbumSpreads.Check(p, cat, idx, Ctx(p, 2026), today);
            var events = story.AlbumOpenEvents(p, covers);
            Check($"Library Buckram is owned once Hollis's Lecture is finished ({string.Join(", ", done)}; owned before: {before}), and the next open plays its cover scene and the first-spread scene ({string.Join(", ", story.Pending(p, events).Select(sc => sc.Id))})",
                !before && done.Contains("lecture") && AlbumCovers.Owns(p, covers, "library-buckram") && AlbumCovers.WearCover(p, covers, "library-buckram") == null
                && story.Pending(p, events).Select(sc => sc.Id).SequenceEqual(new[] { "album-cover-library-buckram", "first-spread-lecture" }));
        }
        {
            // Only one first-spread scene ever plays.
            var p = Fresh(0x5906);
            p.Seen.Add(Story.AlbumGiftScene);
            foreach (var c in box) Put(p, c, Rarity.UltraRare);
            foreach (var id in cat.Get("rivals")!.Slots.Select(x => x.Rules[0].Arg)) { Put(p, unlocks.SignatureOf(id), Rarity.Common); p.Wins[id] = 1; }
            var idx = Index(p, 2005);
            var both = AlbumSpreads.Check(p, cat, idx, Ctx(p, 2005), today);
            var e1 = story.AlbumOpenEvents(p, covers).Where(e => e.StartsWith(Story.FirstSpreadPrefix)).ToList();
            var s1 = story.Pending(p, story.AlbumOpenEvents(p, covers)).Where(sc => sc.Trigger.StartsWith(Story.FirstSpreadPrefix)).ToList();
            foreach (var sc in s1) Story.MarkSeen(p, sc);
            foreach (var c in cat.Get("ryos-notebook")!.Slots.Select(x => x.Rules.First(r => r.Kind == SpreadRuleKind.Set).Arg))
                Put(p, catalog.Find(c)!.Pool[Rarity.Common].OrderBy(x => x).First(x => !p.Collection.Owns(x)), Rarity.Common);
            var third = AlbumSpreads.Check(p, cat, Index(p, 2005), Ctx(p, 2005), today.AddDays(1));
            var s2 = story.Pending(p, story.AlbumOpenEvents(p, covers)).Where(sc => sc.Trigger.StartsWith(Story.FirstSpreadPrefix)).ToList();
            Check($"two counted spreads finished at one check ({string.Join(", ", both)}) raise one firstspread event ({string.Join(", ", e1)}) and one scene ({string.Join(", ", s1.Select(x => x.Id))}); "
                  + $"a third later ({string.Join(", ", third)}) plays none ({s2.Count})",
                both.SequenceEqual(new[] { "first-box", "rivals" }) && e1.SequenceEqual(new[] { "firstspread:first-box" }) && s1.Count == 1 && s1[0].Id == "first-spread-first-box"
                && third.SequenceEqual(new[] { "ryos-notebook" }) && s2.Count == 0);
            // album-gift neither seen nor due (its gate fails), with a first spread recorded: the open raises only "album".
            var gated = Story.Parse("scene: album-gift\nwhen: album\nafter: never-seen\nold-gus: Here.\n\nscene: first-spread-rivals\nwhen: firstspread:rivals\nvera: Every signature.\n");
            var noGift = Fresh(0x5907);
            noGift.Seen.Add(AlbumSpreads.FirstSeenPrefix + "rivals");
            var gatedEvents = gated.AlbumOpenEvents(noGift, covers);
            noGift.Seen.Add(Story.AlbumGiftScene);
            var afterGift = gated.AlbumOpenEvents(noGift, covers);
            Check($"the firstspread event waits for album-gift: neither seen nor due, the open raises only ({string.Join(", ", gatedEvents)}); once it's seen, firstspread:rivals ({string.Join(", ", afterGift)})",
                gatedEvents.SequenceEqual(new[] { Story.AlbumEvent }) && afterGift.Contains("firstspread:rivals"));
            Check($"every counted spread has its first-spread scene, First Pages none, and each trigger is an Album trigger; firstspread:first-pages and :nope are not",
                cat.All.Where(s => s.Counts).All(s => story.Scenes.Count(sc => sc.Trigger == Story.FirstSpreadEvent(s.Id)) == 1)
                && !story.Scenes.Any(sc => sc.Trigger == "firstspread:first-pages")
                && story.Scenes.Where(sc => sc.Trigger.StartsWith(Story.FirstSpreadPrefix)).All(sc => Story.IsAlbumTrigger(sc.Trigger, covers, cat))
                && !Story.IsAlbumTrigger("firstspread:first-pages", covers, cat) && !Story.IsAlbumTrigger("firstspread:nope", covers, cat)
                && !Story.IsAlbumTrigger("firstspread:lecture", covers));
        }
        Directory.Delete(tmp, true);
    }

    /// <summary>
    /// Section 16 (JAK-45; docs/dev/ROAD-PAGE-SPEC-2026-11-30.md Part E): the Road page. The spread in spreads.txt; when it opens
    /// (the road-invite scene, or any Road keepsake given; then it stays open); 11 sealed pockets carrying no card data; a keepsake
    /// fills its rank's pocket only (an ordinary copy of the card fills nothing; two ranks paying one card fill two); the pockets,
    /// reveal keys and stamp survive a save and reload, and a save with no Road data re-saves byte-identical; ToReveal and
    /// MarkRevealed; all 11 record the stamp once without counting for spread-1 or a first-spread scene; Gone; New Game+; timing.
    /// Card codes are the first cards in the card data (never a list of the Road's rewards). Nothing here moves DP.
    /// </summary>
    private static void RoadPage(Action<string, bool> Check, ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        CardUnlocks unlocks, Func<uint, Profile> Fresh, Func<Profile, int, AlbumIndex> Index)
    {
        Console.WriteLine("\nThe Road page (JAK-45, AlbumRoad, spreads.txt the-road):");
        var today = new DateTime(2026, 11, 30);
        (int, int, int) LedgerOf(Profile p) => (p.Dp, p.DpSpent.Values.Sum(), p.DpEarned.Values.Sum());
        // RoadOpen false: the page opens from the profile alone (rule 2), as the app's own context would say anyway.
        SpreadContext Ctx(Profile p) => new SpreadContext { Level = p.Level, ShopYear = 2026, LibraryOpen = p.LibraryOpen, ScenesSeen = p.Seen, SignatureOf = unlocks.SignatureOf, Cards = cards };
        var cat = SpreadCatalog.Load(Path.Combine(root, "campaign", SpreadCatalog.FileName));
        var road = cat.Get(AlbumRoad.SpreadId);
        if (road == null) { Check("spreads.txt has the-road", false); return; }
        var codes = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any()).Select(c => c.Code).OrderBy(c => c).Take(Keepsakes.RoadRanks).ToList();
        CardCopy? Give(Profile p, int rank, uint? code = null) => unlocks.GiveKeepsake(p, code ?? codes[rank], Rarity.Common, 0, AlbumRoad.KeepsakeId(rank));
        SpreadPage Page(Profile p) => AlbumSpreads.Match(p, road, Index(p, 2026), Ctx(p));
        string Pockets(SpreadPage page) => string.Join(" ", page.Pockets.Select(x => x.Copy != null ? x.Copy.Id.ToString() : x.Gone ? "g" : x.Sealed ? "#" : "-"));
        bool SealedOnly(SpreadPocket x) => x.Sealed && !x.Gone && x.Copy == null && x.NamedCode == 0 && x.Text == AlbumRoad.SealedWords(x.RoadRank);
        var tmp = Path.Combine(Path.GetTempPath(), $"ygo-album-jak45-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);

        // ---- 16.1 The file ---------------------------------------------------------------------------------------------
        var ranks = road.Slots.Select(x => x.Rules.Count == 1 && x.Rules[0].Kind == SpreadRuleKind.Road ? x.Rules[0].Arg : "?").ToList();
        Check($"the-road: The Road, curated by kit, opens: road, count: no, LINES 4.2's note and done, 11 slots road:0..road:10 in rank order ({string.Join(" ", ranks)}); "
              + $"11 spreads, no problems, the four that don't count are {string.Join(", ", cat.All.Where(s => !s.Counts).Select(s => s.Id))}",
            cat.Problems.Count == 0 && cat.All.Count == 11 && cat.All[^1] == road && road.Title == "The Road" && road.Curator == "kit" && road.Opens.SequenceEqual(new[] { "road" }) && !road.Counts
            && road.Note == "Eleven pockets, one per rank. Whatever the road pays, it pays once. No peeking."
            && road.Done == "Eleven for eleven. I've driven that road more times than I can count. Never filled the page." && road.PaysCover == ""
            && ranks.SequenceEqual(Enumerable.Range(0, 11).Select(i => i.ToString())) && cat.All.Where(s => !s.Counts).Select(s => s.Id).SequenceEqual(new[] { "first-pages", "office-hours", "the-shoebox", AlbumRoad.SpreadId }));
        Check($"the words: \"{AlbumRoad.SealedWords(4)}\", \"{AlbumRoad.LipWords(4)}\", \"{AlbumRoad.GoneWords(4, null)}\", \"{AlbumRoad.GoneWords(4, "X")}\"; ids road:0..road:10 valid keepsake ids, reveal keys album-road:<n>",
            AlbumRoad.SealedWords(4) == "Road Rank 4 · ?????" && AlbumRoad.LipWords(10) == "Road Rank 10" && AlbumRoad.GoneWords(4, null) == "Road Rank 4 · Gone"
            && AlbumRoad.GoneWords(4, "X") == "X · Gone" && Enumerable.Range(0, 11).All(r => Keepsakes.ValidId(AlbumRoad.KeepsakeId(r))) && AlbumRoad.RevealKey(7) == "album-road:7");

        // ---- 16.2 Opening ---------------------------------------------------------------------------------------------
        {
            var fresh = Fresh(0x4501);
            var post = Fresh(0x4502);
            post.LibraryOpen = true; // post-Gauntlet: the Library is open, the Road's invite not seen
            foreach (var id in new[] { "vera", "hollis", "old-gus" }) post.Wins[id] = 3;
            bool shutFresh = !AlbumRoad.IsOpen(fresh) && !AlbumSpreads.IsOpen(fresh, road, Ctx(fresh)) && AlbumSpreads.MarkOpen(fresh, cat, Ctx(fresh)).All(id => id != AlbumRoad.SpreadId);
            bool shutPost = !AlbumRoad.IsOpen(post) && !AlbumSpreads.IsOpen(post, road, Ctx(post)) && AlbumSpreads.MarkOpen(post, cat, Ctx(post)).All(id => id != AlbumRoad.SpreadId)
                            && !post.Seen.Contains(AlbumSpreads.SeenKey(AlbumRoad.SpreadId));
            var invited = Fresh(0x4503);
            invited.Seen.Add(AlbumRoad.InviteScene);
            bool openInvite = AlbumRoad.IsOpen(invited) && AlbumSpreads.IsOpen(invited, road, Ctx(invited));
            var given = Fresh(0x4504);
            Give(given, 6);
            bool openGiven = AlbumRoad.IsOpen(given) && AlbumSpreads.IsOpen(given, road, Ctx(given)) && !given.Seen.Contains(AlbumRoad.InviteScene);
            var byCtx = Fresh(0x450E);
            var roadCtx = Ctx(byCtx);
            roadCtx.RoadOpen = true;
            bool openCtx = AlbumSpreads.IsOpen(byCtx, road, roadCtx) && !AlbumRoad.IsOpen(byCtx) && !AlbumSpreads.IsOpen(byCtx, road, Ctx(byCtx));
            Check($"ctx.RoadOpen alone (no invite key, no keepsake) opens the page ({openCtx})", openCtx);
            var opened = AlbumSpreads.MarkOpen(invited, cat, Ctx(invited));
            invited.Seen.Remove(AlbumRoad.InviteScene);
            bool stays = !AlbumRoad.IsOpen(invited) && AlbumSpreads.IsOpen(invited, road, Ctx(invited)) && invited.Seen.Contains(AlbumSpreads.SeenKey(AlbumRoad.SpreadId));
            Check($"the Road page is shut on a fresh save ({shutFresh}) and on a post-Gauntlet save without the invite ({shutPost}); open with road-invite seen ({openInvite}); "
                  + $"open with one Road keepsake and no invite ({openGiven}); stays open after the invite key is removed, by its own seen key ({string.Join(", ", opened)}: {stays})",
                shutFresh && shutPost && openInvite && openGiven && opened.Contains(AlbumRoad.SpreadId) && stays);
        }

        // ---- 16.3 Sealed, and one rank filled ---------------------------------------------------------------------------
        var p = Fresh(0x4505);
        p.Seen.Add(AlbumRoad.InviteScene);
        var l0 = LedgerOf(p);
        var sealedPage = Page(p);
        Console.WriteLine($"    sealed: {string.Join(" | ", sealedPage.Pockets.Select(x => $"{x.RoadRank} \"{x.Text}\"{(x.Sealed ? " sealed" : "")}{(x.NamedCode != 0 ? " names " + x.NamedCode : "")}"))}");
        Check($"11 sealed pockets: each Sealed, RoadRank 0..10 in order, NamedCode 0, no copy, the words exactly SealedWords(rank) ({sealedPage.Filled} filled)",
            sealedPage.Pockets.Count == 11 && sealedPage.Pockets.All(SealedOnly) && sealedPage.Pockets.Select(x => x.RoadRank).SequenceEqual(Enumerable.Range(0, 11))
            && sealedPage.Filled == 0 && !sealedPage.Complete && AlbumRoad.Filled(p) == 0 && AlbumRoad.ToReveal(p).Count == 0);
        var four = Give(p, 4)!;
        var page4 = Page(p);
        var plain = Fresh(0x4506);
        plain.Seen.Add(AlbumRoad.InviteScene);
        var ordinary = plain.Collection.NewCopy(codes[4], Rarity.Common, CopySource.Pack);
        plain.Collection.Insert(ordinary);
        var plainPage = Page(plain);
        // The same card's ordinary copy beside the keepsake: pocket 4 still shows the keepsake.
        var extra = p.Collection.NewCopy(codes[4], Rarity.SecretRare, CopySource.Pack);
        extra.Grade = 10;
        p.Collection.Insert(extra);
        var page4b = Page(p);
        p.Collection.Remove(extra);
        Console.WriteLine($"    road:4 given: {Pockets(page4)}; an ordinary copy alone: {Pockets(plainPage)}; with a better ordinary copy beside it: {Pockets(page4b)}");
        Check($"GiveKeepsake(..., \"road:4\") fills pocket 4 and only pocket 4 (copy #{four.Id}, \"{page4.Pockets[4].Text}\", names {page4.Pockets[4].NamedCode}); an ordinary copy of the same card fills nothing, "
              + "alone or beside the keepsake (pocket 4 keeps the keepsake copy)",
            four.Keepsake == "road:4" && page4.Pockets[4].Copy == four && !page4.Pockets[4].Sealed && !page4.Pockets[4].Gone && page4.Pockets[4].Text == AlbumRoad.LipWords(4)
            && page4.Pockets[4].NamedCode == codes[4] && page4.Pockets[4].RoadRank == 4 && page4.Filled == 1 && page4.Pockets.Where(x => x.Slot != 4).All(SealedOnly)
            && plainPage.Filled == 0 && plainPage.Pockets.All(SealedOnly) && page4b.Pockets[4].Copy == four && page4b.Filled == 1 && page4b.Pockets.Where(x => x.Slot != 4).All(SealedOnly)
            && AlbumRoad.Filled(p) == 1 && AlbumRoad.CopyOf(p, 4) == four && AlbumRoad.Earned(p, 4) && !AlbumRoad.Earned(p, 3));

        // ---- 16.4 ToReveal and MarkRevealed ---------------------------------------------------------------------------
        var two = Give(p, 2)!;
        var toReveal = AlbumRoad.ToReveal(p).ToList();
        bool first2 = AlbumRoad.MarkRevealed(p, 2), again2 = AlbumRoad.MarkRevealed(p, 2), sealed5 = AlbumRoad.MarkRevealed(p, 5), bad = AlbumRoad.MarkRevealed(p, 11) || AlbumRoad.MarkRevealed(p, -1);
        var left = AlbumRoad.ToReveal(p).ToList();
        Check($"ToReveal lists the filled ranks not yet revealed, ascending ({string.Join(",", toReveal)}); MarkRevealed once per rank ({first2}, then {again2}), nothing for a sealed rank ({sealed5}) "
              + $"or a rank out of range; then {string.Join(",", left)}",
            toReveal.SequenceEqual(new[] { 2, 4 }) && first2 && !again2 && !sealed5 && !bad && left.SequenceEqual(new[] { 4 }) && p.Seen.Contains("album-road:2") && !p.Seen.Contains("album-road:5"));

        // ---- 16.5 Save, load from the file, match again -----------------------------------------------------------------
        {
            AlbumSpreads.Check(p, cat, Index(p, 2026), Ctx(p), today);
            var before = Page(p);
            var path = Path.Combine(tmp, "road.txt");
            p.Save(path, backup: false);
            var back = Profile.Load(path)!;
            back.Collection.CommonestOf = p.Collection.CommonestOf;
            var after = Page(back);
            back.Save(path + "2", backup: false);
            var lines = File.ReadAllLines(path).Where(l => l.Contains("road")).ToList();
            Console.WriteLine($"    save lines: {string.Join(" | ", lines)}");
            Check($"save, load from the file, match again: the same pockets with the same copy ids ({Pockets(before)} / {Pockets(after)}), the reveal key, the open key and the "
                  + "keepsake keys survive (ToReveal still 4 only), and the reloaded save re-saves byte-identical",
                Pockets(after) == Pockets(before) && after.Filled == 2 && after.Pockets[4].Copy?.Keepsake == "road:4" && after.Pockets[2].Copy?.Id == two.Id && after.Pockets[4].Copy?.Id == four.Id
                && after.Pockets.Where(x => x.Slot != 2 && x.Slot != 4).All(SealedOnly) && back.Seen.Contains("album-road:2") && AlbumRoad.ToReveal(back).SequenceEqual(new[] { 4 })
                && back.Seen.Contains(AlbumSpreads.SeenKey(AlbumRoad.SpreadId)) && AlbumRoad.Earned(back, 2) && AlbumRoad.IsOpen(back)
                && File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(path + "2")));
            // No Road data: an ordinary save loads and re-saves byte-identical; after the spreads check its file still has no road line.
            var old = Fresh(0x4507);
            foreach (var c in codes) { var cc = old.Collection.NewCopy(c, Rarity.Rare, CopySource.Pack); old.Collection.Insert(cc); }
            old.Seen.Add("novice");
            var oldPath = Path.Combine(tmp, "old.txt");
            old.Save(oldPath, backup: false);
            var oldBack = Profile.Load(oldPath)!;
            oldBack.Collection.CommonestOf = old.Collection.CommonestOf;
            oldBack.Save(oldPath + "2", backup: false);
            AlbumSpreads.Check(oldBack, cat, Index(oldBack, 2026), Ctx(oldBack), today);
            var oldPage = Page(oldBack);
            oldBack.Save(oldPath + "3", backup: false);
            Check("a save with no Road data re-saves byte-identical; after the spreads check it stays shut and sealed and its file has no road line",
                File.ReadAllBytes(oldPath).SequenceEqual(File.ReadAllBytes(oldPath + "2")) && !File.ReadAllText(oldPath + "3").Contains("road")
                && !oldBack.Seen.Contains(AlbumSpreads.SeenKey(AlbumRoad.SpreadId)) && oldPage.Pockets.All(SealedOnly) && !AlbumRoad.IsOpen(oldBack));
            // The stamp survives too: all 11 on a scratch save, recorded, saved and loaded.
            var full = Fresh(0x4508);
            for (int r = 0; r < 11; r++) Give(full, r);
            AlbumSpreads.Check(full, cat, Index(full, 2026), Ctx(full), today);
            var fullPath = Path.Combine(tmp, "full.txt");
            full.Save(fullPath, backup: false);
            var fullBack = Profile.Load(fullPath)!;
            fullBack.Collection.CommonestOf = full.Collection.CommonestOf;
            Check($"the Road's stamp survives the reload ({fullBack.Stamps.GetValueOrDefault(AlbumSpreads.StampId(AlbumRoad.SpreadId))?.Date}) and the page is still complete",
                fullBack.Stamps.TryGetValue(AlbumSpreads.StampId(AlbumRoad.SpreadId), out var fr) && fr.Date == "2026-11-30" && Page(fullBack).Complete && Pockets(Page(fullBack)) == Pockets(Page(full)));
        }
        Check("filling, revealing, checking and saving moved no DP and wrote no ledger line", LedgerOf(p) == l0);

        // ---- 16.6 All 11 -----------------------------------------------------------------------------------------------
        {
            var all = Fresh(0x4509);
            all.Seen.Add(Story.AlbumGiftScene);
            var l1 = LedgerOf(all);
            int countedBefore = AlbumSpreads.FinishedCount(all, cat);
            for (int r = 0; r < 10; r++) Give(all, r);
            var ten = AlbumSpreads.Check(all, cat, Index(all, 2026), Ctx(all), today);
            Give(all, 10);
            var idx = Index(all, 2026);
            var stamps = AlbumStamps.Check(all, idx, catalog, today, null, cat, Ctx(all), out var finished);
            var again = AlbumSpreads.Check(all, cat, Index(all, 2026), Ctx(all), today.AddDays(1));
            var pg = Page(all);
            Console.WriteLine($"    all 11: {Pockets(pg)}; finished {string.Join(", ", finished)}; stamps {string.Join(", ", stamps.DefaultIfEmpty("none"))}");
            Check($"all 11 given: Complete, spread:the-road recorded once ({all.Stamps.GetValueOrDefault("spread:the-road")?.Date}, not at 10 of 11, not again a day later), "
                  + $"FinishedCount unchanged ({countedBefore} -> {AlbumSpreads.FinishedCount(all, cat)}), no spread-1, no firstspread: key, no DP",
                ten.Count == 0 && pg.Complete && pg.Filled == 11 && finished.SequenceEqual(new[] { AlbumRoad.SpreadId }) && again.Count == 0
                && all.Stamps.TryGetValue(AlbumSpreads.StampId(AlbumRoad.SpreadId), out var rec) && rec.Date == "2026-11-30" && !rec.Landed
                && AlbumSpreads.FinishedCount(all, cat) == countedBefore && !stamps.Contains("spread-1") && !stamps.Contains("spreads-6") && !all.Stamps.ContainsKey("spread-1")
                && AlbumSpreads.FirstFinished(all) == null && !all.Seen.Any(k => k.StartsWith(AlbumSpreads.FirstSeenPrefix, StringComparison.Ordinal)) && LedgerOf(all) == l1
                && AlbumRoad.Filled(all) == 11 && AlbumRoad.ToReveal(all).Count == 11);
            // New Game+ (the profile's own reset) keeps the pockets and the keys.
            AlbumRoad.MarkRevealed(all, 0);
            var beforeNg = Pockets(Page(all));
            all.NewGamePlus();
            Check($"New Game+ keeps the pockets ({Pockets(Page(all))}), the reveal key, the keepsake keys, the open key and the stamp",
                Pockets(Page(all)) == beforeNg && Page(all).Complete && all.Seen.Contains(AlbumRoad.RevealKey(0)) && AlbumRoad.ToReveal(all).Count == 10
                && Enumerable.Range(0, 11).All(r => all.Seen.Contains(Keepsakes.SeenKey(AlbumRoad.KeepsakeId(r)))) && AlbumRoad.IsOpen(all)
                && all.Seen.Contains(AlbumSpreads.SeenKey(AlbumRoad.SpreadId)) && all.Stamps.ContainsKey(AlbumSpreads.StampId(AlbumRoad.SpreadId)));
        }

        // ---- 16.7 Gone, and one card at two ranks ------------------------------------------------------------------------
        {
            var g = Fresh(0x450A);
            var three = Give(g, 3)!;
            var idx = Index(g, 2026);
            var ctx = Ctx(g);
            var withCopy = AlbumSpreads.Match(g, road, idx, ctx);
            g.Collection.Remove(three);
            var gone = AlbumSpreads.Match(g, road, idx, ctx);
            var regive = Give(g, 3);
            var x = gone.Pockets[3];
            Console.WriteLine($"    Gone: pocket 3 \"{x.Text}\" (sealed {x.Sealed}, gone {x.Gone}, names {x.NamedCode}); re-given: {(regive == null ? "refused" : "#" + regive.Id)}");
            // The keepsake key alone (no copy ever held, an edited save): Gone too, with the same context (the page isn't stale).
            var keyOnly = Fresh(0x450B);
            var kctx = Ctx(keyOnly);
            var kidx = Index(keyOnly, 2026);
            var kBefore = AlbumSpreads.Match(keyOnly, road, kidx, kctx);
            keyOnly.Seen.Add(Keepsakes.SeenKey("road:8"));
            var kAfter = AlbumSpreads.Match(keyOnly, road, kidx, kctx);
            Check($"Gone: the copy removed by hand with its keepsake:road:3 key kept gives Gone, not Sealed (\"{x.Text}\", no card data), and can't be re-given; "
                  + "a keepsake key with no copy (an edited save) is Gone too, on the same context",
                withCopy.Pockets[3].Copy == three && x.Gone && !x.Sealed && x.Copy == null && x.NamedCode == 0 && x.Text == "Road Rank 3 · Gone" && x.RoadRank == 3
                && gone.Filled == 0 && gone.Pockets.Where(y => y.Slot != 3).All(SealedOnly) && regive == null && AlbumRoad.Earned(g, 3) && AlbumRoad.CopyOf(g, 3) == null
                && AlbumRoad.Filled(g) == 0 && AlbumRoad.ToReveal(g).Count == 0 && !AlbumRoad.MarkRevealed(g, 3)
                && SealedOnly(kBefore.Pockets[8]) && kAfter.Pockets[8].Gone && !kAfter.Pockets[8].Sealed && kAfter.Pockets[8].NamedCode == 0);
            var twin = Fresh(0x450C);
            var five = Give(twin, 5, codes[0])!;
            var six = Give(twin, 6, codes[0])!;
            var tp = Page(twin);
            Check($"the same card code at two ranks fills both pockets with their own copies (#{tp.Pockets[5].Copy?.Id}, #{tp.Pockets[6].Copy?.Id})",
                tp.Filled == 2 && tp.Pockets[5].Copy == five && tp.Pockets[6].Copy == six && five.Code == six.Code && five.Id != six.Id);
        }

        // ---- 16.8 Timing ------------------------------------------------------------------------------------------------
        {
            var big = Fresh(0x450D);
            big.LibraryOpen = true;
            var rng = new Random(45);
            var pool = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any()).Select(c => c.Code).ToList();
            while (big.Collection.Total < 20000 - 11)
            {
                var c = big.Collection.NewCopy(pool[rng.Next(pool.Count)], Rarity.Common, CopySource.Shop);
                c.Grade = rng.Next(5, 11);
                if (rng.Next(10) == 0) c.Slab = c.Grade;
                big.Collection.Insert(c);
            }
            // The Road shut on 20,000 copies: MarkOpen (every cheap stamp check) and IsOpen read Seen keys only, never the collection.
            double Median(Action a, int n)
            {
                var t = new List<double>();
                var w = new Stopwatch();
                for (int i = 0; i < n; i++) { w.Restart(); a(); t.Add(w.Elapsed.TotalMilliseconds * 1000); }
                t.Sort();
                return t[t.Count / 2];
            }
            var shutCtx = Ctx(big);
            AlbumSpreads.MarkOpen(big, cat, shutCtx);
            bool shutOpen = false;
            for (int w = 0; w < 50; w++) { AlbumSpreads.MarkOpen(big, cat, shutCtx); shutOpen |= AlbumRoad.IsOpen(big); }
            double markUs = Median(() => AlbumSpreads.MarkOpen(big, cat, shutCtx), 400), openUs = Median(() => AlbumRoad.IsOpen(big), 400);
            Console.WriteLine($"    the Road shut on {big.Collection.Total} copies: MarkOpen median {markUs:F1} us, AlbumRoad.IsOpen median {openUs:F2} us");
            Check($"the Road shut on {big.Collection.Total} copies: MarkOpen (the cheap stamp check's) median {markUs:F1} us and AlbumRoad.IsOpen median {openUs:F2} us, both under 50 us (no walk of the collection)",
                markUs < 50 && openUs < 50 && !shutOpen && !big.Seen.Contains(AlbumSpreads.SeenKey(AlbumRoad.SpreadId)));
            for (int r = 0; r < 11; r++) Give(big, r);
            for (int w = 0; w < 20; w++) { AlbumRoad.Filled(big); AlbumRoad.ToReveal(big); }
            double filledUs = Median(() => AlbumRoad.Filled(big), 100), revealUs = Median(() => AlbumRoad.ToReveal(big), 100);
            Console.WriteLine($"    all 11 given on {big.Collection.Total} copies: Filled median {filledUs / 1000:F3} ms, ToReveal median {revealUs / 1000:F3} ms");
            Check($"all 11 given on {big.Collection.Total} copies: Filled ({AlbumRoad.Filled(big)}) median {filledUs / 1000:F3} ms and ToReveal ({AlbumRoad.ToReveal(big).Count}) median {revealUs / 1000:F3} ms, both under 1.5 ms (one pass, not one scan per rank)",
                filledUs < 1500 && revealUs < 1500 && AlbumRoad.Filled(big) == 11 && AlbumRoad.ToReveal(big).SequenceEqual(Enumerable.Range(0, 11)));
            var idx = Index(big, 2026);
            for (int w = 0; w < 30; w++) AlbumSpreads.Match(big, road, idx, Ctx(big));
            var ts = new List<double>();
            SpreadPage pg = null!;
            var sw = new Stopwatch();
            for (int i = 0; i < 15; i++) { var ctx = Ctx(big); sw.Restart(); pg = AlbumSpreads.Match(big, road, idx, ctx); ts.Add(sw.Elapsed.TotalMilliseconds); }
            ts.Sort();
            var allTimes = new List<double>();
            for (int i = 0; i < 9; i++) { sw.Restart(); foreach (var s in cat.All) AlbumSpreads.Match(big, s, idx, Ctx(big)); allTimes.Add(sw.Elapsed.TotalMilliseconds); }
            allTimes.Sort();
            Check($"timing on {big.Collection.Total} copies: the Road matches in under 5 ms (median {ts[ts.Count / 2]:F2} ms, {pg.Filled} filled) and all {cat.All.Count} spreads in under 20 ms (median {allTimes[allTimes.Count / 2]:F1} ms)",
                ts[ts.Count / 2] < 5 && pg.Complete && allTimes[allTimes.Count / 2] < 20);
        }
        Directory.Delete(tmp, true);
    }

    /// <summary>A hand-made copy (the test's local <c>Put</c>): rarity, true grade, slab, printing, source, DP paid.</summary>
    private delegate CardCopy PutCopy(Profile p, uint code, Rarity rarity, int grade = 8, int slab = 0, string set = "", string printed = "",
        CopySource source = CopySource.Shop, int paid = 40);

    /// <summary>The test's local <c>Index</c>: an AlbumIndex at shop year 9999 with these pinned ids.</summary>
    private delegate AlbumIndex BuildIndex(Profile p, int year = 9999, ShopShelves? shelves = null, ISet<int>? pins = null, Func<uint, int>? needed = null);

    /// <summary>
    /// Section 15a (JAK-43; ALBUM-NEXT-DESIGN 4.2, ALBUM-NEXT-SPEC "JAK-43 build interfaces"): on a hand-built collection every
    /// "#" tag's pockets equal its chip's or filter's exactly (by card and by copy, faces included), or, for a tag with no chip,
    /// the copies its rule names worked out here apart from <see cref="AlbumSearch"/>; AND, rarity OR, card-type OR, "-" on tags
    /// and words, copy tags on one copy, the face being the passing copy; names with tag words still found by name; the parse
    /// of every tag, unknown tags, #missing with and without a code, and the Reading and Hint lines.
    /// </summary>
    private static void SearchTags(Action<string, bool> Check, ICardDataProvider cards, Func<uint, Profile> Fresh, PutCopy Put, BuildIndex Index,
        Func<string, uint> Code, Func<uint, string> Name, uint darkMagician, uint dmg, uint sangan, string lob)
    {
        Console.WriteLine("\nSearch tags (JAK-43):");
        uint Named(string name) => cards.All.FirstOrDefault(c => c.Name == name && c.Alias == 0)?.Code ?? 0;
        var p = Fresh(0x7A65);
        // Dark Magician: an Ultra slab 9 (LOB), a raw Secret at 9 (mint), a gift Common, a Secret slab 10 (gem).
        var a1 = Put(p, darkMagician, Rarity.UltraRare, grade: 9, slab: 9, set: lob);
        var a2 = Put(p, darkMagician, Rarity.SecretRare, grade: 9);
        var a3 = Put(p, darkMagician, Rarity.Common, grade: 7, paid: 0);
        var a4 = Put(p, darkMagician, Rarity.SecretRare, grade: 10, slab: 10);
        var a5 = Put(p, darkMagician, Rarity.Common, grade: 6);
        // Dark Magician Girl: a raw Secret at the desk and a Common slab: a Secret copy and a slab, but no slabbed Secret.
        var b1 = Put(p, dmg, Rarity.SecretRare, grade: 8);
        b1.ReadyAt = 99;
        var b2 = Put(p, dmg, Rarity.Common, grade: 8, slab: 8);
        // Sangan: the 2002 printing (an original text), the 2023 reprint, a Platinum Secret.
        var c1 = Put(p, sangan, Rarity.Common, grade: 8, set: "MRD-069", printed: "2002-06");
        var c2 = Put(p, sangan, Rarity.Common, grade: 8, set: "MRD-EN069", printed: "2023-04");
        var c3 = Put(p, sangan, Rarity.PlatinumSecretRare, grade: 9);
        // Three more worn reprints: past the three a deck plays, so Sell spares lists some.
        for (int i = 0; i < 3; i++) Put(p, sangan, Rarity.Common, grade: 5, set: "MRD-EN069", printed: "2023-04");
        uint giftElf = Named("Gift of The Mystical Elf"), garnet = Named("Gem-Knight Garnet"), rareMetal = Named("Rare Metal Dragon"), relinquished = Named("Relinquished");
        Check($"the filler cards exist (Gift of The Mystical Elf {giftElf}, Gem-Knight Garnet {garnet}, Rare Metal Dragon {rareMetal}, Relinquished {relinquished})",
            giftElf != 0 && garnet != 0 && rareMetal != 0 && relinquished != 0);
        var e1 = Put(p, giftElf, Rarity.Common, grade: 8);
        var e2 = Put(p, garnet, Rarity.Common, grade: 8);
        var e3 = Put(p, rareMetal, Rarity.ShortPrint, grade: 8);
        var e4 = Put(p, relinquished, Rarity.GhostGoldRare, grade: 8);
        // One each of the Extra Deck and Pendulum types, so every card-type tag has a card.
        var extras = new[] { "Junk Warrior", "Number 39: Utopia", "Decode Talker", "Timegazer Magician" }.Select(n => (n, code: Named(n))).ToList();
        Check($"the type fillers exist ({string.Join(", ", extras.Select(x => $"{x.n} {x.code}"))})", extras.All(x => x.code != 0));
        CardCopy last = e4;
        foreach (var x in extras) last = Put(p, x.code, Rarity.SuperRare, grade: 8);
        p.AlbumLastSeen = last.Id;
        // New since the last close: Pot of Greed (Rare: a silver name, so foil), Mirror Force (a keepsake that cost DP), Polymerization (Ghost), the Ultimate Dragon.
        var n1 = Put(p, Code("Pot of Greed"), Rarity.Rare, grade: 8);
        var n2 = Put(p, Code("Mirror Force"), Rarity.UltraRare, grade: 8, paid: 40);
        n2.Keepsake = "gus-album";
        var n3 = Put(p, Code("Polymerization"), Rarity.GhostRare, grade: 8);
        var n4 = Put(p, Code("Blue-Eyes Ultimate Dragon"), Rarity.UltraParallelRare, grade: 8);
        p.Wishlist[dmg] = 3;
        p.Wishlist[sangan] = 1;
        Check("placing the front page and a stand works", AlbumFront.PlaceFront(p, 2, a3) == null && AlbumFront.PlaceStand(p, 0, b2) == null && AlbumFront.PlaceFront(p, 4, e2) == null);
        var pins = new HashSet<int> { a2.Id, c2.Id, e1.Id };
        var ix = Index(p, pins: pins);
        int None(uint _) => 0;
        var spares = p.Collection.Spares(None, pins).ToHashSet();
        List<AlbumEntry> Q(AlbumQuery q) => ix.Pockets(q).ToList();
        AlbumQuery S(string box, bool every = false, AlbumSort sort = AlbumSort.SetNumber) => new AlbumQuery { Search = box, EveryCopy = every, Sort = sort };
        string Key(IEnumerable<AlbumEntry> es) => string.Join(",", es.Select(e => $"{e.Code}:{e.Face.Id}"));
        string Show(IEnumerable<AlbumEntry> es) => string.Join(", ", es.Select(e => $"{Name(e.Code)} #{e.Face.Id}"));
        HashSet<int> Ids(IEnumerable<AlbumEntry> es) => es.Select(e => e.Face.Id).ToHashSet();
        var all = p.Collection.All.ToList();
        Console.WriteLine($"    {all.Count} copies of {p.Collection.Distinct} cards; spares {spares.Count}; pinned {pins.Count}; shown {AlbumFront.ShownIds(p).Count}");

        // 15.1 Each tag against its chip or filter: the same pockets, faces and order, by card (two sorts) and by copy.
        bool Same(string box, Func<AlbumQuery> chip, out string detail)
        {
            bool ok = true;
            detail = "";
            foreach (var every in new[] { false, true })
                foreach (var sort in new[] { AlbumSort.SetNumber, AlbumSort.Value })
                {
                    var q = chip();
                    q.EveryCopy = every;
                    q.Sort = sort;
                    var tag = Q(S(box, every, sort));
                    var want = Q(q);
                    ok &= Key(tag) == Key(want) && want.Count > 0;
                    if (every && sort == AlbumSort.SetNumber) detail = $"{tag.Count} copies";
                }
            var cardsOnly = Q(chip());
            return ok && cardsOnly.Count < p.Collection.Distinct;
        }
        var chips = new (string tag, Func<AlbumQuery> chip)[]
        {
            ("#slab", () => new AlbumQuery { SlabsOnly = true }),
            ("#spare", () => new AlbumQuery { SparesOnly = true }),
            ("#picked", () => new AlbumQuery { PickedOnly = true }),
            ("#desk", () => new AlbumQuery { AtDeskOnly = true }),
            ("#original", () => new AlbumQuery { OriginalOnly = true }),
            ("#new", () => new AlbumQuery { NewOnly = true }),
            ("#wish", () => new AlbumQuery { WantedOnly = true }),
        };
        foreach (var (tag, chip) in chips)
            Check($"{tag} == its chip, by card and by copy, set-number and value sorts ({(Same(tag, chip, out var d) ? d : "differs")})", Same(tag, chip, out _));
        // Rarity words: the Rarity filter with every rarity whose name has the word. The sets are spelled out here for five.
        var spelled = new Dictionary<string, Rarity[]>
        {
            ["secret"] = new[] { Rarity.SecretRare, Rarity.PrismaticSecretRare, Rarity.GoldSecretRare, Rarity.ExtraSecretRare, Rarity.PlatinumSecretRare, Rarity.QuarterCenturySecretRare },
            ["gold"] = new[] { Rarity.GoldRare, Rarity.PremiumGoldRare, Rarity.GoldSecretRare, Rarity.GhostGoldRare },
            ["ghost"] = new[] { Rarity.GhostRare, Rarity.GhostGoldRare },
            ["ultra"] = new[] { Rarity.UltraRare, Rarity.UltraParallelRare },
            ["parallel"] = new[] { Rarity.NormalParallelRare, Rarity.RareParallelRare, Rarity.SuperParallelRare, Rarity.UltraParallelRare },
            ["common"] = new[] { Rarity.Common },
        };
        Check($"rarity words name the rarities by hand: {string.Join("; ", spelled.Select(s => $"#{s.Key} = {string.Join(", ", AlbumSearch.RaritiesFor(s.Key).Select(Rarities.Name))}"))}",
            spelled.All(s => AlbumSearch.RaritiesFor(s.Key).ToHashSet().SetEquals(s.Value)) && AlbumSearch.RaritiesFor("normal").Count == 0 && AlbumSearch.RaritiesFor("shiny").Count == 0);
        Check($"every rarity word is a word of some rarity's name and every rarity has one ({AlbumSearch.RarityTags.Count} words: {string.Join(" ", AlbumSearch.RarityTags.Select(w => "#" + w))})",
            AlbumSearch.RarityTags.All(w => AlbumSearch.RaritiesFor(w).All(r => Rarities.Name(r).ToLowerInvariant().Replace("'s", "").Split(' ', '/').Contains(w)))
            && Enum.GetValues<Rarity>().All(r => AlbumSearch.RarityTags.Any(w => AlbumSearch.RaritiesFor(w).Contains(r))));
        var rarityFails = new List<string>();
        int rarityRun = 0;
        foreach (var w in AlbumSearch.RarityTags)
        {
            var set = spelled.TryGetValue(w, out var hand) ? hand.ToHashSet() : AlbumSearch.RaritiesFor(w).ToHashSet();
            if (!all.Any(c => set.Contains(c.Rarity))) continue;
            rarityRun++;
            foreach (var every in new[] { false, true })
                if (Key(Q(S("#" + w, every))) != Key(Q(new AlbumQuery { Rarities = set, EveryCopy = every }))) rarityFails.Add(w);
        }
        Check($"each rarity tag the collection holds ({rarityRun}) == the Rarity filter with its rarities, by card and by copy{(rarityFails.Count > 0 ? ": differ " + string.Join(", ", rarityFails.Distinct()) : "")}",
            rarityFails.Count == 0 && rarityRun >= 8);
        var typeFails = new List<string>();
        foreach (var t in AlbumSearch.TypeTags)
            foreach (var every in new[] { false, true })
                if (Key(Q(S("#" + t, every))) != Key(Q(new AlbumQuery { CardType = t, EveryCopy = every }))) typeFails.Add(t);
        var typeCounts = AlbumSearch.TypeTags.Select(t => $"#{t} {Q(S("#" + t)).Count}");
        Check($"each card-type tag == the Card type filter's word, by card and by copy ({string.Join(", ", typeCounts)}){(typeFails.Count > 0 ? ": differ " + string.Join(", ", typeFails.Distinct()) : "")}",
            typeFails.Count == 0 && AlbumSearch.TypeTags.All(t => Q(S("#" + t)).Count > 0));
        // Tags with no chip: the copies their rule names, worked out here.
        var shownIds = new HashSet<int> { a3.Id, b2.Id, e2.Id };
        var rules = new (string tag, Func<CardCopy, bool> rule)[]
        {
            ("#raw", c => c.Slab == 0),
            ("#gem", c => c.Slab == 10),
            ("#mint", c => c.Shown >= 9),
            ("#foil", c => !Rarities.FinishOf(c.Rarity).IsPlain),
            ("#gift", c => c.Paid <= 0 || c.Keepsake.Length > 0),
            ("#front", c => shownIds.Contains(c.Id)),
        };
        foreach (var (tag, rule) in rules)
        {
            var want = all.Where(rule).Select(c => c.Id).ToHashSet();
            var got = Q(S(tag, true));
            var byCard = Q(S(tag));
            Check($"{tag}: the copies its rule names ({Show(got)}), and by card one pocket per card with one, its face one of them",
                Ids(got).SetEquals(want) && got.Count == want.Count && want.Count > 0 && want.Count < all.Count
                && byCard.Select(e => e.Code).ToHashSet().SetEquals(all.Where(rule).Select(c => c.Code)) && byCard.All(e => want.Contains(e.Face.Id)));
        }
        Check($"#gem never shows a raw 10 (a raw Grade 10 copy is #raw, not #gem); #mint holds the raw 9s and 10s ({Show(Q(S("#mint", true)))})",
            !Ids(Q(S("#gem", true))).Contains(a2.Id) && Ids(Q(S("#mint", true))).Contains(a2.Id) && Ids(Q(S("#gem", true))).SetEquals(new[] { a4.Id }));
        Check("#gift is the Sell desk's gift refusal: a Paid-0 copy and a keepsake that cost DP; the desk refuses each of them",
            Ids(Q(S("#gift", true))).SetEquals(new[] { a3.Id, n2.Id }) && SellDesk.Blocked(p, a3, None) != null && SellDesk.Blocked(p, n2, None) != null);
        AlbumFront.TakeOffFront(p, 4);
        Check("#front is read when asked (a copy taken off leaves it with no rebuild)", Ids(Q(S("#front", true))).SetEquals(new[] { a3.Id, b2.Id }));
        AlbumFront.PlaceFront(p, 4, e2);

        // 15.2 How they combine.
        var secretSlab = Q(S("#secret #slab"));
        Check($"copy tags hold on one copy: #secret #slab is Dark Magician only, its face the Secret slab #{a4.Id} ({Show(secretSlab)}); Dark Magician Girl (a raw Secret, a Common slab) is out",
            secretSlab.Count == 1 && secretSlab[0].Code == darkMagician && secretSlab[0].Face == a4 && Q(S("#secret")).Any(e => e.Code == dmg) && Q(S("#slab")).Any(e => e.Code == dmg));
        Check("copy tags and chips hold on one copy too: #secret with the Slabs chip == #secret #slab",
            Key(Q(new AlbumQuery { Search = "#secret", SlabsOnly = true })) == Key(secretSlab) && Key(Q(new AlbumQuery { Search = "#secret", SlabsOnly = true, EveryCopy = true })) == $"{darkMagician}:{a4.Id}");
        var rawSecret = Q(S("#secret -#slab", true));
        var rawSecretCards = Q(S("#secret -#slab"));
        Check($"a negative copy tag removes copies: #secret -#slab is the raw Secrets ({Show(rawSecret)}); by card Dark Magician's face is its raw Secret #{a2.Id}",
            Ids(rawSecret).SetEquals(new[] { a2.Id, b1.Id, c3.Id }) && rawSecretCards.First(e => e.Code == darkMagician).Face == a2);
        Check($"per-card face is the passing copy: #gift shows Dark Magician by its gift Common #{a3.Id} (sorted by value, too), not its best copy",
            Q(S("#gift")).First(e => e.Code == darkMagician).Face == a3 && Q(S("#gift", sort: AlbumSort.Value)).First(e => e.Code == darkMagician).Face == a3
            && Q(new AlbumQuery()).First(e => e.Code == darkMagician).Face != a3);
        var notSlab = Q(S("-#slab"));
        Check($"-#slab by card keeps a card with any raw copy, its face raw (Dark Magician Girl's #{b1.Id}); by copy it is #raw exactly",
            notSlab.First(e => e.Code == dmg).Face == b1 && Key(Q(S("-#slab", true))) == Key(Q(S("#raw", true))) && notSlab.All(e => !e.Face.IsSlab));
        var ultraGhost = Q(S("#ultra #ghost", true));
        Check($"rarity tags OR each other: #ultra #ghost == the Rarity filter with Ultra, Ultra Parallel, Ghost, Ghost/Gold ({Show(ultraGhost)})",
            Key(ultraGhost) == Key(Q(new AlbumQuery { Rarities = new HashSet<Rarity> { Rarity.UltraRare, Rarity.UltraParallelRare, Rarity.GhostRare, Rarity.GhostGoldRare }, EveryCopy = true }))
            && ultraGhost.Count >= 4);
        Check("rarity OR, then AND with a copy tag: #ultra #ghost #new is the new Ultras and Ghosts only",
            Ids(Q(S("#ultra #ghost #new", true))).SetEquals(new[] { n2.Id, n3.Id, n4.Id }));
        var spellTrap = Q(S("#spell #trap"));
        Check($"card-type tags OR each other: #spell #trap == spell cards + trap cards ({Show(spellTrap)})",
            spellTrap.Select(e => e.Code).ToHashSet().SetEquals(Q(new AlbumQuery { CardType = "spell" }).Concat(Q(new AlbumQuery { CardType = "trap" })).Select(e => e.Code)) && spellTrap.Count >= 3);
        Check("a type tag ANDs a rarity tag: #trap #common is Gift of The Mystical Elf; #trap #ultra Mirror Force",
            Q(S("#trap #common")).Select(e => e.Code).SequenceEqual(new[] { giftElf }) && Q(S("#trap #ultra")).Select(e => e.Code).SequenceEqual(new[] { n2.Code }));
        Check("a tag ANDs the name: #secret girl is Dark Magician Girl; #slab magician both Magicians; #wish -#secret is Sangan and Dark Magician Girl (its Common slab)",
            Q(S("#secret girl")).Select(e => e.Code).SequenceEqual(new[] { dmg }) && Q(S("#slab magician")).Select(e => e.Code).ToHashSet().SetEquals(new[] { darkMagician, dmg })
            && Q(S("#wish -#secret")).Select(e => e.Code).ToHashSet().SetEquals(new[] { dmg, sangan }) && Q(S("#wish -#secret")).First(e => e.Code == dmg).Face == b2);
        Check("a tag ANDs the filters: #secret with the set filter MRD is Sangan's Platinum Secret; with card type spell, nothing",
            Key(Q(new AlbumQuery { Search = "#secret", SetPrefix = "MRD", EveryCopy = true })) == $"{sangan}:{c3.Id}" && Q(new AlbumQuery { Search = "#secret", CardType = "spell" }).Count == 0);
        Check("-#wish and -#spell leave out cards; -#monster leaves only spells and traps",
            !Q(S("-#wish")).Any(e => e.Code == dmg || e.Code == sangan) && !Q(S("-#spell")).Any(e => e.Code == n1.Code)
            && Q(S("-#monster")).All(e => (cards.Get(e.Code)!.Type & (CardType.Spell | CardType.Trap)) != 0) && Q(S("-#monster")).Count >= 3);
        Check("a \"-\" word leaves out what the word finds: -dragon drops Rare Metal Dragon and the Ultimate Dragon; #ultra -dragon is Dark Magician and Mirror Force; -MRD drops Sangan",
            !Q(S("-dragon")).Any(e => e.Code == rareMetal || e.Code == n4.Code) && Q(S("-dragon")).Count == p.Collection.Distinct - 2
            && Q(S("#ultra -dragon")).Select(e => e.Code).ToHashSet().SetEquals(new[] { darkMagician, n2.Code }) && !Q(S("-MRD")).Any(e => e.Code == sangan));
        Check("name words left over join into one phrase as v1: \"#new blue-eyes  ultimate\" finds the Ultimate Dragon; \"#new ultimate blue-eyes\" nothing",
            Q(S("#new blue-eyes  ultimate")).Select(e => e.Code).SequenceEqual(new[] { n4.Code }) && Q(S("#new ultimate blue-eyes")).Count == 0);
        Check("a set code still searches with tags: \"#slab LOB-005\" is Dark Magician",
            Q(S("#slab LOB-005")).Select(e => e.Code).SequenceEqual(new[] { darkMagician }));

        // 15.3 Names that hold tag words, unknown tags, #missing in the Cards tab.
        Check($"names with tag words are still found by name: gem -> {Show(Q(S("gem")))}; gift -> {Show(Q(S("gift")))}; rare -> {Show(Q(S("rare")))}; secret, ghost, gold find no rarity",
            Q(S("gem")).Select(e => e.Code).SequenceEqual(new[] { garnet }) && Q(S("gift")).Select(e => e.Code).SequenceEqual(new[] { giftElf })
            && Q(S("rare")).Select(e => e.Code).SequenceEqual(new[] { rareMetal }) && Q(S("secret")).Count == 0 && Q(S("ghost")).Count == 0);
        Check("a tag word and the name word differ: #gem is the gem slab, not Gem-Knight Garnet; #gift gift finds nothing (the Elf cost DP); #gem gem nothing",
            Q(S("#gem")).Select(e => e.Code).SequenceEqual(new[] { darkMagician }) && Q(S("#gift gift")).Count == 0 && Q(S("#gem gem")).Count == 0);
        Check("an unknown tag is ignored, never name text: #shiny == the empty box; #shiny dragon == dragon",
            Key(Q(S("#shiny"))) == Key(Q(S(""))) && Key(Q(S("#shiny dragon"))) == Key(Q(S("dragon"))) && Q(S("dragon")).Count == 2);
        Check("#missing MRD leaves the Cards tab's box out (no ghosts: the owned cards only); #missing alone is ignored, its other tags apply",
            Key(Q(S("#missing MRD #slab dragon"))) == Key(Q(S(""))) && Key(Q(S("#missing #slab"))) == Key(Q(S("#slab"))));
        Check("a box with no tag searches exactly as v1 (\"dark magician\", \"magician girl\", \"MRD-EN069\")",
            Q(S("dark magician")).Select(e => e.Code).ToHashSet().SetEquals(new[] { darkMagician, dmg }) && Q(S("magician girl")).Select(e => e.Code).SequenceEqual(new[] { dmg })
            && Q(S("MRD-EN069")).Select(e => e.Code).SequenceEqual(new[] { sangan }));

        // 15.4 The parse: every tag's kind, unknown tags, #missing, Reading and Hint.
        var kinds = AlbumSearch.CopyTags.Select(t => (t, AlbumTagKind.Copy)).Concat(new[] { ("wish", AlbumTagKind.Card), ("missing", AlbumTagKind.Missing) })
            .Concat(AlbumSearch.TypeTags.Select(t => (t, AlbumTagKind.CardType))).Concat(AlbumSearch.RarityTags.Select(t => (t, AlbumTagKind.Rarity))).ToList();
        var badKinds = kinds.Where(k => AlbumSearch.Parse("#" + k.Item1) is var pp && (pp.Tags.Count != 1 || pp.Tags[0].Kind != k.Item2 || pp.Tags[0].Word != k.Item1 || pp.Tags[0].Not || pp.Name != "")).ToList();
        Check($"every tag parses to its kind ({kinds.Count}: {AlbumSearch.CopyTags.Length} copy, 1 card, {AlbumSearch.TypeTags.Length} card type, #missing, {AlbumSearch.RarityTags.Count} rarity){(badKinds.Count > 0 ? ": wrong " + string.Join(", ", badKinds.Select(k => k.Item1)) : "")}",
            badKinds.Count == 0 && AlbumSearch.CopyTags.SequenceEqual(new[] { "slab", "raw", "gem", "mint", "foil", "spare", "picked", "desk", "original", "new", "gift", "front" })
            && AlbumSearch.TypeTags.SequenceEqual(new[] { "monster", "spell", "trap", "normal", "effect", "ritual", "fusion", "synchro", "xyz", "link", "pendulum" }));
        Check("tags ignore case and a trailing 's: #SLAB, #Secret, #Pharaoh's",
            AlbumSearch.Parse("#SLAB").Tags[0].Word == "slab" && AlbumSearch.Parse("#Secret").Tags[0].Kind == AlbumTagKind.Rarity
            && AlbumSearch.Parse("#Pharaoh's").Tags[0].Word == "pharaoh" && AlbumSearch.RaritiesFor("pharaoh").SequenceEqual(new[] { Rarity.PharaohsRare }));
        var r1 = AlbumSearch.Parse("#slab #secret dragon");
        Check($"Reading: \"{r1.Reading}\"", r1.Reading == "Reading: #slab · #secret · name 'dragon'" && r1.Hint == "" && r1.Name == "dragon" && r1.MissingSet == "");
        var r2 = AlbumSearch.Parse("-#slab blue-eyes  white -dragon #slab");
        Check($"Reading with negations and a repeat: \"{r2.Reading}\" (name \"{r2.Name}\", not {string.Join(",", r2.NotWords)})",
            r2.Reading == "Reading: -#slab · #slab · name 'blue-eyes white' · not name 'dragon'" && r2.Name == "blue-eyes white" && r2.NotWords.SequenceEqual(new[] { "dragon" })
            && r2.Tags.Count(t => t.Word == "slab") == 2);
        var plain = AlbumSearch.Parse("dark magician");
        Check("a box with no tag has no Reading and no hint, and isn't read as tags", plain.Reading == "" && plain.Hint == "" && !plain.HasTags && plain.Name == "dark magician"
            && !AlbumSearch.MayHaveTags("dark magician") && !AlbumSearch.MayHaveTags("blue-eyes - white") && AlbumSearch.MayHaveTags("-dragon") && AlbumSearch.MayHaveTags("#x"));
        var u = AlbumSearch.Parse("#shiny dragon");
        Check($"an unknown tag: kind Unknown, not in the name, the hint names the closest tag (\"{u.Hint}\"; \"{u.Reading}\")",
            u.Tags.Count == 1 && u.Tags[0].Kind == AlbumTagKind.Unknown && u.Name == "dragon" && u.Hint == $"No tag #shiny: did you mean #{AlbumSearch.Closest("shiny")}?"
            && u.Reading == "Reading: name 'dragon'");
        Check($"closest tags: #slb -> #{AlbumSearch.Closest("slb")}, #secrte -> #{AlbumSearch.Closest("secrte")}, #spel -> #{AlbumSearch.Closest("spel")}, #mising -> #{AlbumSearch.Closest("mising")}; hint \"{AlbumSearch.Parse("#slb").Hint}\"",
            AlbumSearch.Closest("slb") == "slab" && AlbumSearch.Closest("secrte") == "secret" && AlbumSearch.Closest("spel") == "spell" && AlbumSearch.Closest("mising") == "missing"
            && AlbumSearch.Parse("#slb").Hint == "No tag #slb: did you mean #slab?");
        var m1 = AlbumSearch.Parse("#missing MRD");
        var m2 = AlbumSearch.Parse("#slab #missing lob dragon");
        var m3 = AlbumSearch.Parse("#missing");
        var m4 = AlbumSearch.Parse("#missing #slab dragon");
        Check($"#missing MRD: MissingSet \"{m1.MissingSet}\", \"{m1.Reading}\", no hint", m1.MissingSet == "MRD" && m1.Reading == "Reading: #missing MRD" && m1.Hint == ""
            && m1.Tags.Count == 1 && m1.Tags[0].Kind == AlbumTagKind.Missing && m1.Tags[0].Arg == "MRD" && m1.Name == "");
        Check($"#missing with other words: MissingSet \"{m2.MissingSet}\" (upper case), the others ignored with a hint (\"{m2.Hint}\")",
            m2.MissingSet == "LOB" && m2.Reading == "Reading: #missing LOB" && m2.Hint == "#missing LOB opens that set's checklist: the other words are ignored");
        Check($"#missing alone: no set, the hint \"{m3.Hint}\"; with tags and no code the hint leads and the rest still reads (\"{m4.Reading}\")",
            m3.MissingSet == "" && m3.Hint == "Add a set code: #missing MRD" && m3.Reading == "" && m4.MissingSet == "" && m4.Hint == "Add a set code: #missing MRD"
            && m4.Reading == "Reading: #slab · name 'dragon'");
        var both = AlbumSearch.Parse("#missing #shny");
        Check($"two hints join: \"{both.Hint}\"", both.Hint == $"Add a set code: #missing MRD · No tag #shny: did you mean #{AlbumSearch.Closest("shny")}?");
        Check("a lone \"#\": the hint asks for a word; a lone \"-\" is name text (\"ark - soul\")", AlbumSearch.Parse("#").Hint == "Add a word after #, like #slab"
            && AlbumSearch.Parse("#slab ark - soul").Name == "ark - soul" && !AlbumSearch.Parse("- dragon").HasTags && AlbumSearch.Parse("- dragon").Name == "- dragon");

        // 15.5 Real names with '#' and '-' in them (vendor/BabelCDB): "#2" is never a tag, "-Assault-" never a "leave out".
        {
            var r = Fresh(0x7A66);
            uint luster = Named("Luster Dragon"), luster2 = Named("Luster Dragon #2"), jinzo = Named("Jinzo"), jinzo7 = Named("Jinzo #7"), assault = Named("Artmage Vandalism -Assault-");
            Check($"the named cards exist (Luster Dragon {luster}, Luster Dragon #2 {luster2}, Jinzo {jinzo}, Jinzo #7 {jinzo7}, Artmage Vandalism -Assault- {assault})",
                luster != 0 && luster2 != 0 && jinzo != 0 && jinzo7 != 0 && assault != 0);
            Put(r, luster, Rarity.Common);
            var l2raw = Put(r, luster2, Rarity.Common);
            var l2slab = Put(r, luster2, Rarity.SuperRare, grade: 9, slab: 9);
            Put(r, jinzo, Rarity.UltraRare);
            Put(r, jinzo7, Rarity.Common);
            Put(r, assault, Rarity.Common);
            var ri = Index(r);
            List<uint> RQ(string box, bool every = false) => ri.Pockets(new AlbumQuery { Search = box, EveryCopy = every }).Select(e => e.Code).ToList();
            var ld2 = AlbumSearch.Parse("luster dragon #2");
            Check($"\"luster dragon #2\" finds Luster Dragon #2 alone ({string.Join(", ", RQ("luster dragon #2").Select(Name))}); \"Jinzo #7\" Jinzo #7 alone; \"#7\" too",
                RQ("luster dragon #2").SequenceEqual(new[] { luster2 }) && RQ("Jinzo #7").SequenceEqual(new[] { jinzo7 }) && RQ("#7").SequenceEqual(new[] { jinzo7 })
                && RQ("luster dragon").ToHashSet().SetEquals(new[] { luster, luster2 }));
            Check($"\"#2\" is name text: no tag, no hint, no Reading, not read as tags (name \"{ld2.Name}\")",
                ld2.Tags.Count == 0 && ld2.Name == "luster dragon #2" && ld2.Hint == "" && ld2.Reading == "" && !ld2.HasTags
                && !AlbumSearch.MayHaveTags("luster dragon #2") && !AlbumSearch.MayHaveTags("Jinzo #7") && AlbumSearch.MayHaveTags("jinzo #slab"));
            Check($"\"#2\" with tags: \"#slab luster dragon #2\" is its slab (#{l2slab.Id}), \"#raw luster dragon #2\" its raw copy; \"{AlbumSearch.Parse("#raw luster dragon #2").Reading}\"",
                ri.Pockets(new AlbumQuery { Search = "#slab luster dragon #2", EveryCopy = true }).Select(e => e.Face.Id).SequenceEqual(new[] { l2slab.Id })
                && ri.Pockets(new AlbumQuery { Search = "#raw luster dragon #2", EveryCopy = true }).Select(e => e.Face.Id).SequenceEqual(new[] { l2raw.Id })
                && AlbumSearch.Parse("#raw luster dragon #2").Reading == "Reading: #raw \u00b7 name 'luster dragon #2'");
            Check("\"-#2\" leaves the #2 out: \"luster dragon -#2\" is Luster Dragon alone", RQ("luster dragon -#2").SequenceEqual(new[] { luster })
                && AlbumSearch.Parse("luster dragon -#2").NotWords.SequenceEqual(new[] { "#2" }));
            var asl = AlbumSearch.Parse("-assault-");
            Check($"a word ending in \"-\" is name text: \"-assault-\" finds Artmage Vandalism -Assault- ({string.Join(", ", RQ("-assault-").Select(Name))}); \"#common -Assault-\" too",
                RQ("-assault-").SequenceEqual(new[] { assault }) && asl.NotWords.Count == 0 && asl.Name == "-assault-" && !AlbumSearch.MayHaveTags("-assault-")
                && RQ("#common -Assault-").SequenceEqual(new[] { assault }));
            Check("-dragon still leaves out: no Luster Dragon, both Jinzos and the Artmage stay",
                RQ("-dragon").ToHashSet().SetEquals(new[] { jinzo, jinzo7, assault }) && AlbumSearch.Parse("-dragon").NotWords.SequenceEqual(new[] { "dragon" }));
        }

        // 15.5b A "-…-" span over several words ("I.A.S. -Invasive Alien Species-", 71768839) is name text as a whole.
        {
            var r = Fresh(0x7A67);
            uint ias = Named("I.A.S. -Invasive Alien Species-"), assault = Named("Artmage Vandalism -Assault-"), turmoil = Named("Artmage Peripeteia -Turmoil-"), luster = Named("Luster Dragon");
            Check($"the named cards exist (I.A.S. -Invasive Alien Species- {ias}, Artmage Vandalism -Assault- {assault}, Artmage Peripeteia -Turmoil- {turmoil}, Luster Dragon {luster})",
                ias == 71768839 && assault != 0 && turmoil != 0 && luster != 0);
            Put(r, ias, Rarity.Common);
            Put(r, assault, Rarity.Common);
            Put(r, turmoil, Rarity.SecretRare);
            Put(r, luster, Rarity.Common);
            var ri = Index(r);
            List<uint> RQ(string box) => ri.Pockets(new AlbumQuery { Search = box }).Select(e => e.Code).ToList();
            var full = AlbumSearch.Parse("I.A.S. -Invasive Alien Species-");
            Check($"its full name, \"-Invasive Alien Species-\" and \"invasive alien\" each find it ({string.Join(" | ", new[] { "I.A.S. -Invasive Alien Species-", "-Invasive Alien Species-", "invasive alien" }.Select(b => string.Join(", ", RQ(b).Select(Name))))})",
                RQ("I.A.S. -Invasive Alien Species-").SequenceEqual(new[] { ias }) && RQ("-Invasive Alien Species-").SequenceEqual(new[] { ias }) && RQ("invasive alien").SequenceEqual(new[] { ias }));
            Check($"the span is name text, not a leave-out (name \"{full.Name}\", no tags, not read as tags)",
                full.Name == "I.A.S. -Invasive Alien Species-" && full.NotWords.Count == 0 && !full.HasTags && !AlbumSearch.MayHaveTags("I.A.S. -Invasive Alien Species-")
                && !AlbumSearch.MayHaveTags("-invasive alien species-"));
            Check("with a tag: \"#common -invasive alien species-\" finds it; \"#common -invasive\" leaves it out (no closing \"-\")",
                RQ("#common -invasive alien species-").SequenceEqual(new[] { ias }) && !RQ("#common -invasive").Contains(ias) && RQ("#common -invasive").Count == 2);
            Check("the Artmage names still work, one word or with tags: \"-assault-\", \"peripeteia -turmoil-\", \"#secret -Turmoil-\"",
                RQ("-assault-").SequenceEqual(new[] { assault }) && RQ("peripeteia -turmoil-").SequenceEqual(new[] { turmoil }) && RQ("#secret -Turmoil-").SequenceEqual(new[] { turmoil }));
            var mixed = AlbumSearch.Parse("-dragon -assault-");
            Check($"-dragon still leaves out, beside a span too (\"-dragon -assault-\": not {string.Join(",", mixed.NotWords)}, name \"{mixed.Name}\"); -#common next to a span stays a tag",
                RQ("-dragon").ToHashSet().SetEquals(new[] { ias, assault, turmoil }) && mixed.NotWords.SequenceEqual(new[] { "dragon" }) && mixed.Name == "-assault-"
                && RQ("-dragon -assault-").SequenceEqual(new[] { assault })
                && AlbumSearch.Parse("-#common peripeteia -turmoil-") is var nc && nc.Tags.Count == 1 && nc.Tags[0].Not && nc.Name == "peripeteia -turmoil-"
                && RQ("-#common peripeteia -turmoil-").SequenceEqual(new[] { turmoil }));
        }

        // 15.6 Each tag keeps the words as typed (the chip's × takes out exactly those).
        {
            var regions = new[] { ("#missing MRD-EN", "MRD"), ("#missing LOB-E", "LOB"), ("#missing mrd-en069", "MRD"), ("#missing sdk", "SDK") }
                .Select(x => (x.Item1, want: x.Item2, got: AlbumSearch.Parse(x.Item1))).ToList();
            Check($"#missing takes a code with a region suffix as its set prefix ({string.Join(", ", regions.Select(x => $"\"{x.Item1}\" -> {x.got.MissingSet}"))}); hint none; a bad code (\"MRD-E!\") is name text",
                regions.All(x => x.got.MissingSet == x.want && x.got.Hint == "" && x.got.Reading == "Reading: #missing " + x.want)
                && regions[0].got.Tags[0].Typed == "#missing MRD-EN" && AlbumSearch.Parse("#missing MRD-E!").MissingSet == "" && AlbumSearch.Parse("#missing MRD-E!").Hint == AlbumSearch.MissingAloneHint);
            var typed = AlbumSearch.Parse("-#Pharaoh's  #missing mrd #SLAB #shiny #");
            Check($"each tag keeps the box's own words: {string.Join(" | ", typed.Tags.Select(t => $"{t.Word}=\"{t.Typed}\""))}",
                typed.Tags.Select(t => t.Typed).SequenceEqual(new[] { "-#Pharaoh's", "#missing mrd", "#SLAB", "#shiny", "#" })
                && typed.Tags[0].Word == "pharaoh" && typed.Tags[0].Not && typed.Tags[1].Arg == "MRD" && typed.Tags[2].Word == "slab");
        }
    }

    /// <summary>
    /// Section 15b (JAK-43; ALBUM-NEXT-DESIGN 4.1): the `albumview` line round-trips, unknown keys are ignored and dropped,
    /// bad values fall back to defaults, defaults are never written, and a save with no view re-saves byte-identical.
    /// </summary>
    private static void ViewMemory(Action<string, bool> Check, Func<uint, Profile> Fresh, PutCopy Put, uint darkMagician)
    {
        Console.WriteLine("\nThe album's view memory (JAK-43):");
        var tmp = Path.Combine(Path.GetTempPath(), $"ygo-albumview-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        var path = Path.Combine(tmp, "profile.txt");
        var p = Fresh(0xA1B1);
        Put(p, darkMagician, Rarity.UltraRare);
        p.AlbumLastSeen = 5;
        p.AlbumOpened = true;
        var d = new AlbumView();
        Check($"the defaults are v1's: set number, ascending, pages, per card, the Sets shelf, Release, Name ({d.Sort} {d.Descending} {d.Grid} {d.EveryCopy} {d.Shelf} {d.SetSort} {d.ThemeSort})",
            d.IsDefault && d.Sort == AlbumSort.SetNumber && !d.Descending && !d.Grid && !d.EveryCopy && d.Shelf == "sets" && d.SetSort == "release" && d.ThemeSort == "name" && d.Line() == null
            && p.AlbumView.IsDefault);
        p.Save(path, backup: false);
        var plain = File.ReadAllBytes(path);
        Check("a default view writes no albumview line", !File.ReadAllLines(path).Any(l => l.StartsWith("albumview")));
        Profile.Load(path)!.Save(path, backup: false);
        Check("a save with no albumview line loads with the defaults and re-saves byte-identical", File.ReadAllBytes(path).SequenceEqual(plain) && Profile.Load(path)!.AlbumView.IsDefault);

        p.AlbumView = new AlbumView { Sort = AlbumSort.Value, Descending = true, Grid = true, EveryCopy = true, Shelf = "themes", SetSort = "closest", ThemeSort = "size" };
        p.Save(path, backup: false);
        var lines = File.ReadAllLines(path);
        var back = Profile.Load(path)!.AlbumView;
        var line = lines.FirstOrDefault(l => l.StartsWith("albumview")) ?? "";
        Check($"\"{line}\" round-trips",
            lines.Count(l => l.StartsWith("albumview")) == 1 && line == "albumview sort=Value desc=1 layout=grid every=1 shelf=themes setsort=closest themesort=size"
            && back.Sort == AlbumSort.Value && back.Descending && back.Grid && back.EveryCopy && back.Shelf == "themes" && back.SetSort == "closest" && back.ThemeSort == "size");
        var once = File.ReadAllBytes(path);
        Profile.Load(path)!.Save(path, backup: false);
        Check("a save with a view re-saves byte-identical", File.ReadAllBytes(path).SequenceEqual(once));
        Check($"the line sits right after the album lines (line {Array.FindIndex(lines, l => l.StartsWith("albumview")) + 1}, after \"album 5 1\")",
            Array.FindIndex(lines, l => l.StartsWith("albumview")) > Array.IndexOf(lines, "album 5 1") && Array.IndexOf(lines, "album 5 1") >= 0);
        var allSorts = Enum.GetValues<AlbumSort>().All(s => AlbumView.Read($"sort={s}").Sort == s && AlbumView.Read($"sort={s.ToString().ToLowerInvariant()}").Sort == s);
        Check("every sort, shelf and shelf sort reads back (case ignored)", allSorts
            && AlbumView.Shelves.All(s => AlbumView.Read("shelf=" + s.ToUpperInvariant()).Shelf == s) && AlbumView.SetSorts.All(s => AlbumView.Read("setsort=" + s).SetSort == s)
            && AlbumView.ThemeSorts.All(s => AlbumView.Read("themesort=" + s).ThemeSort == s));
        Check("one key off its default writes the line (layout=grid); the screen's indexes map to the words",
            new AlbumView { Grid = true }.Line() == "albumview sort=SetNumber desc=0 layout=grid every=0 shelf=sets setsort=release themesort=name"
            && AlbumView.IndexOf(AlbumView.SetSorts, "complete") == 2 && AlbumView.IndexOf(AlbumView.ThemeSorts, "size") == 3 && AlbumView.IndexOf(AlbumView.ThemeSorts, "bogus") == 0);

        string Edit(params string[] replace)
        {
            File.WriteAllLines(path, lines.Where(l => !l.StartsWith("albumview")).Concat(replace));
            return path;
        }
        var unknown = Profile.Load(Edit("albumview sort=Name colour=blue zoom=3 desc=1 =x layout= junk"))!;
        unknown.Save(path, backup: false);
        var unknownLine = File.ReadAllLines(path).FirstOrDefault(l => l.StartsWith("albumview")) ?? "";
        Check($"unknown keys and stray words are ignored and dropped (\"{unknownLine}\")",
            unknown.AlbumView.Sort == AlbumSort.Name && unknown.AlbumView.Descending && !unknown.AlbumView.Grid && unknownLine == "albumview sort=Name desc=1 layout=pages every=0 shelf=sets setsort=release themesort=name");
        var bad = Profile.Load(Edit("albumview sort=Bogus desc=2 layout=round every=yes shelf=attic setsort=fastest themesort=release"))!;
        Check("bad values fall back to defaults (sort=Bogus desc=2 layout=round every=yes shelf=attic setsort=fastest themesort=release)", bad.AlbumView.IsDefault && bad.Dp == p.Dp
            && bad.Collection.Total == 1 && bad.AlbumLastSeen == 5);
        bad.Save(path, backup: false);
        Check("an all-default view (read back from bad values) writes no line", !File.ReadAllLines(path).Any(l => l.StartsWith("albumview")));
        var numeric = Profile.Load(Edit("albumview sort=4 sort=-1 desc=1"))!;
        Check($"a numeric sort is a bad value ({numeric.AlbumView.Sort}), the good key beside it still reads", numeric.AlbumView.Sort == AlbumSort.SetNumber && numeric.AlbumView.Descending);
        var empty = Profile.Load(Edit("albumview"))!;
        Check("a bare albumview line loads as the defaults", empty.AlbumView.IsDefault);
        var odd = new AlbumView { Shelf = "attic", SetSort = "Closest", ThemeSort = "" };
        Check($"an odd value set in code is written as its word or the default (\"{odd.Line()}\"); only odd values: default", odd.Line() == "albumview sort=SetNumber desc=0 layout=pages every=0 shelf=sets setsort=closest themesort=name"
            && new AlbumView { Shelf = "attic", ThemeSort = "" }.IsDefault);
        Directory.Delete(tmp, true);
    }

    /// <summary>The owner's save (read only, in memory): which spreads are open and how full, and what a first check would record.</summary>
    private static void SpreadsOnSave(Action<string, bool> Check, Profile real, AlbumIndex index, ICardDataProvider cards, string root, CardUnlocks unlocks, Circuits circuits,
        List<Personality> roster, PackCatalog catalog)
    {
        var ledger = (real.Dp, real.DpSpent.Values.Sum(), real.DpEarned.Values.Sum());
        int total = real.Collection.Total;
        var cat = SpreadCatalog.Load(Path.Combine(root, "campaign", SpreadCatalog.FileName));
        var names = roster.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First().Name);
        var ctx = new SpreadContext
        {
            Level = real.Level, ShopYear = circuits.ShopYear(real), LibraryOpen = real.LibraryOpen, ScenesSeen = real.Seen,
            SignatureOf = unlocks.SignatureOf, RivalBeaten = real.HasBeaten,
            RivalMet = id => real.HasBeaten(id) || unlocks.MeetCircuit(id) is int m && m >= 0 && circuits.IsUnlocked(m, real),
            OnSale = index.OnSale, NameOf = id => names.TryGetValue(id, out var n) ? n : id, Cards = cards,
        };
        Console.WriteLine($"    spreads on this save (shop year {ctx.ShopYear}, level {ctx.Level}, library {(ctx.LibraryOpen ? "open" : "closed")}):");
        foreach (var s in cat.All)
        {
            bool open = AlbumSpreads.IsOpen(real, s, ctx);
            var page = AlbumSpreads.Match(real, s, index, ctx);
            Console.WriteLine($"      {s.Id,-13} {(open ? "open  " : "sealed")} {page.Filled,2} of {s.Slots.Count,2}{(page.Complete ? " COMPLETE" : "")}"
                              + $"{(open ? "  " + string.Join(" | ", page.Pockets.Where(x => x.Copy == null).Select(x => (x.Sealed ? "sealed: " : "") + x.Text).Distinct().Take(4)) : "")}");
        }
        var done = AlbumSpreads.Check(real, cat, index, ctx, new DateTime(2026, 11, 29));
        var stamps = AlbumStamps.Check(real, index, catalog, new DateTime(2026, 11, 29), null, cat, ctx);
        Console.WriteLine($"    a first Album check would finish: {(done.Count > 0 ? string.Join(", ", done) : "none")}; first counted spread: {AlbumSpreads.FirstFinished(real) ?? "none"}; "
                          + $"spread stamps counted {AlbumSpreads.FinishedCount(real, cat)}; bookplate stamps it adds: {(stamps.Count > 0 ? string.Join(", ", stamps) : "none")}");
        Check($"the real save's spreads check moves no DP, writes no ledger line and adds no card ({real.Collection.Total} copies)",
            (real.Dp, real.DpSpent.Values.Sum(), real.DpEarned.Values.Sum()) == ledger && real.Collection.Total == total);
    }

    /// <summary>The first line two files differ at (1-based): "n: given | re-saved"; "none" when they match.</summary>
    private static string FirstDiff(string[] a, string[] b)
    {
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            if (i >= a.Length || i >= b.Length || a[i] != b[i]) return $"{i + 1}: \"{(i < a.Length ? a[i] : "")}\" | \"{(i < b.Length ? b[i] : "")}\"";
        return "none";
    }

    /// <summary>The editor's archetype chips for a card (<see cref="CardSearch.ArchetypesOf"/>), names only: what Themes must match.</summary>
    private sealed class CardSearchArchetypes
    {
        private readonly CardSearch _search;
        private readonly ICardDataProvider _cards;

        public CardSearchArchetypes(ICardDataProvider cards, Archetypes archetypes)
        {
            _cards = cards;
            _search = new CardSearch(cards);
            _search.SetArchetypes(archetypes);
        }

        public List<string> Of(uint code) => _search.ArchetypesOf(_cards.Get(code)!).Select(a => a.name).ToList();
    }
}
