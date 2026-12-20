using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using Ygo.Engine.Protocol;
using Ygo.Engine.Replays;

namespace Ygo.Harness;

/// <summary>
/// `--renumber-test [save file]`: cards the card data renumbered (campaign/card-renumbers.txt, <see cref="CardRenumbers"/>).
/// 1 the table against the card data (every old id gone, every new id a real card with a script); 2 the table's grammar
/// (chains, loops, self-maps, missing or empty file); 3 a synthetic old save holding old ids on every kind of line loads
/// with the new ids and the same totals (copies, DP, ledger), merging a card held under both ids, keeping seeds and deck
/// names that look like an old id; 4 loading it twice changes nothing; 5 a .ydk (mods/decks and the save's recipes), a YDKE
/// link, an imported .ydk, the seen log and a replay; 6 with no table nothing changes; 7 (with a save file) a copy of a real
/// save reads the same with and without the table when it holds no old id. Everything is written to a temporary folder;
/// the save given is only read. Exit 1 on any failure.
/// </summary>
public static class RenumberTest
{
    public static int Run(string root, string[] args)
    {
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        int at = Array.IndexOf(args, "--renumber-test");
        string? realSave = at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("--") ? args[at + 1] : null;

        var before = CardRenumbers.Current;
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        static string KeyOf(string line) { var t = line.Trim(); var sp = t.IndexOf(' '); return sp < 0 ? t : t.Substring(0, sp); }
        var tablePath = Path.Combine(root, "campaign", CardRenumbers.FileName);
        var table = CardRenumbers.Load(tablePath);
        var temp = Path.Combine(Path.GetTempPath(), $"ygo-renumber-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            // ---- 1. The table against the card data ----
            Console.WriteLine($"\n1. The table ({tablePath}) against the card data:");
            var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
            var scripts = new HashSet<string>(Directory.GetFiles(Path.Combine(root, "vendor", "CardScripts"), "c*.lua", SearchOption.AllDirectories)
                .Select(Path.GetFileName)!);
            Check($"the table has the 33 pairs of the 2026-12-20 batch ({table.Count})", table.Count >= 33);
            var stillThere = table.Pairs.Keys.Where(o => cards.Get(o) != null).ToList();
            Check($"no old id is in the card data ({(stillThere.Count == 0 ? "none" : string.Join(", ", stillThere))})", stillThere.Count == 0);
            var notReal = table.Pairs.Values.Where(n => cards.Get(n) is not CardInfo c || c.Name.Length == 0 || c.Type == 0 || c.Alias != 0
                                                         || !scripts.Contains($"c{n}.lua")).ToList();
            Check($"every new id is a real card: in the data, named, typed, not an alias, with a script ({(notReal.Count == 0 ? "all" : "not: " + string.Join(", ", notReal))})", notReal.Count == 0);
            Check("every new id lists the old ids it went by (pictures named by an old id are found)",
                table.Pairs.All(kv => table.OldIdsOf(kv.Value).Contains(kv.Key)) && table.Pairs.Keys.All(o => table.OldIdsOf(o).Count == 0));
            var oldScripts = table.Pairs.Keys.Where(o => scripts.Contains($"c{o}.lua")).ToList();
            Check($"no old id has a script left ({(oldScripts.Count == 0 ? "none" : string.Join(", ", oldScripts))})", oldScripts.Count == 0);

            // ---- 2. The table's grammar ----
            Console.WriteLine("\n2. The table's grammar:");
            var t2 = CardRenumbers.Parse("# c\n1 2\n2 3   # chain\n5 5\n6 7\n7 6\nx 9\n8\n10 11 12\n13 14\n13 15\n0 4\n");
            Check("a chain is followed (1 -> 3, 2 -> 3)", t2.Map(1) == 3 && t2.Map(2) == 3);
            Check("a self-map, a loop, a malformed line and a 0 are ignored", t2.Map(5) == 5 && t2.Map(6) == 6 && t2.Map(7) == 7 && t2.Map(10) == 10 && t2.Map(0) == 0 && t2.Map(4) == 4);
            Check("a second pair for an old id: the first stands (13 -> 14)", t2.Map(13) == 14);
            Check("a missing file is the empty table", CardRenumbers.Load(Path.Combine(temp, "nope.txt")).IsEmpty);
            File.WriteAllText(Path.Combine(temp, "empty.txt"), "# nothing yet\n\n");
            Check("an empty file is the empty table", CardRenumbers.Load(Path.Combine(temp, "empty.txt")).IsEmpty && CardRenumbers.Parse("").IsEmpty);
            Check("ids in a field: whole digit runs only (not inside a longer number, not next to a \".\")",
                t2.MapText("1 21 12 x1 1x5 1@Rare 1,1 1:0:5 .1 1. a1b") == "3 21 12 x3 3x5 3@Rare 3,3 3:0:5 .1 1. a3b");
            Check("the old ids of a new id, chains followed (3: 1 and 2; 1: none)", t2.OldIdsOf(3).SequenceEqual(new uint[] { 1, 2 }) && t2.OldIdsOf(1).Count == 0);

            // The pairs the synthetic files use (real pairs from the table).
            var pairs = table.Pairs.OrderBy(p => p.Key).Take(6).ToList();
            if (pairs.Count < 6) { Console.WriteLine("  FAIL the table has fewer than 6 pairs: the rest can't run"); return 1; }
            uint A = pairs[0].Key, B = pairs[1].Key, C = pairs[2].Key, D = pairs[3].Key, E = pairs[4].Key, S = pairs[5].Key;
            uint nA = table.Pairs[A], nB = table.Pairs[B], nC = table.Pairs[C], nD = table.Pairs[D], nE = table.Pairs[E];   // the table itself, never Map
            const uint N = 14558127; // a card nobody renumbered
            Check($"the plain card {N} is in the data and not renumbered", cards.Get(N) != null && !table.IsOld(N));

            // ---- 3. A synthetic old save ----
            Console.WriteLine($"\n3. A synthetic old save (old ids {A}, {B}, {C}, {D}, {E}; seed {S} is a seed, not a card):");
            var oldSave = new[]
            {
                "# YgoCampaign save. One fact per line; one line per card copy: copy <id> <rarity> <grade> <wear seed> <copy id> <source>.",
                "version 1",
                "started 2026-11-03T01:24:40.0000000Z",
                "dp 5000",
                $"vanshelf 12 0,3 {A}.1.3,{N}.2.5,{C}.3.4",
                $"deck Deck {A}",                                    // a deck name that looks like an old id stays
                "packs 3", "exp 100", "tokens 1 0", "bought 0 0", "cycle 0",
                $"deckused Deck {A}",
                $"setdone DBGV {A}",
                "spent packs 100",
                "earned circuit 5100",
                $"nlowed {S}",                                        // a seed equal to an old id stays
                $"storyq kit",
                $"storyqgrant RivalGift {B} Rare 1 kit gift DBGV-EN002 Old%20Name DBGV%20Set Gus%20kept%20{B}",
                "alley 1",
                $"alleyopp t1 0 1 regular vera base {S} {A},{N} {B} Handle {A}",
                $"binder vera 1 0",
                $"stake vera 0 {A} Rare 8 0 {S} -",
                $"antelive t1 0 1 5 vera",
                $"antetheirs {B} Common 6 0 4242 -",
                $"anteyours {A} Common 4 {S} 90 Old 10 0 0 0 0",
                $"rail 300 9999 {C} Common 5 999123 91 Pack 50 0 0 0 0",
                $"unlisted k1 t1 regular - {A},{B} {C} The {A} Handle",
                $"capsulepin c2002 1 5 | {A}x2 {N}x1 {nB}x1 {B}x2 | {C}x1",
                $"careercard {A} 3 1",
                $"careercard {nC} 2 0",
                $"careercard {C} 1 1",
                $"careerhand 2026-12-01 {A},{B},{N} Hand {A}",
                $"careerdeck 4 2 0 {S} Deck {A}",
                $"wish {A} 2",
                $"wish {nC} 2",
                $"wish {C} 1",
                "wishfor my:Deck",
                "album 9 1",
                $"front 0 1 {A}",
                $"shelf 1 2 {B}",
                "copies 4242 40",
                $"copy {A} Common 7 {S} 1 Pack 50 0 0 0 0",
                $"copy {A} Rare 9 777 2 Pack 80 3 0 0 0 {A} DBGV-EN001 2026-10-01",
                $"copy {B} Common 5 888 3 Pack 50 0 0 0 0 0 - - gus-album",
                $"copy {N} Common 5 999 4 Pack 50 0 0 0 0",
                $"copy {nC} Common 5 111 5 Pack 50 0 0 0 0",
                $"copy {C} SuperRare 6 222 6 Pack 50 0 0 0 0",
                $"card {D} Common 2",                                // a save from before copies: counts by rarity
                "duels 7",
            };
            var oldPath = Path.Combine(temp, "save", "profile.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(oldPath)!);
            File.WriteAllLines(oldPath, oldSave);

            CardRenumbers.Use(CardRenumbers.Empty);
            var asIs = Profile.Load(oldPath)!;                      // as a build without the table reads it (old ids kept)
            CardRenumbers.Use(table);
            var p = Profile.Load(oldPath)!;

            string Copy(CardCopy c) => $"{c.Rarity}/{c.Grade}/{c.Seed}/{c.Source}/{c.Paid}/{c.Slab}/{c.Text}/{c.Set}/{c.Printed}/{c.Keepsake}";
            var oldCopies = asIs.Collection.All.ToDictionary(c => c.Id);
            var newCopies = p.Collection.All.ToDictionary(c => c.Id);
            Check($"the same copies by id ({oldCopies.Count} -> {newCopies.Count}), none lost or made", oldCopies.Count == newCopies.Count && oldCopies.Count == 8
                  && oldCopies.Keys.OrderBy(k => k).SequenceEqual(newCopies.Keys.OrderBy(k => k)));
            Check("every copy's card is its new id", newCopies.Values.All(c => !table.IsOld(c.Code))
                  && oldCopies.All(kv => newCopies[kv.Key].Code == table.Map(kv.Value.Code)));
            // (The "card" line's copies are made at load from the card's id, as an old save's always were: their grades follow the new id.)
            Check("every saved copy keeps rarity, grade, wear seed, source, price, slab and keepsake; its printing's text id is mapped",
                oldCopies.Where(kv => kv.Key <= 6).All(kv => Copy(newCopies[kv.Key]) == Copy(kv.Value).Replace($"/{A}/", $"/{nA}/")));
            Check($"the copy whose wear seed equals {S} keeps it", newCopies[1].Seed == S);
            Check($"held under both ids, the copies add up ({nC}: {p.Collection.Count(nC)} = 2)", p.Collection.Count(nC) == 2 && p.Collection.Count(C) == 0);
            Check($"an old count line (\"card {D} Common 2\") becomes 2 copies of {nD}", p.Collection.Count(nD) == 2 && p.Collection.Count(D) == 0);
            Check($"DP, ledger and duels unchanged ({asIs.Dp} -> {p.Dp})", p.Dp == asIs.Dp && p.Dp == 5000 && p.DuelsPlayed == 7
                  && p.DpEarned.OrderBy(x => x.Key).SequenceEqual(asIs.DpEarned.OrderBy(x => x.Key)) && p.DpSpent.OrderBy(x => x.Key).SequenceEqual(asIs.DpSpent.OrderBy(x => x.Key)));
            Check($"the wishlist: {nA} x2, and {nC} wanted 2 and 1: the larger, 2 (a target, not a tally)",
                p.Wishlist.TryGetValue(nA, out var wa) && wa == 2 && p.Wishlist.TryGetValue(nC, out var wc) && wc == 2 && !p.Wishlist.Keys.Any(table.IsOld)
                && p.Wishlist.Count == asIs.Wishlist.Count - 1);
            Check($"Moth's van shelf: the sold keys name the new ids, rarity and grade kept ({string.Join(",", p.VanShelfSoldCards.OrderBy(k => k))})",
                p.VanShelfSoldCards.SetEquals(new[] { $"{nA}.1.3", $"{N}.2.5", $"{nC}.3.4" }) && p.VanShelfSold.SetEquals(asIs.VanShelfSold) && p.VanShelfEpoch == 12);
            Check("set completion, the Album's front and shelf name the new ids", p.SetsDone["DBGV"] == nA && p.Front[0]?.Code == nA && p.Front[0]?.CopyId == 1 && p.Shelf[1]?.Code == nB);
            Check($"the Scorebook's card table: {nA} 3/1, {nC} merged 3/1; totals kept",
                p.Career.Cards.TryGetValue(nA, out var ca) && ca == (3, 1) && p.Career.Cards.TryGetValue(nC, out var cc) && cc == (3, 1) && !p.Career.Cards.Keys.Any(table.IsOld)
                && p.Career.Cards.Values.Sum(v => v.plays) == asIs.Career.Cards.Values.Sum(v => v.plays) && p.Career.Cards.Values.Sum(v => v.finishes) == asIs.Career.Cards.Values.Sum(v => v.finishes));
            Check($"the Scorebook's hand lists the new ids, its name kept (\"{p.Career.Hands.FirstOrDefault()?.Name}\")",
                p.Career.Hands.Count == 1 && p.Career.Hands[0].Main.SequenceEqual(new[] { nA, nB, N }) && p.Career.Hands[0].Name == $"Hand {A}");
            Check("the Scorebook's deck row keeps its name and hash", p.Career.Decks.TryGetValue($"Deck {A}", out var cd) && cd.Hash == S);
            Check($"deck names that look like an old id are kept (\"{p.Deck}\")", p.Deck == $"Deck {A}" && p.DeckUsed.SequenceEqual(new[] { $"Deck {A}" }));
            Check($"a No Limits pack's seed equal to an old id is kept ({string.Join(",", p.NoLimitsPacksOwed)})", p.NoLimitsPacksOwed.SequenceEqual(new[] { S }));
            var grant = p.StoryQueue.SelectMany(b => b.Grants).FirstOrDefault();
            Check($"the story queue's grant is of {nB}, its texts kept as written (\"{grant?.Text}\")", grant != null && grant.Code == nB && grant.Text == $"Gus kept {B}");
            var opp = p.AlleyOpponents.FirstOrDefault();
            Check("an alley opponent's added and cut cards are the new ids; its tint and handle kept",
                opp != null && opp.Added.SequenceEqual(new[] { nA, N }) && opp.Cut.SequenceEqual(new[] { nB }) && opp.Tint == S && opp.Handle == $"Handle {A}");
            Check("a stake in a binder is of the new id, its seed kept", p.Binders.TryGetValue("vera", out var vb) && vb.Cards.Count == 1 && vb.Cards[0].Code == nA && vb.Cards[0].Seed == S);
            Check("the live ante: theirs and yours are the new ids, seeds kept",
                p.AnteLive?.Theirs?.Code == nB && p.AnteLive?.Theirs?.Seed == 4242 && p.AnteLive?.Yours?.Code == nA && p.AnteLive?.Yours?.Seed == S);
            Check("Moth's rail holds the new id, its copy id and seed kept", p.Rail.Count == 1 && p.Rail[0].Copy.Code == nC && p.Rail[0].Copy.Id == 91 && p.Rail[0].Copy.Seed == 999123);
            var page = p.UnlistedPages.FirstOrDefault();
            Check("an Unlisted page's cards are the new ids, its handle kept", page != null && page.Added.SequenceEqual(new[] { nA, nB }) && page.Cut.SequenceEqual(new[] { nC }) && page.Handle == $"The {A} Handle");
            var pin = p.Capsule.Pins.FirstOrDefault();
            Check($"a Time Capsule pin's deck: {nA} x2, {N}, {nB} x3 (1 new + 2 old), extra {nC}",
                pin != null && pin.List.Main.Count == 6 && pin.List.Main.Count(c => c == nA) == 2 && pin.List.Main.Count(c => c == nB) == 3 && pin.List.Main.Contains(N)
                && pin.List.Extra.SequenceEqual(new[] { nC }));

            // ---- 3b. Only the fields that hold card ids ----
            Console.WriteLine("\n3b. Only the fields that hold card ids change (an allowlist by line key):");
            string One(string line) => table.SaveLines(new[] { line })[0];
            Check("a Time Capsule run's pack (code@Rarity): its cards mapped, its set and index kept",
                One($"capsulerunpack {A} DBGV {A}@Rare {N}@Common {B}@SuperRare") == $"capsulerunpack {A} DBGV {nA}@Rare {N}@Common {nB}@SuperRare");
            Check("a Time Capsule run's deck (idxN): mapped", One($"capsulerundeck {A}x2 {N}x1 | {C}x1") == $"capsulerundeck {nA}x2 {N}x1 | {nC}x1");
            Check("a bracket splash: added and cut mapped; slot, base, tint and handle kept",
                One($"bracketsplash 3 vera {A} {S} {A},{N} {B} Handle%20{A}") == $"bracketsplash 3 vera {A} {S} {nA},{N} {nB} Handle%20{A}");
            Check("Last call's offer: one card, a bag, a binder page mapped; day and price kept",
                One($"calendarlast 4 one-short {A} 0 {B}") == $"calendarlast 4 one-short {A} 0 {nB}"
                && One($"calendarlast 4 bag 900 1 {A},{N},{C}") == $"calendarlast 4 bag 900 1 {nA},{N},{nC}"
                && One($"calendarlast 4 binder 900 0 2004 {A}:3,{N}:1") == $"calendarlast 4 binder 900 0 2004 {nA}:3,{N}:1");
            Check("a copy's price and seed equal to old ids kept, its card and printing text id mapped",
                One($"copy {A} Common 7 {B} 9 Pack {C} 0 0 0 0 {A} DBGV-EN001 2026-10-01") == $"copy {nA} Common 7 {B} 9 Pack {C} 0 0 0 0 {nA} DBGV-EN001 2026-10-01");
            Check("Moth's rail: its price and expiry kept, its card and text id mapped",
                One($"rail {A} {B} {C} Common 5 {D} 91 Pack {E} 0 0 0 0 {C}") == $"rail {A} {B} {nC} Common 5 {D} 91 Pack {E} 0 0 0 0 {nC}");
            Check("a vanshelf line: its epoch and slots kept, only the codes of the sold keys mapped",
                One($"vanshelf {A} 1,2 {A}.1.3,{A}") == $"vanshelf {A} 1,2 {nA}.1.3,{nA}");
            // Lines with no card id: left as written even when a value equals an old id (DP, the ledger, counts, seeds, deck names).
            var noIds = new[]
            {
                $"dp {A}", $"spent packs {A}", $"earned circuit {A}", $"bountyowed {A}", $"exp {A}", $"packs {A}", $"tokens {A} {B}", $"bought {A} {B}",
                $"duels {A}", $"copies {A} {B}", $"calendarpaid 3 {A}", $"weekendpaid {A} {B}", $"win vera {A}", $"career wins {A}",
                $"deck Deck {A}", $"partnerdeck vera {A}", $"bracketslot 0 vera {A} 1500", $"bracket regular ev1 {A} 0 -1 0 Cup {A}",
                $"roadrun phase=seat stop=1 strikes=0 deck={A} chosen={B} kitindex=0 kitpassed=0 miles=0 first=0 flags=-",
                $"roadroute seat 0 vera {A} {B}", $"calendarpick 3 {A}", $"calendarbought 3 1 card:{A}", $"capsulerun box=c2002 pool=x stamp={A} n=1 seed={A}",
                $"liveduel regular ev1 0 0 0 {A}", $"weekendseat 0 vera {A} 1500", $"weekend b 1 5 open {A} {A}", $"weekendowed {A} DBGV",
                $"nlowed {A}", $"careerdeck 4 2 0 {A} Deck {A}", $"storyq kit {A}", $"storyqfill {A} {B}", $"albumview sort={A}",
                $"careerweekset 3 owndecks Deck%20{A}", $"unknownfuture {A} {B}",
            };
            var noIdsOut = table.SaveLines(noIds);
            var rewritten = noIds.Where((l, n) => noIdsOut[n] != l).ToList();
            Check($"{noIds.Length} lines with no card id (DP, ledger, counts, seeds, deck names, an unknown key) are left as written{(rewritten.Count > 0 ? ": not " + string.Join(" / ", rewritten) : "")}",
                rewritten.Count == 0 && noIdsOut.Count == noIds.Length);
            var numbersPath = Path.Combine(temp, "numbers", "profile.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(numbersPath)!);
            File.WriteAllLines(numbersPath, new[] { "version 1", $"dp {A}", $"spent packs {B}", $"earned circuit {C}", $"exp {D}", $"packs {E}", $"bountyowed {A}",
                                                    $"deck {A}", $"deckused {B}", $"partnerdeck vera {C}", $"duels {D}", $"copies 4242 1", $"copy {N} Common 5 999 1 Pack {A} 0 0 0 0" });
            CardRenumbers.Use(CardRenumbers.Empty);
            var n0 = Profile.Load(numbersPath)!;
            CardRenumbers.Use(table);
            var n1 = Profile.Load(numbersPath)!;
            Check($"through Profile.Load: DP {n1.Dp}, the ledger, EXP, packs, bounty, duels and a copy's price equal to old ids are kept",
                n1.Dp == n0.Dp && n1.Dp == (int)A && n1.Exp == n0.Exp && n1.PacksOpened == n0.PacksOpened && n1.BountyOwed == n0.BountyOwed && n1.DuelsPlayed == n0.DuelsPlayed
                && n1.DpEarned.OrderBy(x => x.Key).SequenceEqual(n0.DpEarned.OrderBy(x => x.Key)) && n1.DpSpent.OrderBy(x => x.Key).SequenceEqual(n0.DpSpent.OrderBy(x => x.Key))
                && n1.Collection.All.Single().Paid == n0.Collection.All.Single().Paid);
            Check($"through Profile.Load: deck names equal to old ids are kept (\"{n1.Deck}\")",
                n1.Deck == $"{A}" && n1.DeckUsed.SequenceEqual(n0.DeckUsed) && n1.PartnerDecks["vera"] == $"{C}");

            // ---- 4. Loading twice ----
            Console.WriteLine("\n4. Idempotent:");
            var once = Path.Combine(temp, "once.txt");
            var twice = Path.Combine(temp, "twice.txt");
            p.Save(once, backup: false);
            Profile.Load(once)!.Save(twice, backup: false);
            var onceLines = File.ReadAllLines(once);
            foreach (var l in oldSave.Concat(onceLines)) seenKeys.Add(KeyOf(l));
            Check("saved, loaded and saved again: the same file", onceLines.SequenceEqual(File.ReadAllLines(twice)));
            Check("the saved file has nothing left to map", table.SaveLines(onceLines).SequenceEqual(onceLines));
            var oldIdPattern = new System.Text.RegularExpressions.Regex($@"(^|[^0-9.])({string.Join("|", table.Pairs.Keys)})([^0-9.]|$)");
            var kept = onceLines.Where(l => oldIdPattern.IsMatch(l)).ToList();
            Check($"an old id is left only where it is a seed, a hash or a name ({kept.Count} lines: {string.Join(" / ", kept.Select(l => l.Split(' ')[0]))})",
                kept.Count > 0 && kept.All(l => l.StartsWith("copy ") || l.StartsWith("nlowed ") || l.StartsWith("stake ") || l.StartsWith("anteyours ") || l.StartsWith("alleyopp ")
                              || l.StartsWith("deck ") || l.StartsWith("deckused ") || l.StartsWith("careerdeck ") || l.StartsWith("careerhand ") || l.StartsWith("unlisted ")
                              || l.StartsWith("storyqgrant ")));
            Check("the copy count is the same after the round trip", Profile.Load(twice)!.Collection.All.Count() == oldCopies.Count);

            // ---- 5. Decks, links, imports, the seen log, a replay ----
            Console.WriteLine("\n5. Decks and other files:");
            var decks = Path.Combine(temp, "decks");
            Directory.CreateDirectory(decks);
            var ydk = $"#created by Duel Circuit\n#campaign\n#passes {A},{N},{A}\n#current {B}\n#pins {A}:0:1 {A}:1:2 {nB}:0:3 {B}:0:4 {N}:0:5\n#starters {A} {nA} {N}\n"
                      + $"#main\n{A}\n{A}\n{N}\n{nB}\n{B}\n#extra\n{C}\n!side\n{E}\n";
            File.WriteAllText(Path.Combine(decks, $"Old {A}.ydk"), ydk);
            var library = new DeckLibrary(Path.Combine(temp, "no-built-in"), decks);
            var d = library.Load($"Old {A}");
            Check($"mods/decks: Main {string.Join(",", d.Main)} (order and count kept)", d.Main.SequenceEqual(new[] { nA, nA, N, nB, nB }));
            Check("Extra and Side mapped; the deck's name (file name) kept", d.Extra.SequenceEqual(new[] { nC }) && d.Side.SequenceEqual(new[] { nE }) && d.Name == $"Old {A}");
            Check($"Ban Passes and #current mapped (\"{d.Note("passes")}\", \"{d.Note("current")}\")", BanPasses.Of(d).SequenceEqual(new[] { nA, N, nA }) && d.Note("current") == nB.ToString());
            Check($"starters: {nA} once, {N} kept", d.Starters.SequenceEqual(new[] { nA, N }));
            var pins = CopyPins.Read(d);
            int Pin(uint card, int k) => pins.TryGetValue((card, k), out var id) ? id : -1;
            Check($"pins: {nA} picks 0,1; {nB} keeps its own pick 0 and the old id's pick becomes 1; {N} kept (\"{d.Note("pins")}\")",
                pins.Count == 5 && Pin(nA, 0) == 1 && Pin(nA, 1) == 2 && Pin(nB, 0) == 3 && Pin(nB, 1) == 4 && Pin(N, 0) == 5);
            var again = Deck.ParseYdk(DeckCodes.ToYdk(d), d.Name);
            Check("the deck written and read again is the same (idempotent)", DeckCodes.ToYdk(again) == DeckCodes.ToYdk(d));
            var recipes = new MyRecipes(oldPath);
            var recipeFolder = Path.Combine(Path.GetDirectoryName(oldPath)!, MyRecipes.FolderName);
            Directory.CreateDirectory(recipeFolder);
            File.WriteAllText(Path.Combine(recipeFolder, "Mine.ydk"), ydk);
            var recipe = recipes.Load(MyRecipes.Prefix + "Mine");
            Check("a recipe saved in the save's recipes folder reads the new ids", recipe != null && recipe.Main.SequenceEqual(new[] { nA, nA, N, nB, nB }));
            var link = DeckCodes.ToYdke(new Deck { Main = new List<uint> { A, N }, Extra = new List<uint> { C }, Side = new List<uint>() });
            var fromLink = DeckCodes.Parse(link, "link");
            Check("a YDKE link with old ids reads the new ones", fromLink != null && fromLink.Main.SequenceEqual(new[] { nA, N }) && fromLink.Extra.SequenceEqual(new[] { nC }));
            var import = YdkImport.Read($"#main\n{A}\n{N}\n{N}\n#extra\n{C}\n", "imported", cards);
            Check($"an imported .ydk with old ids: every card known ({import.Error})", import.Deck != null && import.Unknown.Count == 0
                  && import.Deck.Main.SequenceEqual(new[] { nA, N, N }) && import.Deck.Extra.SequenceEqual(new[] { nC }));
            var seenPath = Path.Combine(decks, "seen.txt");
            File.WriteAllText(seenPath, $"duel 2026-12-15 08:23\tFern\tcampaign\n{A} 3\n{N} 1\n{nB} 2\n{B} 1\nduel 2026-12-14 08:23\tGus\tcampaign\n{C} 1\nviewed {A} {N} {nA}\n");
            var seen = SeenLog.Read(seenPath);
            Check($"the seen log: {nA} 3, {N} 1, {nB} merged 2+1 = 3; the older duel's {nC}",
                seen.Duels.Count == 2 && seen.Duels[0].Cards.SequenceEqual(new[] { (nA, 3), (N, 1), (nB, 3) }) && seen.Duels[1].Cards.SequenceEqual(new[] { (nC, 1) }));
            Check("the seen log's viewed cards: new ids, each once", seen.Viewed.SequenceEqual(new[] { nA, N }));
            CardRenumbers.Use(CardRenumbers.Empty);
            var replay = new Replay
            {
                Decks = new[] { new Deck { Main = new List<uint> { A, N, B }, Extra = new List<uint> { C } }, new Deck { Main = new List<uint> { N, E } } },
                Names = new[] { "You", "Gus" }, Characters = new[] { "you", "old-gus" }, DeckNames = new[] { "a", "b" },
            };
            replay.Responses.Add(new byte[] { 1, 2, 3 });
            var code = replay.ToCode();
            CardRenumbers.Use(table);
            var back = Replay.FromCode(code);
            Check("a replay recorded with old ids plays its decks under the new ids, same order, same answers",
                back != null && back.Decks[0].Main.SequenceEqual(new[] { nA, N, nB }) && back.Decks[0].Extra.SequenceEqual(new[] { nC })
                && back.Decks[1].Main.SequenceEqual(new[] { N, nE }) && back.Responses.Count == 1 && back.Responses[0].SequenceEqual(new byte[] { 1, 2, 3 }));
            var recorded = new List<byte[]> { BitConverter.GetBytes(A), BitConverter.GetBytes(A), BitConverter.GetBytes(N), new byte[] { 1, 2, 3 } };
            var seat = new ReplayDuelist(new ReplayFeed(recorded));
            var declared = seat.Respond(new AnnounceCardPrompt(), 0);
            var notDeclared = seat.Respond(new AnnounceNumberPrompt(), 0);
            var plainDeclared = seat.Respond(new AnnounceCardPrompt(), 0);
            var shortAnswer = seat.Respond(new AnnounceCardPrompt(), 0);
            Check("a replay's declared card (AnnounceCard) under an old id is declared under the new one; other answers and the recording kept",
                declared != null && BitConverter.ToUInt32(declared, 0) == nA && notDeclared != null && BitConverter.ToUInt32(notDeclared, 0) == A
                && plainDeclared != null && BitConverter.ToUInt32(plainDeclared, 0) == N && shortAnswer!.SequenceEqual(new byte[] { 1, 2, 3 })
                && BitConverter.ToUInt32(recorded[0], 0) == A);

            // ---- 6. No table ----
            Console.WriteLine("\n6. With no table (missing or empty file), nothing changes:");
            CardRenumbers.Use(CardRenumbers.Load(Path.Combine(temp, "nope.txt")));
            Check("the save's lines come back as they are", CardRenumbers.Current.SaveLines(oldSave).SequenceEqual(oldSave));
            var plain = Profile.Load(oldPath)!;
            Check("the old save loads with its old ids, every copy there", plain.Collection.All.Count() == oldCopies.Count && plain.Collection.Count(A) == 2 && plain.Dp == 5000);
            Check("a deck keeps its old ids", library.Load($"Old {A}").Main.SequenceEqual(new[] { A, A, N, nB, B }));

            // ---- 7. A real save (a copy; read only) ----
            if (realSave != null)
            {
                Console.WriteLine($"\n7. A real save ({realSave}, read only):");
                var copyPath = Path.Combine(temp, "real.txt");
                File.Copy(realSave, copyPath);
                var realLines = File.ReadAllLines(copyPath);
                int oldLines = realLines.Count(l => table.SaveLines(new[] { l })[0] != l);
                CardRenumbers.Use(CardRenumbers.Empty);
                var r0 = Profile.Load(copyPath)!;
                r0.Save(Path.Combine(temp, "real-without.txt"), backup: false);
                CardRenumbers.Use(table);
                var r1 = Profile.Load(copyPath)!;
                r1.Save(Path.Combine(temp, "real-with.txt"), backup: false);
                var without = File.ReadAllLines(Path.Combine(temp, "real-without.txt"));
                var with = File.ReadAllLines(Path.Combine(temp, "real-with.txt"));
                Console.WriteLine($"  {realLines.Length} lines, {oldLines} with an old id; {r1.Collection.All.Count()} copies, {r1.Dp} DP");
                if (oldLines == 0) Check("it reads the same with and without the table", without.SequenceEqual(with));
                else Check("its copies and DP are the same with and without the table", r0.Collection.All.Count() == r1.Collection.All.Count() && r0.Dp == r1.Dp);
                Check("the save itself is untouched", File.ReadAllLines(realSave).SequenceEqual(realLines));
                Check($"its DP and ledger are the same with and without the table ({r0.Dp} -> {r1.Dp})", r0.Dp == r1.Dp
                      && r1.DpEarned.OrderBy(x => x.Key).SequenceEqual(r0.DpEarned.OrderBy(x => x.Key)) && r1.DpSpent.OrderBy(x => x.Key).SequenceEqual(r0.DpSpent.OrderBy(x => x.Key)));
                foreach (var l in realLines.Concat(with)) seenKeys.Add(KeyOf(l));
            }

            // ---- 8. Every save line key is classified ----
            Console.WriteLine("\n8. Every save line key is in the card-id allowlist or the no-id list:");
            // The keys the engine writes, read from its source (AppendLine("key ..."), AppendLine($"{Key} ..."), Append(Key).Append(' '),
            // Write(sb, Key), $"{Key} ..." in AlbumSearch), with each constant looked up in its own file; plus every key in the saves above.
            int fromSource = 0;
            foreach (var file in Directory.GetFiles(Path.Combine(root, "src", "Ygo.Engine", "Campaign"), "*.cs"))
            {
                var text = File.ReadAllText(file);
                var consts = System.Text.RegularExpressions.Regex.Matches(text, @"\b(\w+)\s*=\s*""([a-z][a-z0-9]*)""")
                    .GroupBy(m => m.Groups[1].Value).ToDictionary(g => g.Key, g => g.First().Groups[2].Value);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"AppendLine\(\$?""([a-z][a-z0-9]*)[ ""{]"))
                { seenKeys.Add(m.Groups[1].Value); fromSource++; }
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text,
                             @"AppendLine\(\$""\{([A-Z]\w*)\} |\bsb\.Append\(([A-Z]\w*)\)\s*\.Append\((?:' '|"" )|\.Write\(sb, (\w+)\)|return \$""\{(Key)\} "))
                {
                    var name = new[] { m.Groups[1], m.Groups[2], m.Groups[3], m.Groups[4] }.First(g => g.Success).Value;
                    if (consts.TryGetValue(name, out var key)) { seenKeys.Add(key); fromSource++; }
                    else Check($"{Path.GetFileName(file)}: the save key constant {name} is found", false);
                }
            }
            var unclassified = seenKeys.Where(k => k.Length > 0 && !k.StartsWith("#") && !CardRenumbers.KeysWithIds.Contains(k) && !CardRenumbers.KeysWithoutIds.Contains(k))
                .OrderBy(k => k, StringComparer.Ordinal).ToList();
            var unseen = CardRenumbers.KeysWithIds.Concat(CardRenumbers.KeysWithoutIds).Where(k => !seenKeys.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (unseen.Count > 0) Console.WriteLine($"  (listed, not written by this source or these saves: {string.Join(", ", unseen)})");
            var both = CardRenumbers.KeysWithIds.Where(CardRenumbers.KeysWithoutIds.Contains).ToList();
            Check($"{seenKeys.Count} keys ({fromSource} writes in the source, the synthetic saves{(realSave != null ? ", the real save" : "")}): each is in exactly one list"
                  + (unclassified.Count > 0 ? $"; not classified: {string.Join(", ", unclassified)}" : "") + (both.Count > 0 ? $"; in both: {string.Join(", ", both)}" : ""),
                unclassified.Count == 0 && both.Count == 0 && seenKeys.Count > 100);
        }
        finally
        {
            CardRenumbers.Use(before);
            try { Directory.Delete(temp, true); } catch (IOException) { }
        }
        Console.WriteLine($"\nRenumber test: {passed} passed, {failures} failed.");
        return failures == 0 ? 0 : 1;
    }
}
