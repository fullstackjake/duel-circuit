using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// The Recipe Book's unlock order and the recently used decks (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md sections D, B.4,
/// F "Recipe Book rows"; JAK-72 stage P1, engine half), run inside `--campaign-test` on a fixture campaign of its own: the stamps
/// a win gives, an old save's first stamps and their save lines, the orders' groups, <see cref="Profile.MarkDeckUsed"/> and
/// <see cref="RecipeBook.DeckOrder"/>, New Game+.
/// </summary>
public static class RecipeStampsTest
{
    /// <summary>Two circuits, a Tag Cup and a "was:" pairing met nowhere else (Vera's zombies), as in ClimbTest's fixture.</summary>
    private const string Fixture =
        "circuit: Fix A\nband: Beginner\nmatch: rookie-ryo classic\nmatch: brask warriors\nmatch: tink gadgets\nwas: 2 brask gadgets\n"
        + "circuit: Fix B\nband: Novice\nmatch: old-gus classic\nmatch: vera warriors\nwas: 2 vera zombies\n"
        + "tagcup: Fix Tag\nafter: Fix A\ntag: brask gadgets + old-gus zombies\n";

    public static int Run(ICardDataProvider cards, PrintingIndex printings, List<Personality> roster, Deck starter)
    {
        int failures = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} recipe order: {what}");
            if (!ok) failures++;
        }
        Console.WriteLine("\nRecipe Book order and recently used decks (unlock stamps, save lines, groups, deck order):");
        var circuits = Circuits.Parse(Fixture, roster);
        Profile Fresh() => Profile.New(starter, cards, printings);
        string Keys(IEnumerable<Recipe> rs) => string.Join(", ", rs.Select(r => r.Key));
        string Stamps(Profile p) => string.Join(" ", p.RecipeStamps.OrderBy(s => s.Value).Select(s => $"{s.Key}={s.Value}"));
        string SaveText(Profile p)
        {
            var file = Path.Combine(Path.GetTempPath(), $"ygo-recipeorder-{Guid.NewGuid():N}.txt");
            p.Save(file);
            var text = File.ReadAllText(file);
            File.Delete(file);
            File.Delete(file + ".bak");
            return text;
        }
        Profile LoadText(string text)
        {
            var file = Path.Combine(Path.GetTempPath(), $"ygo-recipeorder-{Guid.NewGuid():N}.txt");
            File.WriteAllText(file, text);
            var p = Profile.Load(file)!;
            File.Delete(file);
            return p;
        }
        bool NewLine(string line) => line.StartsWith("recipeseq ") || line.StartsWith("recipeat ") || line.StartsWith("deckused ");
        string Without(string text) => string.Join("\n", text.Split('\n').Where(l => !NewLine(l)));

        // 1. Two wins in the later circuit (B), then one in the earlier (A): the earlier circuit's recipe is newest.
        var p1 = Fresh();
        circuits.Record(p1, 1, 0, 0);
        circuits.Record(p1, 1, 1, 0);
        circuits.Record(p1, 0, 0, 0);
        var newest1 = RecipeBook.Ordered(circuits, p1, RecipeOrder.Newest);
        var first1 = newest1.FirstOrDefault()?.Rows.FirstOrDefault();
        var loaners1 = RecipeBook.Newest(circuits, p1);
        Check($"1. wins B.1, B.2, then A.1: Newest's first group {newest1.FirstOrDefault()?.Name} [{Keys(newest1.FirstOrDefault()?.Rows ?? new List<Recipe>())}], "
              + $"Newest() [{Keys(loaners1)}]; stamps {Stamps(p1)}",
            newest1.Count > 0 && newest1[0].Name == "NEW" && first1?.Key == "rookie-ryo|classic"
            && Keys(newest1[0].Rows) == "rookie-ryo|classic, vera|warriors, old-gus|classic" && Keys(loaners1) == Keys(newest1[0].Rows)
            && p1.RecipeSeq == 3 && RecipeBook.StampOf(first1!, p1) == 3);

        // 2. An old save (wins, no recipeat lines): Stamp numbers it in circuit order and the save gains exactly its lines; a second
        // load gives the same stamps and Stamp finds nothing more. Circuits.Migrate (the load path) stamps too, in All() order, with
        // the former recipe its migration keeps (Brask's gadgets: A.2 was won before that match's swap) in its place.
        var p2 = Fresh();
        foreach (var key in new[] { Profile.MatchKey(1, 0), Profile.MatchKey(0, 1), Profile.MatchKey(0, 0) }) p2.MatchWins[key] = 1;
        var oldText = SaveText(p2);
        var loaded = LoadText(oldText);
        bool noneBefore = loaded.RecipeStamps.Count == 0 && loaded.RecipeSeq == 0;
        bool stamped = RecipeBook.Stamp(circuits, loaded);
        var newText = SaveText(loaded);
        var again = LoadText(newText);
        bool stampedAgain = RecipeBook.Stamp(circuits, again);
        var migrated = LoadText(oldText);
        circuits.Migrate(migrated);
        var lines2 = newText.Split('\n').Where(NewLine).ToList();
        Check($"2. an old save: stamped {stamped} ({Stamps(loaded)}), latest circuit highest; new lines [{string.Join(" / ", lines2)}]; "
              + $"reloaded {Stamps(again)}, Stamp again {stampedAgain}; without the new lines the text is the old one {Without(newText) == oldText}; Migrate stamps {Stamps(migrated)}",
            noneBefore && stamped && Stamps(loaded) == "rookie-ryo|classic=1 brask|warriors=2 old-gus|classic=3" && loaded.RecipeSeq == 3
            && lines2.SequenceEqual(new[] { "recipeseq 3", "recipeat 1 rookie-ryo|classic", "recipeat 2 brask|warriors", "recipeat 3 old-gus|classic" })
            && Stamps(again) == Stamps(loaded) && again.RecipeSeq == 3 && !stampedAgain && SaveText(again) == newText
            && Without(newText) == oldText && !oldText.Split('\n').Any(NewLine)
            && Stamps(migrated) == "rookie-ryo|classic=1 brask|warriors=2 brask|gadgets=3 old-gus|classic=4");

        // 3. Nothing to write: a profile with no stamps and no used decks saves no recipeseq / recipeat / deckused line.
        var p3 = Fresh();
        var text3 = SaveText(p3);
        Check($"3. a new save writes none of the new lines ({text3.Split('\n').Count(NewLine)} found), a load keeps none",
            !text3.Split('\n').Any(NewLine) && LoadText(text3) is Profile back3 && back3.RecipeStamps.Count == 0 && back3.RecipeSeq == 0 && back3.DeckUsed.Count == 0);

        // 4. The orders' groups: A.1-A.3 and B.1 won (stamps in circuit order), rookie-ryo's opened in the book.
        var p4 = Fresh();
        foreach (var key in new[] { Profile.MatchKey(0, 0), Profile.MatchKey(0, 1), Profile.MatchKey(0, 2), Profile.MatchKey(1, 0) }) p4.MatchWins[key] = 1;
        RecipeBook.Stamp(circuits, p4);
        var all = RecipeBook.All(circuits);
        var rookie = all.First(r => r.Key == "rookie-ryo|classic");
        p4.Seen.Add(RecipeBook.SeenKey(rookie));
        // Recipe objects are new on every All() call: compared by key.
        var unlocked4 = RecipeBook.Unlocked(circuits, p4).Select(r => r.Key).ToHashSet();
        var unseen4 = all.Where(r => unlocked4.Contains(r.Key) && !p4.Seen.Contains(RecipeBook.SeenKey(r))).Select(r => r.Key).ToHashSet();
        var lockedAll = Keys(all.Where(r => !unlocked4.Contains(r.Key) && !r.Former));
        var newest4 = RecipeBook.Ordered(circuits, p4, RecipeOrder.Newest);
        var power = new Dictionary<string, int?> { ["rookie-ryo|classic"] = 1, ["brask|warriors"] = null, ["tink|gadgets"] = null, ["old-gus|classic"] = 5 };
        var strongest4 = RecipeBook.Ordered(circuits, p4, RecipeOrder.Strongest, r => power.TryGetValue(r.Key, out var s) ? s : null);
        var circuit4 = RecipeBook.Ordered(circuits, p4, RecipeOrder.Circuit);
        string Groups(List<RecipeGroup> gs) => string.Join(" | ", gs.Select(g => $"{g.Name}: {Keys(g.Rows)}"));
        bool NoLockedFormer(List<RecipeGroup> gs) => !gs.SelectMany(g => g.Rows).Any(r => r.Former && !unlocked4.Contains(r.Key));
        Check($"4a. Newest: {Groups(newest4)}",
            newest4.Select(g => g.Name).SequenceEqual(new[] { "NEW", "UNLOCKED", "LOCKED" })
            && newest4[0].Rows.Select(r => r.Key).ToHashSet().SetEquals(unseen4) && newest4[0].Rows.Count == unseen4.Count
            && Keys(newest4[0].Rows) == "old-gus|classic, tink|gadgets, brask|warriors" && Keys(newest4[1].Rows) == "rookie-ryo|classic"
            && Keys(newest4[2].Rows) == lockedAll && NoLockedFormer(newest4));
        Check($"4b. Strongest (old-gus 5, rookie-ryo 1, tink and brask unrated): {Groups(strongest4)}",
            strongest4.Select(g => g.Name).SequenceEqual(new[] { "UNLOCKED", "LOCKED" })
            && Keys(strongest4[0].Rows) == "old-gus|classic, rookie-ryo|classic, tink|gadgets, brask|warriors"
            && Keys(strongest4[1].Rows) == lockedAll && NoLockedFormer(strongest4));
        var formerHolder = Fresh();
        var veraZombies = all.First(r => r.Former && r.Key == "vera|zombies");
        formerHolder.Unlocks.Add(RecipeBook.FormerKey(veraZombies));
        var formerNewest = RecipeBook.Ordered(circuits, formerHolder, RecipeOrder.Newest);
        var formerCircuit = RecipeBook.Ordered(circuits, formerHolder, RecipeOrder.Circuit);
        Check($"4c. Circuit: {Groups(circuit4)}; a won former recipe is listed ({Groups(formerCircuit)}), a locked one never",
            circuit4.Count == 1 && circuit4[0].Name == "" && Keys(circuit4[0].Rows) == Keys(all.Where(r => !r.Former || unlocked4.Contains(r.Key)))
            && !circuit4[0].Rows.Any(r => r.Key == veraZombies.Key)
            && formerCircuit.Count == 1 && Keys(formerCircuit[0].Rows) == Keys(all)
            && formerNewest.Count == 2 && formerNewest[0].Name == "NEW" && Keys(formerNewest[0].Rows) == veraZombies.Key && formerNewest[1].Name == "LOCKED"
            && Groups(RecipeBook.Ordered(circuits, Fresh(), RecipeOrder.Newest)) == "LOCKED: " + Keys(all.Where(r => !r.Former)));

        // 5. Recently used decks: front, once, at most 8, empty ignored; the lines round trip (names and a stamp key with spaces).
        var p5 = Fresh();
        for (int i = 1; i <= 10; i++) p5.MarkDeckUsed($"deck number {i}");
        p5.MarkDeckUsed("deck number 5");
        p5.MarkDeckUsed("");
        var expectedUsed = new[] { 5, 10, 9, 8, 7, 6, 4, 3 }.Select(i => $"deck number {i}").ToList();
        p5.RecipeStamps["someone|a deck with spaces"] = 7;
        p5.RecipeSeq = 7;
        var back5 = LoadText(SaveText(p5));
        var order5 = RecipeBook.DeckOrder(new[] { "zeta", "Alpha", "beta", "cur", "used one", "used two", "zeta" }, "cur",
            new[] { "used two", "missing", "used one", "cur" }, d => d == "zeta" ? "Aardvark" : d);
        var noCurrent = RecipeBook.DeckOrder(new[] { "b", "A", "c" }, "gone", Array.Empty<string>(), d => d);
        var sameTitle = RecipeBook.DeckOrder(new[] { "b2", "b1" }, "", Array.Empty<string>(), d => "Same");
        Check($"5. used [{string.Join(", ", p5.DeckUsed)}], reloaded [{string.Join(", ", back5.DeckUsed)}], stamp {Stamps(back5)}; "
              + $"DeckOrder [{string.Join(", ", order5)}], no current [{string.Join(", ", noCurrent)}], same title [{string.Join(", ", sameTitle)}]",
            p5.DeckUsed.SequenceEqual(expectedUsed) && back5.DeckUsed.SequenceEqual(expectedUsed)
            && Stamps(back5) == "someone|a deck with spaces=7" && back5.RecipeSeq == 7
            && order5.SequenceEqual(new[] { "cur", "used two", "used one", "zeta", "Alpha", "beta" })
            && noCurrent.SequenceEqual(new[] { "A", "b", "c" }) && sameTitle.SequenceEqual(new[] { "b1", "b2" }));

        // 6. New Game+ (with and without circuits) keeps the stamps, the sequence and the used decks; a win then numbers on from there.
        var p6 = Fresh();
        circuits.Record(p6, 0, 0, 0);
        circuits.Record(p6, 1, 0, 0);
        p6.MarkDeckUsed("my deck");
        p6.MarkDeckUsed("other deck");
        var before6 = Stamps(p6);
        p6.NewGamePlus(circuits);
        bool kept = Stamps(p6) == before6 && p6.RecipeSeq == 2 && p6.DeckUsed.SequenceEqual(new[] { "other deck", "my deck" });
        circuits.Record(p6, 0, 1, 0);
        var p6b = LoadText(SaveText(p6));
        p6b.NewGamePlus();
        Check($"6. New Game+ keeps {before6} and [{string.Join(", ", p6.DeckUsed)}]; a later win: {Stamps(p6)}; without circuits, reloaded: {Stamps(p6b)}",
            before6 == "rookie-ryo|classic=1 old-gus|classic=2" && kept
            && Stamps(p6) == "rookie-ryo|classic=1 old-gus|classic=2 brask|warriors=3" && p6.RecipeSeq == 3
            && Stamps(p6b) == Stamps(p6) && p6b.RecipeSeq == 3 && p6b.DeckUsed.SequenceEqual(p6.DeckUsed));

        // 7. A Tag Cup win (RecordTag) stamps its two opponents' recipes right then: after an earlier circuit win, before a later one.
        var p7 = Fresh();
        circuits.Record(p7, 0, 0, 0);
        circuits.RecordTag(p7, 0, 0, 0);
        var afterTag = Stamps(p7);
        circuits.Record(p7, 1, 0, 0);
        Check($"7. circuit win, Tag Cup win, circuit win: after the tag win {afterTag}; at the end {Stamps(p7)}",
            afterTag == "rookie-ryo|classic=1 brask|gadgets=2 old-gus|zombies=3"
            && Stamps(p7) == "rookie-ryo|classic=1 brask|gadgets=2 old-gus|zombies=3 old-gus|classic=4" && p7.RecipeSeq == 4);
        return failures;
    }
}
