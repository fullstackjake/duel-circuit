using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-test [--break name,...]`: Gus's Time Capsule (JAK-54; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5). Part 1
/// (stage T1): the sealed builder's rules on hand-made piles and real packs, the buildable gate, the vault file's round trip
/// and every loader rule, and the box lines of campaign/capsules.txt (no later stage's Run is ever called here). Part 2 (stage T4) is the rules of the mode.
/// Every line states one rule and fails when it is broken; `--break` feeds a rule a deliberately wrong expectation (the names
/// are in <see cref="Breaks"/>): the run must then FAIL on that line. Piles are picked from the card data at run time by
/// property (type, level, value), never from a list of names written here. Writes no file.
/// </summary>
public static class CapsuleTest
{
    /// <summary>The rules `--break` can feed a wrong expectation, to see their line fail.</summary>
    public static readonly string[] Breaks =
    {
        "determinism", "outside", "copies", "size", "gate", "roundtrip", "problems", "boxes", "fixture", "ritual", "fusion", "extra", "tribute",
        "target",
    };

    /// <summary>What both parts share: the card data, the catalog, the check counters and the breaks.</summary>
    public sealed class Context
    {
        public string Root = "";
        public ICardDataProvider Cards = null!;
        public PackCatalog Catalog = null!;
        public Action<string, bool> Check = null!;
        public Func<string, bool> Br = null!;
    }

    public static int Run(string root, string[] args)
    {
        var broken = new HashSet<string>();
        for (int i = 0; args != null && i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        if (broken.Count > 0) Console.WriteLine($"--capsule-test with deliberately wrong expectations for: {string.Join(", ", broken)} (those lines must FAIL)");
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var ctx = new Context { Root = root, Cards = cards, Catalog = new PackCatalog(printings, cards), Check = Check, Br = broken.Contains };
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Part1(ctx);
        }
        catch (Exception e)
        {
            Check($"part 1 ran to the end (threw {e.GetType().Name}: {e.Message})", false);
        }
        Part2(ctx);
        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:F1} s)");
        Console.WriteLine(failures == 0 ? $"\nCapsule test: all {passed} checks passed." : $"\nCapsule test: {passed} passed, {failures} failed.");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Part 2, stage T4: the mode's rules (pairing, the offset, levels, the free seat, frames, save and load...). Not built yet.</summary>
    public static void Part2(Context ctx)
    {
        Console.WriteLine("\npart 2: not built (JAK-54 T4)");
    }

    /// <summary>Part 1, stage T1: the sealed builder, the gate, the vault file, the box lines.</summary>
    public static void Part1(Context ctx)
    {
        var cards = ctx.Cards;
        var catalog = ctx.Catalog;
        var Check = ctx.Check;
        var Br = ctx.Br;

        // Real booster cards only (in a catalog set's pool, no alternate art), in id order.
        var real = new HashSet<uint>(catalog.Sets.SelectMany(s => s.Pool.Values.SelectMany(x => x)));
        var pool = cards.All.Where(c => c.Alias == 0 && real.Contains(c.Code)).OrderBy(c => c.Code).ToList();
        var byName = new Dictionary<string, CardInfo>(StringComparer.Ordinal);
        foreach (var c in pool) byName.TryAdd(c.Name, c);
        var taken = new HashSet<uint>();
        // The n lowest-id real cards matching a property, each card used by one pick only (so piles don't overlap by accident).
        List<CardInfo> Pick(int n, Func<CardInfo, bool> pred, string what)
        {
            var list = pool.Where(c => !taken.Contains(c.Code) && pred(c)).Take(n).ToList();
            if (list.Count < n) throw new InvalidOperationException($"the card data has only {list.Count} of {n} {what}");
            foreach (var c in list) taken.Add(c.Code);
            return list;
        }
        const uint NormalMonster = CardType.Monster | CardType.Normal;
        bool Spell(CardInfo c) => (c.Type & CardType.Spell) != 0;
        bool NoRitual(CardInfo c) => (c.Type & CardType.Ritual) == 0;
        bool NoFusionText(CardInfo c) => c.Text.IndexOf("Fusion Summon", StringComparison.Ordinal) < 0;
        bool Normal(CardInfo c, int lo, int hi) => c.Type == NormalMonster && c.Level >= lo && c.Level <= hi;
        var strong = Pick(30, c => Normal(c, 4, 4) && AutoDeck.Value(c) >= 18, "Level-4 Normal monsters of Value >= 18");
        var medium = Pick(20, c => Normal(c, 3, 4) && AutoDeck.Value(c) >= 10 && AutoDeck.Value(c) <= 12, "Level 3-4 Normal monsters of Value 10-12");
        var weak = Pick(10, c => Normal(c, 1, 4) && AutoDeck.Value(c) <= 7, "Level 1-4 Normal monsters of Value <= 7");
        var tribute = Pick(5, c => Normal(c, 5, 6) && AutoDeck.Value(c) >= 10, "Level 5-6 Normal monsters of Value >= 10");
        var plain = Pick(10, c => Spell(c) && NoRitual(c) && NoFusionText(c) && AutoDeck.Value(c) == 8, "Spells with no role (Value 8)");
        var role = Pick(12, c => (Spell(c) || (c.Type & CardType.Trap) != 0) && NoRitual(c) && NoFusionText(c) && AutoDeck.Value(c) >= 15 && AutoDeck.Value(c) <= 17,
            "Spells or Traps of Value 15-17");
        Console.WriteLine($"\nPiles from the card data: {strong.Count} strong, {medium.Count} medium, {weak.Count} weak, {tribute.Count} tribute Normal monsters; "
                          + $"{plain.Count} plain and {role.Count} role spells/traps.");

        Collection Pile(IEnumerable<(CardInfo card, int n)> parts, bool reverse = false)
        {
            var list = parts.SelectMany(p => Enumerable.Repeat(p.card.Code, p.n)).ToList();
            if (reverse) list.Reverse();
            var pile = new Collection();
            foreach (var code in list) pile.Add(code, Rarity.Common);
            return pile;
        }
        IEnumerable<(CardInfo, int)> Each(IEnumerable<CardInfo> list, int n) => list.Select(c => (c, n));
        List<uint> Cards(Collection pile) => pile.Codes.SelectMany(c => Enumerable.Repeat(c, pile.Count(c))).ToList();
        int MonstersIn(Deck d) => d.Main.Count(c => (cards.Get(c)?.Type & CardType.Monster) != 0);
        var outside = new List<string>();
        // Every deck the test builds: nothing outside the pile, never over what it holds or 3, no token, Extra only Extra Deck monsters.
        List<string> Audit(Deck d, Collection pile, string label)
        {
            var found = new List<string>();
            foreach (var g in d.Main.Concat(d.Extra).GroupBy(c => c))
                if (g.Count() > Math.Min(pile.Count(g.Key), Collection.DeckCopies) || (cards.Get(g.Key)?.Type & CardType.Token) != 0)
                    found.Add($"{label}: {g.Key} x{g.Count()} (pile {pile.Count(g.Key)})");
            foreach (var e in d.Extra.Distinct())
                if (cards.Get(e) is not CardInfo ei || !ei.IsExtraDeckMonster) found.Add($"{label}: {e} in the Extra Deck is not an Extra Deck monster");
            if (d.Extra.Count > 15) found.Add($"{label}: Extra {d.Extra.Count}");
            return found;
        }
        Deck Build(Collection pile, AutoDeck.SealedOptions? o = null, string label = "")
        {
            var d = AutoDeck.BuildSealed(pile, cards, "capsule test", o).Deck;
            outside.AddRange(Audit(d, pile, label));
            return d;
        }
        uint fake = 1;
        while (cards.Get(fake) != null) fake++;
        bool Same(Deck a, Deck b) => a.Main.SequenceEqual(b.Main) && a.Extra.SequenceEqual(b.Extra);

        // ---- 1. The sealed builder -----------------------------------------------------------------------------------------
        Console.WriteLine("\nThe sealed builder (CAPSULE-LEVEL section 7, CAPSULE-BUILD-SPEC 3.1):");
        (Collection pile, List<(uint code, Rarity rarity)> pulls) Real(uint year, params string[] sets)
        {
            var pulls = new List<(uint, Rarity)>();
            int k = 0;
            foreach (var code in sets)
            {
                var set = catalog.Find(code) ?? throw new InvalidOperationException($"set {code} is not in the pack catalog");
                for (int n = 0; n < 4; n++, k++)
                    foreach (var pull in PackCatalog.Open(set, new Random((int)(Hash.Mix(0xCAFEu, year, (uint)k) & 0x7FFFFFFF))))
                        pulls.Add((pull.Code, pull.Rarity));
            }
            var pile = new Collection();
            foreach (var (c, r) in pulls) pile.Add(c, r);
            return (pile, pulls);
        }
        var (p2002, pulls2002) = Real(2002, "LOB", "MRD", "MRL");
        var (p2020, pulls2020) = Real(2020, "ETCO", "ROTD", "PHRA");
        var rev2002 = new Collection();
        foreach (var (c, r) in Enumerable.Reverse(pulls2002)) rev2002.Add(c, r);
        var d2002 = Build(p2002, label: "c2002");
        var d2002b = Build(p2002, label: "c2002 again");
        var d2002r = Build(rev2002, label: "c2002 reversed");
        var d2020 = Build(p2020, label: "c2020");
        var d2020b = Build(p2020, label: "c2020 again");
        if (Br("determinism")) d2002r.Main.Reverse();
        Check($"the same pile gives the same deck twice, and in reverse order of adding (c2002 and c2020 real packs: {pulls2002.Count} and {pulls2020.Count} pulls)",
            Same(d2002, d2002b) && Same(d2002, d2002r) && Same(d2020, d2020b));
        int links = pulls2020.Count(p => (cards.Get(p.code)?.Type & CardType.Link) != 0), pends = pulls2020.Count(p => (cards.Get(p.code)?.Type & CardType.Pendulum) != 0);
        var realAudit = Audit(d2002, p2002, "c2002").Concat(Audit(d2020, p2020, "c2020")).ToList();
        int realOutside = AutoDeck.Gate(Cards(p2002), d2002, cards).Outside + AutoDeck.Gate(Cards(p2020), d2020, cards).Outside;
        Check($"real packs build: c2002 Main {d2002.Main.Count} ({MonstersIn(d2002)} monsters) Extra {d2002.Extra.Count}; c2020 Main {d2020.Main.Count} "
              + $"({MonstersIn(d2020)} monsters) Extra {d2020.Extra.Count}, its pile holding {links} Link and {pends} Pendulum pulls; every card in the pile and within "
              + $"its count, the Extra only Extra Deck monsters ({realAudit.Count} faults), the gate's outside count {realOutside}",
            links > 0 && pends > 0 && d2002.Main.Count == 40 && d2020.Main.Count == 40 && realAudit.Count == 0 && realOutside == 0);
        int sizeWant = Br("size") ? 41 : 40;
        Check($"a 108-card pile gives a Main of exactly 40 and an Extra of at most 15 ({d2002.Main.Count}/{d2002.Extra.Count}, {d2020.Main.Count}/{d2020.Extra.Count})",
            pulls2002.Count == 108 && d2002.Main.Count == sizeWant && d2020.Main.Count == sizeWant && d2002.Extra.Count <= 15 && d2020.Extra.Count <= 15);
        var plainA = AutoDeck.Build(p2002, Ygo.Engine.DeckBuilding.Banlist.None, cards).Deck;
        var plainB = AutoDeck.Build(rev2002, Ygo.Engine.DeckBuilding.Banlist.None, cards).Deck;
        var plainC = AutoDeck.Build(p2002, Ygo.Engine.DeckBuilding.Banlist.None, cards).Deck;
        Check($"AutoDeck.Build on the same pile still gives 40 cards and the same deck twice ({plainA.Main.Count}, Extra {plainA.Extra.Count})",
            plainA.Main.Count == sizeWant && Same(plainA, plainC) && plainB.Main.Count == 40);

        // Copies: 5 held of one card, 2 of another.
        var five = strong[0];
        var two = strong[1];
        var copiesPile = new Collection();
        copiesPile.Add(five.Code, Rarity.Common, 3);
        copiesPile.Add(five.Code, Rarity.Rare, 2);
        copiesPile.Add(two.Code, Rarity.Common, 2);
        foreach (var c in medium.Take(15)) copiesPile.Add(c.Code, Rarity.Common, 3);
        var dCopies = Build(copiesPile, label: "copies");
        int nFive = dCopies.Main.Count(c => c == five.Code), nTwo = dCopies.Main.Count(c => c == two.Code);
        Check($"a pile holding 5 of a card (really held: {copiesPile.Count(five.Code)}) plays 3 of it, and a card held twice plays 2 ({nFive}, {nTwo})",
            copiesPile.Count(five.Code) == 5 && nFive == (Br("copies") ? 4 : 3) && nTwo == 2);

        // 39 playable cards: a Main of 39.
        var p39 = Pile(Each(strong.Take(13), 3));
        var d39 = Build(p39, label: "39");
        var g39 = AutoDeck.Gate(Cards(p39), d39, cards);
        Check($"a pile of 39 cards gives a Main of 39 and the gate fails with \"main 39\" ({d39.Main.Count}; {string.Join(", ", g39.Fails)})",
            d39.Main.Count == (Br("size") ? 40 : 39) && !g39.Ok && g39.Fails.Contains("main 39"));
        var pSpells = Pile(Each(plain, 3).Concat(Each(role.Take(5), 3)));
        var dSpells = Build(pSpells, label: "spells");
        var gSpells = AutoDeck.Gate(Cards(pSpells), dSpells, cards);
        Check($"a pile of spells and traps only builds a Main of {dSpells.Main.Count} and fails the gate on monsters ({string.Join(", ", gSpells.Fails)})",
            dSpells.Main.Count == 40 && !gSpells.Ok && gSpells.Fails.Contains("monsters 0") && gSpells.Fails.Contains("low monsters 0"));
        var pMon = Pile(Each(strong.Take(20), 3));
        var dMon = Build(pMon, label: "monsters");
        var gMon = AutoDeck.Gate(Cards(pMon), dMon, cards);
        Check($"a pile of monsters only builds 40 monsters; the gate says {(gMon.Ok ? "ok" : string.Join(", ", gMon.Fails))}",
            dMon.Main.Count == 40 && MonstersIn(dMon) == 40);
        var dEmpty = Build(new Collection(), label: "empty");
        var gEmpty = AutoDeck.Gate(new List<uint>(), dEmpty, cards);
        Check($"an empty pile gives an empty deck without throwing (gate: {string.Join(", ", gEmpty.Fails)})", dEmpty.Main.Count == 0 && dEmpty.Extra.Count == 0 && !gEmpty.Ok);

        // Rules 3 and 4 can leave the Main short of a pile of 40+: 11 Level 1-4 Normals and 20 different Level 5-6 Normals x 3.
        var big = Pick(20, c => Normal(c, 5, 6), "Level 5-6 Normal monsters");
        var pShort = Pile(Each(strong.Take(11), 1).Concat(Each(big, 3)));
        Deck? dShort = null;
        string shortThrew = "";
        try { dShort = Build(pShort, label: "short"); } catch (Exception e) { shortThrew = e.GetType().Name; }
        var gShort = dShort == null ? null : AutoDeck.Gate(Cards(pShort), dShort, cards);
        Check($"the tribute floor and caps can leave the Main short ({pShort.Total} cards, 11 no-tribute: Main {dShort?.Main.Count}{shortThrew}); the gate fails on main "
              + $"({(gShort == null ? "-" : string.Join(", ", gShort.Fails))})",
            shortThrew.Length == 0 && dShort != null && dShort.Main.Count < 40 && gShort != null && gShort.Fails.Contains($"main {dShort.Main.Count}") != Br("size"));
        // A token and an id the card data doesn't know: skipped.
        var token = cards.All.Where(c => c.Alias == 0 && (c.Type & CardType.Token) != 0).OrderBy(c => c.Code).First();
        var pOdd = Pile(Each(strong.Take(13), 3));
        pOdd.Add(token.Code, Rarity.Common, 3);
        pOdd.Add(fake, Rarity.Common, 3);
        Deck? dOdd = null;
        string oddThrew = "";
        try { dOdd = Build(pOdd, label: "token and unknown id"); } catch (Exception e) { oddThrew = e.GetType().Name; }
        Check($"a pile holding a token ({token.Code}) and an unknown id ({fake}) builds without them ({dOdd?.Main.Count} cards{oddThrew})",
            oddThrew.Length == 0 && dOdd != null && dOdd.Main.Count == 39 && !dOdd.Main.Contains(token.Code) && !dOdd.Main.Contains(fake) && !dOdd.Extra.Contains(fake));

        // Rituals: pairs from the card data (either card quotes the other's name).
        bool Pair(CardInfo s, CardInfo m) => s.Text.Contains("\"" + m.Name + "\"") || m.Text.Contains("\"" + s.Name + "\"");
        var ritualSpells = pool.Where(c => Spell(c) && !NoRitual(c)).ToList();
        var ritualMon = pool.Where(c => (c.Type & CardType.Monster) != 0 && !NoRitual(c) && c.Attack >= 2500
                                         && ritualSpells.Any(s => Pair(s, c))).First();
        var ritualSpell = ritualSpells.First(s => Pair(s, ritualMon));
        var loneSpell = ritualSpells.First(s => !Pair(s, ritualMon));
        var pLone = Pile(Each(strong.Take(13), 3).Append((loneSpell, 1)));
        var dLone = Build(pLone, label: "lone ritual spell");
        Check($"a lone Ritual Spell never enters (13 x 3 monsters and one Ritual Spell: Main {dLone.Main.Count}, the spell {dLone.Main.Count(c => c == loneSpell.Code)})",
            dLone.Main.Count == 39 && !dLone.Main.Contains(loneSpell.Code) && !Br("ritual"));
        var pPair = Pile(Each(medium, 2).Append((ritualMon, 2)).Append((ritualSpell, 1)));
        var dPair = Build(pPair, label: "ritual pair");
        var pNoSpell = Pile(Each(medium, 2).Append((ritualMon, 2)));
        var dNoSpell = Build(pNoSpell, label: "ritual monster alone");
        int pm = dPair.Main.Count(c => c == ritualMon.Code), ps = dPair.Main.Count(c => c == ritualSpell.Code);
        Check($"a Ritual pair enters together or not at all (2 monsters, 1 spell: {pm} and {ps} in the Main; without the spell, {dNoSpell.Main.Count(c => c == ritualMon.Code)} monsters; "
              + $"dead Ritual cards {AutoDeck.Gate(Cards(pPair), dPair, cards).DeadRituals})",
            pm == 1 && ps == (Br("ritual") ? 0 : 1) && !dNoSpell.Main.Contains(ritualMon.Code) && AutoDeck.Gate(Cards(pPair), dPair, cards).DeadRituals == 0);

        // Fusions: one whose material line names two Level 1-4 Normal monsters, with a "Fusion Summon 1 Fusion Monster" spell.
        List<string> Named(CardInfo f) => Regex.Matches(f.Text.TrimStart().Split('\n')[0], "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        var poly = pool.First(c => Spell(c) && NoRitual(c) && c.Text.Contains("Fusion Summon 1 Fusion Monster"));
        var fusions = pool.Where(c => (c.Type & CardType.Fusion) != 0).ToList();
        var fusion = fusions.First(f => Named(f) is var n && n.Count == 2 && n[0] != n[1]
                                        && n.All(x => byName.TryGetValue(x, out var m) && Normal(m, 1, 4) && !taken.Contains(m.Code)));
        var mats = Named(fusion).Select(x => byName[x]).ToList();
        var fillers = strong.Where(c => !mats.Contains(c)).Take(13).ToList();
        var fusion2 = fusions.First(f => f != fusion && Named(f) is var n && n.Count >= 1 && n.All(byName.ContainsKey)
                                         && n.All(x => !mats.Any(m => m.Name == x) && !fillers.Any(m => m.Name == x)));
        var generic = fusions.First(f => Named(f).Count == 0);
        // 36 + 1 fillers, 2 materials, the spell: exactly 40 Main Deck cards.
        var fusionParts = Each(fillers.Take(12), 3).Append((fillers[12], 1)).Concat(Each(mats, 1)).Append((fusion, 1)).Append((fusion2, 1)).Append((generic, 1)).ToList();
        var dFusion = Build(Pile(fusionParts.Append((poly, 1))), label: "fusion");
        var dNoPoly = Build(Pile(fusionParts.Append((strong[13], 1))), label: "fusion without its spell");
        Check($"a Fusion with its spell and named materials enters the Extra; one whose materials are missing, a generic one, and the same Fusion without the spell stay out "
              + $"(Extra {dFusion.Extra.Count}: {string.Join(" ", dFusion.Extra)}; without the spell {dNoPoly.Extra.Count})",
            dFusion.Main.Contains(poly.Code) && dFusion.Extra.Contains(fusion.Code) && !dFusion.Extra.Contains(fusion2.Code) && !dFusion.Extra.Contains(generic.Code)
            && dNoPoly.Extra.Count == (Br("fusion") ? 1 : 0));
        var dPolyAlone = Build(Pile(Each(strong.Take(13), 3).Append((poly, 1)).Append((fusion2, 1))), label: "fusion spell with no target");
        Check($"a Fusion spell with no summonable target never enters (Main {dPolyAlone.Main.Count}, the spell {dPolyAlone.Main.Count(c => c == poly.Code)})",
            dPolyAlone.Main.Count == 39 && !dPolyAlone.Main.Contains(poly.Code) && !Br("fusion"));
        // The spell over 40 medium monsters (20 x 2), with a Fusion whose named materials the pile lacks. Step 1's material check keeps
        // it out; with that check gone the Extra-time check and the redo still would, so this row catches only both gone together.
        bool InPile(IEnumerable<CardInfo> pileCards, string name) => pileCards.Any(c => c.Name == name);
        var fusionNoMats = fusions.First(f => Named(f) is var n && n.Count >= 1 && n.All(byName.ContainsKey) && !n.Any(x => InPile(medium, x)));
        var dNoMats = Build(Pile(Each(medium, 2).Append((poly, 1)).Append((fusionNoMats, 1))), label: "fusion spell, materials missing");
        Check($"a Fusion spell whose only Fusion lacks its named materials in the pile stays out over 40 other cards (Main {dNoMats.Main.Count}, "
              + $"the spell {dNoMats.Main.Count(c => c == poly.Code)}, its score {AutoDeck.Value(poly) + 9:0} against medium {medium.Max(AutoDeck.Value):0} + 4)",
            dNoMats.Main.Count == 40 && !dNoMats.Main.Contains(poly.Code) && dNoMats.Extra.Count == 0 && !Br("fusion"));
        // The spell, its Fusion and the Fusion's materials all in the pile, but the materials too weak to make the Main: the first fill
        // takes the spell, the Extra can't take the Fusion, and the redo drops the spell and refills to 40.
        bool WeakMain(CardInfo m) => (m.Type & CardType.Monster) != 0 && !m.IsExtraDeckMonster && NoRitual(m) && AutoDeck.Value(m) <= 9 && !medium.Contains(m);
        var fusionWeak = fusions.First(f => Named(f) is var n && n.Count >= 1 && n.All(x => byName.TryGetValue(x, out var m) && WeakMain(m)));
        var weakMats = Named(fusionWeak).GroupBy(x => x).Select(g => (byName[g.Key], g.Count())).ToList();
        var dWeak = Build(Pile(Each(medium, 2).Concat(weakMats).Append((poly, 1)).Append((fusionWeak, 1))), label: "fusion, weak materials");
        Check($"a Fusion spell whose Fusion's materials don't make the Main is dropped and the Main refilled to 40 (Main {dWeak.Main.Count}, the spell "
              + $"{dWeak.Main.Count(c => c == poly.Code)}, materials {string.Join(",", weakMats.Select(m => $"{m.Item1.Code}:{AutoDeck.Value(m.Item1):0}"))}, Extra {dWeak.Extra.Count})",
            dWeak.Main.Count == 40 && !dWeak.Main.Contains(poly.Code) && !dWeak.Extra.Contains(fusionWeak.Code) && !Br("fusion"));

        // Ties go to the lower id: two archetype-less Normal monsters of one Level, ATK and DEF, and 39 better cards; one slot left.
        var twin = pool.Where(c => !taken.Contains(c.Code) && Normal(c, 1, 4) && c.Setcodes.All(s => s == 0) && AutoDeck.Value(c) < 15)
            .GroupBy(c => (c.Level, c.Attack, c.Defense)).Where(g => g.Count() >= 2).OrderBy(g => g.Min(c => c.Code)).First().OrderBy(c => c.Code).Take(2).ToList();
        var dTie = Build(Pile(Each(strong.Take(13), 3).Append((twin[1], 1)).Append((twin[0], 1))), label: "tie");
        Check($"a tie for the last slot goes to the lower id ({twin[0].Code} and {twin[1].Code}, Level {twin[0].Level} {twin[0].Attack}/{twin[0].Defense}: "
              + $"{(dTie.Main.Contains(twin[0].Code) ? "the lower" : "")}{(dTie.Main.Contains(twin[1].Code) ? " the higher" : "")} in the Main of {dTie.Main.Count})",
            dTie.Main.Count == 40 && dTie.Main.Contains(twin[Br("determinism") ? 1 : 0].Code) && !dTie.Main.Contains(twin[Br("determinism") ? 0 : 1].Code));

        // Synchro, Xyz, Link.
        var tuners = Pick(2, c => c.Type == (CardType.Monster | CardType.Effect | 0x1000u) && c.Level >= 1 && c.Level <= 4, "Level 1-4 Tuner effect monsters");
        var synchro = pool.First(c => (c.Type & CardType.Synchro) != 0);
        var dSyn1 = Build(Pile(Each(strong.Take(13), 3).Append((tuners[0], 1)).Append((synchro, 1))), label: "synchro 1 tuner");
        var dSyn2 = Build(Pile(Each(strong.Take(12), 3).Append((strong[12], 2)).Append((tuners[0], 1)).Append((tuners[1], 1)).Append((synchro, 1))), label: "synchro 2 tuners");
        Check($"a Synchro stays out with 1 Tuner in the Main and enters with 2 ({dSyn1.Extra.Count}, {dSyn2.Extra.Count})",
            !dSyn1.Extra.Contains(synchro.Code) && dSyn2.Extra.Contains(synchro.Code) != Br("extra"));
        var rank3 = pool.First(c => (c.Type & CardType.Xyz) != 0 && c.Level == 3);
        var level3 = Pick(5, c => Normal(c, 3, 3), "Level-3 Normal monsters");
        var dXyz4 = Build(Pile(Each(strong.Take(12), 3).Concat(Each(level3.Take(4), 1)).Append((rank3, 1))), label: "xyz 4");
        var dXyz5 = Build(Pile(Each(strong.Take(11), 3).Append((strong[11], 2)).Concat(Each(level3, 1)).Append((rank3, 1))), label: "xyz 5");
        Check($"a Rank-3 Xyz stays out with 4 Level-3 monsters in the Main and enters with 5 ({dXyz4.Main.Count(c => level3.Any(l => l.Code == c))}, "
              + $"{dXyz5.Main.Count(c => level3.Any(l => l.Code == c))})",
            !dXyz4.Extra.Contains(rank3.Code) && dXyz5.Extra.Contains(rank3.Code) != Br("extra"));
        var link = pool.First(c => (c.Type & CardType.Link) != 0);
        var dLink15 = Build(Pile(Each(strong.Take(15), 1).Concat(Each(plain.Take(8), 3)).Append((plain[8], 1)).Append((link, 1))), label: "link 15");
        var dLink16 = Build(Pile(Each(strong.Take(16), 1).Concat(Each(plain.Take(8), 3)).Append((link, 1))), label: "link 16");
        Check($"a Link stays out below 16 Main monsters and enters at 16 ({MonstersIn(dLink15)}: {dLink15.Extra.Count}; {MonstersIn(dLink16)}: {dLink16.Extra.Count})",
            MonstersIn(dLink15) == 15 && !dLink15.Extra.Contains(link.Code) && MonstersIn(dLink16) == 16 && dLink16.Extra.Contains(link.Code) != Br("extra"));

        // The tribute floor.
        bool HasTribute(Deck d) => d.Main.Any(c => tribute.Any(t => t.Code == c));
        var dTrib11 = Build(Pile(Each(strong.Take(11), 1).Concat(Each(tribute.Take(3), 1)).Concat(Each(plain, 3))), label: "tribute 11");
        var dTrib12 = Build(Pile(Each(strong.Take(12), 1).Concat(Each(tribute.Take(3), 1)).Concat(Each(plain, 3))), label: "tribute 12");
        Check($"no tribute monster below 12 no-tribute monsters (11: {dTrib11.Main.Count(c => tribute.Any(t => t.Code == c))} tributes; "
              + $"12: {dTrib12.Main.Count(c => tribute.Any(t => t.Code == c))})",
            !HasTribute(dTrib11) && HasTribute(dTrib12) != Br("tribute"));

        // The monster target and the soft ceiling.
        var pTarget = Pile(Each(weak, 3).Concat(Each(role, 3)));
        int m14 = MonstersIn(Build(pTarget, new AutoDeck.SealedOptions { MonsterTarget = 14 }, "target 14"));
        int m18 = MonstersIn(Build(pTarget, null, "target default"));
        int m22 = MonstersIn(Build(pTarget, new AutoDeck.SealedOptions { MonsterTarget = 22 }, "target 22"));
        Check($"MonsterTarget sets the monster count when spells outscore the monsters (14 / default / 22: {m14} / {m18} / {m22})",
            m14 == 14 && m18 == (Br("target") ? 17 : 18) && m22 == 22);
        // 30 monsters of Value >= 18 outscore every role spell (15-17): all 30 play unless the ceiling holds them to 24.
        var pCeil = Pile(Each(strong, 1).Concat(Each(role.Take(6), 3)));
        int cOff = MonstersIn(Build(pCeil, null, "ceiling off")), cOn = MonstersIn(Build(pCeil, new AutoDeck.SealedOptions { SoftCeiling = true }, "ceiling on"));
        Check($"SoftCeiling holds the Main to 24 monsters when the pile has 16+ spells/traps with a role ({cOff} off, {cOn} on)", cOff > 24 && cOn == (Br("target") ? 25 : 24));

        // ---- 2. The gate --------------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe buildable gate (CAPSULE-LEVEL section 2; one rule broken at a time):");
        void GateRow(string what, Collection pile, Deck deck, string[] want)
        {
            var g = AutoDeck.Gate(Cards(pile), deck, cards);
            if (Br("gate") && want.Length > 0) want = new[] { want[0] + "0" };
            Check($"{what}: {(g.Ok ? "ok" : string.Join(", ", g.Fails))} (main {g.Main}, monsters {g.Monsters}, low {g.LowMonsters}, playable {g.Playable}, dead ritual {g.DeadRituals})",
                g.Ok == (want.Length == 0) && g.Fails.SequenceEqual(want));
        }
        var pGood = Pile(Each(strong.Take(15), 3));
        GateRow("a good pile passes", pGood, Build(pGood, label: "good"), Array.Empty<string>());
        GateRow("rule 1 alone: a Main of 39", pGood, new Deck { Main = Cards(pGood).Take(39).ToList() }, new[] { "main 39" });
        var pR2 = Pile(Each(strong.Take(15), 1).Concat(Each(role.Take(9), 3)));
        GateRow("rule 2 alone: 15 monsters", pR2, Build(pR2, label: "rule 2"), new[] { "monsters 15" });
        var pR2b = Pile(Each(strong.Take(12), 1).Concat(Each(tribute, 1)).Concat(Each(role.Take(9), 3)));
        GateRow("rule 2 alone: 12 low monsters (5 tributes)", pR2b, Build(pR2b, label: "rule 2 low"), new[] { "low monsters 12" });
        var pR3 = Pile(Each(strong.Take(13), 1).Concat(Each(weak, 1)).Concat(Each(plain.Take(7), 3)));
        GateRow("rule 3 alone: 13 playable cards", pR3, Build(pR3, label: "rule 3"), new[] { "playable 13" });
        // The 3-copy cap decides it: 13 playable cards x 3 and 2 more copies of one (41 copies, 39 counted).
        var pCap = Pile(Each(strong.Take(13), 3).Append((strong[0], 2)));
        GateRow("the playable count caps copies at 3 (13 x 3 + 2 more of one)", pCap, Build(pCap, label: "cap"), new[] { "main 39", "playable 39" });
        var pR4 = Pile(Each(strong.Take(15), 3).Append((loneSpell, 1)));
        var dR4 = Build(pGood, label: "rule 4");
        dR4.Main[39] = loneSpell.Code;
        GateRow("rule 4 alone: a Ritual Spell with no monster in the Main", pR4, dR4, new[] { "dead ritual 1" });
        var dForeign = Build(pGood, label: "foreign");
        dForeign.Main[0] = strong[20].Code; // a real monster the pile doesn't hold
        GateRow("rule 1's \"from the pool\" alone: a deck with one card not in the pile", pGood, dForeign, new[] { "outside 1" });
        if (Br("outside"))
        {
            // Real state: a built deck with a foreign card, through the same audit as every deck above.
            var broken = d2002.Clone();
            broken.Main[0] = fake;
            outside.AddRange(Audit(broken, p2002, "c2002 with a foreign card"));
        }
        Check($"no deck card outside its pile, over what the pile holds or over 3, and no token, over every deck built above ({outside.Count}: {string.Join("; ", outside.Take(3))})",
            outside.Count == 0);

        // ---- 3. The vault file -------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe vault file (CAPSULE-BUILD-SPEC 3.2):");
        var mix2002 = new List<(string, int)> { ("LOB", 4), ("MRD", 4), ("MRL", 4) };
        var text = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 1);
        var again = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 1);
        var other = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 2);
        var vault = CapsuleVault.Parse(text, c => cards.Get(c) != null);
        foreach (var pr in vault.Problems) Console.WriteLine($"    problem: {pr}");
        Check($"the fixture vault (c2002, 6 pools) parses with no problems ({vault.Problems.Count}), {vault.Pools.Count} pools, none disabled, all rated, marked \"fit fixture\"",
            vault.Problems.Count == 0 && vault.Pools.Count == 6 && vault.Pools.All(p => !p.Disabled && p.Rated) && vault.RatedStamp.Contains("fit fixture")
            && vault.Made.Contains("builder " + AutoDeck.SealedVersion));
        var written = vault.Write();
        Check($"Write(Parse(text)) gives the text back byte for byte ({written.Length} and {text.Length} chars), with no \\r",
            written == (Br("roundtrip") ? text + "\n" : text) && !text.Contains('\r') && CapsuleVault.Parse(written).Write() == written);
        if (Br("fixture"))
        {
            // Real state: one byte of the second text changed.
            int at = again.IndexOf("@Common", StringComparison.Ordinal);
            again = again.Substring(0, at - 1) + (again[at - 1] == '0' ? '1' : '0') + again.Substring(at);
        }
        Check("the same arguments give the same text, another seed another text", text == again && text != other);
        var v0 = vault.Pools[0];
        Check($"Cards holds 108 ids for 12 packs ({v0.Cards.Count()}); AsRated carries the pool's numbers ({v0.AsRated.Slug} {v0.AsRated.Elo} {v0.AsRated.FirstPct}/{v0.AsRated.SecondPct} {v0.AsRated.Turns})",
            v0.Packs.Count == 12 && v0.Cards.Count() == 108 && v0.AsRated.Slug == "capsule:c2002:0" && v0.AsRated.Elo == v0.Elo && v0.AsRated.Turns == v0.Turns
            && v0.AsRated.FirstPct == v0.FirstPct && v0.AsRated.SecondPct == v0.SecondPct && v0.Deck.Main.Count == 40);
        var t48 = System.Diagnostics.Stopwatch.StartNew();
        var text48 = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002);
        var v48 = CapsuleVault.Parse(text48, c => cards.Get(c) != null);
        Check($"a 48-pool fixture is Playable ({v48.Pools.Count} pools, {v48.Problems.Count} problems, Elo {v48.MinElo}-{v48.MaxElo}, edge {v48.SecondEdge:0.000}, "
              + $"{t48.Elapsed.TotalSeconds:F1} s; made: {v48.Made}); the 6-pool one is not (MinPools {CapsuleVault.MinPools})",
            v48.Playable != Br("fixture") && !vault.Playable && v48.Problems.Count == 0 && v48.MinElo <= v48.MaxElo && vault.MinElo <= vault.MaxElo && v48.MinElo < v48.MaxElo
            && CapsuleVault.Parse(text48).Write() == text48);

        // Each loader rule, by editing the fixture's text: a Problems line naming the pool, that pool disabled and no other, never a throw.
        var lines = text.Split('\n').ToList();
        int LineOf(string prefix) => lines.FindIndex(l => l.StartsWith(prefix, StringComparison.Ordinal));
        string Edited(Action<List<string>> edit) { var l = new List<string>(lines); edit(l); return string.Join("\n", l); }
        List<uint> PoolCards(int i) => vault.Pools[i].Cards.ToList();
        void Rule(string what, string edited, int[] disabled, string problem, Func<uint, bool>? exists = null, int pools = 6, string[]? kept = null)
        {
            CapsuleVault? v = null;
            string threw = "";
            try { v = CapsuleVault.Parse(edited, exists ?? (c => cards.Get(c) != null)); } catch (Exception e) { threw = e.GetType().Name; }
            var want = Br("problems") && disabled.Length > 0 ? disabled.Select(d => d + 1).ToArray() : disabled;
            var off = v?.Pools.Where(p => p.Disabled).Select(p => p.Index).OrderBy(x => x).ToArray() ?? Array.Empty<int>();
            var named = v?.Problems.Where(p => p.Contains(problem)).ToList() ?? new List<string>();
            bool namesPool = disabled.All(d => named.Any(p => p.StartsWith($"pool {d}:", StringComparison.Ordinal)));
            // kept: lines Write must give back as read (a disabled pool is never repaired on a rewrite).
            string writeThrew = "";
            var back = new HashSet<string>();
            try { if (v != null) back = new HashSet<string>(v.Write().Split('\n')); } catch (Exception e) { writeThrew = e.GetType().Name; }
            bool keptOk = kept == null || kept.All(back.Contains);
            Check($"{what}: {(threw.Length > 0 ? "threw " + threw : named.FirstOrDefault() ?? "no problem line")}; disabled [{string.Join(",", off)}]"
                  + (kept != null ? $"; Write gives its lines back as read: {(keptOk ? "yes" : "no")}" : "") + (writeThrew.Length > 0 ? $"; Write threw {writeThrew}" : ""),
                threw.Length == 0 && writeThrew.Length == 0 && v != null && named.Count > 0 && namesPool && off.SequenceEqual(want) && v.Pools.Count == pools && keptOk);
        }
        // An unknown id: a pull of pool 1 its deck doesn't play.
        var notPlayed = PoolCards(1).First(c => !vault.Pools[1].Deck.Main.Contains(c) && !vault.Pools[1].Deck.Extra.Contains(c));
        int packOf = vault.Pools[1].Packs.FindIndex(p => p.Pulls.Any(x => x.Code == notPlayed));
        Rule("an unknown card id", Edited(l => { int at = l.FindIndex(x => x.StartsWith($"pack 1.{packOf}: ")); l[at] = Regex.Replace(l[at], $" {notPlayed}@", $" {fake}@"); }),
            new[] { 1 }, "unknown card id");
        Rule("a pack with 8 pulls", Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 2.11: ")); l[at] = l[at].Substring(0, l[at].LastIndexOf(' ')); }), new[] { 2 }, "has 8 pulls");
        var foreign = PoolCards(0).First(c => !PoolCards(3).Contains(c));
        Rule("a deck with a card not in its packs", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 3: ")); l[at] = l[at].Replace("deck 3: ", $"deck 3: {foreign}x1 "); }),
            new[] { 3 }, "not drawn from its packs");
        var pulled4 = PoolCards(4).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var main4 = vault.Pools[4].Deck.Main.GroupBy(c => c).First(g => pulled4[g.Key] == g.Count());
        Rule("a deck with more copies than pulled", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 4: ")); l[at] = Regex.Replace(l[at], $"\\b{main4.Key}x{main4.Count()}\\b", $"{main4.Key}x{main4.Count() + 1}"); }),
            new[] { 4 }, "not drawn from its packs");
        var main5 = vault.Pools[5].Deck.Main.GroupBy(c => c).First();
        Rule("a Main of 39", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 5: ")); l[at] = Regex.Replace(l[at], $"\\b{main5.Key}x{main5.Count()}( |$)", main5.Count() == 1 ? "" : $"{main5.Key}x{main5.Count() - 1} "); }),
            new[] { 5 }, "Main Deck 39");
        Rule("an Extra of 16 (by text)", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 0: ")); l[at] = l[at].Substring(0, l[at].IndexOf('|')) + "| " + string.Join(" ", PoolCards(0).Take(16).Select(c => c + "x1")); }),
            new[] { 0 }, "Extra Deck 16");
        Rule("an elo line with no deck line", Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("deck 1: ")))), new[] { 1 }, "elo line with no deck line");
        Rule("a pool with no elo line in a rated vault", Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("elo 2: ")))), new[] { 2 }, "no elo line");
        Rule("a pack index given twice", Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 3.5: ")); l.Insert(at + 1, l[at]); }), new[] { 3 }, "given twice");
        Rule("a pool's deck line given twice", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 4: ")); l.Insert(at + 1, l[at]); }), new[] { 4 }, "a second deck line");
        Rule("a pool whose packs don't match the mix", Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 5.0: ")); l[at] = l[at].Replace("pack 5.0: LOB ", "pack 5.0: MRD "); }),
            new[] { 5 }, "don't match the box's mix");
        Rule("a pool's line that can't be read", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 2: ")); l[at] = "deck 2: 12xx | ?"; }), new[] { 2 }, "can't read");
        Rule("a garbage line (named by its line number, no pool disabled)", Edited(l => l.Insert(LineOf("made: ") + 1, "this is not a vault line")), Array.Empty<int>(), "can't read");
        var noRated = Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("rated: "))));
        Rule("elo lines with no rated: line (no pool disabled)", noRated, Array.Empty<int>(), "no rated: line");
        Check("... and that vault is not Playable, nor a 48-pool one without its rated: line",
            !CapsuleVault.Parse(noRated).Playable && !CapsuleVault.Parse(string.Join("\n", text48.Split('\n').Where(x => !x.StartsWith("rated: ")))).Playable != Br("problems"));
        Rule("no box: line (no pool disabled)", Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("box: ")))), Array.Empty<int>(), "no box line");
        Rule("an elo line given twice", Edited(l => { int at = l.FindIndex(x => x.StartsWith("elo 1: ")); l.Insert(at + 1, l[at]); }), new[] { 1 }, "a second elo line");
        Rule("a pack line for a pool with no deck and no elo line", Edited(l => l.Add("pack 9.0: " + l[l.FindIndex(x => x.StartsWith("pack 0.0: "))].Substring("pack 0.0: ".Length))),
            new[] { 9 }, "pack lines with no deck line", pools: 7);
        // Over 3 alone: pool 3's packs made to hold 4 of a card its deck plays, and the deck playing all 4.
        var x3 = vault.Pools[3].Deck.Main.GroupBy(c => c).OrderBy(g => g.Key).First();
        var deck3 = new HashSet<uint>(vault.Pools[3].Deck.Main.Concat(vault.Pools[3].Deck.Extra));
        Rule("a deck playing 4 of a card pulled 4 times (over 3 alone)", Edited(l =>
            {
                int need = 4 - PoolCards(3).Count(c => c == x3.Key);
                for (int i = 0; i < l.Count && need > 0; i++)
                {
                    if (!l[i].StartsWith("pack 3.")) continue;
                    var tokens = l[i].Split(' ');
                    for (int t = 2; t < tokens.Length && need > 0; t++)
                        if (uint.TryParse(tokens[t].Split('@')[0], out var c) && !deck3.Contains(c)) { tokens[t] = $"{x3.Key}@Common"; need--; }
                    l[i] = string.Join(" ", tokens);
                }
                int at = l.FindIndex(x => x.StartsWith("deck 3: "));
                l[at] = Regex.Replace(l[at], $"\\b{x3.Key}x{x3.Count()}\\b", $"{x3.Key}x4");
            }), new[] { 3 }, "(over 3)");
        string EloEdited(int pool, Func<string, string> edit, out string line)
        {
            var l = new List<string>(lines);
            int at = l.FindIndex(x => x.StartsWith($"elo {pool}: "));
            line = l[at] = edit(l[at]);
            return string.Join("\n", l);
        }
        var overflow = EloEdited(0, x => Regex.Replace(x, "games [0-9]+$", "games 99999999999"), out var overflowLine);
        Rule("an elo line with an overflowing number", overflow, new[] { 0 }, "can't read", kept: new[] { overflowLine });
        var arabic = EloEdited(1, x => Regex.Replace(x, "^elo 1: -?[0-9]+", "elo 1: ١٥٠٠"), out var arabicLine);
        Rule("an elo line with non-ASCII digits", arabic, new[] { 1 }, "can't read", kept: new[] { arabicLine });
        var hugeBox = Edited(l => l[l.FindIndex(x => x.StartsWith("box: "))] = "box: c2002 | 2002 | LOB:2000000000,MRD:4,MRL:4");
        Rule("a box line with a huge pack count (no throw, no pool disabled)", hugeBox, Array.Empty<int>(), "can't read the box line");
        string boxesThrew = "";
        int hugeBoxes = -1;
        try { hugeBoxes = CapsuleVault.Boxes(hugeBox + "\nbox: c1 | 1 | LOB:2000000000,MRD:2000000000\n").Count; } catch (Exception e) { boxesThrew = e.GetType().Name; }
        Check($"Boxes skips a huge pack count without throwing ({hugeBoxes} boxes{boxesThrew})", boxesThrew.Length == 0 && hugeBoxes == 0);

        // More round trips: an unrated vault, a vault with no pool, and the fixture under a comma-decimal culture.
        var unrated = string.Join("\n", lines.Where(x => !x.StartsWith("rated: ") && !x.StartsWith("elo ")));
        var vUnrated = CapsuleVault.Parse(unrated);
        var empty = new CapsuleVault { Box = "c2002", Years = "2002", Made = $"{CapsuleFixtures.Date} seed 1 builder {AutoDeck.SealedVersion} pools 0 rejected 0" };
        empty.Mix.AddRange(mix2002);
        var emptyText = empty.Write();
        var vEmpty = CapsuleVault.Parse(emptyText);
        Check($"an unrated vault and a vault with no pool round-trip byte for byte ({vUnrated.Problems.Count} and {vEmpty.Problems.Count} problems; {vUnrated.Pools.Count(p => p.Rated)} rated)",
            vUnrated.Problems.Count == 0 && vUnrated.Pools.Count == 6 && vUnrated.Pools.All(p => !p.Rated && !p.Disabled) && vUnrated.Write() == (Br("roundtrip") ? unrated + "\n" : unrated)
            && vEmpty.Problems.Count == 0 && vEmpty.Pools.Count == 0 && vEmpty.Write() == emptyText && !vUnrated.Playable);
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        string deText, deRound;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            deText = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 1);
            deRound = CapsuleVault.Parse(deText).Write();
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
        Check($"under de-DE the fixture text and its round trip are byte-identical to the invariant run ({deText.Length} chars)", deText == text && deRound == text);

        // A vault whose decks have an Extra Deck (c2020): the Main | Extra separator and the Extra read back.
        var text2020 = CapsuleFixtures.VaultText(cards, catalog, "c2020", new List<(string, int)> { ("ETCO", 4), ("ROTD", 4), ("PHRA", 4) }, pools: 3, seed: 1);
        var v2020 = CapsuleVault.Parse(text2020, c => cards.Get(c) != null);
        bool extrasMatch = text2020.Split('\n').Where(l => l.StartsWith("deck ")).All(l =>
        {
            try
            {
                int i = int.Parse(l.Substring(5, l.IndexOf(':') - 5));
                var written = l.Substring(l.IndexOf('|') + 1).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .SelectMany(t => Enumerable.Repeat(uint.Parse(t.Split('x')[0]), int.Parse(t.Split('x')[1]))).OrderBy(c => c);
                return v2020.Pools.Single(p => p.Index == i).Deck.Extra.OrderBy(c => c).SequenceEqual(written);
            }
            catch (FormatException) { return false; } // a deck line not in the spec's form
        });
        Check($"a c2020 fixture (3 pools, Extras {string.Join("/", v2020.Pools.Select(p => p.Deck.Extra.Count))}) parses with no problems ({v2020.Problems.Count}), "
              + "each Extra as written, and round-trips byte for byte",
            v2020.Problems.Count == 0 && v2020.Pools.Count == 3 && v2020.Pools.Any(p => p.Deck.Extra.Count > 0) && extrasMatch
            && v2020.Write() == (Br("roundtrip") ? text2020 + "\n" : text2020));

        // The exact line format (spec 3.2), from a one-pool vault built by hand with fixed numbers.
        var handPulls = strong.Take(9).Select((c, k) => new VaultPull { Code = c.Code, Rarity = k == 8 ? Rarity.SuperRare : Rarity.Common }).ToList();
        uint a = strong[0].Code, b = strong[1].Code;
        var hand = new CapsuleVault { Box = "c2002", Years = "2002", Made = "2026-12-10 seed 2002 builder sealed-1 pools 1 rejected 0", RatedStamp = "2026-12-11 6768 duels skilled seed 1 fit bt-1" };
        hand.Mix.Add(("LOB", 1));
        var handPool = new VaultPool
        {
            Index = 0, Rated = true, Elo = 1534.4, Se = 21.2, HalfA = 1541.3, HalfB = 1525.6, FirstPct = 55.4, SecondPct = 47.6, Turns = 13.84, Games = 282,
            Deck = new Deck { Main = new List<uint> { b, a, b }, Extra = new List<uint> { fusion.Code } },
        };
        handPool.Packs.Add(new VaultPack { Set = "LOB", Pulls = handPulls });
        hand.Add(handPool);
        var handLines = hand.Write().Split('\n').Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
        var (lo, hi) = a < b ? (a, b) : (b, a);
        var wantLines = new List<string>
        {
            "box: c2002 | 2002 | LOB:1",
            "made: 2026-12-10 seed 2002 builder sealed-1 pools 1 rejected 0",
            "rated: 2026-12-11 6768 duels skilled seed 1 fit bt-1",
            "pack 0.0: LOB " + string.Join(" ", handPulls.Select(p => $"{p.Code}@{p.Rarity}")),
            $"deck 0: {lo}x{(lo == a ? 1 : 2)} {hi}x{(hi == a ? 1 : 2)} | {fusion.Code}x1",
            Br("roundtrip") ? "elo 0: 1534.4" : "elo 0: 1534 se 21 halves 1541/1526 first 55 second 48 turns 13.8 games 282",
        };
        Check($"a hand-built vault writes the spec's exact lines ({string.Join(" / ", handLines.Skip(4))})", handLines.SequenceEqual(wantLines));

        var broken8 = CapsuleVault.Parse(Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 2.11: ")); l[at] = l[at].Substring(0, l[at].LastIndexOf(' ')); }));
        var rewritten = broken8.Write();
        var short8 = lines[LineOf("pack 2.11: ")];
        short8 = short8.Substring(0, short8.LastIndexOf(' '));
        Check($"a disabled pool survives Write as read (its short pack line kept; {CapsuleVault.Parse(rewritten).Pools.Count(p => p.Disabled)} disabled after a re-read)",
            rewritten.Split('\n').Contains(short8) != Br("roundtrip") && CapsuleVault.Parse(rewritten).Pools.Single(p => p.Index == 2).Disabled
            && CapsuleVault.Parse(rewritten).Pools.Count == 6 && CapsuleVault.Parse(rewritten).Write() == rewritten);
        var missing = CapsuleVault.Load(Path.Combine(ctx.Root, "build", "capsule-t1", "no-such-vault-" + Guid.NewGuid().ToString("N") + ".txt"));
        Check($"Load on a missing path gives an empty vault with one problem ({missing.Problems.FirstOrDefault()})",
            missing.Pools.Count == 0 && missing.Problems.Count == (Br("problems") ? 2 : 1) && !missing.Playable);

        // ---- 4. The box lines --------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe box lines (campaign/capsules.txt, CAPSULE-BUILD-SPEC 3.3):");
        var capsulesPath = Path.Combine(ctx.Root, "campaign", "capsules.txt");
        var capsules = File.ReadAllText(capsulesPath);
        var boxes = CapsuleVault.Boxes(capsules);
        var wantIds = new[] { "c2002", "c2004", "c2007", "c2008", "c2010", "c2012", "c2017", "c2020" };
        if (Br("boxes")) wantIds = wantIds.Reverse().ToArray();
        var missingSets = boxes.SelectMany(b => b.mix).Where(m => catalog.Find(m.set) == null).Select(m => m.set).ToList();
        Check($"the eight boxes in order, three sets of 4 packs each, every set in the pack catalog ({string.Join("; ", boxes.Select(b => $"{b.id} {b.years} {string.Join(",", b.mix.Select(m => m.set + ":" + m.packs))}"))})",
            boxes.Select(b => b.id).SequenceEqual(wantIds) && boxes.All(b => b.mix.Count == 3 && b.mix.All(m => m.packs == 4) && b.years == b.id.Substring(1))
            && missingSets.Count == 0);
        Check("capsules.txt has no \\r, starts with a comment, and every box line says ships no",
            !capsules.Contains('\r') && capsules.StartsWith("#") && capsules.Split('\n').Where(l => l.StartsWith("box:")).All(l => l.Contains("| ships no")));
        var withBad = capsules + "box: broken | | LOB:x\nbox: c1999 1999 LOB:4\nbox: c9999 | 1999 | LOB:4\n";
        var badBoxes = CapsuleVault.Boxes(withBad);
        Check($"a box line that can't be read is skipped ({badBoxes.Count} boxes from 8 good, 2 bad and 1 more good line)",
            badBoxes.Count == (Br("boxes") ? 11 : 9) && badBoxes.Last().id == "c9999");
    }
}
